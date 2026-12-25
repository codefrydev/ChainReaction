// Google H5 Games Ads (Ad Placement API) + analytics events.
// The game never waits on an ad that cannot show: if Google's script is blocked or not ready,
// every call here reports "unavailable" straight away.
window.adsbygoogle = window.adsbygoogle || [];
window.adBreak = window.adConfig = function (o) { window.adsbygoogle.push(o); };

window.gameAds = (function () {
    const START_TIMEOUT_MS = 3000;     // how long to wait for an ad to begin before moving on
    const REWARD_RETRY_MS = [4000, 8000, 15000, 30000, 60000]; // waits while no reward ad is available

    let dotNet = null;
    let ready = false;
    let adPlaying = false;
    let reward = null;                 // the reward ad currently on offer
    let rewardWanted = false;
    let rewardMisses = 0;
    let rewardTimer = 0;
    const events = [];                 // recent analytics events, handy when testing locally

    function track(name, pairs) {
        const params = {};
        for (let i = 0; pairs && i + 1 < pairs.length; i += 2) params[pairs[i]] = pairs[i + 1];
        events.push([name, params]);
        if (events.length > 200) events.shift();
        window.cfdMeasure?.(name, params); // to Google Analytics and Clarity, see measure.js
    }

    function adStarted() {
        adPlaying = true;
        window.blazorFunctions.SetAdPlaying(true);
        dotNet?.invokeMethodAsync('OnAdStarted');
    }

    function adEnded() {
        adPlaying = false;
        window.blazorFunctions.SetAdPlaying(false);
        dotNet?.invokeMethodAsync('OnAdEnded');
    }

    function offerReward(available) {
        dotNet?.invokeMethodAsync('OnRewardReady', available);
    }

    // Resolves once: when the break is over, or if no ad is playing by the time limit.
    // An ad that starts late still pauses the game through adStarted/adEnded.
    function settleOnce(resolve, timeoutValue, timeoutMs) {
        let open = true;
        const finish = value => { if (open) { open = false; clearTimeout(timer); resolve(value); } };
        const check = () => adPlaying ? (timer = setTimeout(check, 500)) : finish(timeoutValue);
        let timer = setTimeout(check, timeoutMs);
        return { finish, isOpen: () => open };
    }

    function setSound(on) {
        window.adConfig({ sound: on ? 'on' : 'off' });
    }

    function init(ref, soundOn) {
        dotNet = ref;
        window.adConfig({
            preloadAdBreaks: 'on',
            sound: soundOn ? 'on' : 'off',
            onReady: () => {
                ready = true;
                if (rewardWanted) prepareReward();
            }
        });
    }

    function betweenMatches() {
        if (!ready) {
            track('ad_break', ['placement', 'between_matches', 'status', 'unavailable']);
            return Promise.resolve('unavailable');
        }
        reward = null; // a new break cancels any reward on offer
        clearTimeout(rewardTimer);
        offerReward(false);
        return new Promise(resolve => {
            const wait = settleOnce(resolve, 'timeout', START_TIMEOUT_MS);
            window.adBreak({
                type: 'next',
                name: 'between_matches',
                beforeAd: adStarted,
                afterAd: adEnded,
                adBreakDone: info => {
                    const status = info?.breakStatus || 'other';
                    track('ad_break', ['placement', 'between_matches', 'status', status]);
                    wait.finish(status);
                }
            });
        });
    }

    // Call when a match that offers help starts, or when more help may be wanted.
    function prepareReward() {
        rewardWanted = true;
        rewardMisses = 0;
        if (ready && !reward) requestReward();
    }

    function requestReward() {
        clearTimeout(rewardTimer);
        const mine = reward = { show: null, wait: null };
        window.adBreak({
            type: 'reward',
            name: 'solo_help',
            beforeReward: show => {
                if (reward !== mine) return;
                mine.show = show;
                rewardMisses = 0;
                offerReward(true);
            },
            beforeAd: adStarted,
            afterAd: adEnded,
            adViewed: () => { },
            adDismissed: () => { },
            adBreakDone: info => {
                const status = info?.breakStatus || 'other';
                if (reward !== mine) return; // replaced by a newer break
                reward = null;
                offerReward(false);
                if (mine.wait) {
                    track('ad_break', ['placement', 'reward', 'status', status]);
                    // Google drops a preloaded ad if the screen has changed size since (a rotated phone).
                    // The player agreed to watch, so an ad that fails to show still earns the reward.
                    // Judge by status: a dropped ad also calls beforeAd and adDismissed.
                    mine.wait.finish(status !== 'dismissed');
                } else if (rewardMisses < REWARD_RETRY_MS.length) {
                    rewardTimer = setTimeout(requestReward, REWARD_RETRY_MS[rewardMisses++]);
                }
            }
        });
    }

    // Resolves true if the player earned the reward: they watched the ad, or it failed to show.
    // Closing it early earns nothing.
    function showReward() {
        const mine = reward;
        if (!mine?.show) return Promise.resolve(false);
        return new Promise(resolve => {
            mine.wait = settleOnce(resolve, true, START_TIMEOUT_MS);
            mine.show();
        });
    }

    function fillDisplay(element) {
        if (element && element.offsetWidth > 0 && !element.dataset.adsbygoogleStatus) {
            try { window.adsbygoogle.push({}); } catch (e) { console.warn('Display ad:', e); }
        }
    }

    return { init, setSound, betweenMatches, prepareReward, showReward, fillDisplay, track, events };
})();

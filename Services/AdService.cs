using Microsoft.JSInterop;

namespace ChainReaction.Services
{
    /// <summary>Shows ads through wwwroot/ads.js and sends analytics events.</summary>
    public sealed class AdService(IJSRuntime js, AdPolicy policy, TimeProvider clock) : IDisposable
    {
        /// <summary>
        /// Slot ID of the AdSense display unit for the Home page.
        /// While empty, the slot is not rendered and takes no space.
        /// </summary>
        public const string HomeDisplaySlot = "";
        public const string ClientId = "ca-pub-7757666112779873";

        private static readonly TimeSpan ShortestRealAd = TimeSpan.FromMilliseconds(500);

        private long adStartedAt;
        private DotNetObjectReference<AdService>? self;

        public AdPolicy Policy => policy;

        /// <summary>True while a full-screen ad covers the game: no moves, no bot turns.</summary>
        public bool IsShowing { get; private set; }

        /// <summary>True when a rewarded ad is loaded and can be offered.</summary>
        public bool RewardReady { get; private set; }

        public event Action? Changed;

        public Task InitAsync(bool soundOn)
        {
            self = DotNetObjectReference.Create(this);
            return Run("gameAds.init", self, soundOn);
        }

        /// <summary>Shows a full-screen ad if the limits allow. Always returns, ad or not.</summary>
        public async Task ShowBetweenMatchesAsync(bool nextIsCountedDaily)
        {
            if (!policy.CanShowBetweenMatches(nextIsCountedDaily)) return;
            try
            {
                await js.InvokeAsync<string>("gameAds.betweenMatches");
            }
            catch (JSException) { }
        }

        public Task PrepareRewardAsync() => Run("gameAds.prepareReward");

        /// <summary>Returns true if the ad was watched to the end, or failed to show. False if closed early.</summary>
        public async Task<bool> ShowRewardAsync(string purpose)
        {
            bool earned = false;
            try
            {
                earned = await js.InvokeAsync<bool>("gameAds.showReward");
            }
            catch (JSException) { }
            await TrackAsync("reward_result", "purpose", purpose, "earned", earned ? "yes" : "no");
            return earned;
        }

        public Task TrackAsync(string name, params string[] pairs) => Run("gameAds.track", name, pairs);

        public Task SetSoundAsync(bool on) => Run("gameAds.setSound", on);

        [JSInvokable]
        public void OnAdStarted()
        {
            adStartedAt = clock.GetTimestamp();
            IsShowing = true;
            Changed?.Invoke();
        }

        [JSInvokable]
        public void OnAdEnded()
        {
            // Google reports start and end even for an ad it then fails to show; those end at once.
            // The gap to the next ad runs from when the player got back to the game.
            if (clock.GetElapsedTime(adStartedAt) >= ShortestRealAd) policy.AdShown();
            IsShowing = false;
            Changed?.Invoke();
        }

        [JSInvokable]
        public void OnRewardReady(bool ready)
        {
            RewardReady = ready;
            Changed?.Invoke();
        }

        private async Task Run(string function, params object?[] args)
        {
            try
            {
                await js.InvokeVoidAsync(function, args);
            }
            catch (JSException) { } // An ad blocker may remove ads.js; the game carries on.
        }

        public void Dispose() => self?.Dispose();
    }
}

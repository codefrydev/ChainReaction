namespace ChainReaction.Services
{
    /// <summary>
    /// Decides whether a full-screen ad may show between matches. All limits live here.
    /// </summary>
    public class AdPolicy(TimeProvider clock)
    {
        public const int MatchesBeforeFirstAd = 2;
        public static readonly TimeSpan GapBetweenAds = TimeSpan.FromMinutes(3);
        public static readonly TimeSpan ShortestMatch = TimeSpan.FromSeconds(60);
        public const int LossesInARowThatSkipAds = 2;

        /// <summary>The player turned ads off. Rewarded ads stay, because players choose those one by one.</summary>
        public bool AdsOff { get; set; }

        private int matchesFinished;
        private int lossesInARow;
        private TimeSpan lastMatchLength;
        private DateTimeOffset? lastAd;

        public void MatchFinished(TimeSpan length, bool playerLost)
        {
            matchesFinished++;
            lastMatchLength = length;
            lossesInARow = playerLost ? lossesInARow + 1 : 0;
        }

        /// <summary>Call when any ad shows, including rewarded ones.</summary>
        public void AdShown() => lastAd = clock.GetUtcNow();

        public bool CanShowBetweenMatches(bool nextIsCountedDaily) =>
            !AdsOff
            && !nextIsCountedDaily
            && matchesFinished >= MatchesBeforeFirstAd
            && lastMatchLength >= ShortestMatch
            && lossesInARow < LossesInARowThatSkipAds
            && (lastAd is not DateTimeOffset shown || clock.GetUtcNow() - shown >= GapBetweenAds);
    }
}

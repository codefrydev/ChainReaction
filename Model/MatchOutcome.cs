namespace ChainReaction.Model
{
    /// <summary>What the result screen shows.</summary>
    public sealed class MatchOutcome
    {
        public required MatchDefinition Definition { get; init; }
        public required Player Winner { get; init; }

        /// <summary>Best first. The leader is on top if the match was still going when the player was knocked out.</summary>
        public required List<Player> Standings { get; init; }

        /// <summary>Null when there is no single human playing against bots.</summary>
        public bool? HumanWon { get; init; }

        /// <summary>False when the player is out but bots are still fighting.</summary>
        public bool MatchFinished { get; init; }

        public int Turns { get; init; }
        public int BiggestChain { get; init; }
        public bool UsedHelp { get; init; }
        public int Stars { get; init; }
        public bool NewBestChain { get; set; }
        public int DailyStreak { get; set; }
        public bool CanRewind { get; set; }
    }
}

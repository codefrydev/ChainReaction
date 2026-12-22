namespace ChainReaction.Model
{
    public enum MatchMode { Custom, Ladder, Daily }

    /// <summary>What to play: chosen on the Home page or by "Next Level", then run by the game page.</summary>
    public sealed record MatchDefinition(MatchMode Mode, int Rows, int Columns, List<Player> Players)
    {
        /// <summary>Pick the 9×6 orientation that suits the screen when the match starts.</summary>
        public bool AutoSize { get; init; }

        /// <summary>Swap rows and columns on wide screens when the match starts.</summary>
        public bool RotateToFit { get; init; }

        public int Level { get; init; }
        public string? BossName { get; init; }

        /// <summary>Win within this many of your own turns for a star. 0 means no target.</summary>
        public int TurnTarget { get; init; }

        public DateOnly? Date { get; init; }
        public int? Seed { get; init; }

        /// <summary>True for the day's first Daily Challenge, which sets the result everyone compares.</summary>
        public bool IsCountedDaily { get; init; }

        public List<(int Row, int Col, int Count, int PlayerIndex)> Opening { get; init; } = [];

        public MatchState CreateMatch(bool wideScreen)
        {
            int rows = Rows, cols = Columns;
            if (AutoSize) (rows, cols) = wideScreen ? (6, 9) : (9, 6);
            else if (RotateToFit && wideScreen) (rows, cols) = (cols, rows);

            var state = new MatchState(rows, cols, Players, Seed is int s ? new Random(s) : new Random());
            if (Opening.Count > 0) state.SetOpening(Opening);
            return state;
        }

        /// <summary>Daily bots answer the same position the same way for everyone.</summary>
        public Random? BotRandom(MatchState state) =>
            Seed is int s ? new Random(unchecked(s * 31 + state.TotalMoves * 7919)) : null;

        /// <summary>One star each for winning, beating the turn target, and using no Undo, Hint or Rewind.</summary>
        public static int CountStars(bool won, int turns, int turnTarget, bool usedHelp) =>
            !won ? 0 : 1 + (turns <= turnTarget ? 1 : 0) + (usedHelp ? 0 : 1);
    }
}

namespace ChainReaction.Model
{
    public sealed record DailyResult(DateOnly Date, bool Won, int Turns, int BiggestChain);

    public static class DailyChallenge
    {
        // Square, so phones and desktops get exactly the same board.
        public const int Size = 7;
        private const int OrbCellsPerSide = 6;

        public static MatchDefinition Create(DateOnly date, Player human, bool counted)
        {
            int seed = date.DayNumber * 1009 + 17;
            var rng = new Random(seed);
            bool weekend = date.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday;

            // Each side gets a mirrored half, so neither starts ahead. Corners are left out:
            // one orb there is already about to explode.
            var spots = new List<(int R, int C)>();
            for (int r = 0; r < Size; r++)
            {
                for (int c = 0; c < Size; c++)
                {
                    bool firstHalf = r * Size + c < Size * Size / 2;
                    if (firstHalf && BoardRules.Capacity(r, c, Size, Size) > 1) spots.Add((r, c));
                }
            }

            var opening = new List<(int, int, int, int)>();
            for (int i = 0; i < OrbCellsPerSide; i++)
            {
                int pick = rng.Next(spots.Count);
                var (r, c) = spots[pick];
                spots.RemoveAt(pick);
                int count = rng.Next(1, BoardRules.Capacity(r, c, Size, Size));
                bool swap = rng.Next(2) == 0;
                opening.Add((r, c, count, swap ? 1 : 0));
                opening.Add((Size - 1 - r, Size - 1 - c, count, swap ? 0 : 1));
            }

            return new MatchDefinition(MatchMode.Daily, Size, Size, LevelCatalog.WithBots(human, [weekend ? "Hard" : "Medium"]))
            {
                Date = date,
                Seed = seed,
                IsCountedDaily = counted,
                Opening = opening
            };
        }

        public static string ShareText(DailyResult result, int streak)
        {
            var outcome = result.Won ? $"🏆 Won in {result.Turns} turns" : $"💥 Lasted {result.Turns} turns";
            var streakLine = streak > 1 ? $"\n🔥 {streak}-day streak" : string.Empty;
            return $"Chain Reaction Daily · {result.Date:d MMM yyyy}\n{outcome} · longest chain ×{result.BiggestChain}{streakLine}\nhttps://codefrydev.in/ChainReaction/";
        }
    }
}

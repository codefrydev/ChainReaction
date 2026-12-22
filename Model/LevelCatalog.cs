namespace ChainReaction.Model
{
    public sealed record LevelInfo(int Number, int Rows, int Columns, string[] Bots, int TurnTarget, string? BossName)
    {
        public bool IsBoss => BossName is not null;
    }

    /// <summary>The solo ladder. Turn targets are the typical winning length
    /// in simulated matches (see LevelBalanceTests), so about half of wins earn that star.</summary>
    public static class LevelCatalog
    {
        private const string E = "Easy", M = "Medium", H = "Hard";

        public static readonly IReadOnlyList<LevelInfo> All = Build(
        [
            (5, 4, [E], 15, null), (6, 4, [E], 18, null), (6, 5, [E], 24, null), (7, 5, [E], 29, null), (6, 4, [M], 19, "Fuse"),
            (6, 5, [M], 25, null), (7, 5, [M], 29, null), (6, 5, [E, E], 18, null), (8, 6, [E], 42, null), (7, 5, [E, M], 21, "Twin Spark"),
            (8, 5, [M], 34, null), (8, 6, [M], 42, null), (7, 6, [E, E], 26, null), (7, 6, [M, E], 26, null), (6, 4, [H], 19, "Ignis"),
            (9, 6, [M], 48, null), (8, 6, [M, M], 30, null), (6, 5, [H], 25, null), (8, 6, [E, E, E], 23, null), (7, 6, [M, M], 25, "Blastline"),
            (7, 5, [H], 30, null), (9, 6, [M, M], 33, null), (8, 6, [H], 42, null), (8, 6, [M, M, E], 24, null), (8, 6, [H, M], 29, "Overload"),
            (9, 6, [H], 48, null), (9, 6, [M, M, M], 27, null), (9, 7, [H, M], 39, null), (9, 6, [H, H], 33, null), (9, 7, [H, H, H], 30, "Supernova"),
        ]);

        public static LevelInfo Get(int number) => All[Math.Clamp(number, 1, All.Count) - 1];

        private static List<LevelInfo> Build((int Rows, int Cols, string[] Bots, int Target, string? Boss)[] rows) =>
            rows.Select((l, i) => new LevelInfo(i + 1, l.Rows, l.Cols, l.Bots, l.Target, l.Boss)).ToList();

        public static MatchDefinition CreateMatch(int number, Player human)
        {
            var level = Get(number);
            return new MatchDefinition(MatchMode.Ladder, level.Rows, level.Columns, WithBots(human, level.Bots, level.BossName))
            {
                RotateToFit = true,
                Level = level.Number,
                TurnTarget = level.TurnTarget,
                BossName = level.BossName
            };
        }

        /// <summary>The human plus one bot per difficulty, in colours that stand apart from the human's.</summary>
        public static List<Player> WithBots(Player human, IEnumerable<string> difficulties, string? leadName = null)
        {
            var me = human.Clone();
            me.IsBot = false;
            var colors = Config.PresetColors
                .Where(c => Math.Abs(c.R - me.RColor) + Math.Abs(c.G - me.GColor) + Math.Abs(c.B - me.BColor) > 120)
                .ToList();

            var players = new List<Player> { me };
            foreach (var difficulty in difficulties)
            {
                int i = players.Count - 1;
                players.Add(new Player
                {
                    Name = i == 0 && leadName is not null ? leadName : Config.PresetBotNames[i],
                    RColor = colors[i].R,
                    GColor = colors[i].G,
                    BColor = colors[i].B,
                    IsBot = true,
                    BotDifficulty = difficulty
                });
            }
            return players;
        }
    }
}

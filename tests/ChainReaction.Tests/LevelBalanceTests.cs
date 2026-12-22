using Xunit.Abstractions;

namespace ChainReaction.Tests;

/// <summary>Plays every level many times with bots standing in for people of different skill.</summary>
public class LevelBalanceTests(ITestOutputHelper output)
{
    private const int Games = 120;
    private static readonly Player Me = new() { Name = "Me", RColor = 239, GColor = 68, BColor = 68 };

    private static (double WinRate, int MedianTurns) Measure(Func<int, MatchDefinition> create, string skill)
    {
        int wins = 0;
        var turns = new List<int>();
        for (int seed = 0; seed < Games; seed++)
        {
            var rng = new Random(seed * 7 + 1);
            var d = create(seed);
            var m = new MatchState(d.Rows, d.Columns, d.Players, rng);
            if (d.Opening.Count > 0) m.SetOpening(d.Opening);
            Simulation.Play(m, rng, skill);
            if (m.SoloHuman!.IsEliminated) continue;
            wins++;
            turns.Add(m.SoloHuman.MovesMade);
        }
        turns.Sort();
        return (wins / (double)Games, turns.Count == 0 ? 0 : turns[turns.Count / 2]);
    }

    [Theory]
    [InlineData(1, 10)]
    [InlineData(11, 20)]
    [InlineData(21, 30)]
    public void Every_level_is_winnable_and_its_turn_target_is_reachable(int first, int last)
    {
        var skills = new[] { "Easy", "Medium", "Hard" };
        var rows = new (LevelInfo Level, (double Win, int Turns)[] By)[last - first + 1];
        Parallel.For(0, rows.Length, new ParallelOptions { MaxDegreeOfParallelism = 3 }, i =>
            rows[i] = (LevelCatalog.Get(first + i), skills.Select(s => Measure(_ => LevelCatalog.CreateMatch(first + i, Me), s)).ToArray()));

        output.WriteLine("lvl board  bots                 easy      medium    hard      target");
        foreach (var (l, by) in rows)
            output.WriteLine($"{l.Number,3} {l.Rows}x{l.Columns}  {string.Join("+", l.Bots),-20} {string.Join("  ", by.Select(b => $"{b.Win,4:P0}/{b.Turns,2}"))}   {l.TurnTarget}");

        Assert.All(rows, r => Assert.True(r.By.Max(b => b.Win) >= 0.12, $"Level {r.Level.Number} is close to unwinnable"));
        Assert.All(rows, r => Assert.InRange(r.Level.TurnTarget, r.By[1].Turns - 4, r.By[1].Turns + 4));
        Assert.All(rows.Where(r => r.Level.Number <= 4), r => Assert.True(r.By[1].Win >= 0.6, $"Level {r.Level.Number} is too hard for a beginner"));
    }

    [Fact]
    public void Daily_is_a_fair_fight()
    {
        var start = new DateOnly(2027, 1, 4);
        var (win, turns) = Measure(i => DailyChallenge.Create(start.AddDays(i), Me, true), "Medium");
        output.WriteLine($"daily {win:P0} / {turns}");
        Assert.InRange(win, 0.25, 0.75);
    }
}

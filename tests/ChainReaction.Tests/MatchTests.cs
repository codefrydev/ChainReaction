namespace ChainReaction.Tests;

public class MatchTests
{
    private static Player P(string name, bool bot = false, string difficulty = "Medium") =>
        new() { Name = name, IsBot = bot, BotDifficulty = difficulty, RColor = name.Length * 20 };

    private static MatchState TwoPlayers(int rows = 5, int cols = 4) =>
        new(rows, cols, [P("Me"), P("Bot", bot: true)], new Random(1));

    private static void Put(MatchState m, int r, int c, string owner, int count)
    {
        m.Grid[r][c].CurrentCount = count;
        m.Grid[r][c].Name = owner;
    }

    [Theory]
    [InlineData(0, 0, 1, 2)]
    [InlineData(0, 1, 2, 3)]
    [InlineData(2, 2, 3, 4)]
    public void Cell_holds_its_capacity_then_bursts_into_every_neighbour(int r, int c, int capacity, int neighbours)
    {
        var grid = BoardRules.CreateGrid(5, 5);
        var cell = grid[r][c];
        for (int i = 0; i < capacity; i++) Assert.Empty(BoardRules.PlaceOrb(cell, "A", ""));
        var wave = BoardRules.PlaceOrb(cell, "A", "");
        Assert.Single(wave);
        BoardRules.ResolveWave(grid, wave, "A", "");
        Assert.Equal(0, cell.CurrentCount);
        Assert.Equal(neighbours, grid.SelectMany(l => l).Count(x => x.CurrentCount == 1 && x.Name == "A"));
    }

    [Fact]
    public void Cells_in_one_wave_explode_together_and_keep_each_others_orbs()
    {
        var grid = BoardRules.CreateGrid(5, 5);
        var a = grid[2][1];
        var b = grid[2][2];
        a.CurrentCount = b.CurrentCount = 4;
        a.Name = b.Name = "A";
        BoardRules.ResolveWave(grid, [a, b], "A", "");
        // Resolving one at a time would lose the orb that A sends into B.
        Assert.Equal(1, a.CurrentCount);
        Assert.Equal(1, b.CurrentCount);
    }

    [Fact]
    public void Knocked_out_player_is_marked_and_winner_keeps_a_real_cell_count()
    {
        var m = TwoPlayers();
        var first = m.Current;
        Assert.True(m.PlayTurn(m.Grid[4][3]));
        var second = m.Current;
        Assert.True(m.PlayTurn(m.Grid[0][1]));
        Put(m, 0, 0, first.Name, 1);
        Assert.True(m.PlayTurn(m.Grid[0][0]));

        Assert.True(m.IsOver);
        Assert.True(second.IsEliminated);
        Assert.Contains(second, m.Players);
        Assert.Same(first, m.Live.Single());
        Assert.True(m.Live[0].CellCount > 0);
    }

    [Fact]
    public void Nobody_is_knocked_out_before_everyone_has_moved()
    {
        var m = TwoPlayers();
        m.PlayTurn(m.Grid[0][0]);
        Assert.False(m.IsOver);
        Assert.Equal(2, m.Live.Count);
    }

    [Fact]
    public void Restore_brings_back_board_turn_and_knocked_out_players()
    {
        var m = TwoPlayers();
        m.PlayTurn(m.Grid[4][3]);
        m.PlayTurn(m.Grid[0][1]);
        Put(m, 0, 0, m.Current.Name, 1);
        var before = m.Capture();
        var mover = m.Current;
        m.PlayTurn(m.Grid[0][0]);
        Assert.True(m.IsOver);

        m.Restore(before);

        Assert.False(m.IsOver);
        Assert.Same(mover, m.Current);
        Assert.Equal(2, m.Live.Count);
        Assert.Empty(m.Eliminated);
        Assert.All(m.Players, p => Assert.False(p.IsEliminated));
        Assert.Equal(1, m.Grid[0][0].CurrentCount);
        Assert.Equal(2, m.TotalMoves);
        Assert.Equal(1, mover.MovesMade);
    }

    [Fact]
    public void Snapshot_is_not_changed_by_later_moves()
    {
        var m = TwoPlayers();
        var s = m.Capture();
        m.PlayTurn(m.Grid[1][1]);
        Assert.All(s.Grid.SelectMany(l => l), c => Assert.Equal(0, c.CurrentCount));
    }

    [Fact]
    public void Blank_and_duplicate_names_become_unique()
    {
        var m = new MatchState(5, 4, [P(""), P("Sam"), P("sam "), P("Sam")], new Random(1));
        Assert.Equal(4, m.Players.Select(p => p.Name.ToLowerInvariant()).Distinct().Count());
        Assert.All(m.Players, p => Assert.False(string.IsNullOrWhiteSpace(p.Name)));
    }

    [Fact]
    public void Cannot_play_on_another_players_cell()
    {
        var m = TwoPlayers();
        m.PlayTurn(m.Grid[2][2]);
        Assert.False(m.Place(m.Grid[2][2]));
    }

    [Theory]
    [InlineData(5, 4, 2)]
    [InlineData(9, 6, 4)]
    [InlineData(12, 8, 8)]
    public void Bot_matches_always_finish(int rows, int cols, int players)
    {
        for (int seed = 0; seed < 5; seed++)
        {
            var bots = Enumerable.Range(1, players).Select(i => P($"B{i}", bot: true));
            var m = Simulation.Play(new MatchState(rows, cols, bots, new Random(seed)), new Random(seed));
            Assert.True(m.IsOver);
            Assert.Equal(players - 1, m.Eliminated.Count);
        }
    }

    [Fact]
    public void Match_creation_rotates_levels_to_suit_the_screen()
    {
        var level = LevelCatalog.CreateMatch(1, P("Me"));
        var tall = level.CreateMatch(wideScreen: false);
        var wide = level.CreateMatch(wideScreen: true);
        Assert.Equal((tall.Rows, tall.Columns), (wide.Columns, wide.Rows));
        Assert.True(tall.Rows > tall.Columns);
    }

    [Theory]
    [InlineData(false, 5, false, 0)]
    [InlineData(true, 10, false, 3)]
    [InlineData(true, 11, false, 2)]
    [InlineData(true, 10, true, 2)]
    [InlineData(true, 11, true, 1)]
    public void Stars(bool won, int turns, bool help, int expected) =>
        Assert.Equal(expected, MatchDefinition.CountStars(won, turns, 10, help));
}

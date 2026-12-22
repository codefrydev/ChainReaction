using Microsoft.Extensions.Time.Testing;

namespace ChainReaction.Tests;

public class ProgressTests
{
    private static readonly DateOnly Day = new(2026, 12, 22);
    private static DailyResult On(int offset) => new(Day.AddDays(offset), true, 10, 3);
    private static readonly Player Me = new() { Name = "Me", RColor = 239, GColor = 68, BColor = 68 };

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not json")]
    [InlineData("{\"Version\":1,\"Stars\":\"oops\"}")]
    [InlineData("{\"Version\":99,\"UnlockedLevel\":7}")]
    public void Missing_or_damaged_save_starts_fresh(string? json) =>
        Assert.Equal(1, ProgressService.Parse(json).UnlockedLevel);

    [Fact]
    public void Null_and_out_of_range_values_in_a_save_are_repaired()
    {
        var p = ProgressService.Parse("{\"Version\":1,\"Stars\":null,\"UnlockedLevel\":900}");
        Assert.Equal(LevelCatalog.All.Count, p.UnlockedLevel);
        Assert.Equal(0, p.TotalStars);
    }

    [Fact]
    public void Save_round_trips()
    {
        var p = new PlayerProgress { Settings = new() { Speed = "Fast", Players = [new() { Name = "Zed" }] } };
        p.RecordLevel(1, 3);
        p.RecordDaily(On(0));
        var copy = ProgressService.Parse(ProgressService.Serialize(p));
        Assert.Equal(2, copy.UnlockedLevel);
        Assert.Equal(3, copy.Stars[1]);
        Assert.Equal(p.LastDaily, copy.LastDaily);
        Assert.Equal("Zed", copy.Settings!.Players[0].Name);
    }

    [Fact]
    public void Level_keeps_best_stars_and_losses_do_not_remove_them()
    {
        var p = new PlayerProgress();
        p.RecordLevel(1, 3);
        p.RecordLevel(1, 1);
        p.RecordLevel(1, 0);
        Assert.Equal(3, p.Stars[1]);
        Assert.Equal(1, p.LevelLosses[1]);
        p.RecordLevel(1, 2);
        Assert.False(p.LevelLosses.ContainsKey(1));
    }

    [Fact]
    public void Last_level_does_not_unlock_past_the_end()
    {
        var p = new PlayerProgress();
        p.RecordLevel(LevelCatalog.All.Count, 1);
        Assert.Equal(LevelCatalog.All.Count, p.UnlockedLevel);
        Assert.True(p.LadderComplete);
    }

    [Fact]
    public void Streak_grows_daily_and_only_first_result_counts()
    {
        var p = new PlayerProgress();
        Assert.True(p.RecordDaily(On(0)));
        Assert.False(p.RecordDaily(On(0)));
        Assert.True(p.RecordDaily(On(1)));
        Assert.Equal(2, p.DailyStreak);
    }

    [Fact]
    public void One_missed_day_a_week_is_forgiven()
    {
        var p = new PlayerProgress();
        p.RecordDaily(On(0));
        Assert.Equal(1, p.CurrentStreak(Day.AddDays(2)));
        p.RecordDaily(On(2)); // missed one: pass used
        Assert.Equal(2, p.DailyStreak);
        Assert.Equal(0, p.CurrentStreak(Day.AddDays(4)));
        p.RecordDaily(On(4)); // missed another within the week
        Assert.Equal(1, p.DailyStreak);
        for (int d = 5; d <= 7; d++) p.RecordDaily(On(d));
        p.RecordDaily(On(9)); // a week after the pass was used
        Assert.Equal(5, p.DailyStreak);
        Assert.Equal(5, p.BestDailyStreak);
    }

    [Fact]
    public void Streak_ends_after_two_missed_days()
    {
        var p = new PlayerProgress();
        p.RecordDaily(On(0));
        Assert.Equal(0, p.CurrentStreak(Day.AddDays(3)));
        p.RecordDaily(On(3));
        Assert.Equal(1, p.DailyStreak);
    }

    [Fact]
    public void Moving_the_clock_back_does_not_replay_or_reset_the_daily()
    {
        var p = new PlayerProgress();
        p.RecordDaily(On(0));
        Assert.False(p.RecordDaily(On(-1)));
        Assert.Equal(1, p.DailyStreak);
    }

    [Fact]
    public void Same_date_plays_out_identically()
    {
        string Run()
        {
            var d = DailyChallenge.Create(Day, Me, true);
            var m = d.CreateMatch(false);
            while (!m.IsOver && m.TotalMoves < 40)
                m.PlayTurn(BotEngine.FindBestMove(m.Grid, m.Rows, m.Columns, m.Current, "Medium", d.BotRandom(m))!);
            return string.Join(",", m.Grid.SelectMany(l => l).Select(c => $"{c.Name}{c.CurrentCount}"));
        }
        Assert.Equal(Run(), Run());
    }

    [Fact]
    public void Daily_openings_are_fair_and_differ_by_date()
    {
        var seen = new HashSet<string>();
        for (int i = 0; i < 60; i++)
        {
            var d = DailyChallenge.Create(Day.AddDays(i), Me, true);
            var m = d.CreateMatch(true);
            Assert.True(m.EveryonePlayed);
            Assert.Equal(m.Players[0].OrbCount, m.Players[1].OrbCount);
            Assert.DoesNotContain(m.Grid.SelectMany(l => l), c => c.IsCritical);
            seen.Add(string.Join(";", d.Opening));
        }
        Assert.Equal(60, seen.Count);
    }

    // ----- Ad limits -----

    private static (AdPolicy Policy, FakeTimeProvider Clock) ReadyForAd()
    {
        var clock = new FakeTimeProvider();
        var policy = new AdPolicy(clock);
        policy.MatchFinished(TimeSpan.FromSeconds(90), false);
        policy.MatchFinished(TimeSpan.FromSeconds(90), false);
        return (policy, clock);
    }

    [Fact]
    public void Ad_allowed_when_every_limit_is_met() =>
        Assert.True(ReadyForAd().Policy.CanShowBetweenMatches(false));

    [Fact]
    public void No_ad_before_two_matches()
    {
        var policy = new AdPolicy(new FakeTimeProvider());
        Assert.False(policy.CanShowBetweenMatches(false));
        policy.MatchFinished(TimeSpan.FromMinutes(5), false);
        Assert.False(policy.CanShowBetweenMatches(false));
    }

    [Fact]
    public void No_ad_within_three_minutes_of_any_ad()
    {
        var (policy, clock) = ReadyForAd();
        policy.AdShown();
        clock.Advance(TimeSpan.FromSeconds(179));
        Assert.False(policy.CanShowBetweenMatches(false));
        clock.Advance(TimeSpan.FromSeconds(1));
        Assert.True(policy.CanShowBetweenMatches(false));
    }

    [Fact]
    public void No_ad_after_a_short_match()
    {
        var (policy, _) = ReadyForAd();
        policy.MatchFinished(TimeSpan.FromSeconds(59), false);
        Assert.False(policy.CanShowBetweenMatches(false));
    }

    [Fact]
    public void No_ad_while_on_a_losing_run()
    {
        var (policy, _) = ReadyForAd();
        policy.MatchFinished(TimeSpan.FromSeconds(90), true);
        Assert.True(policy.CanShowBetweenMatches(false));
        policy.MatchFinished(TimeSpan.FromSeconds(90), true);
        Assert.False(policy.CanShowBetweenMatches(false));
        policy.MatchFinished(TimeSpan.FromSeconds(90), false);
        Assert.True(policy.CanShowBetweenMatches(false));
    }

    [Fact]
    public void No_ad_before_the_counted_daily() =>
        Assert.False(ReadyForAd().Policy.CanShowBetweenMatches(nextIsCountedDaily: true));

    [Fact]
    public void No_ad_between_matches_when_the_player_turned_ads_off()
    {
        var (policy, _) = ReadyForAd();
        policy.AdsOff = true;
        Assert.False(policy.CanShowBetweenMatches(false));
        policy.AdsOff = false;
        Assert.True(policy.CanShowBetweenMatches(false));
    }

    [Fact]
    public void Ad_switch_unlocks_after_five_different_levels_and_is_saved()
    {
        var p = new PlayerProgress();
        for (int i = 0; i < 6; i++) p.RecordLevel(1, 3); // replays of one level don't count
        for (int level = 2; level <= 4; level++) p.RecordLevel(level, 1);
        Assert.False(p.CanTurnOffAds);
        p.RecordLevel(5, 0); // a loss doesn't count
        Assert.False(p.CanTurnOffAds);
        p.RecordLevel(5, 1);
        Assert.True(p.CanTurnOffAds);

        p.AdsOff = true;
        Assert.True(ProgressService.Parse(ProgressService.Serialize(p)).AdsOff);
    }
}

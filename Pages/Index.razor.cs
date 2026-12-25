using ChainReaction.Model;
using ChainReaction.Services;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace ChainReaction.Pages;

public partial class Index : IAsyncDisposable
{
    private const int RewindTurns = 3;
    private const int SnapshotsKept = 12;
    private const int LossesForExtraHint = 3;
    private const int CalloutFromWave = 3;

    [Inject] protected IJSRuntime JSRuntime { get; set; } = null!;
    [Inject] public NavigationManager NavigationManager { get; set; } = null!;
    [Inject] private GameSession Session { get; set; } = null!;
    [Inject] private ProgressService Progress { get; set; } = null!;
    [Inject] private AdService Ads { get; set; } = null!;
    [Inject] private TimeProvider Clock { get; set; } = null!;

    private MatchDefinition definition = null!;
    private MatchState? match;

    // Every new match, undo or exit bumps this. Animations left over from before see the change and stop.
    private int matchId;

    private bool busy;
    private bool isBotThinking;
    private bool watching;      // the player is out and chose to watch the bots finish
    private bool switching;     // moving to the next match, possibly through an ad
    private bool waitingForReward;

    private readonly List<GameSnapshot> snapshots = [];
    private int freeUndos;
    private int freeHints;
    private bool usedHelp;
    private bool usedRewind;
    private Cell? hintCell;

    private int calloutChain;
    private long startedAt;
    private TimeSpan matchLength;
    private MatchOutcome? outcome;
    private bool recorded;

    private WindowSize? arena;
    private DotNetObjectReference<Index>? dotNetRef;

    private bool confirmLeaveOpen;
    private bool confirmRestartOpen;
    private bool helpOpen;

    private Player? CurrentPlayer => match?.Current;
    private Player? Human => match?.SoloHuman;
    private bool IsCountedDaily => definition is { IsCountedDaily: true } && !recorded;

    /// <summary>Undo, Hint and Rewind are for solo games. The counted Daily is the same test for everyone.</summary>
    private bool HelpAllowed => Human is { IsEliminated: false } && !definition.IsCountedDaily;

    private bool HumanCanAct =>
        !busy && !waitingForReward && !switching && outcome is null && !Ads.IsShowing && CurrentPlayer is { IsBot: false };

    private bool InDanger =>
        match is { EveryonePlayed: true, Round: > 3 } && Human is { IsEliminated: false, CellCount: <= 2 };

    private string MatchTitle => definition.Mode switch
    {
        MatchMode.Ladder when definition.BossName is not null => $"Level {definition.Level} · Boss: {definition.BossName}",
        MatchMode.Ladder => $"Level {definition.Level}",
        MatchMode.Daily => definition.IsCountedDaily ? "Daily Challenge" : "Daily practice",
        _ => Human is not null ? "Custom Match" : "Pass & Play"
    };

    private string? Tip
    {
        get
        {
            if (watching) return "You're out. Watching the bots finish…";
            if (InDanger) return "⚠️ Danger! You're almost out of cells.";
            if (definition is not { Mode: MatchMode.Ladder, Level: 1 } || Human is null) return null;
            return Human.MovesMade switch
            {
                0 => "👆 Tap any cell to place an orb. Corners fill up fastest.",
                1 => "Add orbs to your own cells. A corner bursts on its 2nd orb, an edge on its 3rd.",
                2 or 3 => "💥 Bursting cells capture the orbs around them.",
                4 or 5 => "🏆 Capture every enemy orb to win!",
                _ => null
            };
        }
    }

    #region Lifecycle
    protected override void OnInitialized()
    {
        if (Session.Match is null)
        {
            NavigationManager.NavigateTo("", replace: true); // opened directly or reloaded
            return;
        }
        definition = Session.Match;
        Ads.Changed += OnAdsChanged;
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (!firstRender || definition is null) return;
        dotNetRef = DotNetObjectReference.Create(this);
        await JSRuntime.InvokeVoidAsync("chainReactionLayout.register", dotNetRef);
        arena = await JSRuntime.InvokeAsync<WindowSize>("getInnerDimensions");
        StartMatch(definition);
    }

    [JSInvokable]
    public async Task OnWindowResize()
    {
        arena = await JSRuntime.InvokeAsync<WindowSize>("getInnerDimensions");
        FitBoard();
        StateHasChanged();
    }

    private void OnAdsChanged() => InvokeAsync(StateHasChanged);

    public async ValueTask DisposeAsync()
    {
        matchId++;
        Ads.Changed -= OnAdsChanged;
        dotNetRef?.Dispose();
        await RecordResult();
        await GiveUpDaily();
        try
        {
            await JSRuntime.InvokeVoidAsync("chainReactionLayout.unregister");
        }
        catch (JSDisconnectedException) { }
    }

    /// <summary>Only the cell size follows the screen; rows and columns are fixed once a match starts.</summary>
    private void FitBoard()
    {
        if (arena is null || match is null) return;
        const int boardPadding = 20;
        int fit = Math.Min((arena.Width - boardPadding) / match.Columns, (arena.Height - boardPadding) / match.Rows);
        Config.CellHeight = Math.Clamp(fit, 22, arena.Width >= 700 ? 84 : 72);
    }
    #endregion

    #region Playing
    private void StartMatch(MatchDefinition next)
    {
        matchId++;
        definition = next;
        Session.Match = next;
        match = next.CreateMatch(wideScreen: arena is { Wide: true });

        busy = isBotThinking = watching = switching = waitingForReward = false;
        usedHelp = usedRewind = recorded = false;
        snapshots.Clear();
        hintCell = null;
        outcome = null;
        calloutChain = 0;
        freeUndos = 1;
        freeHints = 1;
        if (next.Mode == MatchMode.Ladder && Progress.Data.LevelLosses.GetValueOrDefault(next.Level) >= LossesForExtraHint)
        {
            freeHints++;
        }
        startedAt = Clock.GetTimestamp();

        FitBoard();
        UpdateTurnColors();
        if (HelpAllowed) _ = Ads.PrepareRewardAsync();
        _ = Ads.TrackAsync("match_start", "mode", next.Mode.ToString(), "level", next.Level.ToString());
        StateHasChanged();
        _ = PlayTurns(null);
    }

    private async Task UserClicked(Cell cell)
    {
        if (match is null || outcome is not null || Ads.IsShowing) return;
        if (!HumanCanAct || !cell.IsAvailableFor(match.Current.Name))
        {
            // A tap that does nothing feels like a broken game, so it always gets an answer
            Js("blazorFunctions.Nope", $"{cell.X}-{cell.Y}",
                match.Current.IsBot ? $"{match.Current.Name} is playing" : HumanCanAct ? $"{cell.Name} has this cell" : "One moment");
            return;
        }
        if (HelpAllowed)
        {
            snapshots.Add(match.Capture());
            if (snapshots.Count > SnapshotsKept) snapshots.RemoveAt(0);
        }
        await PlayTurns(cell);
    }

    /// <summary>Plays the human's move, if any, then bot turns until a human is up or the match ends.</summary>
    private async Task PlayTurns(Cell? humanMove)
    {
        int id = matchId;
        var m = match!;
        busy = true;
        hintCell = null;
        try
        {
            if (humanMove is not null && !await PlayMove(m, humanMove, id)) return;

            while (m.Current.IsBot)
            {
                isBotThinking = true;
                StateHasChanged();
                await Task.Delay(Config.GameSpeed switch { "Fast" => 240, "Dramatic" => 750, _ => 450 });
                while (Ads.IsShowing && id == matchId) await Task.Delay(100);
                if (id != matchId) return;

                var move = BotEngine.FindBestMove(m.Grid, m.Rows, m.Columns, m.Current, m.Current.BotDifficulty, definition.BotRandom(m));
                isBotThinking = false;
                if (move is null || !await PlayMove(m, move, id)) return;
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Turn error: {ex}");
        }
        finally
        {
            if (id == matchId)
            {
                busy = isBotThinking = false;
                StateHasChanged();
            }
        }
    }

    /// <summary>Animates one move. Returns false if the match ended or was replaced meanwhile.</summary>
    private async Task<bool> PlayMove(MatchState m, Cell cell, int id)
    {
        int turn = m.CurrentIndex;
        if (!m.Place(cell)) return false;
        if (Config.Dhwani) Js("blazorFunctions.PlayPop", 0.9 + turn * 0.1);
        calloutChain = 0;

        while (m.HasPendingWave)
        {
            int wave = m.ResolveNextWave();
            if (Config.Kampan || Config.Dhwani) Js("blazorFunctions.BhukampLao", Config.Kampan, Config.Dhwani, wave);
            if (wave >= CalloutFromWave) calloutChain = wave;
            if (wave >= 5 && wave % 3 == 2) Js("blazorFunctions.ShakeBoard", Math.Min(wave, 14));
            StateHasChanged();
            await Task.Delay(WaveDelay(wave));
            if (id != matchId) return false;
        }

        var knockedOut = m.EndTurn();
        if (knockedOut.Count > 0 && Config.Dhwani && !m.IsOver) Js("blazorFunctions.PlayEliminate");
        UpdateTurnColors();
        StateHasChanged();

        bool playerJustLost = Human is not null && knockedOut.Contains(Human);
        if (!m.IsOver && !playerJustLost) return true;

        matchLength = Clock.GetElapsedTime(startedAt);
        await Task.Delay(500);
        if (id != matchId) return false;
        await ShowOutcome(m);
        return false;
    }

    /// <summary>Later waves come faster, so long chains build up instead of dragging.</summary>
    private static int WaveDelay(int wave) =>
        Math.Max(12, (int)(Config.DelayTimeInMilliSecond * Math.Pow(0.9, Math.Max(0, wave - 3))));

    private void UpdateTurnColors()
    {
        if (CurrentPlayer is null) return;
        Config.CurrentUserColor = CurrentPlayer.ColorFormed();
        Config.HoverColor = CurrentPlayer.HoverColorFormed();
    }
    #endregion

    #region Results
    private async Task ShowOutcome(MatchState m)
    {
        var stillIn = m.Live.OrderByDescending(p => p.CellCount).ToList();
        bool? won = Human is null ? null : m.IsOver && m.Live[0] == Human;
        int turns = Human?.MovesMade ?? m.TotalMoves;

        outcome = new MatchOutcome
        {
            Definition = definition,
            Winner = stillIn[0],
            Standings = [.. stillIn, .. m.Eliminated.AsEnumerable().Reverse()],
            HumanWon = won,
            MatchFinished = m.IsOver,
            Turns = turns,
            BiggestChain = m.BiggestChain,
            UsedHelp = usedHelp,
            Stars = definition.Mode == MatchMode.Ladder
                ? MatchDefinition.CountStars(won == true, turns, definition.TurnTarget, usedHelp)
                : 0,
            CanRewind = won == false && !watching && !usedRewind && !definition.IsCountedDaily && snapshots.Count > 0
        };

        bool celebrate = won ?? (!outcome.Winner.IsBot || m.Players.All(p => p.IsBot));
        if (!watching) Js(celebrate ? "blazorFunctions.PlayVictory" : "blazorFunctions.PlayDefeat");

        if (outcome.CanRewind)
        {
            // Not saved as a loss yet: the player may still rewind and win.
            _ = Ads.PrepareRewardAsync();
        }
        else
        {
            await RecordResult();
        }
        StateHasChanged();
    }

    /// <summary>Saves the finished match once.</summary>
    private async Task RecordResult()
    {
        if (outcome is null || recorded) return;
        recorded = true;
        var data = Progress.Data;
        bool lost = outcome.HumanWon == false;

        data.MatchesFinished++;
        if (outcome.HumanWon == true) data.SoloWins++;
        if (outcome.HumanWon is not null) outcome.NewBestChain = data.RecordChain(outcome.BiggestChain);
        if (definition.Mode == MatchMode.Ladder) data.RecordLevel(definition.Level, outcome.Stars);
        if (definition.IsCountedDaily) RecordDaily(!lost, outcome.Turns, outcome.BiggestChain);
        outcome.DailyStreak = data.DailyStreak;

        Ads.Policy.MatchFinished(matchLength, lost);
        _ = Ads.TrackAsync("match_end",
            "mode", definition.Mode.ToString(),
            "level", definition.Level.ToString(),
            "result", outcome.HumanWon switch { true => "win", false => "loss", _ => "shared" },
            "stars", outcome.Stars.ToString(),
            "seconds", ((int)matchLength.TotalSeconds).ToString());
        await Progress.SaveAsync();
    }

    private void RecordDaily(bool won, int turns, int chain)
    {
        if (Progress.Data.RecordDaily(new DailyResult(definition.Date!.Value, won, turns, chain)))
        {
            _ = Ads.TrackAsync("daily_played", "result", won ? "win" : "loss", "streak", Progress.Data.DailyStreak.ToString());
        }
    }

    /// <summary>Leaving or restarting the counted Daily after moving uses up the attempt.</summary>
    private async Task GiveUpDaily()
    {
        if (!IsCountedDaily || outcome is not null || Human is not { MovesMade: > 0 }) return;
        recorded = true;
        RecordDaily(false, Human.MovesMade, match!.BiggestChain);
        await Progress.SaveAsync();
    }

    /// <summary>The one place a full-screen ad can appear: after a result, on the way to the next match.</summary>
    private async Task ContinueTo(MatchDefinition next)
    {
        if (switching || waitingForReward) return;
        switching = true;
        await RecordResult();
        await Ads.ShowBetweenMatchesAsync(next.IsCountedDaily);
        while (Ads.IsShowing) await Task.Delay(100);
        StartMatch(next);
    }

    private Task PlayAgain() => ContinueTo(definition with { IsCountedDaily = false });

    private Task NextLevel() => ContinueTo(LevelCatalog.CreateMatch(
        definition.Mode == MatchMode.Ladder ? definition.Level + 1 : Progress.Data.UnlockedLevel,
        Config.PlayerList[0]));

    private async Task WatchBots()
    {
        await RecordResult();
        watching = true;
        outcome = null;
        await PlayTurns(null);
    }

    private async Task GoHome()
    {
        matchId++;
        await RecordResult();
        await GiveUpDaily();
        NavigationManager.NavigateTo("");
    }

    private async Task RestartMatch()
    {
        confirmRestartOpen = false;
        await GiveUpDaily();
        StartMatch(recorded ? definition with { IsCountedDaily = false } : definition);
    }
    #endregion

    #region Undo, Hint, Rewind
    private bool CanUndo => HumanCanAct && HelpAllowed && snapshots.Count > 0 && (freeUndos > 0 || Ads.RewardReady);
    private bool CanHint => HumanCanAct && HelpAllowed && hintCell is null && (freeHints > 0 || Ads.RewardReady);

    private string HelpLabel(int free) => free > 0 ? $" ({free} free)" : Ads.RewardReady ? " ▶ Ad" : string.Empty;

    private async Task Undo()
    {
        if (!CanUndo) return;
        if (freeUndos > 0) freeUndos--;
        else if (!await EarnReward("undo")) return;
        GoBack(1);
    }

    private async Task Hint()
    {
        if (!CanHint || match is null) return;
        if (freeHints > 0) freeHints--;
        else if (!await EarnReward("hint")) return;
        usedHelp = true;
        hintCell = BotEngine.FindBestMove(match.Grid, match.Rows, match.Columns, match.Current, "Hard");
    }

    private async Task Rewind()
    {
        if (outcome is not { CanRewind: true } || switching || !await EarnReward("rewind")) return;
        usedRewind = true;
        GoBack(RewindTurns);
    }

    private void GoBack(int turns)
    {
        if (match is null || snapshots.Count == 0) return;
        int index = Math.Max(0, snapshots.Count - turns);
        match.Restore(snapshots[index]);
        snapshots.RemoveRange(index, snapshots.Count - index);

        matchId++;
        busy = isBotThinking = false;
        usedHelp = true;
        hintCell = null;
        calloutChain = 0;
        outcome = null;
        UpdateTurnColors();
        StateHasChanged();
    }

    private async Task<bool> EarnReward(string purpose)
    {
        if (waitingForReward || !Ads.RewardReady) return false;
        int id = matchId;
        waitingForReward = true;
        bool earned = await Ads.ShowRewardAsync(purpose);
        waitingForReward = false;
        if (id != matchId) return false;
        _ = Ads.PrepareRewardAsync();
        return earned;
    }
    #endregion

    private async Task ToggleSound()
    {
        Config.Dhwani = !Config.Dhwani;
        Js("blazorFunctions.SetMute", !Config.Dhwani);
        await Ads.SetSoundAsync(Config.Dhwani);
        await Progress.SaveAsync();
    }

    /// <summary>Sound and effects: start them and don't wait.</summary>
    private void Js(string function, params object[] args) => _ = JSRuntime.InvokeVoidAsync(function, args).AsTask();
}

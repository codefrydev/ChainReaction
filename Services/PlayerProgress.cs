using System.Text.Json.Serialization;
using ChainReaction.Model;

namespace ChainReaction.Services
{
    public sealed class SavedPlayer
    {
        public string Name { get; set; } = string.Empty;
        public string Color { get; set; } = "#EF4444";
        public bool IsBot { get; set; }
        public string BotDifficulty { get; set; } = "Medium";
    }

    public sealed class SavedSettings
    {
        public bool Sound { get; set; } = true;
        public bool Vibration { get; set; } = true;
        public string Speed { get; set; } = "Normal";
        public string GameMode { get; set; } = "PvBot";
        public string BotDifficulty { get; set; } = "Medium";
        public string BoardPreset { get; set; } = "Auto";
        public bool CustomSize { get; set; }
        public int Rows { get; set; } = 9;
        public int Columns { get; set; } = 6;
        public int PlayerCount { get; set; } = 2;
        public List<SavedPlayer> Players { get; set; } = [];
    }

    /// <summary>Everything kept on this device between visits.</summary>
    public sealed class PlayerProgress
    {
        public const int CurrentVersion = 1;
        public const int LevelsToUnlockAdSwitch = 5;

        public int Version { get; set; } = CurrentVersion;
        public SavedSettings? Settings { get; set; }

        public int UnlockedLevel { get; set; } = 1;
        public Dictionary<int, int> Stars { get; set; } = [];
        public Dictionary<int, int> LevelLosses { get; set; } = [];

        public int MatchesFinished { get; set; }
        public int SoloWins { get; set; }
        public int BiggestChain { get; set; }

        /// <summary>The player's own choice in the Rules & Guide panel.</summary>
        public bool AdsOff { get; set; }

        public DailyResult? LastDaily { get; set; }
        public int DailyStreak { get; set; }
        public int BestDailyStreak { get; set; }
        public DateOnly? StreakPassUsed { get; set; }

        [JsonIgnore] public int TotalStars => Stars.Values.Sum();
        /// <summary>The switch stays hidden until the player has cleared a few levels.</summary>
        [JsonIgnore] public bool CanTurnOffAds => Stars.Count >= LevelsToUnlockAdSwitch;
        [JsonIgnore] public bool LadderComplete => Stars.ContainsKey(LevelCatalog.All.Count);

        public bool HasPlayedDaily(DateOnly today) => LastDaily is not null && LastDaily.Date >= today;

        /// <summary>The streak as of today: zero once it can no longer be continued.</summary>
        public int CurrentStreak(DateOnly today) =>
            LastDaily is not null && CanContinueStreak(today) ? DailyStreak : 0;

        private bool CanContinueStreak(DateOnly today)
        {
            int gap = today.DayNumber - LastDaily!.Date.DayNumber;
            return gap <= 1 || (gap == 2 && PassAvailable(today));
        }

        private bool PassAvailable(DateOnly today) =>
            StreakPassUsed is not DateOnly used || today.DayNumber - used.DayNumber >= 7;

        /// <summary>Records the day's first result. One missed day a week is forgiven.</summary>
        public bool RecordDaily(DailyResult result)
        {
            if (HasPlayedDaily(result.Date)) return false;
            bool continues = LastDaily is not null && CanContinueStreak(result.Date);
            if (continues && result.Date.DayNumber - LastDaily!.Date.DayNumber == 2) StreakPassUsed = result.Date;
            DailyStreak = continues ? DailyStreak + 1 : 1;
            BestDailyStreak = Math.Max(BestDailyStreak, DailyStreak);
            LastDaily = result;
            return true;
        }

        public void RecordLevel(int level, int stars)
        {
            if (stars == 0)
            {
                LevelLosses[level] = LevelLosses.GetValueOrDefault(level) + 1;
                return;
            }
            LevelLosses.Remove(level);
            Stars[level] = Math.Max(stars, Stars.GetValueOrDefault(level));
            UnlockedLevel = Math.Clamp(Math.Max(UnlockedLevel, level + 1), 1, LevelCatalog.All.Count);
        }

        /// <summary>Returns true for a new personal best.</summary>
        public bool RecordChain(int chain)
        {
            if (chain <= BiggestChain) return false;
            bool hadRecord = BiggestChain > 0;
            BiggestChain = chain;
            return hadRecord;
        }
    }

    [JsonSerializable(typeof(PlayerProgress))]
    public sealed partial class ProgressJson : JsonSerializerContext;
}

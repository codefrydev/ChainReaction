using System.Text.Json;
using ChainReaction.Model;
using Microsoft.JSInterop;

namespace ChainReaction.Services
{
    public class ProgressService(IJSRuntime js)
    {
        private const string StorageKey = "cr_save_v1";
        private string lastSaved = string.Empty;

        public PlayerProgress Data { get; private set; } = new();

        public async Task LoadAsync()
        {
            string? json = null;
            try
            {
                json = await js.InvokeAsync<string?>("localStorage.getItem", StorageKey);
            }
            catch (JSException) { } // Storage can be blocked; play on without saving.

            Data = Parse(json);
            if (Data.Settings is not null) ApplySettings(Data.Settings);
        }

        /// <summary>Reads a save. Missing or damaged data gives a fresh start instead of an error.</summary>
        public static PlayerProgress Parse(string? json)
        {
            if (string.IsNullOrWhiteSpace(json)) return new();
            try
            {
                var data = JsonSerializer.Deserialize(json, ProgressJson.Default.PlayerProgress);
                if (data is null || data.Version != PlayerProgress.CurrentVersion) return new();
                data.Stars ??= [];
                data.LevelLosses ??= [];
                data.UnlockedLevel = Math.Clamp(data.UnlockedLevel, 1, LevelCatalog.All.Count);
                return data;
            }
            catch (JsonException)
            {
                return new();
            }
        }

        public static string Serialize(PlayerProgress data) =>
            JsonSerializer.Serialize(data, ProgressJson.Default.PlayerProgress);

        /// <summary>Saves progress and the current settings, if anything changed.</summary>
        public async Task SaveAsync()
        {
            Data.Settings = CaptureSettings();
            var json = Serialize(Data);
            if (json == lastSaved) return;
            lastSaved = json;
            try
            {
                await js.InvokeVoidAsync("localStorage.setItem", StorageKey, json);
            }
            catch (JSException) { }
        }

        private static SavedSettings CaptureSettings() => new()
        {
            Sound = Config.Dhwani,
            Vibration = Config.Kampan,
            Speed = Config.GameSpeed,
            GameMode = Config.GameMode,
            BotDifficulty = Config.DefaultBotDifficulty,
            BoardPreset = Config.BoardPreset,
            CustomSize = Config.IsCusTomDimention,
            Rows = Config.Rows,
            Columns = Config.Column,
            PlayerCount = Config.NumberOfPlayer,
            Players = Config.PlayerList.Select(p => new SavedPlayer
            {
                Name = p.Name,
                Color = p.HexColor,
                IsBot = p.IsBot,
                BotDifficulty = p.BotDifficulty
            }).ToList()
        };

        private static void ApplySettings(SavedSettings s)
        {
            Config.Dhwani = s.Sound;
            Config.Kampan = s.Vibration;
            Config.GameSpeed = s.Speed;
            Config.GameMode = s.GameMode;
            Config.DefaultBotDifficulty = s.BotDifficulty;
            Config.BoardPreset = s.BoardPreset;
            Config.IsCusTomDimention = s.CustomSize;
            Config.Rows = Math.Clamp(s.Rows, 4, 25);
            Config.Column = Math.Clamp(s.Columns, 4, 25);
            for (int i = 0; i < Math.Min(s.Players?.Count ?? 0, Config.PlayerList.Count); i++)
            {
                var saved = s.Players![i];
                var player = Config.PlayerList[i];
                player.Name = saved.Name ?? string.Empty;
                player.HexColor = saved.Color;
                player.IsBot = saved.IsBot;
                player.BotDifficulty = saved.BotDifficulty;
            }
            Config.NumberOfPlayer = Math.Clamp(s.PlayerCount, 2, Config.PlayerList.Count);
        }
    }
}

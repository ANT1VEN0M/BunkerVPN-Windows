using System;
using System.IO;
using System.Text.Json;

namespace BunkerVPN.Models
{
    public class AppSettings
    {
        public string SelectedFeedUrl { get; set; } = "https://raw.githubusercontent.com/ANT1VEN0M/Bunker-Auto-Engine/main/sub/mix.txt";
        public string CustomSubscriptionUrl { get; set; } = "";
        public string VpnMode { get; set; } = "TUN"; // "TUN" or "SystemProxy"
        public bool BypassRussianSites { get; set; } = true;
        public bool GameBoosterMode { get; set; } = true; // Enabled by default for Discord and Gaming stability
        public bool DisableCopilotAutostart { get; set; } = false;
        public bool AutoConnectOnStartup { get; set; } = false;
        public bool StartWithWindows { get; set; } = false;
        public bool MinimizeToTrayOnClose { get; set; } = true;
        public bool AutoCheckUpdates { get; set; } = true;
        public bool AutoSortByPing { get; set; } = true;
        public string LastSelectedServerId { get; set; } = "";
        public string PrimaryDns { get; set; } = "1.1.1.1";
        public string SecondaryDns { get; set; } = "77.88.8.8";

        private const string LegacyBunkerFeedUrl = "https://hub.mos.ru/akelladejavu/bunker/-/raw/main/BLWL_MIX.txt";
        private const string BunkerFeedUrl = "https://hub.mos.ru/akelladejavu/bunker-premium/-/raw/main/pass_b64.txt";

        private static readonly string SettingsPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "BunkerVPN",
            "settings.json"
        );

        private bool MigrateLegacyFeedUrls()
        {
            var changed = false;
            if (string.Equals(SelectedFeedUrl?.Trim(), LegacyBunkerFeedUrl, StringComparison.OrdinalIgnoreCase))
            {
                SelectedFeedUrl = BunkerFeedUrl;
                changed = true;
            }
            if (string.Equals(CustomSubscriptionUrl?.Trim(), LegacyBunkerFeedUrl, StringComparison.OrdinalIgnoreCase))
            {
                CustomSubscriptionUrl = BunkerFeedUrl;
                changed = true;
            }
            return changed;
        }

        public static AppSettings Load()
        {
            try
            {
                if (File.Exists(SettingsPath))
                {
                    var json = File.ReadAllText(SettingsPath);
                    var settings = JsonSerializer.Deserialize<AppSettings>(json) ?? new AppSettings();
                    if (settings.MigrateLegacyFeedUrls())
                    {
                        settings.Save();
                    }
                    return settings;
                }
            }
            catch
            {
                // Fallback to defaults
            }
            return new AppSettings();
        }

        public void Save()
        {
            try
            {
                var dir = Path.GetDirectoryName(SettingsPath);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                {
                    Directory.CreateDirectory(dir);
                }

                var json = JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true });
                var tempPath = SettingsPath + ".tmp";
                File.WriteAllText(tempPath, json);
                File.Move(tempPath, SettingsPath, overwrite: true);
            }
            catch
            {
                // Ignore save errors
            }
        }
    }
}

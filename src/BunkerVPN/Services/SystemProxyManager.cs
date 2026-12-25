using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.Json;
using Microsoft.Win32;

namespace BunkerVPN.Services
{
    public static class SystemProxyManager
    {
        [DllImport("wininet.dll")]
        private static extern bool InternetSetOption(IntPtr hInternet, int dwOption, IntPtr lpBuffer, int dwBufferLength);

        private const int INTERNET_OPTION_SETTINGS_CHANGED = 39;
        private const int INTERNET_OPTION_REFRESH = 37;
        private const string UserRoot = @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Internet Settings";
        private static readonly object Sync = new();
        private static readonly string BackupDirectory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "BunkerVPN");
        private static readonly string BackupPath = Path.Combine(BackupDirectory, "system-proxy-backup.json");
        private static Dictionary<string, (bool Exists, object? Value, RegistryValueKind Kind)>? _originalValues;
        private static Dictionary<string, (bool Exists, object? Value, RegistryValueKind Kind)>? _appliedValues;

        internal sealed class ProxyBackup
        {
            public List<ProxyBackupEntry> Entries { get; set; } = new();
            public List<ProxyBackupEntry>? AppliedEntries { get; set; }
        }

        internal sealed class ProxyBackupEntry
        {
            public string Name { get; set; } = "";
            public bool Exists { get; set; }
            public int Kind { get; set; }
            public string? StringValue { get; set; }
            public int? DwordValue { get; set; }
        }

        // Called only after this process has acquired the single-instance mutex.
        // A leftover backup therefore belongs to a previous process that did not clean up.
        public static void RecoverAbandonedProxyState()
        {
            lock (Sync)
            {
                if (!File.Exists(BackupPath)) return;
                try
                {
                    var json = File.ReadAllText(BackupPath);
                    var backup = JsonSerializer.Deserialize<ProxyBackup>(json);
                    if (backup == null || !IsValidBackup(backup))
                        throw new InvalidDataException("Proxy backup is invalid or contains unexpected registry values.");

                    // Older backups did not store the applied values; their known defaults are still checked.
                    var appliedEntries = backup.AppliedEntries ?? CreateExpectedAppliedEntries();
                    if (!IsValidBackup(new ProxyBackup { Entries = appliedEntries }))
                        throw new InvalidDataException("Proxy backup applied-state is invalid.");
                    _appliedValues = appliedEntries.ToDictionary(
                        entry => entry.Name,
                        entry => (entry.Exists, entry.Exists
                            ? entry.Kind == (int)RegistryValueKind.DWord ? (object?)entry.DwordValue ?? 0 : entry.StringValue
                            : null, (RegistryValueKind)entry.Kind),
                        StringComparer.OrdinalIgnoreCase);

                    _originalValues = backup.Entries.ToDictionary(
                        entry => entry.Name,
                        entry => (
                            entry.Exists,
                            entry.Exists
                                ? entry.Kind == (int)RegistryValueKind.DWord
                                    ? (object?)entry.DwordValue ?? 0
                                    : entry.StringValue
                                : null,
                            (RegistryValueKind)entry.Kind),
                        StringComparer.OrdinalIgnoreCase);

                    if (RestoreOriginalValues())
                        System.Diagnostics.Debug.WriteLine("Recovered Windows proxy settings left by an interrupted BunkerVPN session.");
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"Failed to recover abandoned system proxy settings: {ex.Message}");
                }
            }
        }

        public static bool SetSystemProxy(string host = "127.0.0.1", int port = 2080)
        {
            lock (Sync)
            {
                try
                {
                    // Capture the user's original settings once. Repeated reconnects must
                    // never replace the original snapshot with our own proxy values.
                    _originalValues ??= CaptureOriginalValues();
                    var proxyServer = $"{host}:{port}";
                    var proxyOverride = "<local>;localhost;127.*;10.*;172.16.*;192.168.*";
                    _appliedValues = new Dictionary<string, (bool, object?, RegistryValueKind)>(StringComparer.OrdinalIgnoreCase)
                    {
                        ["ProxyEnable"] = (true, 1, RegistryValueKind.DWord),
                        ["ProxyServer"] = (true, proxyServer, RegistryValueKind.String),
                        ["ProxyOverride"] = (true, proxyOverride, RegistryValueKind.String)
                    };
                    PersistBackup(_originalValues, _appliedValues);

                    Registry.SetValue(UserRoot, "ProxyEnable", 1, RegistryValueKind.DWord);
                    Registry.SetValue(UserRoot, "ProxyServer", proxyServer, RegistryValueKind.String);
                    Registry.SetValue(UserRoot, "ProxyOverride", proxyOverride, RegistryValueKind.String);

                    NotifyWindows();
                    return true;
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"Failed to set system proxy: {ex.Message}");
                    RestoreOriginalValues();
                    return false;
                }
            }
        }

        public static void ClearSystemProxy()
        {
            lock (Sync)
            {
                RestoreOriginalValues();
            }
        }

        // Treat the recovery file as untrusted input. Only restore the three
        // registry values owned by this feature, with their expected types.
        internal static bool IsValidBackup(ProxyBackup backup)
        {
            if (backup.Entries == null || backup.Entries.Count != 3)
                return false;

            var expectedKinds = new Dictionary<string, RegistryValueKind>(StringComparer.OrdinalIgnoreCase)
            {
                ["ProxyEnable"] = RegistryValueKind.DWord,
                ["ProxyServer"] = RegistryValueKind.String,
                ["ProxyOverride"] = RegistryValueKind.String
            };
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var entry in backup.Entries)
            {
                if (entry == null || string.IsNullOrWhiteSpace(entry.Name) ||
                    !expectedKinds.TryGetValue(entry.Name, out var expectedKind) ||
                    !seen.Add(entry.Name) || entry.Kind != (int)expectedKind)
                    return false;

                if (!entry.Exists)
                {
                    if (entry.StringValue != null || entry.DwordValue != null)
                        return false;
                    continue;
                }

                if (expectedKind == RegistryValueKind.DWord)
                {
                    if (entry.DwordValue == null || entry.StringValue != null)
                        return false;
                }
                else if (entry.StringValue == null || entry.DwordValue != null)
                {
                    return false;
                }
            }

            return seen.Count == expectedKinds.Count;
        }

        private static Dictionary<string, (bool Exists, object? Value, RegistryValueKind Kind)> CaptureOriginalValues()
        {
            var values = new Dictionary<string, (bool, object?, RegistryValueKind)>(StringComparer.OrdinalIgnoreCase);
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Internet Settings", writable: false);

            foreach (var name in new[] { "ProxyEnable", "ProxyServer", "ProxyOverride" })
            {
                if (key == null || Array.IndexOf(key.GetValueNames(), name) < 0)
                {
                    values[name] = (false, null,
                        name == "ProxyEnable" ? RegistryValueKind.DWord : RegistryValueKind.String);
                    continue;
                }

                var kind = key.GetValueKind(name);
                var value = key.GetValue(name, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
                values[name] = (true, value, kind);
            }

            return values;
        }

        private static bool RestoreOriginalValues()
        {
            if (_originalValues == null) return true;

            try
            {
                using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Internet Settings", writable: true)
                    ?? Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Internet Settings", writable: true);

                foreach (var entry in _originalValues)
                {
                    if (_appliedValues != null && _appliedValues.TryGetValue(entry.Key, out var applied) &&
                        !IsCurrentValueEqualToApplied(entry.Key, applied))
                    {
                        // Preserve any value changed manually while the VPN was active.
                        continue;
                    }

                    if (entry.Value.Exists && entry.Value.Value != null)
                    {
                        key.SetValue(entry.Key, entry.Value.Value, entry.Value.Kind);
                    }
                    else
                    {
                        key.DeleteValue(entry.Key, throwOnMissingValue: false);
                    }
                }

                NotifyWindows();
                _originalValues = null;
                _appliedValues = null;
                try { if (File.Exists(BackupPath)) File.Delete(BackupPath); } catch { }
                return true;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Failed to restore original system proxy: {ex.Message}");
                return false;
            }
        }

        private static void PersistBackup(
            Dictionary<string, (bool Exists, object? Value, RegistryValueKind Kind)> values,
            Dictionary<string, (bool Exists, object? Value, RegistryValueKind Kind)> appliedValues)
        {
            Directory.CreateDirectory(BackupDirectory);
            var backup = new ProxyBackup
            {
                Entries = values.Select(entry => new ProxyBackupEntry
                {
                    Name = entry.Key,
                    Exists = entry.Value.Exists,
                    Kind = (int)entry.Value.Kind,
                    StringValue = entry.Value.Value as string,
                    DwordValue = entry.Value.Value is int number ? number : null
                }).ToList(),
                AppliedEntries = appliedValues.Select(entry => new ProxyBackupEntry
                {
                    Name = entry.Key,
                    Exists = entry.Value.Exists,
                    Kind = (int)entry.Value.Kind,
                    StringValue = entry.Value.Value as string,
                    DwordValue = entry.Value.Value is int number ? number : null
                }).ToList()
            };

            var temporaryPath = BackupPath + ".tmp";
            File.WriteAllText(temporaryPath, JsonSerializer.Serialize(backup));
            if (File.Exists(BackupPath))
                File.Replace(temporaryPath, BackupPath, null);
            else
                File.Move(temporaryPath, BackupPath);
        }

        internal static bool ShouldRestoreValue(bool currentExists, object? currentValue, RegistryValueKind currentKind,
            bool appliedExists, object? appliedValue, RegistryValueKind appliedKind)
        {
            if (currentExists != appliedExists) return false;
            if (!appliedExists) return true;
            return currentKind == appliedKind && object.Equals(currentValue, appliedValue);
        }

        private static bool IsCurrentValueEqualToApplied(string name,
            (bool Exists, object? Value, RegistryValueKind Kind) applied)
        {
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Internet Settings", writable: false);
            var exists = key != null && Array.IndexOf(key.GetValueNames(), name) >= 0;
            if (!exists)
                return ShouldRestoreValue(false, null, applied.Kind, applied.Exists, applied.Value, applied.Kind);

            var kind = key!.GetValueKind(name);
            var value = key.GetValue(name, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
            return ShouldRestoreValue(true, value, kind, applied.Exists, applied.Value, applied.Kind);
        }

        private static List<ProxyBackupEntry> CreateExpectedAppliedEntries() => new()
        {
            new() { Name = "ProxyEnable", Exists = true, Kind = (int)RegistryValueKind.DWord, DwordValue = 1 },
            new() { Name = "ProxyServer", Exists = true, Kind = (int)RegistryValueKind.String, StringValue = "127.0.0.1:2080" },
            new() { Name = "ProxyOverride", Exists = true, Kind = (int)RegistryValueKind.String, StringValue = "<local>;localhost;127.*;10.*;172.16.*;192.168.*" }
        };

        private static void NotifyWindows()
        {
            InternetSetOption(IntPtr.Zero, INTERNET_OPTION_SETTINGS_CHANGED, IntPtr.Zero, 0);
            InternetSetOption(IntPtr.Zero, INTERNET_OPTION_REFRESH, IntPtr.Zero, 0);
        }
    }
}

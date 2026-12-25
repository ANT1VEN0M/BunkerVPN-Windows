using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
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
        private static Dictionary<string, (bool Exists, object? Value, RegistryValueKind Kind)>? _originalValues;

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

        private static Dictionary<string, (bool Exists, object? Value, RegistryValueKind Kind)> CaptureOriginalValues()
        {
            var values = new Dictionary<string, (bool, object?, RegistryValueKind)>(StringComparer.OrdinalIgnoreCase);
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Internet Settings", writable: false);

            foreach (var name in new[] { "ProxyEnable", "ProxyServer", "ProxyOverride" })
            {
                if (key == null || Array.IndexOf(key.GetValueNames(), name) < 0)
                {
                    values[name] = (false, null, RegistryValueKind.String);
                    continue;
                }

                var kind = key.GetValueKind(name);
                var value = key.GetValue(name, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
                values[name] = (true, value, kind);
            }

            return values;
        }

        private static void RestoreOriginalValues()
        {
            if (_originalValues == null) return;

            try
            {
                using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Internet Settings", writable: true)
                    ?? Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Internet Settings", writable: true);

                foreach (var entry in _originalValues)
                {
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
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Failed to restore original system proxy: {ex.Message}");
            }
            finally
            {
                _originalValues = null;
            }
        }

        private static void NotifyWindows()
        {
            InternetSetOption(IntPtr.Zero, INTERNET_OPTION_SETTINGS_CHANGED, IntPtr.Zero, 0);
            InternetSetOption(IntPtr.Zero, INTERNET_OPTION_REFRESH, IntPtr.Zero, 0);
        }
    }
}

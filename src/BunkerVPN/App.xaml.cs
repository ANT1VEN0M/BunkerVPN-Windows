using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Threading;
using Forms = System.Windows.Forms;
using BunkerVPN.Services;

namespace BunkerVPN
{
    public partial class App : System.Windows.Application
    {
        private static readonly string CrashLogPath = Path.Combine(Path.GetTempPath(), "BunkerVPN-crash.log");
        private static readonly object CrashLogLock = new();

        static App()
        {
            // Register before WPF loads App.xaml so startup/XAML failures are captured too.
            AppDomain.CurrentDomain.UnhandledException += (s, args) =>
                WriteCrashLog("AppDomain.UnhandledException", args.ExceptionObject?.ToString() ?? "Unknown exception");

            TaskScheduler.UnobservedTaskException += (s, args) =>
            {
                WriteCrashLog("TaskScheduler.UnobservedTaskException", args.Exception.ToString());
                args.SetObserved();
            };
        }

        private static void WriteCrashLog(string source, string details)
        {
            try
            {
                lock (CrashLogLock)
                {
                    File.AppendAllText(CrashLogPath,
                        $"[{DateTimeOffset.Now:O}] {source}{Environment.NewLine}{details}{Environment.NewLine}{new string('-', 72)}{Environment.NewLine}");
                }
            }
            catch { /* Crash diagnostics must never cause another crash. */ }
        }
        private static Mutex? _mutex;
        private Forms.NotifyIcon? _notifyIcon;
        private MainWindow? _mainWindow;
        private bool _ownsMutex;

        protected override void OnStartup(StartupEventArgs e)
        {
            const string mutexName = "BunkerVPN_SingleInstance_Mutex_KotAntidot";
            _mutex = new Mutex(true, mutexName, out bool isNewInstance);
            _ownsMutex = isNewInstance;

            if (!isNewInstance)
            {
                // App is already running
                Shutdown();
                return;
            }

            // Restore a proxy snapshot left behind if the previous process crashed or was killed.
            SystemProxyManager.RecoverAbandonedProxyState();

            base.OnStartup(e);

            DispatcherUnhandledException += (s, args) =>
            {
                WriteCrashLog("DispatcherUnhandledException", args.Exception.ToString());
                Debug.WriteLine($"Unhandled UI exception: {args.Exception}");
                // Keep WPF's default crash behavior; the full exception is now persisted.
            };

            SetupTrayIcon();
        }

        private void SetupTrayIcon()
        {
            _notifyIcon = new Forms.NotifyIcon
            {
                Text = "Бункер Кота VPN",
                Visible = true
            };

            try
            {
                var iconStream = GetResourceStream(new Uri("pack://application:,,,/Resources/Icons/tray_disconnected.ico"))?.Stream;
                if (iconStream != null)
                {
                    _notifyIcon.Icon = new Icon(iconStream);
                }
                else
                {
                    _notifyIcon.Icon = SystemIcons.Shield;
                }
            }
            catch
            {
                _notifyIcon.Icon = SystemIcons.Shield;
            }

            var contextMenu = new Forms.ContextMenuStrip();
            contextMenu.Items.Add("🐾 Открыть Бункер", null, (s, e) => ShowMainWindow());
            contextMenu.Items.Add(new Forms.ToolStripSeparator());
            contextMenu.Items.Add("⚡ Подключить", null, (s, e) => _mainWindow?.ToggleConnection());
            contextMenu.Items.Add(new Forms.ToolStripSeparator());
            contextMenu.Items.Add("❌ Выход", null, (s, e) => ExitApplication());

            _notifyIcon.ContextMenuStrip = contextMenu;
            _notifyIcon.DoubleClick += (s, e) => ShowMainWindow();
        }

        public void RegisterMainWindow(MainWindow window)
        {
            _mainWindow = window;
        }

        public void UpdateTrayIcon(bool connected, string serverName)
        {
            if (_notifyIcon == null) return;

            try
            {
                var iconName = connected ? "tray_connected.ico" : "tray_disconnected.ico";
                var iconStream = GetResourceStream(new Uri($"pack://application:,,,/Resources/Icons/{iconName}"))?.Stream;
                if (iconStream != null)
                {
                    _notifyIcon.Icon = new Icon(iconStream);
                }

                _notifyIcon.Text = connected ? $"Бункер: {serverName}" : "Бункер Кота VPN (Отключено)";
            }
            catch
            {
                // Ignore icon update errors
            }
        }

        public void ShowNotification(string title, string message)
        {
            _notifyIcon?.ShowBalloonTip(3000, title, message, Forms.ToolTipIcon.Info);
        }

        public void ShowMainWindow()
        {
            if (_mainWindow != null)
            {
                _mainWindow.Show();
                _mainWindow.WindowState = WindowState.Normal;
                _mainWindow.Activate();
            }
        }

        public void ExitApplication()
        {
            // Centralize cleanup in OnExit so processes, tray icon and mutex are released once.
            Shutdown();
        }

        protected override void OnExit(ExitEventArgs e)
        {
            try { _mainWindow?.CleanUp(); } catch (Exception ex) { Debug.WriteLine($"Cleanup error: {ex}"); }
            _mainWindow = null;

            try { _notifyIcon?.Dispose(); } catch (Exception ex) { Debug.WriteLine($"Tray cleanup error: {ex}"); }
            _notifyIcon = null;

            if (_ownsMutex)
            {
                try { _mutex?.ReleaseMutex(); } catch (ApplicationException ex) { Debug.WriteLine($"Mutex release error: {ex}"); }
            }
            _mutex?.Dispose();
            _mutex = null;
            _ownsMutex = false;

            base.OnExit(e);
        }
    }
}

using System;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using BunkerVPN.Models;

namespace BunkerVPN.Services
{
    public class CoreManager
    {
        private Process? _coreProcess;
        private bool _systemProxyApplied;
        public bool IsRunning => _coreProcess != null && !_coreProcess.HasExited;

        public event Action<string>? LogReceived;
        public event Action? CoreExited;

        public static string GetCoreExecutablePath()
        {
            var baseDir = AppDomain.CurrentDomain.BaseDirectory;
            var subPath = Path.Combine(baseDir, "core", "sing-box.exe");
            if (File.Exists(subPath)) return subPath;

            var localPath = Path.Combine(baseDir, "sing-box.exe");
            if (File.Exists(localPath)) return localPath;

            return subPath; // Default target
        }

        public async Task<bool> StartAsync(ServerNode node, AppSettings settings)
        {
            Stop();

            var coreExe = GetCoreExecutablePath();
            if (!File.Exists(coreExe))
            {
                LogReceived?.Invoke($"[-] sing-box core not found at: {coreExe}");
                return false;
            }

            var configJson = ConfigGenerator.GenerateSingBoxConfig(node, settings);
            var configPath = Path.Combine(Path.GetTempPath(), $"bunker_singbox_{Guid.NewGuid():N}.json");

            LogReceived?.Invoke($"[+] [PC v{UpdateService.CurrentVersion}] Starting core with server: {node.Name} ({node.Protocol}) in {settings.VpnMode} mode...");

            Process? process = null;
            try
            {
                await File.WriteAllTextAsync(configPath, configJson);

                var psi = new ProcessStartInfo
                {
                    FileName = coreExe,
                    Arguments = $"run -c \"{configPath}\"",
                    WorkingDirectory = Path.GetDirectoryName(coreExe),
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    CreateNoWindow = true
                };
                psi.EnvironmentVariables["ENABLE_DEPRECATED_TUN_ADDRESS_FIELDS"] = "true";
                psi.EnvironmentVariables["ENABLE_DEPRECATED_SPECIAL_OUTBOUNDS"] = "true";
                psi.EnvironmentVariables["ENABLE_DEPRECATED_GEOIP"] = "true";
                psi.EnvironmentVariables["ENABLE_DEPRECATED_GEOSITE"] = "true";
                psi.EnvironmentVariables["ENABLE_LEGACY_TUN_ADDRESS_FIELDS"] = "1";
                psi.EnvironmentVariables["ENABLE_LEGACY_SPECIAL_OUTBOUNDS"] = "1";
                psi.EnvironmentVariables["ENABLE_LEGACY_GEOIP"] = "1";
                psi.EnvironmentVariables["ENABLE_LEGACY_GEOSITE"] = "1";

                process = new Process { StartInfo = psi, EnableRaisingEvents = true };
                _coreProcess = process;

                process.OutputDataReceived += (s, e) =>
                {
                    if (!string.IsNullOrEmpty(e.Data)) LogReceived?.Invoke(e.Data);
                };
                process.ErrorDataReceived += (s, e) =>
                {
                    if (!string.IsNullOrEmpty(e.Data)) LogReceived?.Invoke(e.Data);
                };
                process.Exited += (s, e) =>
                {
                    int exitCode;
                    try { exitCode = process.ExitCode; }
                    catch { exitCode = -1; }

                    // A process from a previous connection attempt can exit after a new
                    // process has already been assigned. It must not tear down the new session.
                    if (!ReferenceEquals(_coreProcess, process))
                    {
                        LogReceived?.Invoke($"[i] Ignored exit from an obsolete sing-box process (code {exitCode}).");
                        return;
                    }

                    _coreProcess = null;
                    LogReceived?.Invoke($"[-] sing-box core process exited (code {exitCode}).");
                    CoreExited?.Invoke();
                };

                var started = process.Start();
                if (!started)
                {
                    process.Dispose();
                    if (ReferenceEquals(_coreProcess, process)) _coreProcess = null;
                    return false;
                }

                process.BeginOutputReadLine();
                process.BeginErrorReadLine();

                // Process.Start only confirms that Windows created the process.
                // Give sing-box time to parse the config and initialize its listeners.
                await Task.Delay(800);
                if (process.HasExited)
                {
                    LogReceived?.Invoke($"[-] sing-box exited during startup (code {process.ExitCode}).");
                    process.Dispose();
                    if (ReferenceEquals(_coreProcess, process)) _coreProcess = null;
                    return false;
                }

                // If System Proxy mode, enable Windows proxy only after core startup is confirmed.
                if (settings.VpnMode.Equals("SystemProxy", StringComparison.OrdinalIgnoreCase))
                {
                    _systemProxyApplied = SystemProxyManager.SetSystemProxy("127.0.0.1", 2080);
                    if (!_systemProxyApplied)
                    {
                        LogReceived?.Invoke("[-] Could not enable Windows System Proxy. Check registry permissions.");
                        Stop();
                        return false;
                    }
                    LogReceived?.Invoke("[+] System Proxy configured to 127.0.0.1:2080");
                }

                return true;
            }
            catch (Exception ex)
            {
                LogReceived?.Invoke($"[-] Failed to start core process: {ex.Message}");
                if (process != null)
                {
                    try
                    {
                        if (process.HasExited == false) process.Kill(entireProcessTree: true);
                    }
                    catch
                    {
                        // Ignore cleanup errors for a partially started process.
                    }
                    try { process.Dispose(); } catch { }
                    if (ReferenceEquals(_coreProcess, process)) _coreProcess = null;
                }
            }
            finally
            {
                // Remove credentials from the temporary config on every path.
                try { if (File.Exists(configPath)) File.Delete(configPath); } catch { }
            }

            return false;
        }

        public async Task StopAsync()
        {
            await Task.Run(() => Stop());
        }

        public void Stop()
        {
            if (_systemProxyApplied)
            {
                try
                {
                    SystemProxyManager.ClearSystemProxy();
                }
                catch
                {
                    // Ignore proxy restore errors
                }
                finally
                {
                    _systemProxyApplied = false;
                }
            }

            try
            {
                if (_coreProcess != null && !_coreProcess.HasExited)
                {
                    try
                    {
                        _coreProcess.Kill(entireProcessTree: true);
                    }
                    catch
                    {
                        // Ignore process kill errors
                    }

                    _coreProcess.WaitForExit(1000);
                    _coreProcess.Dispose();
                }
            }
            catch
            {
                // Ignore kill errors
            }
            finally
            {
                _coreProcess = null;
            }
        }
    }
}

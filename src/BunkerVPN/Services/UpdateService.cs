using System;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Security.Cryptography;
using System.Threading.Tasks;

namespace BunkerVPN.Services
{
    public class UpdateInfo
    {
        public bool HasUpdate { get; set; }
        public string LatestVersion { get; set; } = "";
        public string DownloadUrl { get; set; } = "";
        public string DownloadSha256 { get; set; } = "";
        public long DownloadSize { get; set; }
        public string ReleaseNotes { get; set; } = "";
    }

    public class UpdateService
    {
        private static readonly HttpClient HttpClient = new()
        {
            Timeout = TimeSpan.FromSeconds(20)
        };

        private static readonly HttpClient DownloadClient = new()
        {
            Timeout = TimeSpan.FromMinutes(10)
        };

        static UpdateService()
        {
            if (!HttpClient.DefaultRequestHeaders.Contains("User-Agent"))
            {
                HttpClient.DefaultRequestHeaders.Add("User-Agent", "BunkerVPN-Windows");
            }
            if (!DownloadClient.DefaultRequestHeaders.Contains("User-Agent"))
            {
                DownloadClient.DefaultRequestHeaders.Add("User-Agent", "BunkerVPN-Windows");
            }
        }

        public static string CurrentVersion => "1.0.24";

        private static async Task<string> GetStringWithLimitAsync(string url, int maxBytes = 1024 * 1024)
        {
            using var response = await HttpClient.GetAsync(url, HttpCompletionOption.ResponseHeadersRead);
            response.EnsureSuccessStatusCode();
            var contentLength = response.Content.Headers.ContentLength;
            if (contentLength.HasValue && contentLength.Value > maxBytes)
            {
                throw new InvalidDataException("Response exceeds the size limit.");
            }
            using var stream = await response.Content.ReadAsStreamAsync();
            using var output = new MemoryStream();
            var buffer = new byte[16 * 1024];
            int read;
            while ((read = await stream.ReadAsync(buffer, 0, buffer.Length)) > 0)
            {
                if (output.Length + read > maxBytes)
                {
                    throw new InvalidDataException("Response exceeds the size limit.");
                }
                output.Write(buffer, 0, read);
            }
            return Encoding.UTF8.GetString(output.ToArray());
        }

        public async Task<UpdateInfo> CheckForUpdatesAsync()
        {
            var info = new UpdateInfo();

            var apiUrls = new[]
            {
                "https://api.github.com/repos/ANT1VEN0M/BunkerVPN-Windows/releases/latest",
                "https://ghfast.top/https://api.github.com/repos/ANT1VEN0M/BunkerVPN-Windows/releases/latest",
                "https://ghproxy.net/https://api.github.com/repos/ANT1VEN0M/BunkerVPN-Windows/releases/latest"
            };

            foreach (var url in apiUrls)
            {
                try
                {
                    var json = await GetStringWithLimitAsync(url);
                    using var doc = JsonDocument.Parse(json);
                    var root = doc.RootElement;

                    var tagName = root.GetProperty("tag_name").GetString() ?? "";
                    var cleanTag = tagName.TrimStart('v', 'V');
                    var body = root.TryGetProperty("body", out var b) ? b.GetString() ?? "" : "";

                    if (IsNewerVersion(cleanTag, CurrentVersion))
                    {
                        if (root.TryGetProperty("assets", out var assets) && assets.ValueKind == JsonValueKind.Array)
                        {
                            foreach (var a in assets.EnumerateArray())
                            {
                                var name = a.GetProperty("name").GetString() ?? "";
                                var expectedAssetName = $"BunkerVPN-Windows-{tagName}-Setup.exe";
                                if (!string.Equals(name, expectedAssetName, StringComparison.OrdinalIgnoreCase))
                                {
                                    continue;
                                }

                                var digest = a.TryGetProperty("digest", out var digestElement)
                                    ? digestElement.GetString() ?? ""
                                    : "";
                                if (digest.StartsWith("sha256:", StringComparison.OrdinalIgnoreCase))
                                {
                                    digest = digest["sha256:".Length..];
                                }

                                var size = a.TryGetProperty("size", out var sizeElement)
                                    ? sizeElement.GetInt64()
                                    : 0L;
                                var downloadUrl = a.GetProperty("browser_download_url").GetString() ?? "";

                                // Do not offer an installer unless GitHub provides a SHA-256 digest and exact size.
                                if (!IsValidSha256(digest) || size <= 0 || string.IsNullOrWhiteSpace(downloadUrl))
                                {
                                    continue;
                                }

                                info.HasUpdate = true;
                                info.LatestVersion = tagName;
                                info.ReleaseNotes = body;
                                info.DownloadUrl = downloadUrl;
                                info.DownloadSha256 = digest;
                                info.DownloadSize = size;
                                return info;
                            }
                        }
                    }
                }
                catch
                {
                    // Fallback to next mirror
                }
            }

            return info;
        }

        public async Task<string> DownloadUpdateAsync(string downloadUrl, string expectedSha256, long expectedSize, IProgress<int>? progress = null)
        {
            if (!IsValidSha256(expectedSha256) || expectedSize <= 0)
            {
                throw new InvalidDataException("Отсутствуют корректные данные проверки целостности установщика.");
            }

            if (!Uri.TryCreate(downloadUrl, UriKind.Absolute, out var parsedUrl) ||
                parsedUrl.Scheme != Uri.UriSchemeHttps)
            {
                throw new InvalidDataException("Ссылка на обновление должна использовать HTTPS.");
            }

            // A unique file prevents two update attempts from overwriting each other's installer.
            var tempSetup = Path.Combine(Path.GetTempPath(), $"BunkerVPN_Setup_Update_{Guid.NewGuid():N}.exe");

            var candidateMirrors = new List<string>();
            if (parsedUrl.Host.Equals("github.com", StringComparison.OrdinalIgnoreCase))
            {
                candidateMirrors.Add($"https://ghfast.top/{downloadUrl}");
                candidateMirrors.Add($"https://ghproxy.net/{downloadUrl}");
                candidateMirrors.Add($"https://mirror.ghproxy.com/{downloadUrl}");
            }
            candidateMirrors.Add(downloadUrl);

            Exception? lastEx = null;
            foreach (var targetUrl in candidateMirrors)
            {
                try
                {
                    using var resp = await DownloadClient.GetAsync(targetUrl, HttpCompletionOption.ResponseHeadersRead);
                    resp.EnsureSuccessStatusCode();

                    var contentLength = resp.Content.Headers.ContentLength;
                    if (contentLength.HasValue && contentLength.Value != expectedSize)
                    {
                        throw new InvalidDataException($"Размер установщика не совпадает: ожидалось {expectedSize}, сервер сообщил {contentLength.Value} байт.");
                    }

                    using var stream = await resp.Content.ReadAsStreamAsync();
                    using (var fs = new FileStream(tempSetup, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                    {
                        var buffer = new byte[81920];
                        long totalRead = 0;
                        int read;
                        while ((read = await stream.ReadAsync(buffer, 0, buffer.Length)) > 0)
                        {
                            totalRead += read;
                            if (totalRead > expectedSize)
                            {
                                throw new InvalidDataException("Размер загружаемого установщика превышает ожидаемый. Загрузка остановлена.");
                            }

                            await fs.WriteAsync(buffer, 0, read);
                            var pct = (int)Math.Min(100L, (totalRead * 100L) / expectedSize);
                            progress?.Report(pct);
                        }

                        await fs.FlushAsync();

                        if (totalRead != expectedSize)
                        {
                            throw new InvalidDataException($"Размер установщика не совпадает: ожидалось {expectedSize}, получено {totalRead} байт.");
                        }
                    }

                    using var hashStream = File.OpenRead(tempSetup);
                    using var sha256 = SHA256.Create();
                    var actualHash = Convert.ToHexString(await sha256.ComputeHashAsync(hashStream));
                    if (!string.Equals(actualHash, expectedSha256, StringComparison.OrdinalIgnoreCase))
                    {
                        throw new InvalidDataException("SHA-256 установщика не совпадает. Запуск заблокирован.");
                    }

                    progress?.Report(100);
                    return tempSetup;
                }
                catch (Exception ex)
                {
                    lastEx = ex;
                    try { if (File.Exists(tempSetup)) File.Delete(tempSetup); } catch { }
                }
            }

            throw lastEx ?? new InvalidOperationException("Не удалось скачать файл обновления ни с одного зеркала");
        }

        public void LaunchInstallerAndExit(string installerPath)
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = installerPath,
                Arguments = "/SILENT /CLOSEAPPLICATIONS /RESTARTAPPLICATIONS",
                UseShellExecute = true
            });

            System.Windows.Application.Current.Dispatcher.Invoke(() =>
            {
                (System.Windows.Application.Current as App)?.ExitApplication();
            });
        }

        private static bool IsValidSha256(string value)
        {
            if (string.IsNullOrWhiteSpace(value) || value.Length != 64) return false;
            foreach (var c in value)
            {
                if (!Uri.IsHexDigit(c)) return false;
            }
            return true;
        }

        private static bool IsNewerVersion(string newVer, string curVer)
        {
            try
            {
                var vNew = new Version(newVer);
                var vCur = new Version(curVer);
                return vNew > vCur;
            }
            catch
            {
                return string.Compare(newVer, curVer, StringComparison.OrdinalIgnoreCase) > 0;
            }
        }
    }
}

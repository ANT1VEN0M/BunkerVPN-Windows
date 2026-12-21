using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using BunkerVPN.Models;

namespace BunkerVPN.Services
{
    public class BunkerFeedItem
    {
        public string Title { get; set; } = "";
        public string Description { get; set; } = "";
        public string Url { get; set; } = "";
        public string Icon { get; set; } = "";
    }

    public sealed class SubscriptionCache
    {
        public string Url { get; set; } = "";
        public List<ServerNode> Nodes { get; set; } = new();
    }

    public class SubscriptionService
    {
        private const int MaxSubscriptionBytes = 10 * 1024 * 1024;
        private static readonly HttpClient HttpClient = new() { Timeout = TimeSpan.FromSeconds(25) };

        private static async Task<string> GetStringWithLimitAsync(string url, int maxBytes, CancellationToken cancellationToken = default)
        {
            using var response = await HttpClient.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            response.EnsureSuccessStatusCode();
            var contentLength = response.Content.Headers.ContentLength;
            if (contentLength.HasValue && contentLength.Value > maxBytes)
            {
                throw new InvalidDataException("Subscription response exceeds the size limit.");
            }
            using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
            using var output = new MemoryStream();
            var buffer = new byte[16 * 1024];
            int read;
            while ((read = await stream.ReadAsync(buffer.AsMemory(0, buffer.Length), cancellationToken)) > 0)
            {
                if (output.Length + read > maxBytes)
                {
                    throw new InvalidDataException("Subscription response exceeds the size limit.");
                }
                output.Write(buffer, 0, read);
            }
            return Encoding.UTF8.GetString(output.ToArray());
        }

        public static readonly List<BunkerFeedItem> DefaultFeeds = new()
        {
            new() { Title = "👑 Золотая Выборка VIP", Description = "Протестированные TOP-серверы VLESS Reality & Hysteria 2 с максимальной скоростью", Url = "https://cdn.jsdelivr.net/gh/ANT1VEN0M/Bunker-Auto-Engine@main/sub/gold.txt", Icon = "👑" },
            new() { Title = "📺 YouTube 4K Ultra", Description = "Выделенные серверы без буферизации для 4K 60fps видеопотока", Url = "https://cdn.jsdelivr.net/gh/ANT1VEN0M/Bunker-Auto-Engine@main/sub/youtube.txt", Icon = "📺" },
            new() { Title = "Мировой Микс (YouTube / DPI)", Description = "70 проверенных серверов + WARP для всех заблокированных сайтов", Url = "https://cdn.jsdelivr.net/gh/ANT1VEN0M/Bunker-Auto-Engine@main/sub/mix.txt", Icon = "🌍" },
            new() { Title = "Discord Voice & Gaming", Description = "Full-Cone UDP для мгновенного подключения голосовых каналов Discord", Url = "https://cdn.jsdelivr.net/gh/ANT1VEN0M/Bunker-Auto-Engine@main/sub/discord.txt", Icon = "🎮" },
            new() { Title = "Турбо-серверы (Минимальный пинг)", Description = "Быстрые сервера с минимальной задержкой для игр и стриминга", Url = "https://cdn.jsdelivr.net/gh/ANT1VEN0M/Bunker-Auto-Engine@main/sub/fast.txt", Icon = "⚡" },
            new() { Title = "🇷🇺 РФ / Банки (Белый список)", Description = "Серверы в белых списках хостингов РФ для обхода глухих блокировок", Url = "https://cdn.jsdelivr.net/gh/ANT1VEN0M/Bunker-Auto-Engine@main/sub/bs.txt", Icon = "🇷🇺" },
            new() { Title = "Cloudflare WARP+ (Порт 880)", Description = "Прямой WireGuard туннель Cloudflare с защитой от ТСПУ", Url = "https://cdn.jsdelivr.net/gh/ANT1VEN0M/Bunker-Auto-Engine@main/sub/warp.txt", Icon = "🚀" },
            new() { Title = "Завод / Проходная (443 & 53)", Description = "Для работы в строгих корпоративных сетях предприятий", Url = "https://cdn.jsdelivr.net/gh/ANT1VEN0M/Bunker-Auto-Engine@main/sub/factory.txt", Icon = "🏭" },

            // Bunker Cat personal subscription
            new() { Title = "🐈‍⬛ Бункер Кота · BL/WL MIX", Description = "Личная подборка Бункера Кота: белые и чёрные списки в одном источнике", Url = "https://hub.mos.ru/akelladejavu/bunker-premium/-/raw/main/pass_b64.txt", Icon = "🐈‍⬛" },

            // Community catalog copied from ANT1VEN0M/OnPulse SUBSCRIPTION_CATALOG.md
            new() { Title = "Кошка жена VPN", Description = "Сообщество · публикатор @halyava_vpnz; автор сервиса отдельно не подтверждён", Url = "https://cat-wife.halyavusvpnus.workers.dev/", Icon = "🐈" },
            new() { Title = "Халява VPN · Aeryx", Description = "Сообщество · AeryxVPN / @AeryxVPN", Url = "https://halyavavpnz.aeryxvpn.workers.dev", Icon = "🎁" },
            new() { Title = "PizdukVPN", Description = "Сообщество · PizdukVPN / @pizmod", Url = "https://pizdukmod.github.io/PizdukVPN.Web/", Icon = "🛡️" },
            new() { Title = "HiddifyCode · allhiddifyvpn", Description = "Сообщество · Remiuc0ff", Url = "https://github.com/Remiuc0ff/vpn-hiddifycode/raw/refs/heads/main/allhiddifyvpn", Icon = "🔐" },
            new() { Title = "HavenVPN", Description = "Сообщество · s0ulcoil", Url = "https://raw.githubusercontent.com/s0ulcoil/HavenVPN/refs/heads/main/Haven", Icon = "🌐" },
            new() { Title = "AeryxVPN", Description = "Сообщество · AeryxVPN", Url = "https://pozor.bond/sub/aeryxvpn", Icon = "⚡" },
            new() { Title = "HiddifyCode · sigridforum", Description = "Сообщество · Remiuc0ff", Url = "https://github.com/Remiuc0ff/vpn-hiddifycode/raw/refs/heads/main/sigridforum", Icon = "🔐" },
            new() { Title = "Libre Configs · minis", Description = "Сообщество · Fakeonomics", Url = "https://raw.githubusercontent.com/Fakeonomics/libre-configs/gh-pages/special/minis", Icon = "📦" },
            new() { Title = "RKP · bl", Description = "Сообщество · RKP / sub-roskompozor", Url = "https://hub.mos.ru/rkp/sub-roskompozor/raw/main/bl", Icon = "📋" },
            new() { Title = "HappCluchi VPN", Description = "Сообщество · HappCluchi (авторство не подтверждено)", Url = "https://freevpn.happcluchi.workers.dev", Icon = "🌍" },
            new() { Title = "RKP · wl", Description = "Сообщество · RKP / sub-roskompozor", Url = "https://hub.mos.ru/rkp/sub-roskompozor/raw/main/wl", Icon = "📋" },
            new() { Title = "Vsem", Description = "Сообщество · короткая ссылка; первоисточник не подтверждён", Url = "https://clck.ru/3VbV3Z#Vsem", Icon = "🔗" },
            new() { Title = "VlessForU · working configs", Description = "Сообщество · VlessForU", Url = "https://sub.vlessfo.ru/vlessforu/working_configs.txt", Icon = "🧩" },
            new() { Title = "Gidroksi · black-list", Description = "Сообщество · Gidroksi", Url = "https://gidroksi.fun/black-list", Icon = "⚫" },
            new() { Title = "Gidroksi · free", Description = "Сообщество · Gidroksi", Url = "https://gidroksi.fun/free", Icon = "🆓" },
            new() { Title = "SafeVPN", Description = "Сообщество · SafeVPN (авторство указано публикатором @halyava_vpnz)", Url = "https://sub.safecdn.eu.cc/sub", Icon = "🛡️" },
            new() { Title = "VPN · clck.ly", Description = "Сообщество · короткая ссылка; автор не указан", Url = "https://clck.ly/3WnEfT", Icon = "🔗" },
            new() { Title = "OWPN Key", Description = "Сообщество · автор не указан", Url = "https://owpn-key.duckdns.org/sub/6d55ba5cefd846d19b3b5f94d59a2f3b1eb2e02110da427b", Icon = "🔑" }
        };

        private static readonly string CachePath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "BunkerVPN",
            "servers_cache.json"
        );

        public async Task<List<ServerNode>> FetchSubscriptionAsync(string url)
        {
            if (string.IsNullOrWhiteSpace(url)) return new List<ServerNode>();

            var candidateUrls = new List<string> { url };
            if (url.Contains("raw.githubusercontent.com/ANT1VEN0M/Bunker-Auto-Engine/main/"))
            {
                var jsd = url.Replace("raw.githubusercontent.com/ANT1VEN0M/Bunker-Auto-Engine/main/", "cdn.jsdelivr.net/gh/ANT1VEN0M/Bunker-Auto-Engine@main/");
                candidateUrls.Insert(0, jsd);
            }
            if (url.Contains("cdn.jsdelivr.net/gh/ANT1VEN0M/Bunker-Auto-Engine@main/"))
            {
                var subFile = url.Substring(url.LastIndexOf('/') + 1);
                candidateUrls.Add($"https://ghfast.top/https://raw.githubusercontent.com/ANT1VEN0M/Bunker-Auto-Engine/main/sub/{subFile}");
                candidateUrls.Add($"https://ghproxy.net/https://raw.githubusercontent.com/ANT1VEN0M/Bunker-Auto-Engine/main/sub/{subFile}");
            }
            if (url.StartsWith("https://raw.githubusercontent.com/", StringComparison.OrdinalIgnoreCase))
            {
                candidateUrls.Add($"https://ghfast.top/{url}");
                candidateUrls.Add($"https://ghproxy.net/{url}");
            }

            foreach (var targetUrl in candidateUrls)
            {
                try
                {
                    var content = await GetStringWithLimitAsync(targetUrl, MaxSubscriptionBytes);
                    content = content.Trim().TrimStart('\uFEFF');

                    // If content is Base64, decode it. Accept standard Base64, URL-safe
                    // Base64, missing padding and line-wrapped subscription payloads.
                    if (!content.Contains("://") && content.Length > 20)
                    {
                        var decoded = TryDecodeBase64(content);
                        if (!string.IsNullOrWhiteSpace(decoded) && decoded.Contains("://"))
                        {
                            content = decoded;
                        }
                    }

                    var lines = content.Split(new[] { "\r\n", "\r", "\n" }, StringSplitOptions.RemoveEmptyEntries);
                    var nodes = new List<ServerNode>();

                    foreach (var line in lines)
                    {
                        var node = ServerNode.FromUri(line);
                        if (node != null)
                        {
                            nodes.Add(node);
                        }
                    }

                    // Remove exact duplicate subscription entries without merging different
                    // credentials or server options that may share the same endpoint.
                    var uniqueNodes = new List<ServerNode>();
                    var seenUris = new HashSet<string>(StringComparer.Ordinal);
                    foreach (var node in nodes)
                    {
                        var key = string.IsNullOrWhiteSpace(node.RawUri)
                            ? $"{node.Protocol}|{node.Server}|{node.Port}|{node.Sni}|{node.Name}"
                            : node.RawUri.Trim();

                        if (seenUris.Add(key))
                        {
                            uniqueNodes.Add(node);
                        }
                    }

                    nodes = uniqueNodes;

                    if (nodes.Count > 0)
                    {
                        SaveCache(url, nodes);
                        return nodes;
                    }
                }
                catch
                {
                    // Fallback to next mirror
                }
            }

            return LoadCache(url);
        }

        private static string? TryDecodeBase64(string value)
        {
            var cleaned = new StringBuilder(value.Length);
            foreach (var c in value)
            {
                if (char.IsWhiteSpace(c)) continue;
                cleaned.Append(c == '-' ? '+' : c == '_' ? '/' : c);
            }
            if (cleaned.Length == 0) return null;

            var normalized = cleaned.ToString();
            normalized += new string('=', (4 - normalized.Length % 4) % 4);
            try
            {
                return Encoding.UTF8.GetString(Convert.FromBase64String(normalized));
            }
            catch
            {
                return null;
            }
        }

        public List<ServerNode> LoadCache(string? sourceUrl = null)
        {
            try
            {
                if (!File.Exists(CachePath)) return new List<ServerNode>();
                var json = File.ReadAllText(CachePath);
                using var document = JsonDocument.Parse(json);
                if (document.RootElement.ValueKind == JsonValueKind.Array)
                {
                    // Legacy cache has no source URL; do not risk showing another feed's nodes.
                    if (!string.IsNullOrWhiteSpace(sourceUrl)) return new List<ServerNode>();
                    return JsonSerializer.Deserialize<List<ServerNode>>(json) ?? new List<ServerNode>();
                }

                var cache = JsonSerializer.Deserialize<SubscriptionCache>(json);
                if (cache?.Nodes == null) return new List<ServerNode>();
                if (!string.IsNullOrWhiteSpace(sourceUrl) &&
                    !string.Equals(cache.Url, sourceUrl, StringComparison.OrdinalIgnoreCase))
                {
                    return new List<ServerNode>();
                }
                return cache.Nodes;
            }
            catch
            {
                // Ignore load error
            }
            return new List<ServerNode>();
        }

        public void SaveCache(string sourceUrl, List<ServerNode> nodes)
        {
            try
            {
                var dir = Path.GetDirectoryName(CachePath);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                {
                    Directory.CreateDirectory(dir);
                }
                var cache = new SubscriptionCache { Url = sourceUrl, Nodes = nodes };
                var json = JsonSerializer.Serialize(cache, new JsonSerializerOptions { WriteIndented = true });
                var tempPath = CachePath + ".tmp";
                File.WriteAllText(tempPath, json);
                File.Move(tempPath, CachePath, overwrite: true);
            }
            catch
            {
                // Ignore save error
            }
        }
    }
}

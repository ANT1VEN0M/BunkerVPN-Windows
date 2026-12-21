using System;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using System.Text.Json;
using System.Text;
using System.Web;

namespace BunkerVPN.Models
{
    public class ServerNode : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler? PropertyChanged;

        private void OnPropertyChanged([CallerMemberName] string? propName = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propName));
        }

        public string Id { get; set; } = Guid.NewGuid().ToString("N");
        public string Name { get; set; } = "Bunker Server";

        public string CleanName
        {
            get
            {
                var clean = Name ?? "";
                clean = Regex.Replace(clean, @"\|\s*\d+\s*ms.*$", "", RegexOptions.IgnoreCase).Trim();
                clean = Regex.Replace(clean, @"\|\s*(VLESS|VMess|Trojan|Shadowsocks|Hysteria2?|WARP|WireGuard)\s*$", "", RegexOptions.IgnoreCase).Trim();
                return string.IsNullOrWhiteSpace(clean) ? Name : clean;
            }
        }
        public string Protocol { get; set; } = "VLESS";
        public string Server { get; set; } = "";
        public int Port { get; set; } = 443;
        public string Sni { get; set; } = "";

        private int _pingMs = -1;
        public int PingMs
        {
            get => _pingMs;
            set
            {
                if (_pingMs != value)
                {
                    _pingMs = value;
                    OnPropertyChanged();
                    OnPropertyChanged(nameof(PingDisplay));
                    OnPropertyChanged(nameof(PingColor));
                }
            }
        }

        public string CountryCode { get; set; } = "UN";
        public string FlagEmoji { get; set; } = "🌐";
        public string RawUri { get; set; } = "";
        public bool IsWarp { get; set; } = false;

        public string PingDisplay => PingMs >= 0 ? $"{PingMs} ms" : "—";
        public string PingColor => PingMs switch
        {
            < 0 => "#6E7681",
            < 100 => "#00E676",
            < 250 => "#FFB300",
            _ => "#FF5252"
        };

        public string ProtocolBadgeColor => Protocol.ToUpperInvariant() switch
        {
            "VLESS" => "#00E5FF",
            "WIREGUARD" or "WARP" => "#FF6D00",
            "MASQUE" => "#FFB300",
            "TROJAN" => "#00E676",
            "HY2" or "HYSTERIA2" => "#FFD600",
            _ => "#8B949E"
        };

        public static ServerNode? FromUri(string rawUri)
        {
            if (string.IsNullOrWhiteSpace(rawUri)) return null;
            rawUri = rawUri.Trim();

            try
            {
                var node = new ServerNode { RawUri = rawUri };

                if (rawUri.StartsWith("wireguard://", StringComparison.OrdinalIgnoreCase))
                {
                    node.Protocol = "WireGuard";
                    node.IsWarp = rawUri.Contains("WARP", StringComparison.OrdinalIgnoreCase) || rawUri.Contains(":880");
                    ExtractHostPortName(rawUri, node);
                    return node;
                }
                else if (rawUri.StartsWith("warp://", StringComparison.OrdinalIgnoreCase))
                {
                    // Note: Official sing-box core does not support Hiddify-specific warp:// MASQUE scheme.
                    // Cloudflare WARP on Windows PC is fully provided via native wireguard:// on port 880.
                    return null;
                }
                else if (rawUri.StartsWith("vless://", StringComparison.OrdinalIgnoreCase))
                {
                    node.Protocol = "VLESS";
                    ExtractHostPortName(rawUri, node);
                    return node;
                }
                else if (rawUri.StartsWith("trojan://", StringComparison.OrdinalIgnoreCase))
                {
                    node.Protocol = "Trojan";
                    ExtractHostPortName(rawUri, node);
                    return node;
                }
                else if (rawUri.StartsWith("ss://", StringComparison.OrdinalIgnoreCase))
                {
                    node.Protocol = "Shadowsocks";
                    if (rawUri.Contains('@'))
                    {
                        ExtractHostPortName(rawUri, node);
                    }
                    else
                    {
                        // Legacy format: ss://base64(method:password@host:port)#name
                        var hashIdx = rawUri.IndexOf('#');
                        if (hashIdx >= 0)
                        {
                            node.Name = HttpUtility.UrlDecode(rawUri[(hashIdx + 1)..]);
                        }
                        var body = rawUri["ss://".Length..];
                        var endIdx = body.IndexOfAny(new[] { '?', '#' });
                        if (endIdx >= 0) body = body[..endIdx];
                        body = body.Replace('-', '+').Replace('_', '/');
                        body += new string('=', (4 - body.Length % 4) % 4);
                        var decoded = Encoding.UTF8.GetString(Convert.FromBase64String(body));
                        var atIdx = decoded.LastIndexOf('@');
                        if (atIdx >= 0)
                        {
                            ParseHostPort(decoded[(atIdx + 1)..], node);
                        }
                        ExtractCountryFromName(node);
                    }
                    if (string.IsNullOrWhiteSpace(node.Server)) return null;
                    return node;
                }
                else if (rawUri.StartsWith("hy2://", StringComparison.OrdinalIgnoreCase) || rawUri.StartsWith("hysteria2://", StringComparison.OrdinalIgnoreCase))
                {
                    node.Protocol = "Hysteria 2";
                    ExtractHostPortName(rawUri, node);
                    return node;
                }
                else if (rawUri.StartsWith("vmess://", StringComparison.OrdinalIgnoreCase))
                {
                    var payload = rawUri.Substring("vmess://".Length).Split('#')[0].Split('?')[0];
                    payload = payload.Replace('-', '+').Replace('_', '/');
                    payload += new string('=', (4 - payload.Length % 4) % 4);
                    var json = Encoding.UTF8.GetString(Convert.FromBase64String(payload));
                    using var document = JsonDocument.Parse(json);
                    var root = document.RootElement;

                    node.Protocol = "VMess";
                    node.Server = root.TryGetProperty("add", out var address) ? address.GetString() ?? "" : "";
                    var portText = root.TryGetProperty("port", out var portValue) ? portValue.ToString() : "";
                    if (!int.TryParse(portText, out var port) || port < 1 || port > 65535) return null;
                    node.Port = port;
                    node.Name = root.TryGetProperty("ps", out var remark) ? remark.GetString() ?? "VMess Node" : "VMess Node";
                    node.Sni = root.TryGetProperty("sni", out var sni) ? sni.GetString() ?? "" : "";
                    if (string.IsNullOrWhiteSpace(node.Server) ||
                        !root.TryGetProperty("id", out var uuid) ||
                        string.IsNullOrWhiteSpace(uuid.GetString()))
                    {
                        return null;
                    }
                    return node;
                }
            }
            catch
            {
                // Ignore malformed URIs
            }

            return null;
        }

        private static void ExtractHostPortName(string uri, ServerNode node)
        {
            var hashIdx = uri.IndexOf('#');
            if (hashIdx >= 0)
            {
                var remark = uri[(hashIdx + 1)..];
                node.Name = HttpUtility.UrlDecode(remark);
            }

            var atIdx = uri.IndexOf('@');
            if (atIdx >= 0)
            {
                var rest = uri[(atIdx + 1)..];
                var qIdx = rest.IndexOfAny(new[] { '?', '#' });
                var hostPort = qIdx >= 0 ? rest[..qIdx] : rest;
                ParseHostPort(hostPort, node);
            }

            var qMarkIdx = uri.IndexOf('?');
            if (qMarkIdx >= 0)
            {
                var endQ = uri.IndexOf('#', qMarkIdx);
                var queryPart = endQ >= 0 ? uri.Substring(qMarkIdx, endQ - qMarkIdx) : uri.Substring(qMarkIdx);
                var query = HttpUtility.ParseQueryString(queryPart);
                node.Sni = query["sni"] ?? "";
            }

            ExtractCountryFromName(node);
        }

        private static void ParseHostPort(string hostPort, ServerNode node)
        {
            hostPort = hostPort.Trim().TrimEnd('/');
            if (string.IsNullOrWhiteSpace(hostPort)) return;

            if (hostPort.StartsWith('['))
            {
                // IPv6 literal: [2001:db8::1]:443
                var closeIdx = hostPort.IndexOf(']');
                if (closeIdx > 0)
                {
                    node.Server = hostPort[1..closeIdx];
                    var portPart = hostPort[(closeIdx + 1)..];
                    if (portPart.StartsWith(':') && int.TryParse(portPart[1..], out int ipv6Port))
                    {
                        node.Port = ipv6Port;
                    }
                    return;
                }
            }

            var colonIdx = hostPort.LastIndexOf(':');
            if (colonIdx >= 0 && hostPort.IndexOf(':') == colonIdx)
            {
                node.Server = hostPort[..colonIdx];
                if (int.TryParse(hostPort[(colonIdx + 1)..], out int port))
                {
                    node.Port = port;
                }
            }
            else
            {
                // No port, or unbracketed IPv6 address.
                node.Server = hostPort;
            }
        }

        private static void ExtractCountryFromName(ServerNode node)
        {
            // Extract Country / Flag from Name
            if (node.Name.Contains("🇷🇺") || node.Name.Contains("[RU]")) { node.FlagEmoji = "🇷🇺"; node.CountryCode = "RU"; }
            else if (node.Name.Contains("🇩🇪") || node.Name.Contains("[DE]")) { node.FlagEmoji = "🇩🇪"; node.CountryCode = "DE"; }
            else if (node.Name.Contains("🇳🇱") || node.Name.Contains("[NL]")) { node.FlagEmoji = "🇳🇱"; node.CountryCode = "NL"; }
            else if (node.Name.Contains("🇺🇸") || node.Name.Contains("[US]")) { node.FlagEmoji = "🇺🇸"; node.CountryCode = "US"; }
            else if (node.Name.Contains("🇫🇮") || node.Name.Contains("[FI]")) { node.FlagEmoji = "🇫🇮"; node.CountryCode = "FI"; }
            else if (node.Name.Contains("🇸🇪") || node.Name.Contains("[SE]")) { node.FlagEmoji = "🇸🇪"; node.CountryCode = "SE"; }
            else if (node.Name.Contains("🇬🇧") || node.Name.Contains("[GB]")) { node.FlagEmoji = "🇬🇧"; node.CountryCode = "GB"; }
            else if (node.Name.Contains("🇹🇷") || node.Name.Contains("[TR]")) { node.FlagEmoji = "🇹🇷"; node.CountryCode = "TR"; }
            else if (node.Name.Contains("🇰🇿") || node.Name.Contains("[KZ]")) { node.FlagEmoji = "🇰🇿"; node.CountryCode = "KZ"; }
            else if (node.IsWarp) { node.FlagEmoji = "⚡"; node.CountryCode = "CF"; }
        }
    }
}

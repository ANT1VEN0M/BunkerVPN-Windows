using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Net.Http;
using System.Net.NetworkInformation;
using System.Net.Security;
using System.Web;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Threading;
using System.Threading.Tasks;
using BunkerVPN.Models;

namespace BunkerVPN.Services
{
    public class PingService
    {
        private static readonly HttpClient HttpClient = new()
        {
            Timeout = TimeSpan.FromSeconds(4)
        };

        public static async Task<int> TestUrlLatencyAsync(string url = "https://cp.cloudflare.com/generate_204", int timeoutMs = 2500, CancellationToken cancellationToken = default)
        {
            try
            {
                var sw = Stopwatch.StartNew();
                using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                cts.CancelAfter(timeoutMs);
                using var resp = await HttpClient.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, cts.Token);
                sw.Stop();
                if ((int)resp.StatusCode >= 200 && (int)resp.StatusCode < 400)
                {
                    return (int)sw.ElapsedMilliseconds;
                }
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch
            {
                // Timeout or network error
            }
            return -1;
        }

        public static async Task<int> TestTlsHandshakePingAsync(string host, int port, string? sni = null, int timeoutMs = 1800, CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(host) || port <= 0) return -1;

            var sw = Stopwatch.StartNew();
            using var client = new TcpClient();
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            cts.CancelAfter(timeoutMs);

            try
            {
                await client.ConnectAsync(host, port, cts.Token);
                using var ssl = new SslStream(client.GetStream(), false, (sender, cert, chain, errors) => true);
                var targetHost = !string.IsNullOrWhiteSpace(sni) ? sni : host;
                var sslOptions = new SslClientAuthenticationOptions
                {
                    TargetHost = targetHost,
                    EnabledSslProtocols = SslProtocols.Tls12 | SslProtocols.Tls13
                };
                await ssl.AuthenticateAsClientAsync(sslOptions, cts.Token);
                sw.Stop();
                return (int)sw.ElapsedMilliseconds;
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch
            {
                return -1;
            }
        }

        public static async Task<int> TestTcpPingAsync(string host, int port, int timeoutMs = 1500, CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(host) || port <= 0) return -1;

            var sw = Stopwatch.StartNew();
            using var client = new TcpClient();
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            cts.CancelAfter(timeoutMs);

            try
            {
                await client.ConnectAsync(host, port, cts.Token);
                sw.Stop();
                return (int)sw.ElapsedMilliseconds;
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch
            {
                return -1;
            }
        }

        public static async Task<int> TestIcmpPingAsync(string host, int timeoutMs = 1200, CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(host)) return -1;

            try
            {
                cancellationToken.ThrowIfCancellationRequested();
                using var ping = new System.Net.NetworkInformation.Ping();
                var reply = await ping.SendPingAsync(host, timeoutMs);
                cancellationToken.ThrowIfCancellationRequested();
                if (reply.Status == IPStatus.Success)
                {
                    return (int)reply.RoundtripTime;
                }
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch
            {
                // Ignore ICMP errors
            }
            return -1;
        }

        public static async Task<int> TestNodePingAsync(ServerNode node, int timeoutMs = 1800, CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(node.Server)) return -1;
            cancellationToken.ThrowIfCancellationRequested();

            // WireGuard / Cloudflare WARP and Hysteria 2 use UDP, so TCP/TLS probes are meaningless.
            if (node.Protocol.Equals("WireGuard", StringComparison.OrdinalIgnoreCase) || node.IsWarp)
            {
                var icmp = await TestIcmpPingAsync(node.Server, timeoutMs, cancellationToken);
                if (icmp > 0) return icmp;
                return await TestTcpPingAsync(node.Server, node.Port > 0 ? node.Port : 880, timeoutMs, cancellationToken);
            }

            if (node.Protocol.Equals("Hysteria 2", StringComparison.OrdinalIgnoreCase) ||
                node.Protocol.Equals("HY2", StringComparison.OrdinalIgnoreCase) ||
                node.Protocol.Equals("Hysteria2", StringComparison.OrdinalIgnoreCase))
            {
                var icmp = await TestIcmpPingAsync(node.Server, timeoutMs, cancellationToken);
                if (icmp > 0) return icmp;
                return await TestTcpPingAsync(node.Server, node.Port > 0 ? node.Port : 443, timeoutMs, cancellationToken);
            }

            if (node.Protocol.Equals("Shadowsocks", StringComparison.OrdinalIgnoreCase))
            {
                return node.Port > 0
                    ? await TestTcpPingAsync(node.Server, node.Port, timeoutMs, cancellationToken)
                    : await TestIcmpPingAsync(node.Server, timeoutMs, cancellationToken);
            }

            // Real TLS Handshake check for VLESS, Trojan, Reality (skip it for VLESS with security=none)
            var usesTls = true;
            if (node.Protocol.Equals("VLESS", StringComparison.OrdinalIgnoreCase))
            {
                var queryIdx = node.RawUri.IndexOf('?');
                if (queryIdx >= 0)
                {
                    var query = HttpUtility.ParseQueryString(node.RawUri[queryIdx..]);
                    var security = query["security"] ?? "none";
                    usesTls = security.Equals("tls", StringComparison.OrdinalIgnoreCase) ||
                              security.Equals("reality", StringComparison.OrdinalIgnoreCase);
                }
                else
                {
                    usesTls = false;
                }
            }

            if (node.Port > 0)
            {
                if (!usesTls)
                {
                    return await TestTcpPingAsync(node.Server, node.Port, timeoutMs, cancellationToken);
                }

                var tlsPing = await TestTlsHandshakePingAsync(node.Server, node.Port, node.Sni, timeoutMs, cancellationToken);
                if (tlsPing > 0) return tlsPing;

                // If TLS handshake failed on a TLS/Reality node, it is dead
                return -1;
            }

            return await TestIcmpPingAsync(node.Server, timeoutMs, cancellationToken);
        }

        public static async Task TestAllNodesAsync(IEnumerable<ServerNode> nodes, Action? onProgress = null, CancellationToken cancellationToken = default)
        {
            var parallelOptions = new ParallelOptions
            {
                MaxDegreeOfParallelism = 20,
                CancellationToken = cancellationToken
            };

            await Parallel.ForEachAsync(nodes, parallelOptions, async (node, ct) =>
            {
                node.PingMs = await TestNodePingAsync(node, cancellationToken: ct);
                onProgress?.Invoke();
            });
        }
    }
}

using System;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Text;
using System.Threading.Tasks;

namespace DuelChaos.View
{
    // Why a relay connection failed, for the log. Nothing here ever prints the friends key (every text goes through Redact) or the path of the address
    // (the host's address carries its room token): only scheme, host and port.
    public static class RelayDiagnostics
    {
        // Switches for finding a platform problem, off by default: the environment variable DUELCHAOS_WS_TWEAKS, a comma list of
        //   noproxy        ClientWebSocket.Options.Proxy = null (no system proxy)
        //   systemproxy    Options.Proxy = the system proxy, explicitly
        //   tls12          ServicePointManager.SecurityProtocol = TLS 1.2 (certificate validation stays on)
        public static bool Tweak(string name)
        {
            string value = Environment.GetEnvironmentVariable("DUELCHAOS_WS_TWEAKS");
            if (string.IsNullOrEmpty(value)) return false;
            foreach (string part in value.Split(',')) if (part.Trim().Equals(name, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        public static void Apply(ClientWebSocketOptions options)
        {
            if (Tweak("noproxy")) options.Proxy = null;
            else if (Tweak("systemproxy")) options.Proxy = WebRequest.GetSystemWebProxy();
            if (Tweak("tls12")) ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
        }

        public static string Where(Uri uri) => uri == null ? "" : uri.Scheme + "://" + uri.Host + ":" + uri.Port;

        // Every exception of the chain: type, message, HResult and the status the type carries.
        public static string Chain(Exception e, string key)
        {
            var text = new StringBuilder();
            int depth = 0;
            for (var x = e; x != null && depth < 8; x = x.InnerException, depth++)
            {
                if (depth > 0) text.Append(" <- ");
                text.Append(x.GetType().Name).Append(": ").Append(x.Message).Append(" [HResult 0x").Append(x.HResult.ToString("X8"));
                if (x is WebSocketException ws) text.Append(", ws ").Append(ws.WebSocketErrorCode).Append(", native ").Append(ws.ErrorCode);
                else if (x is SocketException so) text.Append(", socket ").Append(so.SocketErrorCode);
                else if (x is WebException we) text.Append(", web ").Append(we.Status);
                text.Append(']');
            }
            string result = text.ToString();
            return string.IsNullOrEmpty(key) ? result : result.Replace(key, "***");
        }

        // Which step breaks, told apart with plain sockets (the same host and port): DNS, TCP per address (IPv6 and IPv4 separately), TLS with the normal
        // certificate check. ClientWebSocket itself only says "Unable to connect". Never throws.
        public static async Task<string> Probe(Uri uri, string key)
        {
            var report = new StringBuilder("probe " + Where(uri) + ":");
            try
            {
                IPAddress[] addresses;
                try { addresses = await Dns.GetHostAddressesAsync(uri.Host).ConfigureAwait(false); report.Append(" DNS ok ").Append(addresses.Length).Append(" address(es)"); }
                catch (Exception e) { return report.Append(" DNS failed ").Append(Chain(e, key)).ToString(); }

                string tlsHost = uri.Host;
                bool tlsDone = false;
                foreach (var address in addresses)
                {
                    using (var client = new TcpClient(address.AddressFamily))
                    {
                        var connect = client.ConnectAsync(address, uri.Port);
                        if (await Task.WhenAny(connect, Task.Delay(5000)).ConfigureAwait(false) != connect) { report.Append("; TCP ").Append(address.AddressFamily).Append(" timeout"); continue; }
                        try { await connect.ConfigureAwait(false); }
                        catch (Exception e) { report.Append("; TCP ").Append(address.AddressFamily).Append(" failed ").Append(Chain(e, key)); continue; }
                        report.Append("; TCP ").Append(address.AddressFamily).Append(" ok");
                        if (tlsDone || uri.Scheme != "wss") continue;
                        tlsDone = true;
                        try
                        {
                            using (var ssl = new SslStream(client.GetStream(), false))
                            {
                                await ssl.AuthenticateAsClientAsync(tlsHost).ConfigureAwait(false);
                                report.Append("; TLS ok ").Append(ssl.SslProtocol);
                            }
                        }
                        catch (Exception e) { report.Append("; TLS failed ").Append(Chain(e, key)); }
                    }
                }
                var proxy = WebRequest.GetSystemWebProxy();
                var via = proxy?.GetProxy(new Uri("https://" + uri.Host));
                report.Append("; system proxy ").Append(via == null || via.Host == uri.Host ? "none" : via.Host);
                report.Append("; security protocol ").Append(ServicePointManager.SecurityProtocol);
            }
            catch (Exception e) { report.Append("; probe broke ").Append(Chain(e, key)); }
            return report.ToString();
        }
    }
}

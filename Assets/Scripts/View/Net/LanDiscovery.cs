using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using UnityEngine;

namespace DuelChaos.View
{
    // "Games found" on the local network. The host announces "DUELCHAOS|name|port|seats" once a second by UDP broadcast on port 47777;
    // a joining player listens on the same port. Typing the IP always works too: this is only a convenience.
    // Plain polling in Update (no threads). Every network call is in try/catch: a firewall must never break the game.
    public class LanDiscovery : MonoBehaviour
    {
        public const int Port = 47777;
        private const float RescanSeconds = 5f;

        // The two sentences about finding a game, here so the product-name guard test can read them.
        public const string NoGameFoundText = "No game found yet. Ask the host to press Host on the same <nobr>Wi-Fi</nobr>.";
        // The port is the one the host really listens on (it moves up from the usual one when that is taken), on every address of this device: the list.
        public static string HostIpsText(string ips, int port) =>
            $"Listening on port {port}. Tell your friends one of these addresses:  {ips}"
            + (port == NetSession.DefaultPort ? "" : $"\nPort {NetSession.DefaultPort} was taken: joiners must type {port} in the Port field.");

        public class Game { public string name, ip; public int port, seats; public float seen; }

        public readonly List<Game> Games = new List<Game>();
        public event Action Changed;

        // THE listener of the LAN menu (Jad, 2026-11-10: one at a time). StartListener stops the one that runs before it makes another, StopListener closes the socket and
        // removes the object. The menu stops it when it closes (Back, the lobby, the Online tab, another menu screen), and it closes its socket by itself while the app is paused.
        private static LanDiscovery listening;

        public static LanDiscovery StartListener()
        {
            StopListener();
            var found = new GameObject("LanListener").AddComponent<LanDiscovery>();
            found.wantsListen = true;
            found.Listen();
            return listening = found;
        }

        public static void StopListener()
        {
            if (listening == null) return;
            var old = listening;
            listening = null;
            old.Stop();   // (an EditMode test never runs OnDestroy: the sockets are closed here)
            Ui.Discard(old.gameObject);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => listening = null;

        private bool wantsListen;
        private UdpClient listener;
        private readonly List<UdpClient> senders = new List<UdpClient>();
        private readonly List<IPEndPoint> targets = new List<IPEndPoint>();
        private readonly List<string> senderKeys = new List<string>();   // "local>broadcast" of each sender: a change of the adapters shows as a change of this list
        private Func<string> message;
        private float nextSend, nextRescan;

        // Why the listener could not start (the Details line of the "Games found" hint), null when it runs.
        public string ListenError { get; private set; }

        public void Listen()
        {
            try
            {
                listener = new UdpClient(AddressFamily.InterNetwork);
                // ReuseAddress: several game windows on one PC can listen together.
                listener.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
                listener.Client.Bind(new IPEndPoint(IPAddress.Any, Port));
                ListenError = null;
                AndroidMulticast.Acquire();   // many Wi-Fi chips drop incoming broadcasts unless an app holds this lock
            }
            catch (Exception e)
            {
                Debug.LogWarning("LAN discovery cannot listen: " + e.Message);
                ListenError = e is SocketException socket && socket.SocketErrorCode == SocketError.AddressAlreadyInUse ? $"port {Port} is in use" : e.GetType().Name;
                listener?.Close();
                listener = null;
            }
        }

        // Host: send the text from 'text' every second, out of every network adapter (a network that is not the default route would never see one
        // broadcast on the default adapter). The adapters are read again every few seconds: one that comes up after the host pressed Host joins in.
        public void Announce(Func<string> text)
        {
            message = text;
            Rescan();
        }

        private void Rescan()
        {
            var wanted = BroadcastTargets();
            if (wanted.Select(t => t.key).SequenceEqual(senderKeys)) return;
            CloseSenders();
            foreach (var (key, local, broadcast) in wanted)
            {
                try
                {
                    senders.Add(new UdpClient(new IPEndPoint(local, 0)) { EnableBroadcast = true });
                    targets.Add(new IPEndPoint(broadcast, Port));
                    senderKeys.Add(key);
                }
                catch (Exception e) { Debug.LogWarning("LAN discovery adapter skipped: " + e.Message); }
            }
        }

        // Each IPv4 address of an adapter that is up, with the broadcast address of its subnet. Reading the adapters or a mask can throw (Mono on Android): that
        // adapter is skipped, and a mask that is missing falls back to the limited broadcast 255.255.255.255 sent from that address.
        private static List<(string key, IPAddress local, IPAddress broadcast)> BroadcastTargets()
        {
            var found = new List<(string, IPAddress, IPAddress)>();
            try
            {
                foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (ni.OperationalStatus != OperationalStatus.Up || ni.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                    foreach (var ua in ni.GetIPProperties().UnicastAddresses)
                    {
                        if (ua.Address.AddressFamily != AddressFamily.InterNetwork) continue;
                        var broadcast = BroadcastOf(ua);
                        found.Add(($"{ua.Address}>{broadcast}", ua.Address, broadcast));
                    }
                }
            }
            catch (Exception e) { Debug.LogWarning("LAN discovery cannot read the adapters: " + e.Message); }
            return found;
        }

        public static IPAddress BroadcastOf(IPAddress address, IPAddress mask)
        {
            if (mask == null) return IPAddress.Broadcast;
            var ip = address.GetAddressBytes();
            var m = mask.GetAddressBytes();
            var broadcast = new byte[4];
            for (int i = 0; i < 4; i++) broadcast[i] = (byte)(ip[i] | ~m[i]);
            return new IPAddress(broadcast);
        }

        private static IPAddress BroadcastOf(UnicastIPAddressInformation ua)
        {
            try { return BroadcastOf(ua.Address, ua.IPv4Mask); }
            catch (Exception) { return IPAddress.Broadcast; }
        }

        private void CloseSenders()
        {
            foreach (var sender in senders) sender.Close();
            senders.Clear();
            targets.Clear();
            senderKeys.Clear();
        }

        private void Update()
        {
            if (message != null && Time.unscaledTime >= nextRescan)
            {
                nextRescan = Time.unscaledTime + RescanSeconds;
                Rescan();
            }
            if (message != null && Time.unscaledTime >= nextSend)
            {
                nextSend = Time.unscaledTime + 1f;
                var bytes = Encoding.UTF8.GetBytes(message());
                for (int i = 0; i < senders.Count; i++)
                    try { senders[i].Send(bytes, bytes.Length, targets[i]); } catch { /* adapter went away: skip */ }
            }

            if (listener == null) return;
            bool changed = false;
            try
            {
                while (listener.Available > 0)
                {
                    IPEndPoint from = null;
                    var parts = Encoding.UTF8.GetString(listener.Receive(ref from)).Split('|');
                    if (parts.Length != 4 || parts[0] != "DUELCHAOS") continue;
                    int.TryParse(parts[2], out int port);
                    int.TryParse(parts[3], out int seats);
                    string ip = from.Address.ToString();
                    var game = Games.Find(g => g.ip == ip && g.port == port);
                    if (game == null) { game = new Game { ip = ip, port = port }; Games.Add(game); changed = true; }
                    if (game.name != parts[1] || game.seats != seats) changed = true;
                    game.name = parts[1];
                    game.seats = seats;
                    game.seen = Time.unscaledTime;
                }
            }
            catch (Exception e) { Debug.LogWarning("LAN discovery receive failed: " + e.Message); }

            if (Games.RemoveAll(g => Time.unscaledTime - g.seen > 4f) > 0) changed = true;   // the host stopped announcing
            if (changed) Changed?.Invoke();
        }

        // Closes every socket of this object. Safe to call twice.
        public void Stop()
        {
            wantsListen = false;
            CloseListener();
            CloseSenders();
        }

        private void CloseListener()
        {
            if (listener == null) return;
            listener.Close();
            listener = null;
            AndroidMulticast.Release();
        }

        private void OnDestroy() => Stop();

        // A paused app (a phone in the background) holds no listening socket; it listens again when it is back.
        private void OnApplicationPause(bool paused)
        {
            if (paused) CloseListener();
            else if (wantsListen && listener == null) Listen();
        }

        // One IPv4 address of one adapter, with what RankIps needs to judge it (a plain value, so a test can list any adapters).
        public readonly struct AdapterAddress
        {
            public readonly string Name, Description;
            public readonly NetworkInterfaceType Type;
            public readonly IPAddress Ip;
            public readonly bool HasGateway;
            public AdapterAddress(string name, string description, NetworkInterfaceType type, IPAddress ip, bool hasGateway)
            { Name = name; Description = description; Type = type; Ip = ip; HasGateway = hasGateway; }
        }

        // Words in an adapter's name that say it is virtual or a tunnel: no friend on the Wi-Fi can reach a game through it.
        private static readonly string[] VirtualWords =
            { "vethernet", "hyper-v", "wsl", "virtualbox", "vmware", "docker", "tap-", "wireguard", "zerotier", "tailscale", "hamachi", "radmin", "vpn", "npcap", "bluetooth", "virtual", "tunnel" };

        private static bool IsVirtual(AdapterAddress a) =>
            a.Type == NetworkInterfaceType.Tunnel || a.Type == NetworkInterfaceType.Ppp
            || VirtualWords.Any(word => (a.Name ?? "").IndexOf(word, StringComparison.OrdinalIgnoreCase) >= 0 || (a.Description ?? "").IndexOf(word, StringComparison.OrdinalIgnoreCase) >= 0);

        private static bool IsUsable(IPAddress ip)
        {
            if (ip.AddressFamily != AddressFamily.InterNetwork || IPAddress.IsLoopback(ip)) return false;
            var b = ip.GetAddressBytes();
            return !(b[0] == 169 && b[1] == 254);   // a self-assigned address: the adapter has no network
        }

        // The addresses a friend on the same Wi-Fi can use, best first: Wi-Fi and Ethernet that have a gateway (a real router), then the other real adapters. Loopback,
        // self-assigned, virtual-machine, VPN and tunnel adapters are left out. If that leaves nothing (an adapter list that does not say what it is) every usable
        // address is returned, so the host always reads out something.
        public static List<string> RankIps(IEnumerable<AdapterAddress> adapters)
        {
            var usable = adapters.Where(a => IsUsable(a.Ip)).ToList();
            var real = usable.Where(a => !IsVirtual(a)).ToList();
            if (real.Count == 0) real = usable;
            bool Lan(AdapterAddress a) => a.HasGateway && (a.Type == NetworkInterfaceType.Wireless80211 || a.Type == NetworkInterfaceType.Ethernet || a.Type == NetworkInterfaceType.GigabitEthernet);
            return real.Where(Lan).Concat(real.Where(a => !Lan(a))).Select(a => a.Ip.ToString()).Distinct().ToList();
        }

        // This PC's IPv4 addresses for the host to read out (RankIps over the real adapters).
        public static List<string> LocalIps()
        {
            var all = new List<AdapterAddress>();
            try
            {
                foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (ni.OperationalStatus != OperationalStatus.Up) continue;
                    var properties = ni.GetIPProperties();
                    bool gateway = false;
                    try { gateway = properties.GatewayAddresses.Any(g => g.Address != null && !g.Address.Equals(IPAddress.Any) && !g.Address.Equals(IPAddress.IPv6Any)); }
                    catch (Exception) { /* not supported on every platform: no gateway known */ }
                    foreach (var ua in properties.UnicastAddresses)
                        all.Add(new AdapterAddress(ni.Name, ni.Description, ni.NetworkInterfaceType, ua.Address, gateway));
                }
            }
            catch (Exception e) { Debug.LogWarning("Cannot read the network adapters: " + e.Message); }
            return RankIps(all);
        }
    }

    // Many Android Wi-Fi chips drop incoming broadcast packets to save power unless an app holds a WifiManager.MulticastLock; without it "Games found" stays empty on a
    // phone. Held only while the LAN tab listens. Not verified on a device yet (Docs/project-status.md, known issues).
    internal static class AndroidMulticast
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        private static AndroidJavaObject held;

        public static void Acquire()
        {
            if (held != null) return;
            try
            {
                using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                using (var context = activity.Call<AndroidJavaObject>("getApplicationContext"))
                using (var wifi = context.Call<AndroidJavaObject>("getSystemService", "wifi"))
                {
                    held = wifi.Call<AndroidJavaObject>("createMulticastLock", "duelchaos");
                    held.Call("setReferenceCounted", false);
                    held.Call("acquire");
                }
            }
            catch (Exception e) { Debug.LogWarning("Multicast lock failed: " + e.Message); held = null; }
        }

        public static void Release()
        {
            if (held == null) return;
            try { held.Call("release"); } catch (Exception) { }
            held.Dispose();
            held = null;
        }
#else
        public static void Acquire() { }
        public static void Release() { }
#endif
    }
}

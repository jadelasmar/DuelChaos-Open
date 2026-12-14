using System.Net;
using System.Net.NetworkInformation;
using NUnit.Framework;

namespace DuelChaos.View.Tests
{
    // The host screen lists the address of the home Wi-Fi first and none of the loopback, VPN or virtual-machine adapters (Jad, 2026-11-16).
    public class LocalIpRankTests
    {
        private static LanDiscovery.AdapterAddress A(string name, string description, NetworkInterfaceType type, string ip, bool gateway) =>
            new LanDiscovery.AdapterAddress(name, description, type, IPAddress.Parse(ip), gateway);

        private static readonly LanDiscovery.AdapterAddress WiFi = A("Wi-Fi", "Intel(R) Wi-Fi 6 AX201 160MHz", NetworkInterfaceType.Wireless80211, "192.168.1.20", true);
        private static readonly LanDiscovery.AdapterAddress Ethernet = A("Ethernet", "Realtek PCIe GbE Family Controller", NetworkInterfaceType.Ethernet, "192.168.1.21", true);

        [Test]
        public void OnlyTheWiFiAddressIsListedOfAWindowsPcWithVirtualAdapters()
        {
            var ips = LanDiscovery.RankIps(new[]
            {
                A("vEthernet (WSL)", "Hyper-V Virtual Ethernet Adapter", NetworkInterfaceType.Ethernet, "172.27.0.1", false),
                A("ZeroTier One [abc]", "ZeroTier Virtual Port", NetworkInterfaceType.Ethernet, "10.147.17.5", false),
                A("VirtualBox Host-Only Network", "VirtualBox Host-Only Ethernet Adapter", NetworkInterfaceType.Ethernet, "192.168.56.1", false),
                A("Loopback", "Software Loopback Interface 1", NetworkInterfaceType.Loopback, "127.0.0.1", false),
                A("Ethernet 3", "Realtek PCIe GbE", NetworkInterfaceType.Ethernet, "169.254.10.4", false),
                WiFi,
            });
            CollectionAssert.AreEqual(new[] { "192.168.1.20" }, ips);
        }

        [Test]
        public void AnAdapterWithAGatewayComesBeforeOneWithout()
        {
            var noGateway = A("Ethernet 2", "USB GbE", NetworkInterfaceType.Ethernet, "192.168.50.2", false);
            CollectionAssert.AreEqual(new[] { "192.168.1.21", "192.168.1.20", "192.168.50.2" }, LanDiscovery.RankIps(new[] { noGateway, Ethernet, WiFi }));
        }

        [Test]
        public void ATenDotNetworkIsANormalLanAndNotRankedAsAVirtualOne()
        {
            var office = A("Ethernet", "Intel I219-V", NetworkInterfaceType.Ethernet, "10.0.4.12", true);
            CollectionAssert.AreEqual(new[] { "10.0.4.12" }, LanDiscovery.RankIps(new[] { office }));
        }

        [Test]
        public void WhenTheFilterLeavesNothingEveryUsableAddressIsReturnedExceptLoopbackAndSelfAssigned()
        {
            var android = new[]
            {
                A("wlan0", "wlan0", NetworkInterfaceType.Unknown, "192.168.0.7", false),
                A("lo", "lo", NetworkInterfaceType.Loopback, "127.0.0.1", false),
                A("dummy0", "dummy0", NetworkInterfaceType.Tunnel, "169.254.3.3", false),
            };
            CollectionAssert.AreEqual(new[] { "192.168.0.7" }, LanDiscovery.RankIps(android));

            var onlyVirtual = new[] { A("tun0", "VPN tunnel", NetworkInterfaceType.Tunnel, "10.8.0.2", false) };
            CollectionAssert.AreEqual(new[] { "10.8.0.2" }, LanDiscovery.RankIps(onlyVirtual), "better a VPN address than none");
        }

        [Test]
        public void NothingIsListedForNoAdaptersAndTheSameAddressTwiceIsListedOnce()
        {
            Assert.IsEmpty(LanDiscovery.RankIps(new LanDiscovery.AdapterAddress[0]));
            CollectionAssert.AreEqual(new[] { "192.168.1.20" }, LanDiscovery.RankIps(new[] { WiFi, WiFi }));
        }

        [Test]
        public void TheBroadcastAddressComesFromTheMaskAndFallsBackToTheLimitedBroadcast()
        {
            Assert.AreEqual(IPAddress.Parse("192.168.1.255"), LanDiscovery.BroadcastOf(IPAddress.Parse("192.168.1.20"), IPAddress.Parse("255.255.255.0")));
            Assert.AreEqual(IPAddress.Parse("10.0.255.255"), LanDiscovery.BroadcastOf(IPAddress.Parse("10.0.4.12"), IPAddress.Parse("255.255.0.0")));
            Assert.AreEqual(IPAddress.Broadcast, LanDiscovery.BroadcastOf(IPAddress.Parse("192.168.1.20"), null), "a phone that gives no mask");
        }
    }
}

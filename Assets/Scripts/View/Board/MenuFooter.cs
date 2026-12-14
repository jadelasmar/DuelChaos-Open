using System;
using System.Collections.Generic;

namespace DuelChaos.View
{
    // The status line at the foot of the main menu, made from what is known on this device: no network request, and never the friends key itself, only whether
    // one is saved. The relay address is its host name only (no scheme, no path, no credentials).
    public static class MenuFooter
    {
        public const string Separator = "   ·   ";

        public static string Text(int decks, bool keySaved, string relayUrl, string version, bool dev)
        {
            var parts = new List<string>
            {
                decks == 1 ? "1 deck" : decks + " decks",
                keySaved ? "Friends key saved" : "Friends key not set",
            };
            string host = HostOf(relayUrl);
            if (host != "") parts.Add("Relay " + host);
            parts.Add("v" + version);
            if (dev) parts.Add("Dev");
            return string.Join(Separator, parts);
        }

        public static string HostOf(string url)
        {
            if (string.IsNullOrWhiteSpace(url)) return "";
            return Uri.TryCreate(url.Trim(), UriKind.Absolute, out var uri) && !string.IsNullOrEmpty(uri.Host) ? uri.Host : "";
        }
    }
}

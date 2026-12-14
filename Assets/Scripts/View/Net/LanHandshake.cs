namespace DuelChaos.View
{
    // The LAN join message and its checks. The first line of a client is "hello2|<version>|<build identity>|<catalogue fingerprint>|<device id>|<name>".
    //   Version 1 was the path handshake ("hello|<device id>|<name>", deck files by path). The new first line has another type on purpose: a host of the old
    //   build does not know it and closes the connection at once (a new client then says so, OldHostMessage), and a new host that gets the old "hello" answers
    //   with "deny|" + OldClientRefusal, which an old client shows as it is. Neither side takes the other in by mistake, and neither hangs.
    public static class LanHandshake
    {
        public const int Version = 3;   // 2 = the hello without a build identity
        public const string HelloType = "hello2";
        public const string OldClientRefusal = "This host runs a newer version of the game; update the game.";
        public const string OldHostMessage = "The host did not answer. It may be another version; update the game.";

        public const string OtherBuildRefusal = "Different version of the game; update the game.";
        private const string OtherCardSetRefusal = "Different card set; update the game.";

        // A refusal that means "the two games are not the same build" (the Details line of a failed join says "wrong version").
        public static bool IsVersionRefusal(string message) =>
            message == OldClientRefusal || message == OtherBuildRefusal || message == OtherCardSetRefusal || (message != null && message.StartsWith("Different version of the game"));

        public static string Hello(string device, string name, string fingerprint, string build) => $"{Version}|{build}|{fingerprint}|{device}|{name}";

        // The name is last, so it may hold a bar. A hello of another version may have other fields (version 2 had no build): it parses as far as the version, the
        // other outputs stay null, and Check refuses it as an old version instead of calling it damaged.
        public static bool TryParse(string body, out int version, out string build, out string fingerprint, out string device, out string name)
        {
            version = 0;
            build = fingerprint = device = name = null;
            if (body == null) return false;
            int a = body.IndexOf('|');
            if (!int.TryParse(a < 0 ? body : body.Substring(0, a), System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out version)) return false;
            if (version != Version) return true;
            int b = a < 0 ? -1 : body.IndexOf('|', a + 1), c = b < 0 ? -1 : body.IndexOf('|', b + 1), d = c < 0 ? -1 : body.IndexOf('|', c + 1);
            if (d < 0) return false;
            build = body.Substring(a + 1, b - a - 1);
            fingerprint = body.Substring(b + 1, c - b - 1);
            device = body.Substring(c + 1, d - c - 1);
            name = body.Substring(d + 1);
            return true;
        }

        // "" = the client may join. The version comes first (the other fields may not exist), then the build (other logic desyncs whatever the cards are), then
        // the card set.
        public static string Check(int version, string fingerprint, string ownFingerprint, string build = "", string ownBuild = "")
        {
            if (version != Version) return $"Different version of the game (yours {version}, the host's {Version}); update the game.";
            if (build != ownBuild) return OtherBuildRefusal;
            if (fingerprint != ownFingerprint) return OtherCardSetRefusal;
            return "";
        }
    }
}

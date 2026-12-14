namespace DuelChaos.View
{
    // The player-facing name and version of the game. The code names (namespaces, assemblies, repo, relay, package id) stay DuelChaos.
    // BuildMenu copies Name and Version into the player settings of every build, so a build and the menus always agree.
    public static class GameInfo
    {
        public const string Name = "DuelChaos";
        public const string TitleText = "DUELCHAOS";
        public const string Version = "1.0";
        // Raised for every build friends get: Android refuses to install over a build with an equal or higher code, and the updater compares it with the server's
        // latest.json. BuildMenu copies it into the bundle version code; publish-build.mjs reads it from here.
        public const int Build = 6;
    }
}

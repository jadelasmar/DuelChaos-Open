using System;
using UnityEngine;

namespace DuelChaos.View
{
    // Why an online game could not start or ended. A later lobby shows RelayText.For(reason).
    public enum RelayFailure
    {
        None,
        NotConfigured,      // no relay address or no friends key is set
        RelayUnavailable,   // the relay cannot be reached, answered with an error, or went away
        WrongKey,
        RoomNotFound,
        RoomFull,
        HostLeft,
        RoomClosed,         // the room expired or the host closed it
        Removed,            // the host removed this player for sending too much (an old relay reports it as RoomClosed)
        TooManyTries,
    }

    public static class RelayText
    {
        // What the player can do about it: one plain sentence, shown after the reason.
        public static string Help(RelayFailure failure)
        {
            switch (failure)
            {
                case RelayFailure.NotConfigured: return "Open Online settings and enter the relay address and the friends key.";
                case RelayFailure.RelayUnavailable: return "Check your internet connection, then try again in a minute.";
                case RelayFailure.WrongKey: return "Open Online settings and enter the key your friend gave you.";
                case RelayFailure.RoomNotFound: return "Check the code with your friend. The host has to open the room first.";
                case RelayFailure.RoomFull: return "Ask the host to open a new room, or wait for a chair.";
                case RelayFailure.HostLeft: return "Ask your friend to host again and join with the new code.";
                case RelayFailure.RoomClosed: return "Ask your friend to host again and join with the new code.";
                case RelayFailure.Removed: return "Join again with the same code.";
                case RelayFailure.TooManyTries: return "Wait a minute, then try again.";
                default: return "";
            }
        }

        // The reason and what to do, for the lobby's status line.
        public static string Explain(RelayFailure failure) => failure == RelayFailure.None ? "" : For(failure) + " " + Help(failure);

        public static string For(RelayFailure failure)
        {
            switch (failure)
            {
                case RelayFailure.None: return "";
                case RelayFailure.NotConfigured: return "Online play needs the relay address and the friends key (Settings).";
                case RelayFailure.RelayUnavailable: return "The online relay is not available right now. Try again later.";
                case RelayFailure.WrongKey: return "The friends key is wrong.";
                case RelayFailure.RoomNotFound: return "No room has that code.";
                case RelayFailure.RoomFull: return "That room is full.";
                case RelayFailure.HostLeft: return "The host left the game.";
                case RelayFailure.RoomClosed: return "The room was closed.";
                case RelayFailure.Removed: return "The host removed you from the room for sending too much data.";
                case RelayFailure.TooManyTries: return "Too many tries. Wait a minute and try again.";
                default: return "Online play failed.";
            }
        }
    }

    // The relay address and the friends key (the relay's shared secret) of one player. Not here, in the build or in the repo: the player types them once.
    public readonly struct RelayConfig
    {
        public readonly string Url, Key;
        public RelayConfig(string url, string key) { Url = RelaySettings.CleanUrl(url); Key = (key ?? "").Trim(); }
        public bool Complete => Url != "" && Key != "";

        // Never prints the key: a config can end up in a log line by accident.
        public override string ToString() => $"RelayConfig({(Url == "" ? "no address" : Url)}, key {(Key == "" ? "not set" : "set")})";
    }

    // The relay address and the friends key, as this player typed them (PlayerPrefs). Nothing is built in: each group runs its own relay.
    public static class RelaySettings
    {
        private const string KeyPref = "DuelChaos.RelayKey", UrlPref = "DuelChaos.RelayUrl";
        public const string DefaultUrl = "";

        public static string Key
        {
            get => PlayerPrefs.GetString(KeyPref, "");
            set { PlayerPrefs.SetString(KeyPref, (value ?? "").Trim()); PlayerPrefs.Save(); }
        }

        public static string Url
        {
            get => PlayerPrefs.GetString(UrlPref, DefaultUrl);
            set { PlayerPrefs.SetString(UrlPref, CleanUrl(value)); PlayerPrefs.Save(); }
        }

        public static RelayConfig Current => new RelayConfig(Url, Key);

        // "https://relay.example.org/" and "relay.example.org" both become "https://relay.example.org".
        internal static string CleanUrl(string url)
        {
            url = (url ?? "").Trim().TrimEnd('/');
            if (url == "") return "";
            return url.IndexOf("://", StringComparison.Ordinal) < 0 ? "https://" + url : url;
        }
    }
}

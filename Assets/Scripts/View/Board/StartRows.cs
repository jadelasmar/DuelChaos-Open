using System.Collections.Generic;
using UnityEngine;

namespace DuelChaos.View
{
    // One entry of the main menu.
    public sealed class StartRow
    {
        public readonly string Id, Title, Tag, Description;
        public readonly bool Small;         // a dev entry: a slim plate under the DEV label, no description
        public readonly MenuIcon Icon;
        public readonly DuelMode? Mode;     // the duel it starts (the dev entries), null for an entry that opens something else

        public StartRow(string id, string title, string description, string tag, MenuIcon icon, DuelMode? mode = null, bool small = false)
        {
            Id = id; Title = title; Description = description; Tag = tag; Icon = icon; Mode = mode; Small = small;
        }
    }

    // What an entry does.
    public enum StartRoute { Play, Decks, Replays, Settings, Quit, Duel }

    // The entries of the main menu, in order. The Card Lab is in every build (`dev` only marks a development build). There is no local duel: a game is
    // LAN or online, or the one-person Card Lab.
    public static class StartRows
    {
        public const string Play = "play", Decks = "decks", Replays = "replays", Settings = "settings", Quit = "quit", Lab = "lab", TagLab = "taglab";

        public static bool CanQuit => Application.platform == RuntimePlatform.WindowsPlayer || Application.platform == RuntimePlatform.WindowsEditor || Application.platform == RuntimePlatform.Android;

        public static StartRoute RouteOf(StartRow row)
        {
            switch (row.Id)
            {
                case Play: return StartRoute.Play;
                case Decks: return StartRoute.Decks;
                case Replays: return StartRoute.Replays;
                case Quit: return StartRoute.Quit;
                case Settings: return StartRoute.Settings;
            }
            return StartRoute.Duel;
        }

        // The two Card Lab entries come after the main ones.
        public static IReadOnlyList<StartRow> For(bool dev, bool canQuit)
        {
            var rows = new List<StartRow>
            {
                new StartRow(Play, "PLAY", "LAN or online with friends", "1v1 · 2v2", MenuIcon.Lan),
                new StartRow(Decks, "DECK BUILDER", "Build, copy and share your decks", null, MenuIcon.Decks),
                new StartRow(Replays, "REPLAYS", "Watch your finished duels again", null, MenuIcon.Replay),
                new StartRow(Settings, "SETTINGS", "Sound, animation speed and other options", null, MenuIcon.Settings),
            };
            if (canQuit) rows.Add(new StartRow(Quit, "QUIT", "Close the game", null, MenuIcon.Quit));
            rows.Add(new StartRow(Lab, "CARD LAB 1V1", null, null, MenuIcon.Lab, DuelMode.Test, small: true));
            rows.Add(new StartRow(TagLab, "CARD LAB 2V2", null, null, MenuIcon.Lab, DuelMode.TagTest, small: true));
            return rows;
        }
    }
}

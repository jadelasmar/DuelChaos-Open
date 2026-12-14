using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DuelChaos.Engine;
using UnityEngine;

namespace DuelChaos.View
{
    // One file of the replay folder: the log it holds (null when the file cannot be read: Problem says why) and its path.
    public sealed class ReplayEntry
    {
        public string Path = "", Problem = "";
        public ReplayLog Log;
    }

    // The saved replays of this device: a folder of small text files (ReplayLog), newest first, the newest Keep of them. A duel is saved when it ends, on every
    // machine that played it. Nothing here runs per frame; the folder is read when the Replays screen opens.
    public static class ReplayStore
    {
        public const int Keep = 30;
        public const string Extension = ".replay";

        public static string FolderOverride;   // tests keep their files out of the real folder
        public static string Folder => FolderOverride ?? Path.Combine(Application.persistentDataPath, "Replays");

        // Writes the log as a new file and removes the oldest beyond Keep. Returns the path, or "" when the file could not be written (a full disk is not worth
        // an error on the end screen).
        public static string Save(ReplayLog log)
        {
            try
            {
                Directory.CreateDirectory(Folder);
                string stamp = DateTime.TryParse(log.RecordedAt, null, System.Globalization.DateTimeStyles.RoundtripKind, out var at) ? at.ToLocalTime().ToString("yyyyMMdd-HHmmss") : DateTime.Now.ToString("yyyyMMdd-HHmmss");
                string path = Path.Combine(Folder, stamp + Extension);
                for (int n = 2; File.Exists(path); n++) path = Path.Combine(Folder, $"{stamp}-{n}{Extension}");
                File.WriteAllText(path, log.ToText());
                Prune();
                return path;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                return "";
            }
        }

        private static void Prune()
        {
            foreach (var old in Files().Skip(Keep))
            {
                try { File.Delete(old); }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { }
            }
        }

        // The paths, newest first (the file name starts with the date and time).
        private static IEnumerable<string> Files() =>
            Directory.Exists(Folder) ? Directory.GetFiles(Folder, "*" + Extension).OrderByDescending(p => System.IO.Path.GetFileName(p), StringComparer.Ordinal) : Enumerable.Empty<string>();

        public static List<ReplayEntry> List()
        {
            var entries = new List<ReplayEntry>();
            foreach (var path in Files()) entries.Add(Read(path));
            return entries;
        }

        public static ReplayEntry Read(string path)
        {
            var entry = new ReplayEntry { Path = path };
            try { entry.Log = ReplayLog.Parse(File.ReadAllText(path), out entry.Problem); }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { entry.Problem = "the file cannot be read"; }
            return entry;
        }

        public static bool Delete(string path)
        {
            try { File.Delete(path); return true; }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { return false; }
        }

        // The decks of a replay as the duel screen takes them (the names of the players travel as the player's name).
        public static DuelSetup SetupOf(ReplayLog log) =>
            new DuelSetup(log.Seats.Select(seat => new SeatDeck { Name = seat.Name, Player = seat.Name, Main = new List<string>(seat.Main), Extra = new List<string>(seat.Extra) }));

        // "" when this build can play the replay, otherwise why not. A replay is only valid on the build and the card set that recorded it.
        public static string WhyNot(ReplayLog log)
        {
            if (log == null) return "The file is not a replay.";
            if (log.Build != BuildIdentity.Current) return "Recorded with another version of the game.";
            if (log.Catalog != CatalogFingerprint.Current) return "Recorded with another card set.";
            return "";
        }
    }
}

using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using DuelChaos.Engine;
using UnityEngine;

namespace DuelChaos.View
{
    // The player's decks: one JSON file per deck in one folder, so a damaged file costs one deck, never all of them.
    // A file that cannot be read is renamed to <name>.bad (kept for repair) and listed in Report; nothing is ever dropped silently.
    public class DeckStore
    {
        public const int Version = 1, MaxDecks = 50, MaxNameLength = 40, MaxFileBytes = 256 * 1024;

        private static readonly Regex SafeId = new Regex("^[a-z0-9_-]{1,64}$");

        private readonly string folder;
        private readonly List<string> report = new List<string>();

        public DeckStore(string folder) { this.folder = folder; }


        internal static string FolderOverride;   // a test points the game at a temp folder (TempDecks)
        public static string DefaultFolder => FolderOverride ?? LocalFolder;

        public string Folder => folder;

        public static string LocalFolder => Path.Combine(Application.persistentDataPath, "Decks");

        public static string NewId() => Guid.NewGuid().ToString("N");

        // What the last LoadAll could not load, one line each. Show it to the player.
        public IReadOnlyList<string> Report => report;

        public List<SavedDeck> LoadAll()
        {
            report.Clear();
            var decks = new List<SavedDeck>();
            if (!Directory.Exists(folder)) return decks;
            string[] files = Directory.GetFiles(folder, "*.json");
            Array.Sort(files, StringComparer.Ordinal);
            foreach (string path in files)
            {
                string id = Path.GetFileNameWithoutExtension(path);
                var deck = Read(path, id);
                if (deck != null) decks.Add(deck);
            }
            return decks;
        }

        // How many deck files there are: no file is opened (the main menu's footer asks at every launch).
        public int FileCount => Directory.Exists(folder) ? Directory.GetFiles(folder, "*.json").Length : 0;

        // Empty string = saved; otherwise the reason it was not. The deck may break the deck rules (a draft); only its shape is checked.
        public string Save(SavedDeck deck)
        {
            if (deck == null || !SafeId.IsMatch(deck.id ?? "")) return "The deck has no valid id.";
            string name = (deck.name ?? "").Trim();
            if (name.Length == 0) return "Give the deck a name.";
            if (name.Length > MaxNameLength) return $"The name is too long (maximum {MaxNameLength} letters).";
            int cards = (deck.main?.Count ?? 0) + (deck.extra?.Count ?? 0);
            if (cards > DeckValidator.MaxEntries) return $"A deck cannot hold {cards} cards.";

            try
            {
                string path = PathOf(deck.id);
                if (!File.Exists(path) && Directory.Exists(folder) && Directory.GetFiles(folder, "*.json").Length >= MaxDecks)
                    return $"You can keep {MaxDecks} decks. Delete one first.";

                Directory.CreateDirectory(folder);
                var copy = new SavedDeck { version = Version, id = deck.id, name = name, main = deck.main ?? new List<string>(), extra = deck.extra ?? new List<string>() };
                string temp = path + ".tmp";
                File.WriteAllText(temp, JsonUtility.ToJson(copy));   // written beside the target, then swapped in: a crash leaves the old deck whole
                if (File.Exists(path)) File.Replace(temp, path, null); else File.Move(temp, path);
                deck.name = name;
                return "";
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                return "The deck could not be saved: " + e.Message;
            }
        }

        public bool Delete(string id)
        {
            if (!SafeId.IsMatch(id ?? "")) return false;
            string path = PathOf(id);
            if (!File.Exists(path)) return false;
            try { File.Delete(path); return true; }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { return false; }
        }

        private string PathOf(string id) => Path.Combine(folder, id + ".json");

        private SavedDeck Read(string path, string id)
        {
            try
            {
                if (new FileInfo(path).Length > MaxFileBytes) return Quarantine(path, "is too large");
                string json = File.ReadAllText(path);
                if (string.IsNullOrWhiteSpace(json)) return Quarantine(path, "is empty");
                var deck = JsonUtility.FromJson<SavedDeck>(json);
                if (deck == null) return Quarantine(path, "is not a deck");
                if (deck.version > Version) { report.Add($"{id}.json was saved by a newer version of the game and was left alone."); return null; }
                if ((deck.main?.Count ?? 0) + (deck.extra?.Count ?? 0) > DeckValidator.MaxEntries) return Quarantine(path, "has too many cards");
                deck.id = id;   // the file name is the id: a file cannot claim another deck's name or a path
                deck.main = deck.main ?? new List<string>();
                deck.extra = deck.extra ?? new List<string>();
                if (string.IsNullOrWhiteSpace(deck.name)) deck.name = "Deck";
                return deck;
            }
            catch (Exception e) when (e is ArgumentException || e is IOException || e is UnauthorizedAccessException)
            {
                return Quarantine(path, "could not be read");
            }
        }

        // Never overwrites an earlier .bad file.
        private SavedDeck Quarantine(string path, string why)
        {
            string target = path + ".bad";
            for (int n = 2; File.Exists(target); n++) target = path + $".{n}.bad";
            try
            {
                File.Move(path, target);
                report.Add($"{Path.GetFileName(path)} {why}. It was kept as {Path.GetFileName(target)}.");
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                report.Add($"{Path.GetFileName(path)} {why} and could not be moved aside: {e.Message}");
            }
            return null;
        }
    }
}

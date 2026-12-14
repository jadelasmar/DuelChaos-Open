using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace DuelChaos.View
{
    // The starter decks that ship with the game: Resources/StarterDecks/*.json (SavedDeck), in file-name order. Every launch copies a starter
    // deck into the player's deck folder when no deck with its id is there, so they reach players with an existing folder too (Jad).
    public static class BuiltInDecks
    {
        public const string ResourceFolder = "StarterDecks";

        public static List<SavedDeck> All() =>
            Resources.LoadAll<TextAsset>(ResourceFolder).OrderBy(asset => asset.name, System.StringComparer.Ordinal)
                     .Select(asset => JsonUtility.FromJson<SavedDeck>(asset.text)).ToList();

        // Checked by file name only (a deck's file is its id), so the launch opens no deck file. A deleted starter deck comes back.
        public static void InstallMissing(string folder)
        {
            var store = new DeckStore(folder);
            foreach (var deck in All())
            {
                if (File.Exists(Path.Combine(folder, deck.id + ".json"))) continue;
                string problem = store.Save(deck);
                if (problem != "") Debug.LogWarning($"Starter deck {deck.name}: {problem}");
            }
        }
    }
}

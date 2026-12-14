using System.Collections.Generic;
using System.Linq;
using DuelChaos.Engine;
using UnityEngine;

namespace DuelChaos.View
{
    // Whether the game stops to ask "do you want to respond?" (Jad, 2026-10-22). A response window (after the draw, in a chain, after an attack...) only
    // opens when a player has a card that can be used, and it waits for the answer, with no timer. A player who does not want to be asked can turn it
    // off for one card (the window then leaves that card out) or for all cards: when no card of the window is left to ask about, the screen answers
    // "pass" by itself and the question is never shown. Kept on this PC (PlayerPrefs), by card name; hot-seat players share it.
    public static class ResponseSettings
    {
        private const string AskKey = "DuelChaos.AskToRespond", AskDefaultKey = "DuelChaos.AskDefault", MutedKey = "DuelChaos.MutedCards", ReduceFxKey = "DuelChaos.ReduceFx";
        private static bool loaded, ask = true, askDefault = true, persist = true, reduceFx;
        private static readonly HashSet<string> muted = new HashSet<string>();

        // true = ask whenever a card can respond (the default); false = never ask, whatever the card.
        public static bool AskAlways
        {
            get { Load(); return ask; }
            set { Load(); ask = value; Save(); }
        }

        // What a new duel starts with (Settings > Gameplay > Ask before responding): on unless the player turned it off there. The switch inside a duel only
        // changes that duel.
        public static bool AskDefault
        {
            get { Load(); return askDefault; }
            set { Load(); askDefault = value; ask = value; Save(); }
        }

        // "Reduce shake and flashes" (next to the Animation speed): no screen shake, soft flashes and half the particles. Not reset by a new duel.
        public static bool ReduceFx
        {
            get { Load(); return reduceFx; }
            set { Load(); reduceFx = value; Save(); }
        }

        public static int MutedCount { get { Load(); return muted.Count; } }
        public static bool IsMuted(string cardName) { Load(); return muted.Contains(cardName); }

        public static void Mute(IEnumerable<string> cardNames)
        {
            Load();
            foreach (var name in cardNames) muted.Add(name);
            Save();
        }

        public static void Unmute(string cardName)
        {
            Load();
            muted.Remove(cardName);
            Save();
        }

        public static void ClearMuted()
        {
            Load();
            muted.Clear();
            Save();
        }

        // Should the screen answer this window by itself? True when asking is off, or every card the window offers is muted.
        public static bool Skips(Prompt prompt) =>
            prompt != null && prompt.IsResponse && (!AskAlways || (prompt.Cards.Count > 0 && prompt.Cards.All(card => IsMuted(card.Name))));

        // Every new duel starts with asking ON and no card muted (Jad, 2026-10-22): a player who turned it off in an earlier game is asked again.
        // They can turn it off again for all cards or for single cards during the duel. The one exception is the saved default of the Settings screen
        // (AskDefault), which is ON until the player turns it off there.
        public static void StartNewDuel()
        {
            if (!persist) return;   // (a test that set its own settings keeps them)
            Load();
            ask = askDefault;
            muted.Clear();
            Save();
        }

        // The tests start from "ask about everything" and never touch the saved settings.
        public static void ResetForTests()
        {
            persist = false;
            loaded = true;
            ask = askDefault = true;
            muted.Clear();
            reduceFx = false;
        }

        private static void Load()
        {
            if (loaded) return;
            loaded = true;
            ask = PlayerPrefs.GetInt(AskKey, 1) == 1;
            askDefault = PlayerPrefs.GetInt(AskDefaultKey, 1) == 1;
            reduceFx = PlayerPrefs.GetInt(ReduceFxKey, 0) == 1;
            foreach (var name in PlayerPrefs.GetString(MutedKey, "").Split('|'))
                if (name.Length > 0) muted.Add(name);
        }

        private static void Save()
        {
            if (!persist) return;
            PlayerPrefs.SetInt(AskKey, ask ? 1 : 0);
            PlayerPrefs.SetInt(AskDefaultKey, askDefault ? 1 : 0);
            PlayerPrefs.SetInt(ReduceFxKey, reduceFx ? 1 : 0);
            PlayerPrefs.SetString(MutedKey, string.Join("|", muted));
        }
    }
}

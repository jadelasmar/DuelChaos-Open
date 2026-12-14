using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;
using DuelChaos.Engine;

namespace DuelChaos.View
{
    // A short fingerprint of the in-game card set. Two machines whose cards.json differ would build different duels from the same deck lists, so the LAN
    // host refuses a player whose fingerprint differs (LanHandshake). It covers everything a duel uses (code, name, text, stats, effect settings) and nothing
    // else (pictures, match confidence). The text it hashes is fixed: one card per line in the order of the codes, fields in a fixed order, "\n" for every
    // kind of line ending, no culture-dependent formatting. A script outside Unity computes the same value (see CatalogFingerprintTests).
    public static class CatalogFingerprint
    {
        private const char Field = '\u001f', Effect = '\u001e';
        private static string current;

        // The fingerprint of this build's in-game cards.
        public static string Current => current ?? (current = Of(DeckCatalog.Pool));

        public static string Of(IEnumerable<CardData> cards)
        {
            var text = new StringBuilder();
            foreach (var card in cards.OrderBy(c => c.image_code, StringComparer.Ordinal))
            {
                var s = card.stats ?? new CardStats();
                string effects = card.effects == null ? "" : string.Join(Effect.ToString(), card.effects.Select(e => JsonUtility.ToJson(e)));
                text.Append(string.Join(Field.ToString(), card.image_code, card.name, card.description, s.category, s.card_type, s.attribute, s.level, s.atk, s.def, s.monster_kind, s.monster_type, effects).Replace("\r\n", "\n").Replace('\r', '\n'));
                text.Append('\n');
            }
            if (text.Length > 0) text.Length--;   // (lines are joined by "\n", none after the last)
            using (var sha = SHA256.Create())
            {
                var hash = sha.ComputeHash(Encoding.UTF8.GetBytes(text.ToString()));
                var hex = new StringBuilder();
                for (int i = 0; i < 8; i++) hex.Append(hash[i].ToString("x2"));
                return hex.ToString();
            }
        }
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace DuelChaos.Engine
{
    public sealed class ParsedDeck
    {
        public readonly List<string> Main = new List<string>(), Extra = new List<string>(), Other = new List<string>();
    }

    // The deck list text format of Docs/decks/*.txt: "count Name | code | type" per card, "## header" lines switch the section
    // ("Extra Deck" = Fusion deck, "Not in the current deck" = Card Lab only), every other line is a note.
    public static class DeckText
    {
        public const int MaxChars = 64 * 1024, MaxLines = 200;

        // A deck file shipped with the game (trusted: no size limits).
        public static ParsedDeck Parse(IEnumerable<string> lines) => Read(lines, int.MaxValue, out _);

        // Text from the clipboard (untrusted): size, line and count limits. error is empty on success.
        public static bool TryImport(string text, out ParsedDeck deck, out string error)
        {
            deck = null;
            if (string.IsNullOrWhiteSpace(text)) { error = "The text is empty."; return false; }
            if (text.Length > MaxChars) { error = $"The text is too large (maximum {MaxChars / 1024} KB)."; return false; }
            string[] lines = text.TrimEnd().Split('\n');
            if (lines.Length > MaxLines) { error = $"Too many lines (maximum {MaxLines})."; return false; }

            var parsed = Read(lines, DeckValidator.MaxEntries, out error);
            if (error.Length > 0) return false;
            int cards = parsed.Main.Count + parsed.Extra.Count;
            if (cards == 0) { error = "No cards found. Lines look like \"3 Card name | CODE\"."; return false; }
            if (cards > DeckValidator.MaxEntries) { error = $"Too many cards ({cards})."; return false; }
            parsed.Other.Clear();   // Card Lab only, not part of a deck
            deck = parsed;
            return true;
        }

        public static string Format(IEnumerable<string> main, IEnumerable<string> extra, Func<string, string> nameOf)
        {
            var text = new StringBuilder("## Main\n");
            AppendSection(text, main, nameOf);
            if (extra != null && extra.Any())
            {
                text.Append("## Extra Deck\n");
                AppendSection(text, extra, nameOf);
            }
            return text.ToString();
        }

        // maxCount: the largest "count" a line may have; a bigger one stops the read with an error (untrusted text must not allocate millions of entries).
        private static ParsedDeck Read(IEnumerable<string> lines, int maxCount, out string error)
        {
            var deck = new ParsedDeck();
            var section = deck.Main;
            int number = 0;
            error = "";
            foreach (string raw in lines)
            {
                number++;
                string line = raw.TrimEnd('\r');
                if (line.StartsWith("##"))
                {
                    section = line.Contains("Extra Deck") ? deck.Extra : line.Contains("Not in the current deck") ? deck.Other : deck.Main;
                    continue;
                }
                var parts = line.Split('|');
                if (parts.Length < 2 || !int.TryParse(parts[0].Trim().Split(' ')[0], out int count) || count <= 0) continue;
                string code = parts[1].Trim();
                if (code.Length == 0) continue;
                if (count > maxCount) { error = $"Line {number}: {count} copies is too many."; return deck; }
                for (int i = 0; i < count; i++) section.Add(code);
            }
            return deck;
        }

        // One line per different card, in first-seen order. A "|" or line break in a name would break the format.
        private static void AppendSection(StringBuilder text, IEnumerable<string> codes, Func<string, string> nameOf)
        {
            var counts = new Dictionary<string, int>();
            var order = new List<string>();
            foreach (string code in codes)
            {
                if (!counts.ContainsKey(code)) { counts[code] = 0; order.Add(code); }
                counts[code]++;
            }
            foreach (string code in order)
            {
                string name = (nameOf(code) ?? code).Replace('|', '/').Replace('\n', ' ').Replace('\r', ' ');
                text.Append(counts[code]).Append(' ').Append(name).Append(" | ").Append(code).Append('\n');
            }
        }
    }
}

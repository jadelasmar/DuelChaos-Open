using System.Collections.Generic;
using System.Text;

namespace DuelChaos.Engine
{
    // The LAN's deck message: "name|main codes|extra codes", the codes separated by commas. It carries codes only; whether a deck can be played is
    // DeckValidator's job. TryDecode is for input from the network: it checks the size before it splits anything, builds no list for a message that is
    // too big, and never throws.
    public static class DeckWire
    {
        public const int MaxNameChars = 40;
        // 40 letters of name + 75 codes of 16 letters and a comma + two bars, with room to spare (the biggest legal deck is about 1,300).
        public const int MaxBodyChars = 2048;
        private const string DefaultName = "Deck";

        public static string Encode(string name, IReadOnlyList<string> main, IReadOnlyList<string> extra) =>
            Clean(name) + "|" + string.Join(",", main) + "|" + string.Join(",", extra);

        public static bool TryDecode(string body, out string name, out List<string> main, out List<string> extra, out string error)
        {
            name = null;
            main = extra = null;
            if (string.IsNullOrWhiteSpace(body)) { error = "The deck message is empty."; return false; }
            if (body.Length > MaxBodyChars) { error = "The deck message is too large."; return false; }

            int first = body.IndexOf('|'), second = first < 0 ? -1 : body.IndexOf('|', first + 1);
            if (first < 0 || second < 0 || body.IndexOf('|', second + 1) >= 0) { error = "The deck message is damaged."; return false; }

            string mainPart = body.Substring(first + 1, second - first - 1), extraPart = body.Substring(second + 1);
            int entries = Entries(mainPart) + Entries(extraPart);
            if (entries > DeckValidator.MaxEntries) { error = $"Deck has {entries} cards, far more than a deck can hold."; return false; }
            if (!TrySplit(mainPart, out var mainList) || !TrySplit(extraPart, out var extraList)) { error = "The deck message is damaged."; return false; }

            name = Clean(body.Substring(0, first));
            main = mainList;
            extra = extraList;
            error = "";
            return true;
        }

        private static int Entries(string part)
        {
            if (part.Length == 0) return 0;
            int n = 1;
            foreach (char c in part) if (c == ',') n++;
            return n;
        }

        // An empty entry ("A,,B", "A,") is a damaged message, not a card.
        private static bool TrySplit(string part, out List<string> list)
        {
            list = new List<string>();
            if (part.Length == 0) return true;
            foreach (string code in part.Split(','))
            {
                if (code.Length == 0) { list = null; return false; }
                list.Add(code);
            }
            return true;
        }

        // No control characters and no bar (the message's own mark), at most 40 letters.
        private static string Clean(string name)
        {
            var text = new StringBuilder();
            foreach (char c in name ?? "")
                if (c >= ' ' && c != '|' && c != '\u007f' && text.Length < MaxNameChars) text.Append(c);
            string clean = text.ToString().Trim();
            return clean.Length == 0 ? DefaultName : clean;
        }
    }
}

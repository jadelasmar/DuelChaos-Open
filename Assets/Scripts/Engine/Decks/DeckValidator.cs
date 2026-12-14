using System;
using System.Collections.Generic;

namespace DuelChaos.Engine
{
    public enum DeckProblemKind { MainTooSmall, MainTooLarge, ExtraTooLarge, TooManyEntries, UnknownCard, TooManyCopies }

    // Detail = the card code (UnknownCard) or the card name (TooManyCopies); Count = the size or the number of copies found.
    public readonly struct DeckProblem
    {
        public readonly DeckProblemKind Kind;
        public readonly string Detail;
        public readonly int Count;

        public DeckProblem(DeckProblemKind kind, string detail = "", int count = 0) { Kind = kind; Detail = detail; Count = count; }

        public override string ToString() => Kind switch
        {
            DeckProblemKind.MainTooSmall => $"Main deck has {Count} cards, minimum is {DeckValidator.MinMain}.",
            DeckProblemKind.MainTooLarge => $"Main deck has {Count} cards, maximum is {DeckValidator.MaxMain}.",
            DeckProblemKind.ExtraTooLarge => $"Extra deck has {Count} cards, maximum is {DeckValidator.MaxExtra}.",
            DeckProblemKind.TooManyEntries => $"Deck has {Count} cards, far more than a deck can hold.",
            DeckProblemKind.UnknownCard => $"Card \"{Detail}\" is not in the game.",
            _ => $"{Detail}: {Count} copies, maximum is {DeckValidator.MaxCopies}.",
        };
    }

    // The one deck rule check (Docs/rules.md: Main 40-60, Extra 0-15, max 3 copies by name over Main + Extra).
    // Used by the deck builder and, on the host, for every deck a client sends: the input is never trusted, so the size is checked
    // before any lookup.
    public static class DeckValidator
    {
        public const int MinMain = DuelEngine.MinDeckSize, MaxMain = 60, MaxExtra = 15, MaxCopies = 3, MaxEntries = MaxMain + MaxExtra, MaxCodeLength = 16;

        // nameOf: the name of a card that is in the game, null for a code that is not. Empty result = the deck can be played.
        public static List<DeckProblem> Validate(IReadOnlyList<string> main, IReadOnlyList<string> extra, Func<string, string> nameOf)
        {
            var problems = new List<DeckProblem>();
            int mainCount = main?.Count ?? 0, extraCount = extra?.Count ?? 0;
            if (mainCount + extraCount > MaxEntries) { problems.Add(new DeckProblem(DeckProblemKind.TooManyEntries, "", mainCount + extraCount)); return problems; }

            if (mainCount < MinMain) problems.Add(new DeckProblem(DeckProblemKind.MainTooSmall, "", mainCount));
            else if (mainCount > MaxMain) problems.Add(new DeckProblem(DeckProblemKind.MainTooLarge, "", mainCount));
            if (extraCount > MaxExtra) problems.Add(new DeckProblem(DeckProblemKind.ExtraTooLarge, "", extraCount));

            var copies = new Dictionary<string, int>();
            var unknown = new HashSet<string>();
            void Count(string code)
            {
                string name = string.IsNullOrEmpty(code) || code.Length > MaxCodeLength ? null : nameOf(code);
                if (name == null)
                {
                    string shown = code == null ? "" : code.Length > MaxCodeLength ? code.Substring(0, MaxCodeLength) : code;
                    if (unknown.Add(shown)) problems.Add(new DeckProblem(DeckProblemKind.UnknownCard, shown));
                    return;
                }
                copies.TryGetValue(name, out int n);
                copies[name] = n + 1;
            }
            if (main != null) foreach (string code in main) Count(code);
            if (extra != null) foreach (string code in extra) Count(code);

            foreach (var pair in copies)
                if (pair.Value > MaxCopies) problems.Add(new DeckProblem(DeckProblemKind.TooManyCopies, pair.Key, pair.Value));
            return problems;
        }
    }
}

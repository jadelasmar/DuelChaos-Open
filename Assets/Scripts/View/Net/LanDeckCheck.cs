using System.Collections.Generic;
using DuelChaos.Engine;

namespace DuelChaos.View
{
    // What the LAN host does with a deck message from a client: decode it (bounded), check it with DeckValidator against the card pool, and accept it only if
    // it can be played. Nothing the client says about its own deck is believed. The refusal is one short plain reason for that player.
    public static class LanDeckCheck
    {
        public static bool TryAccept(string body, out SeatDeck deck, out string refusal)
        {
            deck = null;
            if (!DeckWire.TryDecode(body, out string name, out var main, out var extra, out refusal)) return false;
            var problems = new List<string>();
            foreach (var problem in DeckValidator.Validate(main, extra, DeckCatalog.NameOf)) problems.Add(problem.ToString());
            if (problems.Count == 0)
                foreach (string code in extra)
                    if (!DeckCatalog.IsExtra(code)) problems.Add($"\"{DeckCatalog.NameOf(code)}\" is not a Fusion Monster, so it cannot go in the extra deck.");
            if (problems.Count > 0)
            {
                refusal = problems.Count == 1 ? problems[0] : $"{problems[0]} And {problems.Count - 1} more problem{(problems.Count > 2 ? "s" : "")}.";
                return false;
            }
            deck = new SeatDeck { Id = "lan", Name = name, Main = main, Extra = extra };
            refusal = "";
            return true;
        }
    }
}

using System.Collections.Generic;
using System.Linq;

namespace DuelChaos.Engine
{
    // Take a card from your Deck into your hand, then shuffle the Deck.
    //   By name (setting name): the Noblemen's search for a card of that name; the copies are identical, so the top one is taken without a question.
    //   By filter (no name, setting maxAtk): any monster with at most "maxAtk" ATK from your Deck to your hand (Cinder Harrier: 1500): you choose which one.
    //   optional: "you may move" (the player may take nothing: Senju, Ivory Harrier, Umber Lantern).
    //   kind "spell": a Spell Card of your choice.
    // You cannot activate a search when the Deck has no such card [RB p.55]. A triggered search that finds nothing only shuffles the Deck.
    public class SearchDeck : IEffect
    {
        private readonly EffectSpec spec;
        public SearchDeck(EffectSpec spec) { this.spec = spec; }

        private bool ByName => !string.IsNullOrEmpty(spec.name) && spec.mode != "ritualSpell" && spec.mode != "ritualMonster";

        public string CheckActivate(DuelEngine engine, Card card) =>
            Candidates(card).Count > 0 ? null : ByName ? $"There is no {spec.name} in your Deck." : spec.kind == "spell" ? "There is no Spell Card in your Deck." : "There is no such monster in your Deck.";

        public IEnumerator<Prompt> Resolve(DuelEngine engine, Card card)
        {
            var candidates = Candidates(card);
            if (ByName)
            {
                var found = candidates.LastOrDefault();   // the copies are identical: take the top one
                if (found != null && spec.optional)   // "You can add" (Umber Lantern)
                {
                    var ask = Prompt.YesNo(card.Seat, $"Add {found.Name} from your Deck to your hand?");
                    yield return ask;
                    if (!ask.Yes) found = null;
                }
                if (found != null) engine.MoveCard(found, Zone.Hand, MoveCause.Searched);
            }
            else if (candidates.Count > 0)
            {
                // The player always chooses, even when only one card fits (Docs/rules.md); "you can" (Senju, Ivory Harrier) allows none.
                string what = spec.kind == "spell" ? "a Spell Card" : spec.mode == "ritualSpell" ? "a Ritual Spell Card" : spec.mode == "ritualMonster" ? "a Ritual Monster"
                    : spec.maxDef > 0 ? $"a monster with {spec.maxDef} DEF or less" : $"a monster with {spec.maxAtk} ATK or less";
                var pick = Prompt.ChooseCards(card.Seat, $"Choose {what} to add to your hand{(spec.optional ? " (or none)" : "")}.", candidates, spec.optional ? 0 : 1, 1);
                yield return pick;
                if (pick.Answer.Length > 0) engine.MoveCard(pick.ChosenCards[0], Zone.Hand, MoveCause.Searched);
            }
            engine.ShuffleDeck(card.Seat);
        }

        private List<Card> Candidates(Card card) =>
            card.Seat.Deck
                .Where(c => spec.kind == "spell" ? EffectSides.IsSpell(c)
                : spec.mode == "ritualSpell" ? c.Effect is RitualSummon
                : spec.mode == "ritualMonster" ? c.IsRitualMonster
                : ByName ? c.Name == spec.name : c.Kind == CardKind.Monster && (spec.maxAtk <= 0 || c.Attack <= spec.maxAtk) && (spec.maxDef <= 0 || c.Defense <= spec.maxDef))
                .ToList();
    }
}

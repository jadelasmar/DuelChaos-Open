using System.Collections.Generic;
using System.Linq;

namespace DuelChaos.Engine
{
    // Special Summon a monster from your Deck, then shuffle the Deck ("Ashen Sprite").
    // Settings: monsterType (only this type), levelFromCost + levelOffset (its level = the level of the Tribute monster + offset).
    // You choose the card and then face-up Attack or face-down Defense Position. Nothing is summoned when no card fits (the Deck is still shuffled).
    public class SummonFromDeck : IEffect
    {
        private readonly EffectSpec spec;
        public SummonFromDeck(EffectSpec spec) { this.spec = spec; }

        // Ashen Sprite: only a Tribute whose Level + 1 has a matching monster in the Deck (a zone of the activator is free once it is offered, or already is).
        public bool AcceptsTribute(DuelEngine engine, Card card, Card tribute) =>
            !spec.levelFromCost
            || (Matching(engine, card, tribute.Level + spec.levelOffset).Count > 0 && (card.Seat.HasFreeMonsterZone || tribute.Seat == card.Seat));

        public string CheckActivate(DuelEngine engine, Card card)
        {
            if (spec.levelFromCost) return card.Seat.Team.Monsters.Any(m => AcceptsTribute(engine, card, m)) ? null : "There is no monster in your Deck that could be summoned for any Tribute you have.";
            if (spec.mode != "afterLoss") return null;
            // Willow Sprite: only during the turn a monster of your team was sent from the field to the Graveyard (2v2: "your Graveyard" = the team's); it is a Spell, so it is used in your own turn.
            if (!card.Seat.Team.Seats.Any(seat => seat.LastMonsterLossTurn == engine.TurnNumber)) return "None of your monsters was sent from the field to the Graveyard this turn.";
            if (!card.Seat.HasFreeMonsterZone) return "Your monster zones are full.";
            return Candidates(engine, card).Count > 0 ? null : "There is no monster to summon in your Deck.";
        }

        private List<Card> Candidates(DuelEngine engine, Card card) =>
            Matching(engine, card, spec.levelFromCost && card.CostCards.Count > 0 ? card.CostCards[0].Level + spec.levelOffset : -1);

        // The Deck cards that fit the settings; level < 0 = any Level.
        private List<Card> Matching(DuelEngine engine, Card card, int level)
        {
            return card.Seat.Deck
                .Where(c => c.Kind == CardKind.Monster
                            && (string.IsNullOrEmpty(spec.monsterType) || c.MonsterType == spec.monsterType)
                            && (string.IsNullOrEmpty(spec.attribute) || string.Equals(c.Attribute, spec.attribute, System.StringComparison.OrdinalIgnoreCase))
                            && (spec.maxAtk <= 0 || c.Attack <= spec.maxAtk)
                            && (level < 0 || c.Level == level))
                .ToList();
        }

        public IEnumerator<Prompt> Resolve(DuelEngine engine, Card card)
        {
            var seat = card.Seat;
            var candidates = Candidates(engine, card);

            if (candidates.Count > 0 && seat.HasFreeMonsterZone)
            {
                // "optional": the player may choose nothing ("you may select 1 ...", Hollow Beacon).
                var pick = Prompt.ChooseCards(seat, "Choose a monster from your Deck to Special Summon.", candidates, spec.optional ? 0 : 1, 1);
                yield return pick;
                if (pick.Answer.Length > 0)
                {
                    bool attack = spec.position == "attack";   // fixed Attack Position: no question
                    if (!attack)
                    {
                        var position = Prompt.ChooseOption(seat, "Choose its position:", "Face-up Attack Position", "Face-down Defense Position");
                        yield return position;
                        attack = position.ChosenOption == 0;
                    }

                    engine.SpecialSummon(pick.ChosenCards[0], attack ? Position.FaceUpAttack : Position.FaceDownDefense);
                }
            }
            engine.ShuffleDeck(seat);
        }
    }
}

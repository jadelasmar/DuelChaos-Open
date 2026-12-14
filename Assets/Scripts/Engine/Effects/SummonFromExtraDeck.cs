using System.Collections.Generic;
using System.Linq;

namespace DuelChaos.Engine
{
    // Special Summon a Fusion Monster from your Fusion Deck without its materials: "Azure Warden" (an ignition effect that costs 5000 Life Points: face-up Attack
    // Position) and "Pale Totem" (FLIP: tribute one other monster of yours; the Fusion Monster dies at the end of the turn: mode "temporary").
    public class SummonFromExtraDeck : IEffect
    {
        private readonly EffectSpec spec;
        public SummonFromExtraDeck(EffectSpec spec) { this.spec = spec; }

        public string CheckActivate(DuelEngine engine, Card card)
        {
            if (engine.SummonLockReason(card.Seat) != null) return engine.SummonLockReason(card.Seat);
            if (card.Seat.ExtraDeck.Count == 0) return "Your Fusion Deck is empty.";
            return card.Seat.HasFreeMonsterZone || spec.mode == "temporary" ? null : "Your Monster Zones are full.";
        }

        public IEnumerator<Prompt> Resolve(DuelEngine engine, Card card)
        {
            var seat = card.Seat;
            if (spec.mode == "temporary")
            {
                var others = seat.Team.Monsters.Where(m => m != card).ToList();
                if (others.Count == 0 || engine.TributesBlocked) yield break;
                var tribute = new List<Card>();
                var pickTribute = engine.PickTributes(seat, "Choose the monster to offer as a Tribute.", others, 1, 1, tribute);
                while (pickTribute.MoveNext()) yield return pickTribute.Current;
                if (engine.ConsumeTributeRefusal()) yield break;
                engine.MoveCard(tribute[0], Zone.Graveyard, MoveCause.Tribute);
            }
            var options = seat.ExtraDeck.ToList();
            if (options.Count == 0 || !seat.HasFreeMonsterZone) yield break;
            var pick = Prompt.ChooseCards(seat, "Choose the Fusion Monster to Special Summon.", options, 1, 1);
            yield return pick;
            var fusion = pick.ChosenCards[0];
            engine.SpecialSummon(fusion, Position.FaceUpAttack, seat, card);
            if (spec.mode == "temporary") fusion.DestroyAtEndOfTurn = engine.TurnNumber;
        }
    }
}

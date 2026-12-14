using System.Collections.Generic;
using System.Linq;

namespace DuelChaos.Engine
{
    // "Ember Warden": brings a monster back from your Graveyard in face-up Attack Position. The two cards are linked: when the card is
    // leaves the field the monster is destroyed too, and when the monster is destroyed (only destroyed: Jad, 2026-11-19, the card's own text) the card
    // is destroyed too (Card.LinkedMonster / LinkedCard, DuelEngine.AfterMove). Hollow Keeper uses the same block with mode "equip": the card is also equipped to
    // the monster (it follows the usual Equip Card rules; the life points it costs are written on the card's settings as a cost).
    // 2v2: the Graveyards of your whole team, onto YOUR field; the monster still belongs to its owner.
    public class ReviveWithLink : IEffect
    {
        private readonly EffectSpec spec;
        public ReviveWithLink(EffectSpec spec) { this.spec = spec; }

        public string CheckActivate(DuelEngine engine, Card card)
        {
            string locked = engine.SummonLockReason(card.Seat);
            if (locked != null) return locked;
            if (!card.Seat.HasFreeMonsterZone) return "Your Monster Zones are full.";
            return Candidates(engine, card).Count > 0 ? null : "There is no monster in your Graveyard.";
        }

        public IEnumerator<Prompt> Resolve(DuelEngine engine, Card card)
        {
            var candidates = Candidates(engine, card);
            if (candidates.Count == 0 || !card.Seat.HasFreeMonsterZone) yield break;

            var pick = Prompt.ChooseCards(card.Seat, "Choose a monster from your Graveyard.", candidates, 1, 1);
            yield return pick;
            var monster = pick.ChosenCards[0];
            if (monster.Zone != Zone.Graveyard) yield break;   // gone meanwhile

            engine.SpecialSummon(monster, Position.FaceUpAttack, card.Seat);
            if (monster.Zone == Zone.MonsterZone && card.Zone == Zone.SpellTrapZone)
            {
                card.LinkedMonster = monster;
                monster.LinkedCard = card;
                if (spec.mode == "equip")   // Hollow Keeper
                {
                    card.EquippedTo = monster;
                    card.EquipBonus = null;   // it gives no ATK / DEF
                    monster.Equips.Add(card);
                    engine.Affected(card, monster, AffectKind.Equipped);
                }
            }
        }

        private static List<Card> Candidates(DuelEngine engine, Card card) =>
            card.Seat.Team.Seats.SelectMany(seat => seat.Graveyard)
                .Where(c => c.Kind == CardKind.Monster)
                .ToList();
    }
}

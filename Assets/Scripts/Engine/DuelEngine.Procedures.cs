using System;
using System.Collections.Generic;
using System.Linq;

namespace DuelChaos.Engine
{
    // The Special Summon of a monster that "can only be Special Summoned by ..." (SummonProcedure): a button on the card in the hand. The player picks the cards that pay for it
    // (nothing has moved yet, so the question can be cancelled), they are paid, and the monster comes to the field face-up in the position its player chooses.
    // It is a Special Summon: it does not use the Normal Summon of the turn, and the window after a summon opens (Stone Wisp... cannot be used: only a Special Summon answer).
    public partial class DuelEngine
    {
        public string CheckSpecialSummonProcedure(Card card)
        {
            string why = CheckCanAct() ?? CheckMainPhase();
            if (why != null) return why;
            if (card.Procedure == null) return $"{card} has no Special Summon of its own.";
            if (card.Seat != ActiveSeat || card.Zone != Zone.Hand) return $"{card} is not in your hand.";
            why = SummonLockReason(ActiveSeat) ?? SpecialSummonsStopped();
            if (why != null) return why;
            if (card.Procedure.Mode == "equipTribute") return $"{card} can only be Special Summoned from the Deck by offering {card.Procedure.Names[0]} equipped with {card.Procedure.Names[1]} (use the Equip Card).";
            if (card.Procedure.Mode == "tribute" && TributesBlocked) return TributesBlockedReason;
            var groups = ProcedureGroups(card);
            if (groups == null) return ProcedureWhyNot(card);
            // Room: the monster comes to YOUR zones; Tributes of yours free a zone.
            bool room = ActiveSeat.HasFreeMonsterZone || (card.Procedure.Mode != "banish" && groups.Any(g => g.Any(c => c.Zone == Zone.MonsterZone && c.Seat == ActiveSeat)));
            return room ? null : "Your Monster Zones are full.";
        }

        private static string ProcedureWhyNot(Card card)
        {
            var p = card.Procedure;
            switch (p.Mode)
            {
                case "tribute": return $"{card} needs {string.Join(", ", p.Names)} on your side of the field" + (p.FromHand ? " or in your hand." : ".");
                case "banish": return $"{card} needs {p.Count} {(p.MonsterType ?? p.Attribute)} monster(s) in your Graveyard to remove from play.";
                default: return $"{card} cannot be Special Summoned this way.";
            }
        }

        // The groups of cards that pay: one card of each group is needed ("tribute"), Count cards of one group ("banish"). null = it cannot be paid.
        private List<List<Card>> ProcedureGroups(Card card)
        {
            var p = card.Procedure;
            var team = ActiveSeat.Team;
            switch (p.Mode)
            {
                case "tribute":
                {
                    var groups = new List<List<Card>>();
                    foreach (var name in p.Names)
                    {
                        var group = team.Monsters.Where(m => m.Name == name).ToList();
                        if (p.FromHand) group.AddRange(ActiveSeat.Hand.Where(c => c.Kind == CardKind.Monster && c.Name == name && c != card));
                        if (group.Count == 0) return null;
                        groups.Add(group);
                    }
                    return groups;
                }
                case "banish":
                {
                    if (GraveyardBanishBlocked(team)) return null;   // Silver Sprite
                    var dead = team.Seats.SelectMany(seat => seat.Graveyard).Where(c => c.Kind == CardKind.Monster && !c.IsToken
                        && (string.IsNullOrEmpty(p.MonsterType) || c.MonsterType == p.MonsterType)
                        && (string.IsNullOrEmpty(p.Attribute) || string.Equals(c.Attribute, p.Attribute, StringComparison.OrdinalIgnoreCase))).ToList();
                    return dead.Count >= p.Count ? new List<List<Card>> { dead } : null;
                }
                default:
                    return null;
            }
        }

        public void SpecialSummonProcedure(Card card)
        {
            if (Intercept != null && Intercept("SpecialSummonProcedure", new object[] { card })) return;
            RequireAction(CheckSpecialSummonProcedure(card));
            Run(ProcedureProcess(card));
        }

        private IEnumerator<Prompt> ProcedureProcess(Card card)
        {
            var p = card.Procedure;
            var groups = ProcedureGroups(card);
            var paid = new List<Card>();
            bool first = true;
            if (p.Mode == "banish")
            {
                var pick = Prompt.ChooseCards(ActiveSeat, $"Choose {p.Count} monster(s) in your Graveyard to remove from play for {card}.", groups[0], p.Count, p.Count);
                pick.Source = card;
                pick.CanCancel = true;
                yield return pick;
                paid.AddRange(pick.ChosenCards);
            }
            else
            {
                foreach (var group in groups)
                {
                    var chosen = new List<Card>();
                    // nothing has moved yet: only the first question can be cancelled
                    var pick = PickTributes(ActiveSeat, $"Choose the monster to offer as a Tribute for {card}.", group, 1, 1, chosen, card, first);
                    first = false;
                    while (pick.MoveNext()) yield return pick.Current;
                    if (ConsumeTributeRefusal()) yield break;   // nothing has moved
                    paid.Add(chosen[0]);
                }
            }
            if (!ActiveSeat.HasFreeMonsterZone && !paid.Any(c => c.Zone == Zone.MonsterZone && c.Seat == ActiveSeat) || p.Mode == "banish" && !ActiveSeat.HasFreeMonsterZone) yield break;

            foreach (var cost in paid)
                if (p.Mode == "banish") { if (cost.Zone == Zone.Graveyard) MoveCard(cost, Zone.Banished); }
                else MoveCard(cost, Zone.Graveyard, MoveCause.Tribute);
            var position = Prompt.ChooseOption(ActiveSeat, $"{card}: Special Summon it in Attack or Defense Position?", "Attack Position", "Defense Position");
            yield return position;
            SpecialSummon(card, position.ChosenOption == 0 ? Position.FaceUpAttack : Position.FaceUpDefense);
        }

        // ---------- A monster comes out of the Deck by offering an equipped monster (Ashen Beacon, Rust Keeper, Cinder Badger) ----------

        // The Deck monsters that this Equip Card (Amber Beacon, Jade Mantle) can bring out: their SummonProcedure ("equipTribute") names the equipped monster and the Equip Card.
        internal List<Card> EquipTributeCandidates(Card equip)
        {
            if (equip.EquippedTo == null || equip.Zone != Zone.SpellTrapZone || !equip.IsFaceUp || equip.Seat != ActiveSeat || equip.EquippedTo.Seat.Team != equip.Seat.Team) return new List<Card>();
            return equip.Seat.Deck.Where(c => c.Procedure != null && c.Procedure.Mode == "equipTribute" && c.Procedure.Names.Length == 2
                && c.Procedure.Names[0] == equip.EquippedTo.Name && c.Procedure.Names[1] == equip.Name).ToList();
        }

        public bool EquipTributeCandidatesFor(Card equip) => equip.Seat.Deck.Any(c => c.Procedure != null && c.Procedure.Mode == "equipTribute" && equip.EquippedTo != null
            && c.Procedure.Names.Length == 2 && c.Procedure.Names[0] == equip.EquippedTo.Name && c.Procedure.Names[1] == equip.Name);

        public string CheckEquipTributeSummon(Card equip)
        {
            string why = CheckCanAct() ?? CheckMainPhase();
            if (why != null) return why;
            if (TributesBlocked) return TributesBlockedReason;
            why = SummonLockReason(ActiveSeat) ?? SpecialSummonsStopped();
            if (why != null) return why;
            if (EquipTributeCandidates(equip).Count == 0) return "Nothing in your Deck can be summoned by offering the monster equipped with this card.";
            return null;
        }

        public void EquipTributeSummon(Card equip)
        {
            if (Intercept != null && Intercept("EquipTributeSummon", new object[] { equip })) return;
            RequireAction(CheckEquipTributeSummon(equip));
            Run(EquipTributeProcess(equip));
        }

        private IEnumerator<Prompt> EquipTributeProcess(Card equip)
        {
            var candidates = EquipTributeCandidates(equip);
            Card summoned;
            if (candidates.Count == 1) summoned = candidates[0];
            else
            {
                var pick = Prompt.ChooseCards(ActiveSeat, "Choose the monster to Special Summon from your Deck.", candidates, 1, 1);
                pick.Source = equip;
                pick.CanCancel = true;
                yield return pick;
                summoned = pick.ChosenCards[0];
            }
            MoveCard(equip.EquippedTo, Zone.Graveyard, MoveCause.Tribute);   // the equipped monster is offered as a Tribute; the Equip Card goes with it
            var position = Prompt.ChooseOption(ActiveSeat, $"{summoned}: Special Summon it in Attack or Defense Position?", "Attack Position", "Defense Position");
            yield return position;
            SpecialSummon(summoned, position.ChosenOption == 0 ? Position.FaceUpAttack : Position.FaceUpDefense, ActiveSeat, equip);
            ShuffleDeck(ActiveSeat);   // "Your Deck is then shuffled"
        }
    }
}

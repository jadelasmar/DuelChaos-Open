using System.Collections.Generic;
using System.Linq;

namespace DuelChaos.Engine
{
    // Rules that a card keeps applying for a while (Jad's deck, batch 4):
    //   Jade Totem      - a non-Machine monster that attacks it is destroyed at the End Phase of its controller's 2nd turn after the attack.
    //   Slate Golem  - while face-up: monsters of Level 3 or lower that were Normal or Flip Summoned this turn are destroyed in the End Phase.
    // Jad's answers to how they work: Docs/rules.md.
    public partial class DuelEngine
    {
        // ---------- Whose turn is which ----------

        // Turns go round the table, so turn n belongs to the seat at place (n - 1) of the turn order.
        internal Seat SeatOfTurn(int turn) => TurnOrder[(turn - 1) % TurnOrder.Count];

        // The number of the first turn that belongs to a player of this team, counting the turn that is running now ("until the end of your turn").
        internal int NextTurnOf(Team team)
        {
            for (int turn = TurnNumber; ; turn++)
                if (SeatOfTurn(turn).Team == team) return turn;
        }

        // The number of the first LATER turn that belongs to a player of the other team ("until the end of your opponent's next turn").
        internal int NextTurnNotOf(Team team)
        {
            for (int turn = TurnNumber + 1; ; turn++)
                if (SeatOfTurn(turn).Team != team) return turn;
        }

        // The number of the first LATER turn of this player (Azure Crane: "during your next turn").
        internal int NextTurnOfSeat(Seat seat)
        {
            for (int turn = TurnNumber + 1; ; turn++)
                if (SeatOfTurn(turn) == seat) return turn;
        }

        // ---------- Cards that come back later ----------

        // Called when a Standby Phase begins: the cards that are due come back.
        // Thorn Totem, Umber Beacon: the count goes down only in the Standby Phase of the player who played the card, never a teammate's
        // or an opponent's (Jad, 2026-11-18); it is destroyed when the count reaches 0.
        private void CountDownStayingCards()
        {
            foreach (var card in ActiveSeat.SpellTrapZones.Where(c => c != null && c.TurnsLeft > 0).ToList())
            {
                card.TurnsLeft--;
                if (card.TurnsLeft == 0) MoveCard(card, Zone.Graveyard, MoveCause.Destroyed);
            }
        }

        // Appropriate: a player drew a card outside of the Draw Phase (an effect, not the turn's draw).
        private void DrawnOutsideDrawPhase(Seat seat)
        {
            if (CurrentPhase == Phase.Draw || IsOver) return;
            QueueWindow(new WindowContext { Kind = WindowKind.DrawnOutside, Seat = seat }, $"{seat.Label} drew a card. Activate a card?");
            FireTriggers(TriggerEvent.FoeDrawsOutside, null, seat);
        }

        // Opal Mantle / Iron Lantern and the others that look for the cards of one kind.
        internal int OutnumberedBy(Seat seat) => OpposingTeam(seat.Team).Monsters.Count() - seat.Team.Monsters.Count();

        // Silver Sprite: while it is face-up on the field, the players of the OTHER team cannot remove any card of either Graveyard from play
        // (effects, costs and Special Summon procedures alike). "actor" is the team that would do it.
        internal bool GraveyardBanishBlocked(Team actor)
        {
            foreach (var seat in TurnOrder)
                foreach (var monster in seat.MonsterZones)
                    if (monster != null && monster.IsFaceUp && monster.RuleName == RuleNames.NoGraveyardBanish && monster.Seat.Team != actor && !EffectNegated(monster)) return true;
            return false;
        }

        // A face-up monster with this rule makes every card that would go to a Graveyard go to the removed-from-play pile instead.
        private bool GraveyardToBanishedOnField()
        {
            foreach (var seat in TurnOrder)
                foreach (var monster in seat.MonsterZones)
                    if (monster != null && monster.IsFaceUp && monster.RuleName == RuleNames.GraveyardToBanished && !EffectNegated(monster)) return true;
            return false;
        }

        // ---------- Lasting rules of a face-up card (Card.RuleName) ----------

        // The first face-up, not negated Spell / Trap Card on the field with this rule, or null.
        internal Card RuleCard(string name)
        {
            foreach (var seat in TurnOrder)
                foreach (var card in seat.SpellTrapZones)
                    if (card != null && card.IsFaceUp && card.RuleName == name && !EffectNegated(card)) return card;
            return null;
        }

        // The first face-up rule card of this player (a rule that works for its controller only).
        internal Card RuleCardOf(string name, Seat seat)
        {
            foreach (var card in seat.SpellTrapZones)
                if (card != null && card.IsFaceUp && card.RuleName == name && !EffectNegated(card)) return card;
            return null;
        }

        // Why the lasting rules stop this monster from attacking, or null. Called by CheckCanAttack.
        private string AttackRuleReason(Card attacker)
        {
            var bog = RuleCard(RuleNames.NoAttackOnSummonTurn);   // Amber Badger
            if (bog != null && (attacker.SummonedOnTurn == TurnNumber || attacker.TurnPlaced == TurnNumber))
                return $"{bog} stops monsters from attacking in the turn they were summoned.";
            var door = RuleCard(RuleNames.OneAttacker);           // Cobalt Totem: each player attacks with 1 monster
            if (door != null)
                foreach (var other in attacker.Seat.MonsterZones)
                    if (other != null && other != attacker && other.AttackedOnTurn == TurnNumber)
                        return $"{door} lets a player attack with only 1 monster.";
            foreach (var seat in TurnOrder)
                foreach (var card in seat.SpellTrapZones)
                {
                    if (card == null || !card.IsFaceUp || EffectNegated(card) || card.RuleType != attacker.MonsterType) continue;
                    if (card.RuleName == RuleNames.OpposingTypeCannotAttack && card.Seat.Team != attacker.Seat.Team)   // Amber Sprite
                        return $"{card} stops {attacker.MonsterType} monsters from attacking.";
                    if (card.RuleName == RuleNames.TypeCannotAttackAny)                                                 // Ember Wisp
                        return $"{card}: {attacker.MonsterType} monsters cannot attack.";
                    if (card.RuleName == RuleNames.KeepInDefense)                                                       // Mossy Herald
                        return $"{card} keeps {attacker.MonsterType} monsters in Defense Position.";
                }
            var toll = RuleCard(RuleNames.PayPerAttack);                  // Toll: 500 Life Points per attacking monster
            if (toll != null && attacker.Seat.Team.LifePoints <= toll.RuleAmount)
                return $"{toll}: your team cannot pay {toll.RuleAmount} Life Points for the attack.";
            return null;
        }

        // Damage to a team's Life Points (effects and battle; not a cost): the window "you take damage" opens afterwards (Jade Lantern, Cobalt Beacon).
        internal void QueueDamageWindow(Team team, int amount)
        {
            if (!IsOver && amount > 0)
                QueueWindow(new WindowContext { Kind = WindowKind.DamageTaken, Seat = team.Seats[0], Amount = amount }, $"Team {team.Index + 1} took {amount} damage. Activate a card?");
        }

        // Effect damage to a team (not a cost, not a loss of Life Points): nothing when the team takes no damage (Quiet Wisp); otherwise the Life Points go down
        // and the window "you take damage" opens (Jade Lantern, Cobalt Beacon). Returns what was really taken (at most the Life Points left).
        internal int InflictDamage(Team team, int amount)
        {
            if (amount <= 0 || IsOver) return 0;
            int before = team.LifePoints;
            ChangeLifePoints(team, -amount);
            int taken = before - team.LifePoints;
            QueueDamageWindow(team, taken);
            return taken;
        }

        // ---------- Azure Crane ----------

        // The Battle Phase ends (also when the turn ends straight from it): a Azure Crane that attacked this turn is changed to Defense Position
        // and can not change it during its controller's next turn.
        private void LeaveBattlePhase()
        {
            if (battleEndKills.Count > 0) triggerQueue.Enqueue(RunBattleEndKills());       // Stone Totem
            foreach (var monster in TurnOrder.SelectMany(seat => seat.Monsters).Where(m => m.DefenseAfterAttack && m.AttackedOnTurn == TurnNumber && m.Position == Position.FaceUpAttack).ToList())
            {
                SetPosition(monster, Position.FaceUpDefense);
                monster.PositionLockedUntil = NextTurnOfSeat(monster.Seat);
            }
        }

        // ---------- Hollow Sprite and Crimson Golem: effects that are negated ----------

        // Hollow Sprite: the first face-up monster that negates Trap Cards, or null. Plain loops, no LINQ: the screen asks for ATK / DEF every frame and that reaches here.
        internal Card TrapNegator()
        {
            foreach (var seat in TurnOrder)
                foreach (var monster in seat.MonsterZones)
                    if (monster != null && monster.NegatesTraps && monster.IsFaceUp) return monster;
            return null;
        }

        // The card that negates the effect of this Spell or Trap Card right now, or null. Hollow Sprite negates every Trap Card (also one that waits to resolve in a
        // chain), Crimson Golem every Spell Card. Crimson Golem is a Trap Card itself, so a face-up Hollow Sprite stops it too. A monster is never negated by these two.
        public Card NegatorOf(Card card)
        {
            if (card.CannotBeNegated) return null;
            if (card.EquippedTo != null && (card.EquipBonus != null || card.ReturnsControlOnLeave))   // Crimson Totem: the effects of all Equip Cards are negated (Willow Harrier gives no bonus but is one)
                foreach (var seat in TurnOrder)
                    foreach (var other in seat.SpellTrapZones)
                        if (other != null && other.IsFaceUp && other.RuleName == RuleNames.NegatesEquips && other != card) return other;
            if (card.IsTrapCard)
            {
                var hollowSprite = TrapNegator();
                if (hollowSprite != null) return hollowSprite;
                foreach (var seat in TurnOrder)   // Amber Harrier: the effects of all other Trap Cards are negated (it cannot be negated by itself: no recursion on it)
                    foreach (var other in seat.SpellTrapZones)
                        if (other != null && other != card && other.IsFaceUp && other.RuleName == RuleNames.NegatesOtherTraps) return other;
                return null;
            }
            if (card.Kind == CardKind.Monster)
                return IsFlipMonster(card) ? FlipEffectNegator() : null;   // Slate Keeper: "Flip monsters' effects cannot be activated, also their effects are negated"
            if (!card.IsSpellCard) return null;
            foreach (var seat in TurnOrder)
                foreach (var other in seat.SpellTrapZones)
                    if (other != null && other.IsFaceUp && other.NegatesSpells && NegatorOf(other) == null) return other;
            return null;
        }

        internal bool EffectNegated(Card card) => NegatorOf(card) != null;

        // A Flip monster: its text starts with "FLIP:" or it has a FLIP effect. Plain loops: this is read on the hot path of NegatorOf.
        private static bool IsFlipMonster(Card card)
        {
            if (card.HasFlipEffect) return true;
            foreach (var trigger in card.Triggers)
                if (trigger.When == TriggerEvent.Flip) return true;
            return false;
        }

        // The first face-up Slate Keeper whose own effect is not negated (Hollow Sprite, Amber Harrier), or null.
        internal Card FlipEffectNegator()
        {
            foreach (var seat in TurnOrder)
                foreach (var card in seat.SpellTrapZones)
                    if (card != null && card.IsFaceUp && card.NegatesFlipEffects && NegatorOf(card) == null) return card;
            return null;
        }

        // Grows by one each time a card arrives on the field (MoveCard). Comparing two numbers tells which came first:
        // a card with a lower FieldStamp was on the field first.
        private int fieldStamp;

        // Called by MoveCard for every card that arrives on the field from somewhere else.
        private void StampFieldArrival(Card card) => card.FieldStamp = ++fieldStamp;

        // ---------- Jade Totem ----------

        // In the Damage Step, once the attacked monster is face-up: an attack on a Jade Totem marks the attacker (not a Machine).
        // A monster that is already marked keeps its first, earlier, date.
        private void MarkScorpionAttacker(Card attacker, Card target)
        {
            if (target.DoomsAttackerTurns <= 0 || !target.IsFaceUp || attacker.IsDoomed) return;
            if (!string.IsNullOrEmpty(target.DoomSparesType) && attacker.MonsterType == target.DoomSparesType) return;
            // "your opponent" seen from Jade Totem: the attacker's team
            attacker.Doom = new DoomMark(target.DoomsAttackerTurns, target, attacker.Seat.Team, TurnNumber);
        }

        // ---------- End Phase ----------

        // Called when the End Phase begins: the marked attackers count one more of their team's turns, then Slate Golem.
        private void EndPhaseDestructions()
        {
            var doomed = new List<Card>();
            foreach (var monster in TurnOrder.SelectMany(seat => seat.Monsters).Where(m => m.IsDoomed).ToList())
            {
                var mark = monster.Doom;
                // Velvet Herald is a Spell Card: while Crimson Golem negates it, its countdown stands still.
                if (mark.Source != null && mark.Source.Kind != CardKind.Monster && EffectNegated(mark.Source)) continue;
                // Only the turns of the marked team AFTER the attack turn count (rulebook 12.9: attack in turn A -> destroyed in that team's turn A + 2 of its own).
                // The attack turn itself only starts the countdown on the screen.
                if (TurnNumber == mark.MarkedOnTurn) { mark.Counting = true; continue; }
                if (ActiveSeat.Team != mark.Team) continue;
                mark.TurnsLeft--;
                if (mark.TurnsLeft == 0) doomed.Add(monster);
            }

            // Slate Golem: both players' monsters, every turn while it is face-up (rulebook 12.10). Special Summons do not count.
            int level = TurnOrder.SelectMany(seat => seat.SpellTrapZones).Where(c => c != null && c.IsFaceUp && !EffectNegated(c)).Select(c => c.DismissesUpToLevel).DefaultIfEmpty(0).Max();
            if (level > 0)
                doomed.AddRange(TurnOrder.SelectMany(seat => seat.Monsters).Where(m => m.SummonedOnTurn == TurnNumber && m.Level <= level && !doomed.Contains(m)));

            // Night Sprite: destroyed at the end of the turn in which it doubled its ATK.
            doomed.AddRange(TurnOrder.SelectMany(seat => seat.Monsters).Where(m => m.DestroyAtEndOfTurn == TurnNumber && !doomed.Contains(m)));

            foreach (var monster in doomed)
            {
                if (monster.Zone != Zone.MonsterZone) continue;
                // Velvet Herald: it goes back to its owner's hand at that moment; it leaves first, an Equip Card would be destroyed with the monster.
                var ekibyo = monster.Equips.FirstOrDefault(e => e.ReturnsToHandAtDoom && e == monster.Doom?.Source);
                if (ekibyo != null && !monster.IsDoomed) MoveCard(ekibyo, Zone.Hand);
                MoveCard(monster, Zone.Graveyard, MoveCause.Destroyed);
            }
        }
    }
}

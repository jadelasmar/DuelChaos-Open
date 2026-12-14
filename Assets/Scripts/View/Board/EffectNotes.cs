using System.Collections.Generic;
using System.Linq;
using DuelChaos.Engine;

namespace DuelChaos.View
{
    // Answers "is an effect running on this card, and for how long?" for the screen.
    // It only READS the engine's card fields; it never changes the game. The board uses Countdown / IsWorking / DeclaredName for the
    // badges, the card viewer uses Lines for its text.
    public static class EffectNotes
    {
        // The number for the round badge on a card, or null when there is none:
        // Thorn Totem = the opponent's turns still to go; a monster marked by Jade Totem = End Phases still to wait.
        public static int? Countdown(Card card)
        {
            if (card == null) return null;
            if (card.Zone == Zone.SpellTrapZone && card.IsFaceUp && card.TurnsLeft > 0) return card.TurnsLeft;
            if (card.Zone == Zone.MonsterZone && card.IsDoomed && card.Doom.Counting) return card.Doom.TurnsLeft;   // not in the turn of the attack
            return null;
        }

        // True for a face-up Spell / Trap on the field whose lasting effect is running right now (it gets the soft pulse).
        public static bool IsWorking(Card card)
        {
            if (card == null || card.Kind == CardKind.Monster || card.Zone != Zone.SpellTrapZone || !card.IsFaceUp) return false;
            if (card.EffectIsNegated) return false;   // Hollow Sprite / Crimson Golem: nothing of this card is running
            return card.Continuous
                || card.NegatesFlipEffects
                || (card.BlocksOpponentAttacks && card.TurnsLeft > 0)
                || card.DismissesUpToLevel > 0;
        }

        // Every effect text for the card viewer, one per line, or "" when there is nothing to say.
        // The engine is needed for the one note that depends on OTHER cards (a Slate Keeper somewhere on the field).
        public static string Lines(IDuelState engine, Card card)
        {
            if (card == null) return "";
            var lines = new List<string>();

            if (IsWorking(card))
            {
                if (card.NegatesFlipEffects) lines.Add("Working: FLIP effects are negated.");
                if (card.BlocksOpponentAttacks && card.TurnsLeft > 0)
                    lines.Add($"Working: the opponent's monsters can not attack. {card.TurnsLeft} of their {Turns(card.TurnsLeft)} left.");
                if (card.DismissesUpToLevel > 0)
                    lines.Add($"Working: monsters of Level {card.DismissesUpToLevel} or lower that are Normal or Flip Summoned are destroyed in the End Phase.");
                if (card.BlocksAllAttacks && card.TurnsLeft > 0)
                    lines.Add($"Working: no monster can attack. {card.TurnsLeft} of the opponent's {Turns(card.TurnsLeft)} left.");
                if (card.BlocksAttackersOfLevel > 0) lines.Add($"Working: monsters of Level {card.BlocksAttackersOfLevel} or higher can not attack.");
                if (card.NegatesSpells) lines.Add("Working: the effects of all Spell Cards are negated.");
                if (lines.Count == 0 && card.Continuous) lines.Add("Working: this card's effect is active.");
            }

            if (card.Owner != null && card.Seat != null && card.Owner.Team != card.Seat.Team && card.Zone == Zone.MonsterZone)
                lines.Add($"Owned by {card.Owner.Label}: it goes back to the owner's hand, Graveyard or Deck when it leaves the field.");
            if (card.DestroyedByBattle) lines.Add("Destroyed by battle: it leaves the field when its FLIP effect is done.");
            if (card.Zone == Zone.MonsterZone && card.LockedBy != null)
                lines.Add($"Locked by {card.LockedBy.Name}: it can not attack or change its battle position.");
            if (card.Zone == Zone.MonsterZone && card.IsFaceUp && card.NegatesTraps)
                lines.Add("Working: Trap Cards can not be activated and the effects of face-up Traps are negated.");
            var negatedBy = engine != null && card.IsFaceUp && (card.Zone == Zone.SpellTrapZone || card.Zone == Zone.FieldZone) ? engine.NegatorOf(card) : null;
            if (negatedBy != null) lines.Add($"Negated by {negatedBy.Name}: the effect of this card does nothing.");

            if (card.Zone == Zone.MonsterZone && card.IsDoomed)
            {
                // Doom.Team is internal to the engine, so the text says "its controller's turns" instead of a player number.
                var doom = card.Doom;
                string source = doom.Source != null ? doom.Source.Name : "a card";
                string countdown = doom.Counting ? "" : " The countdown starts next turn.";
                lines.Add($"Marked by {source}: destroyed at the End Phase after {doom.TurnsLeft} more {Turns(doom.TurnsLeft)} of its controller{(card.Seat.Teammate != null ? "'s team" : "")}.{countdown}");
            }

            // Equip Cards: the monster lists what it wears, the Equip Card says what it is attached to.
            foreach (var equip in card.EquipCards)
                lines.Add($"Equipped with: {equip.Name}{BonusText(equip)}.");
            if (card.EquippedMonster != null && card.Zone == Zone.SpellTrapZone)
                lines.Add($"Equipped to: {card.EquippedMonster.Name}{BonusText(card)}.");

            if (card.Zone == Zone.MonsterZone && card.IsFaceUp && HasFlipEffect(card))
            {
                var negator = FlipNegator(engine);
                if (negator != null) lines.Add($"FLIP effect negated by {negator.Name}.");
            }

            return string.Join("\n", lines);
        }

        private static string Turns(int count) => count == 1 ? "turn" : "turns";

        // " (+1,500 ATK / +500 DEF)", or "" when the Equip Card changes no stat.
        private static string BonusText(Card equip)
        {
            var parts = new List<string>();
            if (equip.EquipAtk != 0) parts.Add($"{(equip.EquipAtk > 0 ? "+" : "")}{equip.EquipAtk:N0} ATK");
            if (equip.EquipDef != 0) parts.Add($"{(equip.EquipDef > 0 ? "+" : "")}{equip.EquipDef:N0} DEF");
            return parts.Count == 0 ? "" : " (" + string.Join(" / ", parts) + ")";
        }

        private static bool HasFlipEffect(Card card) =>
            card.HasFlipEffect || card.Triggers.Any(trigger => trigger.When == TriggerEvent.Flip);

        // A face-up Spell / Trap on the field that negates FLIP effects (Slate Keeper), or null.
        private static Card FlipNegator(IDuelState engine)
        {
            if (engine == null) return null;
            foreach (var team in engine.Teams)
                foreach (var seat in team.Seats)
                    foreach (var card in seat.SpellTrapZones)
                        if (card != null && card.IsFaceUp && card.NegatesFlipEffects) return card;
            return null;
        }
    }
}

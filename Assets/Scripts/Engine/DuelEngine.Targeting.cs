using System.Collections.Generic;
using System.Linq;

namespace DuelChaos.Engine
{
    // "Unaffected by Spell Cards" (Hollow Herald, Copper Wisp: Jad, 2026-11-05, Docs/rules.md).
    public partial class DuelEngine
    {
        // Is a face-up Field Spell with this name on the field? (Cobalt Wisp: the condition of the two cards above.)
        internal bool FieldSpellFaceUp(string name)
        {
            foreach (var seat in TurnOrder)
            {
                var field = seat.FieldSpell;
                if (field != null && field.IsFaceUp && field.Name == name) return true;
            }
            return false;
        }

        // Does this monster ignore what the card "source" does to it? True only for a Spell Card (any speed, any kind) acting on a face-up monster that has the trait
        // while its condition holds. The check order keeps the common case (no trait) at one null test: AuraChange and StatChange call it every frame.
        internal bool IsUnaffectedBy(Card monster, Card source)
        {
            if (monster.UnaffectedBySpellsWith == null || source == null || !source.IsSpellCard) return false;
            return monster.Kind == CardKind.Monster && monster.Zone == Zone.MonsterZone && monster.IsFaceUp
                && FieldSpellFaceUp(monster.UnaffectedBySpellsWith);   // (a monster is never negated: see NegatorOf)
        }

        // "Cannot be targeted" (Slate Sprite: while it is face-up, no Dragon monster can be chosen as a target). Jad, 2026-11-05: every card that makes the player pick 1 monster on the field designates it (attacks, "destroy all" and random picks do not), and only a face-up
        // Dragon is safe. The blocks that pick a monster run their candidates through this; with no shield on the field it returns the same list at the cost of one scan of the Monster Zones.
        internal List<Card> Targetable(List<Card> candidates)
        {
            var shielded = new List<string>(1);
            foreach (var seat in TurnOrder)
                foreach (var card in seat.MonsterZones)
                    if (card != null && card.ShieldedTypeFromTargets != null && card.IsFaceUp) shielded.Add(card.ShieldedTypeFromTargets);
            if (shielded.Count == 0) return candidates;
            return candidates.Where(m => !(m.Kind == CardKind.Monster && m.Zone == Zone.MonsterZone && m.IsFaceUp && shielded.Contains(m.MonsterType))).ToList();
        }
    }
}

using System.Collections.Generic;
using System.Linq;

namespace DuelChaos.Engine
{
    // Things that happen between Battle Phases: Dusk Badger's second Battle Phase and Silver Keeper's summons "at the end of the Battle Phase"
    // (Docs/rules.md, Jad 2026-11-03).
    public partial class DuelEngine
    {

        // Stone Totem: the equipped monster, the monster it battled, and the Sword. Destroyed when the Battle Phase ends (if the Sword is still on its monster).
        private readonly List<KeyValuePair<Card, Card>> battleEndKills = new List<KeyValuePair<Card, Card>>();

        // Both monsters of a battle are known: a Dragon-slaying Equip Card on either one marks the other if it has the Type.
        private void NoteDragonSwords(Card attacker, Card target)
        {
            NoteDragonSwordOf(attacker, target);
            NoteDragonSwordOf(target, attacker);
        }

        private void NoteDragonSwordOf(Card holder, Card other)
        {
            foreach (var equip in holder.Equips)
                if (equip.BattleKillType != null && equip.BattleKillType == other.MonsterType && !battleEndKills.Any(pair => pair.Key == equip && pair.Value == other))
                    battleEndKills.Add(new KeyValuePair<Card, Card>(equip, other));
        }

        private IEnumerator<Prompt> RunBattleEndKills()
        {
            var due = battleEndKills.ToList();
            battleEndKills.Clear();
            foreach (var pair in due)
            {
                Card sword = pair.Key, victim = pair.Value;
                // Jad: the Sword must still be face-up on the monster it was equipped to (and not negated); the victim must still be on the field.
                if (sword.Zone != Zone.SpellTrapZone || sword.EquippedTo == null || sword.EquippedTo.Zone != Zone.MonsterZone || EffectNegated(sword)) continue;
                if (victim.Zone == Zone.MonsterZone) MoveCard(victim, Zone.Graveyard, MoveCause.Destroyed);
            }
            yield break;
        }


    }
}

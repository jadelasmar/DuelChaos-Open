using System;
using System.Collections.Generic;
using System.Linq;

namespace DuelChaos.Engine
{
    // Destroy monsters. Settings: side (whose monsters), count (0 = all of them, otherwise the owner chooses that many),
    // faceUp, monsterType, level (filters), lowestAtk (only the weakest monsters qualify), requiresName (needs that monster on your side),
    // damageBoth (Willow Keeper: both teams then take damage equal to the destroyed monster's ATK on the field), mode2 "exceptSelf" (Cinder Wisp: every
    // other monster of yours).
    public class DestroyMonsters : IEffect, ITargeting
    {
        private readonly EffectSpec spec;
        public DestroyMonsters(EffectSpec spec) { this.spec = spec; }

        public string CheckActivate(DuelEngine engine, Card card)
        {
            if (!string.IsNullOrEmpty(spec.requiresName) &&
                !card.Seat.Team.Monsters.Any(monster => monster.IsFaceUp && monster.Name == spec.requiresName))
                return $"You need a face-up {spec.requiresName} on your side.";
            if (spec.count > 0 && Candidates(engine, card).Count < spec.count)
                return spec.count == 1 ? "There is no monster to destroy." : $"There are not {spec.count} monsters to destroy.";
            return null;
        }

        // Designates exactly 1 monster only when it picks 1 (not "all", not the lowest ATK).
        public List<Card> TargetCandidates(DuelEngine engine, Card card) => spec.count == 1 && !spec.lowestAtk ? Candidates(engine, card) : null;

        public IEnumerator<Prompt> Resolve(DuelEngine engine, Card card)
        {
            var targets = Candidates(engine, card);
            // The player always chooses, even when only one card fits (Docs/rules.md): a unique lowest-ATK monster is not a choice.
            int pick = Math.Min(spec.count, targets.Count);
            if (spec.count > 0 && targets.Count > 0 && !(spec.lowestAtk && targets.Count <= spec.count))
            {
                var prompt = Prompt.ChooseCards(card.Seat, $"Choose {pick} monster(s) to destroy.", targets, pick, pick);
                yield return prompt;
                targets = prompt.ChosenCards;
            }

            foreach (var target in targets.ToList())
            {
                if (target.Zone != Zone.MonsterZone) continue;   // already gone while the effect was resolving
                int attackOnField = target.Attack;   // read before it leaves: in the Graveyard its Equip Cards and Field Spell bonuses are gone (Willow Keeper)
                engine.MoveCard(target, Zone.Graveyard, MoveCause.Destroyed);
                if (spec.damageBoth)   // 2v2: each team's shared pool takes it once
                    foreach (var team in engine.Teams)
                        engine.InflictDamage(team, attackOnField);
            }
        }

        private List<Card> Candidates(DuelEngine engine, Card card)
        {
            var monsters = EffectSides.Monsters(engine, card, spec.side)
                .Where(m => (!spec.faceUp || m.IsFaceUp) && (string.IsNullOrEmpty(spec.monsterType) || m.MonsterType == spec.monsterType) && (spec.level <= 0 || m.Level == spec.level)
                            && (spec.mode2 != "exceptSelf" || m != card))
                .ToList();
            if (spec.count > 0 && !spec.lowestAtk) monsters = engine.Targetable(monsters);   // one that picks designates (Slate Sprite); "all" and the lowest ATK do not
            if (spec.lowestAtk && monsters.Count > 0)
            {
                int lowest = monsters.Min(m => m.Attack);
                monsters = monsters.Where(m => m.Attack == lowest).ToList();
            }
            return monsters;
        }
    }
}

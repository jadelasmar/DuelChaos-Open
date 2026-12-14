using System.Collections.Generic;

namespace DuelChaos.Engine
{
    // "Stone Wisp": when a monster is summoned (the window after the summon), destroy it if its ATK is at least "amount".
    // Setting mode "normalOrFlip": a Special Summon does not count ("excluding Special Summon"). Used in the Summoned window.
    public class DestroySummoned : IEffect
    {
        private readonly EffectSpec spec;
        public DestroySummoned(EffectSpec spec) { this.spec = spec; }

        public string CheckActivate(DuelEngine engine, Card card)
        {
            var window = engine.Window;
            if (window == null || window.Kind != WindowKind.Summoned || window.Subject == null || window.Subject.Zone != Zone.MonsterZone)
                return "There is no summoned monster.";
            if (spec.mode == "normalOrFlip" && window.Summon == SummonKind.Special)
                return "A Special Summon does not count for this card.";
            // Stone Wisp: ATK at least "amount". Umber Herald: ATK at most maxAtk. Willow Golem: per "def", DEF at most maxAtk.
            int value = spec.per == "def" ? window.Subject.Defense : window.Subject.Attack;
            if (spec.maxAtk > 0 ? value > spec.maxAtk : value < spec.amount)
                return spec.maxAtk > 0 ? $"The summoned monster's {(spec.per == "def" ? "DEF" : "ATK")} is above {spec.maxAtk}." : $"The summoned monster's ATK is below {spec.amount}.";
            return null;
        }

        public IEnumerator<Prompt> Resolve(DuelEngine engine, Card card)
        {
            var subject = engine.Window?.Subject;
            if (subject != null && subject.Zone == Zone.MonsterZone)   // it may have left the field while the chain resolved
                engine.MoveCard(subject, Zone.Graveyard, MoveCause.Destroyed);
            yield break;
        }
    }
}

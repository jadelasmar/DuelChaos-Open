using System;

namespace DuelChaos.Engine
{
    // Pale Sprite, Copper Sprite (Card.BattleBonus): a bonus during damage calculation against a monster of one Type or Attribute.
    public sealed class BattleBonusRule
    {
        public int Atk { get; }
        public int Def { get; }
        public string Type { get; }          // a monster of this Type ...
        public string Attribute { get; }     // ... or this Attribute
        public bool AttackingOnly { get; }   // only when this monster is the attacker

        public BattleBonusRule(int atk, int def, string type, string attribute, bool attackingOnly)
        {
            Atk = atk;
            Def = def;
            Type = type;
            Attribute = attribute;
            AttackingOnly = attackingOnly;
        }

        internal bool Applies(Card other, bool attacking)
        {
            if (Atk == 0 && Def == 0) return false;
            if (AttackingOnly && !attacking) return false;
            return (!string.IsNullOrEmpty(Type) && other.MonsterType == Type)
                || (!string.IsNullOrEmpty(Attribute) && string.Equals(other.Attribute, Attribute, StringComparison.OrdinalIgnoreCase));
        }
    }
}

using System.Collections.Generic;

namespace DuelChaos.Engine
{
    // "Frost Sprite" (trigger: your Standby Phase): a token "Umber Harrier" (face-up Attack, Aqua, WATER, Level 1, 500 / 500) comes to your side of the
    // field. Needs a free Monster Zone. (Its other rule, "you cannot Summon any other monster", is the card's lasting rule controllerCannotSummon.)
    public class SummonToken : IEffect
    {
        private readonly EffectSpec spec;
        public SummonToken(EffectSpec spec) { this.spec = spec; }

        public string CheckActivate(DuelEngine engine, Card card) => null;

        public IEnumerator<Prompt> Resolve(DuelEngine engine, Card card)
        {
            if (spec.mode == "owed")   // Cinder Sprite: one token for each monster she destroyed in battle since the last time; "you can": each one is asked
            {
                while (card.TokensOwed > 0 && card.Zone == Zone.MonsterZone)
                {
                    card.TokensOwed--;
                    if (!card.Seat.HasFreeMonsterZone) continue;
                    if (spec.optional)
                    {
                        var ask = Prompt.YesNo(card.Seat, $"Place 1 {spec.name} on your side of the field?");
                        yield return ask;
                        if (!ask.Yes) continue;
                    }
                    engine.CreateToken(card.Seat, spec.name, 1, spec.atk, spec.def, spec.monsterType, spec.attribute, Position.FaceUpAttack);
                }
                yield break;
            }
            if (card.Seat.HasFreeMonsterZone)
                engine.CreateToken(card.Seat, spec.name, 1, spec.atk, spec.def, spec.monsterType, spec.attribute, Position.FaceUpAttack);
            yield break;
        }
    }
}

using System.Linq;
using NUnit.Framework;
using static DuelChaos.Engine.Tests.TestUtil;

namespace DuelChaos.Engine.Tests
{
    // Jad, 2026-10-20: "all cards should follow Iron Beacon": a change of ATK / DEF reaches the screen in steps, in the order of the other messages. A monster that gains +300
    // for each of 3 removed cards (Bazoo) shows +300, +600, +900, and Iron Beacon follows its hand one card at a time.
    public class StatStepTests
    {
        private static readonly EffectSpec[] IronBeacon = { new EffectSpec { block = "StatPassive", atk = 300, def = 300, per = "cardsInHand" } };

        private static Card Monster(string name, int attack, EffectSpec[] specs = null, int defense = 1000)
        {
            var card = new Card(name, 4, attack, defense);
            if (specs != null)
            {
                Assert.IsTrue(EffectRegistry.ApplyTraits(card, specs), name + " does not build.");
                var own = specs.Where(spec => !EffectRegistry.IsTrait(spec)).ToList();
                if (own.Count > 0) card.Effect = EffectRegistry.Create(own);
            }
            return card;
        }

        [Test]
        public void IronBeacon_FollowsItsHandOneCardAtATime()
        {
            var muka = Monster("Iron Beacon", 600, IronBeacon);
            var engine = OneVsOne(new[] { muka }, new Card[0]);
            var seat = engine.TurnOrder[0];
            ToMonsterZone(engine, muka);
            int before = engine.Log.Count;
            int startAttack = muka.Attack;

            engine.MoveCard(seat.Hand[0], Zone.Graveyard);
            engine.MoveCard(seat.Hand[0], Zone.Graveyard);

            var steps = engine.Log.Skip(before).OfType<StatsChangedMessage>().Where(m => m.Card == muka).ToList();
            Assert.AreEqual(2, steps.Count, "One step for each card that left the hand.");
            Assert.AreEqual(startAttack - 300, steps[0].ToAttack);
            Assert.AreEqual(startAttack - 600, steps[1].ToAttack);
        }
    }
}

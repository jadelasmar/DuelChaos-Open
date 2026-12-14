using NUnit.Framework;
using static DuelChaos.Engine.Tests.TestUtil;

namespace DuelChaos.Engine.Tests
{
    // A question that comes BEFORE anything happened (the Tribute of a summon, the cost of an activation) can be cancelled.
    public class CancelTests
    {
        [Test]
        public void TributeSummon_Cancel_ChangesNothing_AndAnotherSummonWorks()
        {
            var big = new Card("Big", level: 5, attack: 2000);
            var small = new Card("Small", level: 4, attack: 1000);
            var tribute = new Card("Tribute", level: 4, attack: 500);
            var engine = OneVsOne(new[] { big, small, tribute }, new Card[0]);
            ToHand(engine, big);
            ToHand(engine, small);
            ToMonsterZone(engine, tribute);

            engine.NormalSummon(big);
            Assert.IsTrue(engine.PendingPrompt.CanCancel);
            engine.CancelPrompt();

            Assert.IsNull(engine.PendingPrompt);
            Assert.AreEqual(Zone.Hand, big.Zone);
            Assert.AreEqual(Zone.MonsterZone, tribute.Zone, "The tribute stays.");

            engine.NormalSummon(small);   // the normal summon of the turn is still there
            Assert.AreEqual(Zone.MonsterZone, small.Zone);
        }

        [Test]
        public void CostPrompt_Cancel_NothingIsPaid()
        {
            var spell = new Card("Costly", EffectRegistry.Create(new[] { new EffectSpec { block = "ChangeLife", side = "opponent", mode = "damage", amount = 500, costLife = 1000, costDiscard = 1 } }));
            var engine = OneVsOne(new[] { spell }, new Card[0]);
            ToHand(engine, spell);
            int hand = engine.ActiveSeat.Hand.Count;

            engine.Activate(spell);
            Assert.AreEqual(PromptType.ChooseCards, engine.PendingPrompt.Type);
            Assert.IsTrue(engine.PendingPrompt.CanCancel);
            engine.CancelPrompt();

            Assert.AreEqual(8000, engine.Teams[0].LifePoints, "No life points were paid.");
            Assert.AreEqual(hand, engine.ActiveSeat.Hand.Count);
            Assert.AreEqual(Zone.Hand, spell.Zone);
            Assert.AreEqual(0, engine.Chain.Count);
        }

        [Test]
        public void ChoiceDuringResolution_CannotBeCancelled()
        {
            var spell = new Card("Destroy one", EffectRegistry.Create(new[] { new EffectSpec { block = "DestroyMonsters", side = "opponent", count = 2 } }));   // picks 2: not a recorded target (Docs/rules.md 12.34), so the pick is made during resolution
            var a = new Card("A");
            var b = new Card("B");
            var engine = OneVsOne(new[] { spell }, new[] { a, b });
            ToMonsterZone(engine, a);
            ToMonsterZone(engine, b);
            ToHand(engine, spell);

            engine.Activate(spell);
            Assert.IsFalse(engine.PendingPrompt.CanCancel, "The card is already activated: no way back.");
            Assert.Throws<System.InvalidOperationException>(() => engine.CancelPrompt());
        }
    }
}

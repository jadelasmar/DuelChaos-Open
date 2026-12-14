using System.Linq;
using NUnit.Framework;
using static DuelChaos.Engine.Tests.TestUtil;

namespace DuelChaos.Engine.Tests
{
    // Batch (2026-10-18): Rust Herald, Ember Keeper, Dusk Beacon. The settings below are the same as in cards.json.
    public class FlipReturnToHandTests
    {
        private static readonly EffectSpec[] EmberKeeper = { new EffectSpec { block = "ReturnToHand", side = "all", count = 2, optional = true, trigger = "flip" } };

        private static Card Monster(string name, int attack, int defense = 1000, EffectSpec[] specs = null, int level = 4)
        {
            var card = new Card(name, level, attack, defense);
            if (specs != null)
            {
                Assert.IsTrue(EffectRegistry.ApplyTraits(card, specs), name + " does not build.");
                var activation = specs.Where(s => !EffectRegistry.IsTrait(s)).ToList();
                if (activation.Count > 0) card.Effect = EffectRegistry.Create(activation);
                var window = CardTrigger.ParseWindow(specs.Select(s => s.window).FirstOrDefault(w => !string.IsNullOrEmpty(w)));
                if (window != null) { card.ActivationWindow = window; card.WindowSeat = specs.Select(s => s.windowSeat).FirstOrDefault(w => !string.IsNullOrEmpty(w)); }
            }
            return card;
        }

        private static void Choose(DuelEngine engine, params Card[] cards)
        {
            var offered = engine.PendingPrompt.Cards.ToList();
            engine.AnswerCards(cards.Select(c => offered.IndexOf(c)).ToArray());
        }

        // ---------- Ember Keeper ----------

        [Test]
        public void EmberKeeper_Flip_ReturnsUpToTwoMonstersFromTheFieldToTheirOwnersHands()
        {
            var soldier = Monster("Ember Keeper", 750, 500, EmberKeeper, 2);
            var mine = Monster("Mine", 1000);
            var foeA = Monster("Foe A", 1500);
            var foeB = Monster("Foe B", 1800);
            var engine = OneVsOne(new[] { soldier, mine }, new[] { foeA, foeB });
            ToMonsterZone(engine, soldier, Position.FaceDownDefense);
            ToMonsterZone(engine, mine);
            ToMonsterZone(engine, foeA);
            ToMonsterZone(engine, foeB, Position.FaceDownDefense);

            engine.FlipSummon(soldier);
            CollectionAssert.AreEquivalent(new[] { soldier, mine, foeA, foeB }, engine.PendingPrompt.Cards, "Any monster on the field, face-down ones and itself too.");
            Choose(engine, foeA, foeB);

            Assert.AreEqual(Zone.Hand, foeA.Zone);
            Assert.AreEqual(Zone.Hand, foeB.Zone);
            Assert.AreSame(engine.TurnOrder[1], foeA.Seat, "To the hand of its owner.");
            Assert.AreEqual(Zone.MonsterZone, mine.Zone);
        }

        [Test]
        public void EmberKeeper_Flip_YouMayChooseFewerOrNone()
        {
            var soldier = Monster("Ember Keeper", 750, 500, EmberKeeper, 2);
            var foeA = Monster("Foe A", 1500);
            var engine = OneVsOne(new[] { soldier }, new[] { foeA });
            ToMonsterZone(engine, soldier, Position.FaceDownDefense);
            ToMonsterZone(engine, foeA);

            engine.FlipSummon(soldier);
            engine.AnswerCards();   // "you can": none

            Assert.AreEqual(Zone.MonsterZone, foeA.Zone);
            Assert.AreEqual(Zone.MonsterZone, soldier.Zone);
        }
    }
}

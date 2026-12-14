using System.Linq;
using NUnit.Framework;
using static DuelChaos.Engine.Tests.TestUtil;

namespace DuelChaos.Engine.Tests
{
    // The rules of costs (pay life points, offer a Tribute) and of the ignition effects of monsters, tested with made-up fixture cards.
    public class CostEffectTests
    {
        // ---------- The settings of the batch ----------

        // A plain ignition effect with a Tribute cost (500 damage). A made-up fixture: the rules of ignition effects and costs are tested here
        // with it; the real cards that use these rules are tested in TriggerEffectTests (and in the files of the next batches).
        private static readonly EffectSpec[] IgnitionDamage = { new EffectSpec { block = "ChangeLife", side = "opponent", mode = "damage", amount = 500, costTribute = 1 } };

        // A made-up spell that costs 1000 life points and shows the opponent's face-down cards (a cost that can be negated).
        private static readonly EffectSpec[] LifeCostReveal = { new EffectSpec { block = "RevealFaceDown", side = "opponent", costLife = 1000 } };

        private static Card Spell(string name, params EffectSpec[] specs) => new Card(name, EffectRegistry.Create(specs));
        private static Card Ignition(string name, int attack, EffectSpec[] specs) => new Card(name, 4, attack, 1000) { Effect = EffectRegistry.Create(specs) };
        private static Card Plain(string name, int attack = 1000, int level = 4, string type = null) => new Card(name, level, attack, 1000) { MonsterType = type };
        private static Card Counter() => new Card("Counter", new NegatePrevious(), CardKind.CounterTrap);

        private static void Choose(DuelEngine engine, params Card[] cards)
        {
            var offered = engine.PendingPrompt.Cards.ToList();
            engine.AnswerCards(cards.Select(c => offered.IndexOf(c)).ToArray());
        }

        // The opponent answers a response window by negating with its counter trap.
        private static void NegateWith(DuelEngine engine, Card counter)
        {
            Assert.IsNotNull(engine.PendingPrompt);
            Assert.IsTrue(engine.PendingPrompt.IsResponse, "A response window was expected: " + engine.PendingPrompt);
            Choose(engine, counter);
            while (engine.PendingPrompt != null && engine.PendingPrompt.IsResponse) engine.Pass();   // nobody else responds
        }

        // ---------- Ignition effects of monsters ----------

        [Test]
        public void Ignition_NeedsAFaceUpMonster_InYourOwnMainPhase()
        {
            var ignition = Ignition("Ignition Monster", 1400, IgnitionDamage);
            var engine = OneVsOne(new[] { ignition }, new Card[0]);
            ToMonsterZone(engine, ignition, Position.FaceDownDefense);
            StringAssert.Contains("face-up", engine.CheckActivate(ignition));

            engine.SetPosition(ignition, Position.FaceUpAttack);
            Assert.IsNull(engine.CheckActivate(ignition));

            GoTo(engine, Phase.Battle);
            StringAssert.Contains("Main Phase", engine.CheckActivate(ignition));
        }

        [Test]
        public void NegatedIgnitionEffect_StillCostsTheTribute_ButDoesNothing()
        {
            var ignition = Ignition("Ignition Monster", 1400, IgnitionDamage);
            var other = Plain("Other");
            var counter = Counter();
            var engine = OneVsOne(new[] { ignition, other }, new[] { counter });
            ToMonsterZone(engine, ignition); ToMonsterZone(engine, other);
            ToSpellTrapZone(engine, counter, faceUp: false);

            engine.Activate(ignition);
            Choose(engine, other);   // the cost is paid before the activation is declared
            NegateWith(engine, counter);

            Assert.AreEqual(Zone.Graveyard, other.Zone, "The cost stays paid.");
            Assert.AreEqual(8000, engine.Teams[1].LifePoints, "The negated effect does nothing.");
        }

        // ---------- Discard costs ----------

        // ---------- Pay life points ----------

        [Test]
        public void LifeCost_IsPaidFirst_NeedsMoreLifeThanTheCost_AndStaysPaidWhenNegated()
        {
            var seal = Spell("Life Cost Spell", LifeCostReveal);
            var counter = Counter();
            var engine = OneVsOne(new[] { seal }, new[] { counter });
            ToHand(engine, seal);
            engine.DebugSetLifePoints(engine.Teams[0], 1000);
            StringAssert.Contains("more than 1000", engine.CheckActivate(seal));

            engine.DebugSetLifePoints(engine.Teams[0], 5000);
            ToSpellTrapZone(engine, counter, faceUp: false);
            var hidden = Plain("Hidden");
            engine.DebugPlace(hidden, engine.TurnOrder[1], Zone.MonsterZone, Position.FaceDownDefense);

            engine.Activate(seal);
            Assert.AreEqual(4000, engine.Teams[0].LifePoints, "The cost is paid before the opponent can respond.");
            NegateWith(engine, counter);
            Assert.AreEqual(4000, engine.Teams[0].LifePoints, "Negated: the cost is not given back.");
            Assert.IsNull(engine.PendingPrompt, "Negated: the cards were not shown.");
            Assert.IsFalse(hidden.IsFaceUp);
        }

        // ---------- Lunar Harrier, Iron Herald, Ashen Sprite ----------

    }
}

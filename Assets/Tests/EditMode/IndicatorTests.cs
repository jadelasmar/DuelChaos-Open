using System.Linq;
using NUnit.Framework;
using static DuelChaos.Engine.Tests.TestUtil;
using DuelChaos.Tests.Support;

namespace DuelChaos.Engine.Tests
{
    // What the screen needs to show "this effect is working" (git history: Docs/card-tests.csv, Jad's notes on Slate Keeper, Jade Totem, Swords, Hollow Mantle):
    // the engine tells who negated what, who marked a monster, and why a set card was not offered.
    public class IndicatorTests
    {
        private static readonly EffectSpec[] JadeTotem = { new EffectSpec { block = "DoomsAttacker", turns = 2, exceptType = "Machine" } };
        private static readonly EffectSpec[] FlipGain = { new EffectSpec { block = "ChangeLife", side = "you", mode = "gain", amount = 500, trigger = "flip" } };

        private static Card FlipEffectNegator()
        {
            var card = new Card("Slate Keeper", new ContinuousOnly(), CardKind.Trap) { Continuous = true };
            Assert.IsTrue(EffectRegistry.ApplyTraits(card, new[] { new EffectSpec { block = "NegatesFlipEffects" } }));
            return card;
        }

        private static Card FlipMonster()
        {
            var flipper = new Card("Flipper", 4, 1000, 1000);
            Assert.IsTrue(EffectRegistry.ApplyTraits(flipper, FlipGain));
            return flipper;
        }

        [Test]
        public void SlateKeeper_TellsWhichFlipEffectItNegated_ButNotForAMonsterWithoutOne()
        {
            var command = FlipEffectNegator();
            var flipper = FlipMonster();
            var plain = new Card("Plain", 4, 1000, 1000);
            var engine = OneVsOne(new[] { flipper, plain }, new[] { command });
            ToSpellTrapZone(engine, command, faceUp: true);
            ToMonsterZone(engine, flipper, Position.FaceDownDefense);
            ToMonsterZone(engine, plain, Position.FaceDownDefense);

            engine.FlipSummon(plain);
            Assert.IsFalse(engine.Log.OfType<EffectNegatedMessage>().Any(), "A monster without a FLIP effect needs no message.");
            engine.FlipSummon(flipper);

            var negated = engine.Log.OfType<EffectNegatedMessage>().Single();
            Assert.AreSame(command, negated.Source);
            Assert.AreSame(flipper, negated.Negated);
        }

        [Test]
        public void JadeTotem_MarkedAttackerKnowsTheCountdownAndTheScorpion()
        {
            var scorpion = new Card("Jade Totem", 1, 250, 300) { MonsterType = "Machine" };
            Assert.IsTrue(EffectRegistry.ApplyTraits(scorpion, JadeTotem));
            var attacker = new Card("Attacker", 4, 1500, 1000) { MonsterType = "Beast" };
            var engine = OneVsOne(new[] { scorpion }, new[] { attacker });
            ToMonsterZone(engine, scorpion);
            ToMonsterZone(engine, attacker);

            NextTurn(engine, Phase.Battle);
            engine.Attack(attacker, scorpion);

            Assert.AreEqual(2, attacker.Doom.TurnsLeft, "Two of its team's turns to go.");
            Assert.AreSame(scorpion, attacker.Doom.Source, "The viewer names the Jade Totem, even though it is in the Graveyard now.");
            Assert.IsFalse(attacker.Doom.Counting, "The countdown is not shown in the turn of the attack.");

            engine.GoToPhase(Phase.End);   // the End Phase of the attack turn: the countdown starts for the screen
            Assert.IsTrue(attacker.Doom.Counting, "It shows from the next turn on.");
            Assert.AreEqual(2, attacker.Doom.TurnsLeft, "The attack turn itself is not one of the two turns.");
        }

        [Test]
        public void ASetCardThatIsNotOffered_SaysWhy()
        {
            var trap = HiddenInfoCards.NotReadyTrap();
            var target = new Card("Target", 4, 1000, 1000);
            var attacker = new Card("Attacker", 4, 1500, 1000);
            var engine = OneVsOne(new[] { trap, target }, new[] { attacker });
            ToMonsterZone(engine, target);
            ToSpellTrapZone(engine, trap, faceUp: false);
            ToMonsterZone(engine, attacker);

            NextTurn(engine, Phase.Battle);
            engine.Attack(attacker, target);

            var note = engine.Log.OfType<CardNotUsableMessage>().Single();
            Assert.AreSame(trap, note.Card);
            Assert.AreEqual(HiddenInfoCards.NotReadyReason, note.Reason);
        }

        [Test]
        public void ASetCardForAnotherWindow_IsNotExplained()
        {
            var trap = HiddenInfoCards.NotReadyTrap();
            var attacker = new Card("Attacker", 4, 1500, 1000);
            var target = new Card("Target", 4, 1000, 1000);
            var engine = OneVsOne(new[] { trap, target }, new[] { attacker });
            ToMonsterZone(engine, target);
            ToSpellTrapZone(engine, trap, faceUp: false);
            ToMonsterZone(engine, attacker);

            // Player 1 attacks (turn 3, so Battle is allowed): its own trap waits for the FOE's attack only.
            NextTurn(engine);
            NextTurn(engine, Phase.Battle);
            engine.Attack(target, attacker);
            Assert.IsFalse(engine.Log.OfType<CardNotUsableMessage>().Any(), "The trap waits for an attack of the opponent; its owner's own attack is not its moment.");
        }
    }
}

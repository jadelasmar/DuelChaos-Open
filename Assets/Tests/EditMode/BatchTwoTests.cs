using System.Linq;
using NUnit.Framework;
using static DuelChaos.Engine.Tests.TestUtil;

namespace DuelChaos.Engine.Tests
{
    // Jad's deck, batch 2: Quiet Golem, Night Totem, Slate Crane (built earlier), Silver Crane, Frost Beacon,
    // Opal Warden, Dusk Sprite, Willow Beacon, Azure Beacon (control change, removed from play).
    // The settings below are the same as in cards.json.
    public class BatchTwoTests
    {
        private static readonly EffectSpec[] QuietGolem = { new EffectSpec { block = "AttacksPerTurn", amount = 2 } };
        private static readonly EffectSpec[] NightTotem = { new EffectSpec { block = "ChangeMonsterPosition", side = "opponent", count = 1, mode = "attack" } };
        private static readonly EffectSpec[] SlateCrane = { new EffectSpec { block = "DrawCards", side = "you", amount = 3, discard = 2 } };
        private static readonly EffectSpec[] Gearfried = { new EffectSpec { block = "DestroysEquips" } };
        private static readonly EffectSpec[] OpalWarden = { new EffectSpec { block = "TakeControl", mode = "turn" } };
        private static readonly EffectSpec[] DuskSprite = { new EffectSpec { block = "SwitchControl", trigger = "flip" } };
        private static readonly EffectSpec[] DuskMantle = { new EffectSpec { block = "Equip", atk = 500, def = 500, per = "spellTrapOnYourSide" } };
        private static readonly EffectSpec[] FlipGain = { new EffectSpec { block = "ChangeLife", side = "you", mode = "gain", amount = 500, trigger = "flip" } };

        private static Card Monster(string name, int attack, EffectSpec[] specs = null, int defense = 1000)
        {
            var card = new Card(name, 4, attack, defense);
            if (specs != null)
            {
                Assert.IsTrue(EffectRegistry.ApplyTraits(card, specs), name + " does not build.");
                var activation = specs.Where(spec => !EffectRegistry.IsTrait(spec)).ToList();
                if (activation.Count > 0) card.Effect = EffectRegistry.Create(activation);
            }
            return card;
        }

        private static Card Spell(string name, EffectSpec[] specs, CardKind kind = CardKind.Spell) => new Card(name, EffectRegistry.Create(specs), kind);
        private static Card Counter() => new Card("Counter", new NegatePrevious(), CardKind.CounterTrap);

        private static void Choose(DuelEngine engine, params Card[] cards)
        {
            var offered = engine.PendingPrompt.Cards.ToList();
            engine.AnswerCards(cards.Select(c => offered.IndexOf(c)).ToArray());
        }

        private static void NegateWith(DuelEngine engine, Card counter)
        {
            Assert.IsTrue(engine.PendingPrompt.IsResponse, "A response window was expected.");
            Choose(engine, counter);
            while (engine.PendingPrompt != null && engine.PendingPrompt.IsResponse) engine.Pass();
        }

        // ---------- Quiet Golem ----------

        [Test]
        public void QuietGolem_AttacksTwiceInOneBattlePhase_ButNotThreeTimes()
        {
            var knight = Monster("Quiet Golem", 1000, QuietGolem);
            var engine = OneVsOne(new[] { knight }, new Card[0]);
            ToMonsterZone(engine, knight);
            NextTurn(engine);
            NextTurn(engine, Phase.Battle);

            engine.DirectAttack(knight);
            engine.DirectAttack(knight);

            Assert.AreEqual(6000, engine.Teams[1].LifePoints);
            Assert.Throws<System.InvalidOperationException>(() => engine.DirectAttack(knight));
        }

        // ---------- Night Totem ----------

        [Test]
        public void NightTotem_FlipsAFaceDownMonsterIntoAttack_AndItsFlipEffectStarts()
        {
            var stop = Spell("Night Totem", NightTotem);
            var flipper = Monster("Flipper", 1000, FlipGain);
            var engine = OneVsOne(new[] { stop }, new[] { flipper });
            ToMonsterZone(engine, flipper, Position.FaceDownDefense);
            ToHand(engine, stop);

            engine.Activate(stop);
            Choose(engine, flipper);   // the player always chooses (Docs/rules.md 12.17)

            Assert.AreEqual(Position.FaceUpAttack, flipper.Position);
            Assert.AreEqual(8500, engine.Teams[1].LifePoints, "The FLIP effect of the monster is activated.");
        }

        // ---------- Slate Crane ----------

        [Test]
        public void SlateCrane_Draws3_ThenYouDiscard2()
        {
            var charity = Spell("Slate Crane", SlateCrane);
            var engine = OneVsOne(new[] { charity }, new Card[0]);
            ToHand(engine, charity);
            var seat = engine.ActiveSeat;
            int hand = seat.Hand.Count;

            engine.Activate(charity);
            Assert.AreEqual(hand + 2, seat.Hand.Count, "Hand - the Spell + 3 drawn.");
            Assert.AreEqual(PromptType.ChooseCards, engine.PendingPrompt.Type);
            engine.AnswerCards(0, 1);

            Assert.AreEqual(hand, seat.Hand.Count);
            Assert.AreEqual(3, seat.Graveyard.Count, "The Spell and the 2 discarded cards.");
        }

        // ---------- Silver Crane ----------

        [Test]
        public void Gearfried_DestroysAnyEquipCard_AtOnce()
        {
            var gearfried = Monster("Silver Crane", 1800, Gearfried);
            var power = Spell("Dusk Mantle", DuskMantle);
            var engine = OneVsOne(new[] { gearfried, power }, new Card[0]);
            ToMonsterZone(engine, gearfried);
            ToHand(engine, power);

            engine.Activate(power);
            Choose(engine, gearfried);

            Assert.AreEqual(Zone.Graveyard, power.Zone);
            Assert.IsNull(power.EquippedTo);
            Assert.AreEqual(1800, gearfried.Attack, "No bonus: the Equip Card is gone.");
        }

        // ---------- Frost Beacon ----------

        // The view needs these facts to animate: where a card really comes from, and the order of the steps.
        // ---------- Opal Warden ----------

        [Test]
        public void OpalWarden_TakesAMonsterUntilTheEndOfYourTurn()
        {
            var heart = Spell("Opal Warden", OpalWarden);
            var victim = Monster("Victim", 1500);
            var engine = OneVsOne(new[] { heart }, new[] { victim });
            var mine = engine.TurnOrder[0];
            var theirs = engine.TurnOrder[1];
            ToMonsterZone(engine, victim, Position.FaceDownDefense);   // regardless of position
            ToHand(engine, heart);

            engine.Activate(heart);
            Choose(engine, victim);
            Assert.AreSame(mine, victim.Seat);
            Assert.IsTrue(mine.Monsters.Contains(victim));
            Assert.AreSame(theirs, victim.Owner);

            EndTurn(engine);
            Assert.AreSame(theirs, victim.Seat, "Back to its owner at the end of the turn.");
            Assert.IsTrue(theirs.Monsters.Contains(victim));
        }

        [Test]
        public void OpalWarden_ADestroyedMonsterGoesToItsOwnersGraveyard_AndNegationDoesNothing()
        {
            var heart = Spell("Opal Warden", OpalWarden);
            var heart2 = Spell("Opal Warden 2", OpalWarden);
            var victim = Monster("Victim", 1500);
            var counter = Counter();
            var engine = OneVsOne(new[] { heart, heart2 }, new[] { victim, counter });
            var theirs = engine.TurnOrder[1];
            ToMonsterZone(engine, victim);
            ToSpellTrapZone(engine, counter, faceUp: false);
            ToHand(engine, heart);
            ToHand(engine, heart2);

            engine.Activate(heart);
            Choose(engine, victim);   // the target is chosen with the activation (Docs/rules.md 12.34)
            NegateWith(engine, counter);
            Assert.AreSame(theirs, victim.Seat, "Negated: nothing happens.");

            engine.Activate(heart2);
            Choose(engine, victim);
            engine.MoveCard(victim, Zone.Graveyard, MoveCause.Destroyed);
            Assert.Contains(victim, theirs.Graveyard);
        }

        // ---------- Dusk Sprite ----------

        [Test]
        public void DuskSprite_FlipSwitchesControlWithAnOpposingMonster()
        {
            var invader = Monster("Dusk Sprite", 1350, DuskSprite, 1700);
            var target = Monster("Target", 2000);
            var engine = OneVsOne(new[] { invader }, new[] { target });
            var mine = engine.TurnOrder[0];
            var theirs = engine.TurnOrder[1];
            ToMonsterZone(engine, invader, Position.FaceDownDefense);
            ToMonsterZone(engine, target);

            engine.FlipSummon(invader);
            Choose(engine, target);

            Assert.AreSame(theirs, invader.Seat);
            Assert.AreSame(mine, target.Seat);
            Assert.IsTrue(mine.Monsters.Contains(target));
            Assert.IsTrue(theirs.Monsters.Contains(invader));
            Assert.AreSame(mine, invader.Owner, "Switching control does not change the owner.");
        }

        [Test]
        public void DuskSprite_CanNotSwitchInTheBattlePhase()
        {
            var invader = Monster("Dusk Sprite", 1350, DuskSprite, 1700);
            var attacker = Monster("Attacker", 100);
            var engine = OneVsOne(new[] { invader }, new[] { attacker });
            ToMonsterZone(engine, invader, Position.FaceDownDefense);
            ToMonsterZone(engine, attacker);

            NextTurn(engine, Phase.Battle);
            engine.Attack(attacker, invader);   // it is flipped by the attack, in the Battle Phase

            Assert.AreSame(engine.TurnOrder[0], invader.Seat, "The effect can not be activated during the Battle Phase.");
            Assert.AreSame(engine.TurnOrder[1], attacker.Seat);
        }
    }
}

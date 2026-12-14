using System.Linq;
using NUnit.Framework;
using static DuelChaos.Engine.Tests.TestUtil;

namespace DuelChaos.Engine.Tests
{
    // Stop 2, part 2: Dusk Badger (a second Battle Phase), Silver Keeper (a summon at the end of the Battle Phase),
    // Cinder Sprite (an ATK count, a Tribute to attack, a token at the end of her controller's turn). Jad's rulings of 2026-11-03 are in Docs/rules.md
    public class Stop2BattleCardsTests
    {
        private static Card Plain(string name, int attack = 1000, string type = "Warrior", int level = 4) => new Card(name, level, attack, 1000) { MonsterType = type };

        private static void Choose(DuelEngine engine, params Card[] cards)
        {
            var offered = engine.PendingPrompt.Cards.ToList();
            engine.AnswerCards(cards.Select(c => offered.IndexOf(c)).ToArray());
        }

        private static void PassAll(DuelEngine engine)
        {
            while (engine.PendingPrompt != null) engine.Pass();
        }

        private static Seat Foe(DuelEngine engine) => engine.Teams[1].Seats[0];

        // The first player's turn 3 (the first turn in which attacks are allowed for him / her), in Main Phase 1.
        private static void ToMyTurnThree(DuelEngine engine)
        {
            NextTurn(engine);
            NextTurn(engine);
        }

        // ---------- Cinder Sprite ----------

        // A Level 7 Insect: +200 ATK for every face-up Insect on the field (StatPassive "faceUpType"), and it attacks only by offering another monster (AttackNeedsTribute).
        private static Card SwarmLeader()
        {
            var card = new Card("Swarm Leader", 7, 2200, 2400) { MonsterType = "Insect", IsEffectMonster = true };
            Assert.IsTrue(EffectRegistry.ApplyTraits(card, new[]
            {
                new EffectSpec { block = "StatPassive", atk = 200, per = "faceUpType", monsterType = "Insect" },
                new EffectSpec { block = "AttackNeedsTribute" },
            }));
            return card;
        }

        [Test]
        public void StatPassive_PerFaceUpType_Gets200AtkForEveryFaceUpInsect_OnEitherSide_ItselfIncluded()
        {
            var queen = SwarmLeader();
            var myBug = Plain("My Insect", 500, "Insect");
            var foeBug = Plain("Foe Insect", 500, "Insect");
            var hiddenBug = Plain("Face-down Insect", 500, "Insect");
            var warrior = Plain("Warrior", 500);
            var engine = OneVsOne(new[] { queen, myBug, hiddenBug, warrior }, new Card[0]);
            ToMonsterZone(engine, queen);
            Assert.AreEqual(2400, queen.Attack, "2200 + 200 for herself");

            engine.DebugPlace(foeBug, Foe(engine), Zone.MonsterZone);
            Assert.AreEqual(2600, queen.Attack, "an opposing Insect counts");
            ToMonsterZone(engine, myBug);
            Assert.AreEqual(2800, queen.Attack);
            ToMonsterZone(engine, hiddenBug, Position.FaceDownDefense);
            ToMonsterZone(engine, warrior);
            Assert.AreEqual(2800, queen.Attack, "a face-down monster and a non-Insect do not count");
        }

        [Test]
        public void AttackNeedsTribute_CannotAttackWithoutOfferingAnotherMonsterAsATribute()
        {
            var queen = SwarmLeader();
            var fodder = Plain("Fodder");
            var foe = Plain("Foe", 500);
            var engine = OneVsOne(new[] { queen, fodder }, new Card[0]);
            ToMyTurnThree(engine);
            ToMonsterZone(engine, queen);
            engine.DebugPlace(foe, Foe(engine), Zone.MonsterZone);
            engine.GoToPhase(Phase.Battle);
            StringAssert.Contains("Tribute", engine.CheckAttack(queen, foe), "no other monster to offer");

            ToMonsterZone(engine, fodder);
            Assert.IsNull(engine.CheckAttack(queen, foe));
            engine.Attack(queen, foe);
            Choose(engine, fodder);
            PassAll(engine);

            Assert.AreEqual(Zone.Graveyard, fodder.Zone, "the Tribute is paid when the attack is declared");
        }
    }
}

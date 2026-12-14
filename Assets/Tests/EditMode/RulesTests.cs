using System;
using NUnit.Framework;
using static DuelChaos.Engine.Tests.TestUtil;   // lets us call MakeDeck(...) instead of TestUtil.MakeDeck(...)

namespace DuelChaos.Engine.Tests
{
    // Milestone 2: summon / set / position / attack rules and their "why not" reasons.
    public class RulesTests
    {
        // ---------- Normal summon / set ----------

        [Test]
        public void NormalSummon_OnlyOncePerTurn()
        {
            var a = new Card("A");
            var b = new Card("B");
            var engine = OneVsOne(new[] { a, b }, new Card[0]);
            ToHand(engine, a);
            ToHand(engine, b);
            GoTo(engine, Phase.Main1);

            engine.NormalSummon(a);

            Assert.AreEqual(Zone.MonsterZone, a.Zone);
            Assert.AreEqual(Position.FaceUpAttack, a.Position);
            StringAssert.Contains("already", engine.CheckNormalSummon(b));
            StringAssert.Contains("already", engine.CheckSet(b));
            Assert.Throws<InvalidOperationException>(() => engine.NormalSummon(b));
        }

        [Test]
        public void NormalSummon_OutsideMainPhase_IsRefused()
        {
            var a = new Card("A");
            var engine = OneVsOne(new[] { a }, new Card[0]);
            ToHand(engine, a);

            GoTo(engine, Phase.Battle);
            StringAssert.Contains("Main Phase", engine.CheckNormalSummon(a));
        }

        [Test]
        public void HighLevelMonster_NeedsTribute()
        {
            var small = new Card("Small");
            var big = new Card("Big", level: 5, attack: 2000);
            var engine = OneVsOne(new[] { small, big }, new Card[0]);
            ToHand(engine, small);
            ToHand(engine, big);
            GoTo(engine, Phase.Main1);
            StringAssert.Contains("needs 1 tribute", engine.CheckNormalSummon(big));   // nothing to tribute yet
            engine.NormalSummon(small);

            NextTurn(engine);   // opponent's turn
            NextTurn(engine);   // our turn again

            StringAssert.Contains("needs 1 tribute", engine.CheckNormalSummon(big, new Card[0]));
            engine.NormalSummon(big, new[] { small });

            Assert.AreEqual(Zone.MonsterZone, big.Zone);
            Assert.AreEqual(Zone.Graveyard, small.Zone);
        }

        // ---------- Positions ----------

        [Test]
        public void ChangePosition_NotOnSummonTurn_AndOncePerTurn()
        {
            var a = new Card("A");
            var engine = OneVsOne(new[] { a }, new Card[0]);
            ToHand(engine, a);
            GoTo(engine, Phase.Main1);
            engine.NormalSummon(a);

            StringAssert.Contains("summoned this turn", engine.CheckChangePosition(a));

            NextTurn(engine);
            NextTurn(engine);
            engine.ChangePosition(a);

            Assert.AreEqual(Position.FaceUpDefense, a.Position);
            StringAssert.Contains("already changed", engine.CheckChangePosition(a));
        }

        [Test]
        public void FlipSummon_NotOnSetTurn()
        {
            var a = new Card("A");
            var engine = OneVsOne(new[] { a }, new Card[0]);
            ToHand(engine, a);
            GoTo(engine, Phase.Main1);
            engine.Set(a);

            Assert.AreEqual(Position.FaceDownDefense, a.Position);
            StringAssert.Contains("set this turn", engine.CheckFlipSummon(a));
            StringAssert.Contains("flip summon", engine.CheckChangePosition(a));

            NextTurn(engine);
            NextTurn(engine);
            engine.FlipSummon(a);

            Assert.AreEqual(Position.FaceUpAttack, a.Position);
        }

        // ---------- Battle ----------

        [Test]
        public void Battle_AttackRules_AndDamage()
        {
            var strong = new Card("Strong", attack: 1500);
            var weak = new Card("Weak", attack: 1000);
            var engine = OneVsOne(new[] { strong }, new[] { weak });
            ToHand(engine, strong);
            ToHand(engine, weak);

            // Turn 1 (Team1): summon, but no attacks on the first turn.
            GoTo(engine, Phase.Main1);
            engine.NormalSummon(strong);
            GoTo(engine, Phase.Battle);
            StringAssert.Contains("first turn", engine.CheckDirectAttack(strong));

            // Turn 2 (Team2): summon the weak monster.
            NextTurn(engine);
            engine.NormalSummon(weak);

            // Turn 3 (Team1): direct attack is blocked, attacking the monster works once.
            NextTurn(engine, Phase.Battle);
            StringAssert.Contains("has a monster", engine.CheckDirectAttack(strong));
            engine.Attack(strong, weak);

            Assert.AreEqual(Zone.Graveyard, weak.Zone);
            Assert.AreEqual(7500, engine.Teams[1].LifePoints);   // 1500 - 1000 = 500 damage
            StringAssert.Contains("already attacked", engine.CheckDirectAttack(strong));
        }

        [Test]
        public void Battle_AttackIntoHigherDefense_HurtsAttacker()
        {
            var attacker = new Card("Attacker", attack: 1200);
            var wall = new Card("Wall", attack: 0, defense: 2000);
            var engine = OneVsOne(new[] { attacker }, new[] { wall });
            ToHand(engine, attacker);
            ToHand(engine, wall);

            GoTo(engine, Phase.Main1);
            engine.NormalSummon(attacker);
            NextTurn(engine);
            engine.Set(wall);
            NextTurn(engine, Phase.Battle);
            engine.Attack(attacker, wall);

            Assert.AreEqual(Position.FaceUpDefense, wall.Position);   // flipped face-up by the attack
            Assert.AreEqual(Zone.MonsterZone, wall.Zone);             // survives
            Assert.AreEqual(Zone.MonsterZone, attacker.Zone);         // survives too
            Assert.AreEqual(7200, engine.Teams[0].LifePoints);        // 2000 - 1200 = 800 damage
        }

        [Test]
        public void Battle_AttackVsAttack_Tie_DestroysBothWithoutDamage()
        {
            var a = new Card("A", attack: 1500);
            var b = new Card("B", attack: 1500);
            var engine = OneVsOne(new[] { a }, new[] { b });
            ToHand(engine, a);
            ToHand(engine, b);
            GoTo(engine, Phase.Main1);
            engine.NormalSummon(a);
            NextTurn(engine);
            engine.NormalSummon(b);
            NextTurn(engine, Phase.Battle);
            engine.Attack(a, b);

            Assert.AreEqual(Zone.Graveyard, a.Zone);
            Assert.AreEqual(Zone.Graveyard, b.Zone);
            Assert.AreEqual(8000, engine.Teams[0].LifePoints);
            Assert.AreEqual(8000, engine.Teams[1].LifePoints);
        }

        // ---------- 2v2 house rules ----------

        [Test]
        public void TwoVsTwo_TributeTeammate_AndDirectAttackBlockedByEitherOpponent()
        {
            var a1 = new Card("A1");
            var big = new Card("Big", level: 5, attack: 2000);
            var enemy = new Card("Enemy");
            var decks = new[]
            {
                new[] { MakeDeck(a1), MakeDeck(big) },     // Team1: seat A, seat B
                new[] { MakeDeck(enemy), MakeDeck() }      // Team2: seat A, seat B
            };
            var engine = new DuelEngine(decks, 16000);
            engine.Start();
            ToHand(engine, a1);
            ToHand(engine, big);
            ToHand(engine, enemy);

            // Turn 1: Team1_A summons A1.
            GoTo(engine, Phase.Main1);
            engine.NormalSummon(a1);

            // Turn 2: Team2_A summons Enemy.
            NextTurn(engine);
            engine.NormalSummon(enemy);

            // Turn 3: Team1_B tributes its teammate's A1; Big lands in Team1_B's own zones.
            NextTurn(engine);
            Assert.AreEqual("Team1_B", engine.ActiveSeat.ToString());
            engine.NormalSummon(big, new[] { a1 });

            Assert.AreEqual(Zone.Graveyard, a1.Zone);
            Assert.Contains(a1, engine.Teams[0].Seats[0].Graveyard);
            Assert.Contains(big, engine.Teams[0].Seats[1].MonsterZones);

            // Turn 3: no attacks yet in 2v2, the first three players cannot attack (Docs/rules.md).
            GoTo(engine, Phase.Battle);
            StringAssert.Contains("turn 4", engine.CheckDirectAttack(big));

            // Turn 7, Team1_B again. Team2_B has no monster, but Team2_A does: direct attack still blocked.
            NextTurn(engine);                  // 4: Team2_B
            NextTurn(engine);                  // 5: Team1_A
            NextTurn(engine);                  // 6: Team2_A
            NextTurn(engine, Phase.Battle);    // 7: Team1_B
            StringAssert.Contains("has a monster", engine.CheckDirectAttack(big));
            Assert.IsNull(engine.CheckAttack(big, enemy));
        }
    }
}

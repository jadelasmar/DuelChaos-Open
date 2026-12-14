using System.Collections.Generic;
using System.Linq;
using DuelChaos.Engine;
using NUnit.Framework;

namespace DuelChaos.View.Tests
{
    // Scripted plays of two or more sample cards together, built the way the game builds them (CardFactory.FromCode: the card data of the game, its kinds
    // and effect settings). The one-card scenarios are the engine's (SampleCardScenarioTests); these check that the cards also work with each other.
    // Team 0 plays first; the foe's turn is turn 2.
    public class RealDataPlayTests
    {
        private static Card Real(string code) => CardFactory.FromCode(code);

        private static List<Card> Filler()
        {
            var deck = new List<Card>();
            while (deck.Count < DuelEngine.MinDeckSize) deck.Add(new Card("Filler " + deck.Count));
            return deck;
        }

        // Filler decks; the cards of a test are put where they belong with Mine / Theirs (DebugPlace: placed on turn 0, so a Set card counts as Set earlier).
        private static DuelEngine Duel(Card[] myExtra = null)
        {
            var extra = new[] { new[] { new List<Card>(myExtra ?? new Card[0]) }, new[] { new List<Card>() } };
            var engine = new DuelEngine(new[] { new[] { Filler() }, new[] { Filler() } }, 8000, extraDecksByTeam: extra);
            engine.Start();
            return engine;
        }

        private static void Mine(DuelEngine engine, Card card, Zone zone, Position position = Position.FaceUpAttack) => engine.DebugPlace(card, engine.TurnOrder[0], zone, position);
        private static void Theirs(DuelEngine engine, Card card, Zone zone, Position position = Position.FaceUpAttack) => engine.DebugPlace(card, engine.TurnOrder[1], zone, position);
        private static Team MyTeam(DuelEngine engine) => engine.TurnOrder[0].Team;
        private static Team TheirTeam(DuelEngine engine) => engine.TurnOrder[1].Team;

        // The foe's turn, in the given phase.
        private static void TheirTurn(DuelEngine engine, Phase phase)
        {
            engine.EndTurn();
            while (engine.PendingPrompt != null && engine.PendingPrompt.Text.StartsWith("Hand limit"))
                engine.AnswerCards(Enumerable.Range(0, engine.PendingPrompt.Min).ToArray());
            engine.DebugSkipToPhase(phase);
        }

        private static void Choose(DuelEngine engine, params Card[] cards)
        {
            Assert.IsNotNull(engine.PendingPrompt, "a question was expected");
            var offered = engine.PendingPrompt.Cards.ToList();
            foreach (var card in cards) CollectionAssert.Contains(offered, card);
            engine.AnswerCards(cards.Select(c => offered.IndexOf(c)).ToArray());
        }

        [Test]
        public void WildGroundAndPlainBladeAddUp_AndTheFieldBoostEndsWithClearBackrow()
        {
            Card warrior = Real("N04"), ground = Real("S07"), blade = Real("S06"), clear = Real("S04");
            var engine = Duel();
            Mine(engine, warrior, Zone.MonsterZone);
            Mine(engine, ground, Zone.Hand);
            Mine(engine, blade, Zone.Hand);

            engine.Activate(ground);
            Assert.AreEqual(1400, warrior.Attack, "Earth Warrior 3 is a Warrior");
            engine.Activate(blade);
            Choose(engine, warrior);
            Assert.AreEqual(1900, warrior.Attack);

            TheirTurn(engine, Phase.Main1);
            Theirs(engine, clear, Zone.Hand);
            engine.Activate(clear);
            Choose(engine, ground);

            Assert.AreEqual(Zone.Graveyard, ground.Zone);
            Assert.AreEqual(1700, warrior.Attack, "the blade stays");
        }

        [Test]
        public void SkyStrikerAttacksPastAMonster_AndGuardVeilStopsTheDamage()
        {
            Card wall = Real("N16"), veil = Real("T03"), striker = Real("E06");
            var engine = Duel();
            Mine(engine, wall, Zone.MonsterZone);
            Mine(engine, veil, Zone.SpellTrapZone, Position.FaceDownDefense);
            Theirs(engine, striker, Zone.MonsterZone);
            TheirTurn(engine, Phase.Battle);
            int before = MyTeam(engine).LifePoints;

            engine.DirectAttack(striker);
            Choose(engine, veil);

            Assert.AreEqual(before, MyTeam(engine).LifePoints);
            Assert.AreEqual(Zone.Graveyard, veil.Zone);
        }

        [Test]
        public void SpellBlockNegatesRemoveMonster_AndTheTargetStays()
        {
            Card remove = Real("S03"), target = Real("N10"), block = Real("T04"), fodder = Real("N01");
            var engine = Duel();
            Theirs(engine, target, Zone.MonsterZone);
            Theirs(engine, block, Zone.SpellTrapZone, Position.FaceDownDefense);
            Theirs(engine, fodder, Zone.Hand);
            Mine(engine, remove, Zone.Hand);

            engine.Activate(remove);
            Choose(engine, target);
            Choose(engine, block);
            Choose(engine, fodder);   // the cost

            Assert.AreEqual(Zone.MonsterZone, target.Zone);
            Assert.AreEqual(Zone.Graveyard, remove.Zone);
            Assert.AreEqual(Zone.Graveyard, fodder.Zone);
        }

        [Test]
        public void RallyTurnsALanceRiderAttack()
        {
            Card defender = Real("N04"), rally = Real("T05"), rider = Real("E07");
            var engine = Duel();
            Mine(engine, defender, Zone.MonsterZone);
            Mine(engine, rally, Zone.SpellTrapZone, Position.FaceDownDefense);
            Theirs(engine, rider, Zone.MonsterZone);
            TheirTurn(engine, Phase.Battle);

            engine.Attack(rider, defender);
            Choose(engine, rally);
            Choose(engine, defender);

            Assert.AreEqual(Zone.Graveyard, rider.Zone, "1200 + 500 beats 1600");
            Assert.AreEqual(Zone.MonsterZone, defender.Zone);
        }

        [Test]
        public void HaltEndsTheBattle_BeforeALanceRiderPierces()
        {
            Card wall = Real("N07"), halt = Real("T01"), rider = Real("E07");
            var engine = Duel();
            Mine(engine, wall, Zone.MonsterZone, Position.FaceUpDefense);
            Mine(engine, halt, Zone.SpellTrapZone, Position.FaceDownDefense);
            Theirs(engine, rider, Zone.MonsterZone);
            TheirTurn(engine, Phase.Battle);
            int before = MyTeam(engine).LifePoints;

            engine.Attack(rider, wall);
            Choose(engine, halt);

            Assert.AreEqual(before, MyTeam(engine).LifePoints);
            Assert.AreNotEqual(Phase.Battle, engine.CurrentPhase);
            Assert.AreEqual(Zone.MonsterZone, wall.Zone);
        }

        [Test]
        public void SummonSnareTakesATributeSummonedDarkDragon()
        {
            Card snare = Real("T02"), dragon = Real("N15"), first = Real("N02"), second = Real("N03");
            var engine = Duel();
            Mine(engine, snare, Zone.SpellTrapZone, Position.FaceDownDefense);
            TheirTurn(engine, Phase.Main1);
            Theirs(engine, dragon, Zone.Hand);
            Theirs(engine, first, Zone.MonsterZone);
            Theirs(engine, second, Zone.MonsterZone);

            engine.NormalSummon(dragon, new[] { first, second });
            Choose(engine, snare);

            Assert.AreEqual(Zone.Graveyard, dragon.Zone);
            Assert.AreEqual(Zone.Graveyard, first.Zone, "the tributes are gone too");
        }

        [Test]
        public void SummonSnareLetsLightFairyThrough()
        {
            Card snare = Real("T02"), fairy = Real("N01");
            var engine = Duel();
            Mine(engine, snare, Zone.SpellTrapZone, Position.FaceDownDefense);
            TheirTurn(engine, Phase.Main1);
            Theirs(engine, fairy, Zone.Hand);

            engine.NormalSummon(fairy);

            Assert.IsTrue(engine.PendingPrompt == null || !engine.PendingPrompt.Cards.Contains(snare), "300 ATK: the snare is not offered");
            Assert.AreEqual(Zone.MonsterZone, fairy.Zone);
        }

        [Test]
        public void FlipReturnScoutSendsAnEquippedMonsterHome_AndTheBladeFalls()
        {
            Card warrior = Real("N04"), blade = Real("S06"), scout = Real("E02");
            var engine = Duel();
            Mine(engine, warrior, Zone.MonsterZone);
            Mine(engine, blade, Zone.Hand);
            engine.Activate(blade);
            Choose(engine, warrior);
            Theirs(engine, scout, Zone.MonsterZone, Position.FaceDownDefense);
            TheirTurn(engine, Phase.Main1);

            engine.FlipSummon(scout);
            Choose(engine, warrior);

            Assert.AreEqual(Zone.Hand, warrior.Zone);
            Assert.AreEqual(Zone.Graveyard, blade.Zone);
        }

        [Test]
        public void PartingFlameBurnsWhenDestroyedByBattle_AndRecallBringsItBack()
        {
            Card flame = Real("E04"), recall = Real("S05"), dinosaur = Real("N13");
            var engine = Duel();
            Mine(engine, flame, Zone.MonsterZone);
            Theirs(engine, dinosaur, Zone.MonsterZone);
            TheirTurn(engine, Phase.Battle);
            int before = TheirTeam(engine).LifePoints;

            engine.Attack(dinosaur, flame);
            Assert.AreEqual(Zone.Graveyard, flame.Zone);
            Assert.AreEqual(before - 500, TheirTeam(engine).LifePoints);

            TheirTurn(engine, Phase.Main1);   // my turn 3
            Mine(engine, recall, Zone.Hand);
            engine.Activate(recall);
            Choose(engine, flame);
            engine.AnswerOption(0);   // Attack Position
            Assert.AreEqual(Zone.MonsterZone, flame.Zone);
        }

        [Test]
        public void MergeMakesMergedKnight_AndWildGroundRaisesTheFusionWarrior()
        {
            Card merge = Real("S08"), warrior = Real("N04"), pyro = Real("N05"), knight = Real("F01"), ground = Real("S07");
            var engine = Duel(new[] { knight });
            foreach (var card in new[] { merge, warrior, pyro, ground }) Mine(engine, card, Zone.Hand);

            engine.Activate(merge);
            Choose(engine, knight);
            Choose(engine, warrior);
            Choose(engine, pyro);
            engine.AnswerOption(0);   // Attack Position
            engine.Activate(ground);

            Assert.AreEqual(Zone.MonsterZone, knight.Zone);
            Assert.AreEqual(2600, knight.Attack);
        }

        [Test]
        public void TetheredReturnRevivesPartingFlame_AndClearBackrowOnTheTetherTakesBoth()
        {
            Card flame = Real("E04"), tether = Real("T06"), clear = Real("S04");
            var engine = Duel();
            Mine(engine, flame, Zone.Graveyard);
            Mine(engine, tether, Zone.SpellTrapZone, Position.FaceDownDefense);

            engine.Activate(tether);
            Choose(engine, flame);
            Assert.AreEqual(Zone.MonsterZone, flame.Zone);

            TheirTurn(engine, Phase.Main1);
            Theirs(engine, clear, Zone.Hand);
            int before = TheirTeam(engine).LifePoints;
            engine.Activate(clear);
            Choose(engine, tether);

            Assert.AreEqual(Zone.Graveyard, tether.Zone);
            Assert.AreEqual(Zone.Graveyard, flame.Zone, "the two leave together");
            Assert.AreEqual(before, TheirTeam(engine).LifePoints, "not destroyed by battle: Parting Flame does not burn");
        }
    }
}

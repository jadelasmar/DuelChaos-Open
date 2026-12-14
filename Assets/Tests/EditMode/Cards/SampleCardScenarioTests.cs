using System.Linq;
using NUnit.Framework;
using static DuelChaos.Tests.Support.SampleCards;
using static DuelChaos.Engine.Tests.TestUtil;

namespace DuelChaos.Engine.Tests
{
    // One played scenario per shipped card.
    public class SampleCardScenarioTests
    {
        private static void Choose(DuelEngine engine, params Card[] cards)
        {
            Assert.IsNotNull(engine.PendingPrompt, "a question was expected");
            var offered = engine.PendingPrompt.Cards.ToList();
            foreach (var card in cards) CollectionAssert.Contains(offered, card);
            engine.AnswerCards(cards.Select(c => offered.IndexOf(c)).ToArray());
        }

        private static Card Plain(string name = "Plain", int attack = 1500, int defense = 1000, int level = 4) => new Card(name, level, attack, defense);

        private static Team Mine(DuelEngine engine) => engine.TurnOrder[0].Team;
        private static Team Theirs(DuelEngine engine) => engine.TurnOrder[1].Team;

        // The second player's turn, in the Battle Phase.
        private static void TheirBattlePhase(DuelEngine engine) => NextTurn(engine, Phase.Battle);

        // ---------- Normal monsters ----------

        [TestCase("N01", "Light Fairy 1", 1, 300, 200)]
        [TestCase("N02", "Dark Fiend 2", 2, 700, 500)]
        [TestCase("N03", "Water Aqua 2", 2, 600, 900)]
        [TestCase("N04", "Earth Warrior 3", 3, 1200, 900)]
        [TestCase("N05", "Fire Pyro 3", 3, 1300, 700)]
        [TestCase("N06", "Wind Winged Beast 3", 3, 1100, 1000)]
        [TestCase("N07", "Earth Rock 3", 3, 800, 1900)]
        [TestCase("N08", "Water Fish 4", 4, 1700, 900)]
        [TestCase("N09", "Dark Spellcaster 4", 4, 1600, 1200)]
        [TestCase("N10", "Earth Beast 4", 4, 1800, 1000)]
        [TestCase("N11", "Light Machine 4", 4, 1400, 1600)]
        [TestCase("N12", "Wind Dragon 4", 4, 1500, 1300)]
        [TestCase("N13", "Fire Dinosaur 5", 5, 2100, 1400)]
        [TestCase("N14", "Light Warrior 6", 6, 2300, 1700)]
        [TestCase("N15", "Dark Dragon 7", 7, 2500, 2000)]
        [TestCase("N16", "Earth Rock 8", 8, 2700, 2500)]
        public void ANormalMonsterIsSummonedWithItsTributes(string code, string name, int level, int attack, int defense)
        {
            var monster = Make(code);
            var first = Plain("First");
            var second = Plain("Second");
            var engine = OneVsOne(new[] { monster, first, second }, new Card[0]);
            ToMonsterZone(engine, first);
            ToMonsterZone(engine, second);
            ToHand(engine, monster);
            var tributes = level >= 7 ? new[] { first, second } : level >= 5 ? new[] { first } : new Card[0];

            engine.NormalSummon(monster, tributes);

            Assert.AreEqual(Zone.MonsterZone, monster.Zone);
            Assert.AreEqual((name, level, attack, defense), (monster.Name, monster.Level, monster.Attack, monster.Defense));
            Assert.AreEqual(EffectStatus.None, monster.EffectStatus);
        }

        // ---------- Effect monsters ----------

        [Test]
        public void E01_FlipDrawScout_DrawsWhenFlipped()
        {
            var scout = Make("E01");
            var engine = OneVsOne(new[] { scout }, new Card[0]);
            ToMonsterZone(engine, scout, Position.FaceDownDefense);
            int before = engine.TurnOrder[0].Hand.Count;

            engine.FlipSummon(scout);

            Assert.AreEqual(before + 1, engine.TurnOrder[0].Hand.Count);
            Assert.IsTrue(scout.HasFlipEffect);
        }

        [Test]
        public void E02_FlipReturnScout_ReturnsTheChosenMonster()
        {
            var scout = Make("E02");
            var foe = Plain("Foe");
            var engine = OneVsOne(new[] { scout }, new[] { foe });
            ToMonsterZone(engine, scout, Position.FaceDownDefense);
            ToMonsterZone(engine, foe);

            engine.FlipSummon(scout);
            Choose(engine, foe);

            Assert.AreEqual(Zone.Hand, foe.Zone);
        }

        [Test]
        public void E03_FlipBreaker_DestroysTheChosenSpellOrTrap()
        {
            var breaker = Make("E03");
            var set = Make("S01");
            var engine = OneVsOne(new[] { breaker }, new[] { set });
            ToMonsterZone(engine, breaker, Position.FaceDownDefense);
            ToSpellTrapZone(engine, set, faceUp: false);

            engine.FlipSummon(breaker);
            Choose(engine, set);

            Assert.AreEqual(Zone.Graveyard, set.Zone);
        }

        [Test]
        public void E04_PartingFlame_BurnsWhenDestroyedByBattle()
        {
            var flame = Make("E04");
            var foe = Plain("Foe", 2000);
            var engine = OneVsOne(new[] { flame }, new[] { foe });
            ToMonsterZone(engine, flame);
            ToMonsterZone(engine, foe);
            TheirBattlePhase(engine);
            int before = Theirs(engine).LifePoints;

            engine.Attack(foe, flame);

            Assert.AreEqual(Zone.Graveyard, flame.Zone);
            Assert.AreEqual(before - 500, Theirs(engine).LifePoints);
        }

        [Test]
        public void E05_BeaconKeeper_TakesASpellFromTheDeck()
        {
            var keeper = Make("E05");
            var spell = Make("S01");
            var engine = OneVsOne(new[] { keeper, spell }, new Card[0]);
            if (spell.Zone != Zone.Deck) engine.MoveCard(spell, Zone.Deck);
            ToMonsterZone(engine, keeper);

            engine.DebugDestroy(keeper);
            Choose(engine, spell);   // only Spells are offered: the filler monsters of the Deck are not

            Assert.AreEqual(Zone.Hand, spell.Zone);
        }

        [Test]
        public void E06_DirectScout_MayAttackDirectlyPastAMonster()
        {
            var scout = Make("E06");
            var foe = Plain("Foe", 3000);
            var engine = OneVsOne(new[] { foe }, new[] { scout });
            ToMonsterZone(engine, foe);
            ToMonsterZone(engine, scout);
            TheirBattlePhase(engine);
            int before = Mine(engine).LifePoints;

            engine.DirectAttack(scout);

            Assert.AreEqual(before - 900, Mine(engine).LifePoints);
        }

        [Test]
        public void E07_LanceRider_PiercesADefender()
        {
            var rider = Make("E07");
            var wall = Plain("Wall", 0, 1000);
            var engine = OneVsOne(new[] { wall }, new[] { rider });
            ToMonsterZone(engine, wall, Position.FaceUpDefense);
            ToMonsterZone(engine, rider);
            TheirBattlePhase(engine);
            int before = Mine(engine).LifePoints;

            engine.Attack(rider, wall);

            Assert.AreEqual(before - 600, Mine(engine).LifePoints);
        }

        [Test]
        public void E08_SpringHealer_GainsLifeInItsControllersStandby()
        {
            var healer = Make("E08");
            var engine = OneVsOne(new[] { healer }, new Card[0]);
            ToMonsterZone(engine, healer);
            int before = Mine(engine).LifePoints;

            NextTurn(engine);
            Assert.AreEqual(before, Mine(engine).LifePoints, "not in the opponent's Standby Phase");
            NextTurn(engine);

            Assert.AreEqual(before + 300, Mine(engine).LifePoints);
        }

        // ---------- Spells ----------

        [Test]
        public void S01_DrawTwo()
        {
            var spell = Make("S01");
            var engine = OneVsOne(new[] { spell }, new Card[0]);
            ToHand(engine, spell);
            int before = engine.TurnOrder[0].Hand.Count;

            engine.Activate(spell);

            Assert.AreEqual(before + 1, engine.TurnOrder[0].Hand.Count);   // two drawn, the spell left the hand
        }

        [Test]
        public void S02_DirectBurn()
        {
            var spell = Make("S02");
            var engine = OneVsOne(new[] { spell }, new Card[0]);
            ToHand(engine, spell);
            int before = Theirs(engine).LifePoints;

            engine.Activate(spell);

            Assert.AreEqual(before - 800, Theirs(engine).LifePoints);
        }

        [Test]
        public void S03_RemoveMonster_DestroysTheChosenFaceUpMonster()
        {
            var spell = Make("S03");
            var foe = Plain("Foe");
            var hidden = Plain("Hidden");
            var engine = OneVsOne(new[] { spell }, new[] { foe, hidden });
            ToMonsterZone(engine, foe);
            ToMonsterZone(engine, hidden, Position.FaceDownDefense);
            ToHand(engine, spell);

            engine.Activate(spell);
            CollectionAssert.DoesNotContain(engine.PendingPrompt.Cards, hidden);
            Choose(engine, foe);

            Assert.AreEqual(Zone.Graveyard, foe.Zone);
        }

        [Test]
        public void S04_ClearBackrow_IsAQuickPlaySpell()
        {
            var spell = Make("S04");
            var set = Make("S01");
            var engine = OneVsOne(new[] { spell }, new[] { set });
            ToSpellTrapZone(engine, set, faceUp: false);
            ToHand(engine, spell);

            engine.Activate(spell);
            Choose(engine, set);

            Assert.AreEqual(CardKind.QuickSpell, spell.Kind);
            Assert.AreEqual(Zone.Graveyard, set.Zone);
        }

        [Test]
        public void S05_Recall_SummonsFromYourGraveyard()
        {
            var spell = Make("S05");
            var fallen = Plain("Fallen");
            var engine = OneVsOne(new[] { spell, fallen }, new Card[0]);
            engine.MoveCard(fallen, Zone.Graveyard);
            ToHand(engine, spell);

            engine.Activate(spell);
            Choose(engine, fallen);
            engine.AnswerOption(0);   // Attack Position

            Assert.AreEqual(Zone.MonsterZone, fallen.Zone);
            Assert.AreEqual(Position.FaceUpAttack, fallen.Position);
        }

        [Test]
        public void S06_PlainBlade_AddsAttackAndFallsOffWithTheMonster()
        {
            var blade = Make("S06");
            var monster = Plain();
            var engine = OneVsOne(new[] { blade, monster }, new Card[0]);
            ToMonsterZone(engine, monster);
            ToHand(engine, blade);

            engine.Activate(blade);
            Choose(engine, monster);

            Assert.AreEqual(2000, monster.Attack);
            engine.DebugDestroy(monster);
            Assert.AreEqual(Zone.Graveyard, blade.Zone);
        }

        [Test]
        public void S07_WildGround_RaisesBeastsAndWarriorsOnly()
        {
            var ground = Make("S07");
            var warrior = Make("N04");
            var beast = Make("N10");
            var pyro = Make("N05");
            var engine = OneVsOne(new[] { ground, warrior, beast }, new[] { pyro });
            ToMonsterZone(engine, warrior);
            ToMonsterZone(engine, beast);
            ToMonsterZone(engine, pyro);
            ToHand(engine, ground);

            engine.Activate(ground);

            Assert.AreEqual(Zone.FieldZone, ground.Zone);
            Assert.AreEqual((1400, 1100), (warrior.Attack, warrior.Defense));
            Assert.AreEqual((2000, 1200), (beast.Attack, beast.Defense));
            Assert.AreEqual((1300, 700), (pyro.Attack, pyro.Defense));
        }

        private static void FuseWithMerge(string fusionCode, string firstCode, string secondCode)
        {
            var merge = Make("S08");
            var first = Make(firstCode);
            var second = Make(secondCode);
            var fusion = Make(fusionCode);
            var decks = new[] { new[] { MakeDeck(merge, first, second) }, new[] { MakeDeck() } };
            var extra = new[] { new[] { new System.Collections.Generic.List<Card> { fusion } }, new[] { new System.Collections.Generic.List<Card>() } };
            var engine = new DuelEngine(decks, 8000, extraDecksByTeam: extra);
            engine.Start();
            ToHand(engine, merge);
            ToHand(engine, first);
            ToHand(engine, second);

            engine.Activate(merge);
            Choose(engine, fusion);
            Choose(engine, first);
            Choose(engine, second);
            engine.AnswerOption(0);   // Attack Position

            Assert.AreEqual(Zone.MonsterZone, fusion.Zone);
            Assert.AreEqual(Zone.Graveyard, first.Zone);
            Assert.AreEqual(Zone.Graveyard, second.Zone);
        }

        [Test]
        public void S08_Merge_AndF01_MergedKnight() => FuseWithMerge("F01", "N04", "N05");

        [Test]
        public void F02_MergedDrake_IsMadeFromItsTwoMaterials() => FuseWithMerge("F02", "N06", "N12");

        // ---------- Traps ----------

        [Test]
        public void T01_Halt_EndsTheBattlePhase()
        {
            var halt = Make("T01");
            var foe = Plain("Foe");
            var engine = OneVsOne(new[] { halt }, new[] { foe });
            ToSpellTrapZone(engine, halt, faceUp: false);
            ToMonsterZone(engine, foe);
            TheirBattlePhase(engine);
            int before = Mine(engine).LifePoints;

            engine.DirectAttack(foe);
            Choose(engine, halt);

            Assert.AreEqual(CardKind.CounterTrap, halt.Kind);
            Assert.AreEqual(before, Mine(engine).LifePoints);
            Assert.AreNotEqual(Phase.Battle, engine.CurrentPhase);
        }

        [TestCase(1200, Zone.Graveyard)]
        [TestCase(1100, Zone.MonsterZone)]
        public void T02_SummonSnare_DestroysOnlyAStrongSummon(int attack, Zone expected)
        {
            var snare = Make("T02");
            var summoned = Plain("Summoned", attack);
            var engine = OneVsOne(new[] { summoned }, new[] { snare });
            ToSpellTrapZone(engine, snare, faceUp: false);
            ToHand(engine, summoned);

            engine.NormalSummon(summoned);
            if (engine.PendingPrompt != null) Choose(engine, snare);

            Assert.AreEqual(expected, summoned.Zone);
        }

        [Test]
        public void T03_GuardVeil_StopsBattleDamageThisTurn()
        {
            var veil = Make("T03");
            var foe = Plain("Foe");
            var engine = OneVsOne(new[] { veil }, new[] { foe });
            ToSpellTrapZone(engine, veil, faceUp: false);
            ToMonsterZone(engine, foe);
            TheirBattlePhase(engine);
            int before = Mine(engine).LifePoints;

            engine.DirectAttack(foe);
            Choose(engine, veil);

            Assert.AreEqual(before, Mine(engine).LifePoints);
            Assert.AreEqual(Zone.Graveyard, veil.Zone);
        }

        [Test]
        public void T04_SpellBlock_DiscardsACardToNegateASpell()
        {
            var block = Make("T04");
            var fodder = Plain("Fodder");
            var burn = Make("S02");
            var engine = OneVsOne(new[] { burn }, new[] { block, fodder });
            ToSpellTrapZone(engine, block, faceUp: false);
            ToHand(engine, fodder);
            ToHand(engine, burn);
            int before = Theirs(engine).LifePoints;

            engine.Activate(burn);
            Choose(engine, block);
            Choose(engine, fodder);   // the cost

            Assert.AreEqual(CardKind.CounterTrap, block.Kind);
            Assert.AreEqual(before, Theirs(engine).LifePoints);
            Assert.AreEqual(Zone.Graveyard, fodder.Zone);
            Assert.AreEqual(Zone.Graveyard, burn.Zone);
        }

        [Test]
        public void T05_Rally_RaisesAMonsterDuringAnAttack()
        {
            var rally = Make("T05");
            var defender = Plain("Defender", 1200);
            var foe = Plain("Foe", 1500);
            var engine = OneVsOne(new[] { rally, defender }, new[] { foe });
            ToSpellTrapZone(engine, rally, faceUp: false);
            ToMonsterZone(engine, defender);
            ToMonsterZone(engine, foe);
            TheirBattlePhase(engine);

            engine.Attack(foe, defender);
            Choose(engine, rally);
            Choose(engine, defender);

            Assert.AreEqual(Zone.Graveyard, foe.Zone);
            Assert.AreEqual(Zone.MonsterZone, defender.Zone);
        }

        [Test]
        public void T06_TetheredReturn_RevivesAndTheTwoLeaveTogether()
        {
            var tether = Make("T06");
            var fallen = Plain("Fallen");
            var engine = OneVsOne(new[] { tether, fallen }, new Card[0]);
            engine.MoveCard(fallen, Zone.Graveyard);
            ToSpellTrapZone(engine, tether, faceUp: false);

            engine.Activate(tether);
            Choose(engine, fallen);

            Assert.AreEqual(Zone.MonsterZone, fallen.Zone);
            Assert.AreEqual(Zone.SpellTrapZone, tether.Zone);
            engine.DebugDestroy(tether);
            Assert.AreEqual(Zone.Graveyard, fallen.Zone);
        }
    }
}

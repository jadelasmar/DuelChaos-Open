using System.Linq;
using NUnit.Framework;
using static DuelChaos.Engine.Tests.TestUtil;

namespace DuelChaos.Engine.Tests
{
    // Stop 3, part 3: Gamble and Stone Totem. Jad's rulings are in Docs/rules.md.
    public class Stop3SwordGambleTests
    {
        private static Card Monster(string name, int attack, int defense, string type) => new Card(name, 4, attack, defense) { MonsterType = type };

        private static void Choose(DuelEngine engine, params Card[] cards)
        {
            var offered = engine.PendingPrompt.Cards.ToList();
            engine.AnswerCards(cards.Select(c => offered.IndexOf(c)).ToArray());
        }

        private static void PassAll(DuelEngine engine)
        {
            while (engine.PendingPrompt != null)
            {
                if (engine.PendingPrompt.Type == PromptType.ChooseOption) engine.AnswerOption(0);
                else engine.Pass();
            }
        }

        private static Seat Foe(DuelEngine engine) => engine.Teams[1].Seats[0];

        // ---------- Gamble ----------

        // ---------- Stone Totem ----------

        // Turn 3: my Warrior (1000 ATK) is equipped with the Sword; the opponent has a Dragon in Defense Position (ATK 2000, DEF 2500) and a Warrior.
        private static DuelEngine SwordDuel(out Card sword, out Card warrior, out Card dragon, out Card foeWarrior)
        {
            sword = Stop3Cards.Make("TC114");
            warrior = Monster("My Warrior", 1000, 1000, "Warrior");
            var other = Monster("My Dragon", 1500, 1500, "Dragon");
            dragon = Monster("Foe Dragon", 2000, 2500, "Dragon");
            foeWarrior = Monster("Foe Warrior", 500, 500, "Warrior");
            var engine = OneVsOne(new[] { sword, warrior, other }, new Card[0]);
            NextTurn(engine);
            NextTurn(engine);
            foreach (var card in engine.Teams[0].Seats[0].Hand.ToList()) engine.MoveCard(card, Zone.Deck);
            ToMonsterZone(engine, warrior);
            ToMonsterZone(engine, other);
            ToHand(engine, sword);
            engine.DebugPlace(dragon, Foe(engine), Zone.MonsterZone, Position.FaceUpDefense);
            engine.DebugPlace(foeWarrior, Foe(engine), Zone.MonsterZone);
            return engine;
        }

        private static void Equip(DuelEngine engine, Card sword, Card warrior)
        {
            engine.Activate(sword);
            while (engine.PendingPrompt != null && engine.PendingPrompt.IsResponse) engine.Pass();
            Choose(engine, warrior);
            PassAll(engine);
        }

        [Test]
        public void StoneTotem_CanOnlyEquipAWarrior_AndGives700Atk()
        {
            var engine = SwordDuel(out var sword, out var warrior, out _, out var foeWarrior);

            engine.Activate(sword);
            while (engine.PendingPrompt != null && engine.PendingPrompt.IsResponse) engine.Pass();
            CollectionAssert.AreEquivalent(new[] { warrior, foeWarrior }, engine.PendingPrompt.Cards, "no Dragon is offered: Warrior-Type monsters only (either side)");
            Choose(engine, warrior);
            PassAll(engine);

            Assert.AreEqual(1700, warrior.Attack);
        }

        [Test]
        public void StoneTotem_ADragonThatIsAttackedByTheEquippedMonster_IsDestroyedAtTheEndOfTheBattlePhase_WhateverItsDefense()
        {
            var engine = SwordDuel(out var sword, out var warrior, out var dragon, out _);
            Equip(engine, sword, warrior);
            engine.GoToPhase(Phase.Battle);

            engine.Attack(warrior, dragon);   // 1700 ATK against 2500 DEF: the Dragon survives the battle itself
            PassAll(engine);
            Assert.AreEqual(Zone.MonsterZone, dragon.Zone, "'at the end of a Battle Phase', not at once");
            engine.GoToPhase(Phase.Main2);

            Assert.AreEqual(Zone.Graveyard, dragon.Zone);
        }

        [Test]
        public void StoneTotem_ADragonThatAttacksTheEquippedMonster_IsDestroyedAtTheEndOfTheFoesBattlePhase()
        {
            var sword = Stop3Cards.Make("TC114");
            var warrior = Monster("My Warrior", 1000, 3000, "Warrior");
            var dragon = Monster("Foe Dragon", 1000, 1000, "Dragon");
            var engine = OneVsOne(new[] { sword, warrior }, new Card[0]);
            ToMonsterZone(engine, warrior, Position.FaceUpDefense);
            ToSpellTrapZone(engine, sword, faceUp: true);
            sword.EquippedTo = warrior;
            sword.EquipBonus = new StatBonus(new EffectSpec { atk = 700 });
            warrior.Equips.Add(sword);
            NextTurn(engine);   // the foe's turn 2
            engine.DebugPlace(dragon, Foe(engine), Zone.MonsterZone);
            engine.GoToPhase(Phase.Battle);

            engine.Attack(dragon, warrior);   // 1000 ATK against 3000 DEF: the Dragon's team takes the damage, nobody is destroyed
            PassAll(engine);
            Assert.AreEqual(Zone.MonsterZone, dragon.Zone);
            engine.GoToPhase(Phase.Main2);

            Assert.AreEqual(Zone.Graveyard, dragon.Zone);
            Assert.AreEqual(Zone.MonsterZone, warrior.Zone);
        }

        [Test]
        public void StoneTotem_OnlyDragons_NotOtherTypes_AndOnlyTheOnesThatBattled()
        {
            var engine = SwordDuel(out var sword, out var warrior, out var dragon, out var foeWarrior);
            engine.DebugSetStats(foeWarrior, 500, 3000);
            engine.DebugTurnCard(foeWarrior, Position.FaceUpDefense);
            Equip(engine, sword, warrior);
            engine.GoToPhase(Phase.Battle);

            engine.Attack(warrior, foeWarrior);   // 1700 ATK against 3000 DEF: nobody is destroyed
            PassAll(engine);
            engine.GoToPhase(Phase.Main2);

            Assert.AreEqual(Zone.MonsterZone, foeWarrior.Zone, "a Warrior that battled the equipped monster is not a Dragon");
            Assert.AreEqual(Zone.MonsterZone, dragon.Zone, "the Dragon did not battle the equipped monster");
            Assert.AreEqual(Zone.MonsterZone, warrior.Zone);
        }

        [Test]
        public void StoneTotem_IfTheSwordIsGoneBeforeTheEndOfTheBattlePhase_TheDragonSurvives()
        {
            var engine = SwordDuel(out var sword, out var warrior, out var dragon, out _);
            Equip(engine, sword, warrior);
            engine.GoToPhase(Phase.Battle);
            engine.Attack(warrior, dragon);
            PassAll(engine);

            engine.DebugDestroy(sword);   // Jad: the Sword must still be equipped when the Battle Phase ends
            engine.GoToPhase(Phase.Main2);

            Assert.AreEqual(Zone.MonsterZone, dragon.Zone);
        }
    }
}

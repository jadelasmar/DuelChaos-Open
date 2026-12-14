using System.Linq;
using NUnit.Framework;
using static DuelChaos.Engine.Tests.TestUtil;

namespace DuelChaos.Engine.Tests
{
    // The cards changed to follow the printed card text (2026-11-20, Docs/rules.md). The settings come from
    // OfficialTextCards, which Step0CardDataTests compares with cards.json.
    public class OfficialTextTests
    {
        private static Card Make(string code, int level = 4, int attack = 1000, int defense = 1000, string type = "Warrior", string attribute = null) =>
            OfficialTextCards.Make(code, level, attack, defense, type, attribute);

        private static Card Plain(string name, int attack = 1000, int defense = 1000, string type = "Warrior", int level = 4, string attribute = "EARTH") =>
            new Card(name, level, attack, defense) { MonsterType = type, Attribute = attribute };

        private static void Choose(DuelEngine engine, params Card[] cards)
        {
            var offered = engine.PendingPrompt.Cards.ToList();
            engine.AnswerCards(cards.Select(c => offered.IndexOf(c)).ToArray());
        }

        private static void PassAll(DuelEngine engine)
        {
            while (engine.PendingPrompt != null) engine.Pass();
        }

        // Answers the response windows (passes) until a question whose text contains the words comes up.
        private static void PassUntil(DuelEngine engine, string words)
        {
            while (engine.PendingPrompt != null && !engine.PendingPrompt.Text.Contains(words)) engine.Pass();
            Assert.IsNotNull(engine.PendingPrompt, $"No question with \"{words}\".");
        }

        // ---------- Destroy all: face-down monsters too ----------

        [Test]
        public void GildedHarrier_TheSearchIsOptional()
        {
            var senju = Make("TC060", type: "Fairy");
            var ritual = new Card("Ritual Monster", 6, 2000, 2000) { IsRitualMonster = true };
            var engine = OneVsOne(new[] { senju, ritual }, new Card[0]);
            ToHand(engine, senju);
            engine.NormalSummon(senju);
            PassUntil(engine, "or none");
            engine.AnswerCards();
            PassAll(engine);
            Assert.AreEqual(Zone.Deck, ritual.Zone, "The player took nothing.");
        }

        // ---------- "When this card is sent to the GY": from anywhere ----------

        [Test]
        public void RustWarden_DiscardedFromTheHand_GoesOnTopOfTheDeck()
        {
            var knight = Make("TC099", level: 3, type: "Insect");
            var engine = OneVsOne(new[] { knight }, new Card[0]);
            ToHand(engine, knight);
            engine.DiscardByEffect(knight);
            engine.RunTriggersIfIdle();
            PassAll(engine);
            var deck = engine.TurnOrder[0].Deck;
            Assert.AreSame(knight, deck[deck.Count - 1], "Top of the Deck.");
        }

        // ---------- "When summoned" monster: any Summon ----------

        // ---------- Dusk Herald: either side ----------

        // ---------- Pale Crane: no position lock ----------

        // ---------- Lunar Warden: once per turn ----------

        // ---------- Brass Wisp: a face-up card, not only a flipped one ----------

        // ---------- Pale Beacon: Attack Position ----------

        [Test]
        public void ThornCrane_ThePlayerMaySummonNoCopy()
        {
            var germ = Make("TC061", level: 2, attack: 1000, defense: 100, type: "Fiend");
            var copy = Make("TC061", level: 2, attack: 1000, defense: 100, type: "Fiend");
            var attacker = Plain("Attacker", attack: 1800);
            var engine = OneVsOne(new[] { germ, copy }, new[] { attacker });
            ToMonsterZone(engine, germ);
            ToMonsterZone(engine, attacker);
            NextTurn(engine, Phase.Battle);
            engine.Attack(attacker, germ);
            PassUntil(engine, "Special Summon up to");
            engine.AnswerCards();
            PassAll(engine);
            Assert.AreEqual(Zone.Deck, copy.Zone);
        }

        // ---------- Battle ----------

        // ---------- Effects that were missing ----------

        [Test]
        public void CinderLantern_AttacksDirectly_OnlyWhileTheOpponentsFaceUpMonstersAreEarthWaterOrFire()
        {
            var alligator = Make("TC105", level: 5, attack: 1700, defense: 1500, type: "Dragon");
            var earth = Plain("Earth", attribute: "EARTH");
            var light = Plain("Light", attribute: "LIGHT");
            var engine = OneVsOne(new[] { alligator }, new[] { earth, light });
            ToMonsterZone(engine, alligator);
            ToMonsterZone(engine, earth);
            NextTurn(engine);
            NextTurn(engine, Phase.Battle);
            Assert.IsNull(engine.CheckDirectAttack(alligator));

            ToMonsterZone(engine, light);
            Assert.IsNotNull(engine.CheckDirectAttack(alligator), "A LIGHT monster stops it.");
            engine.DebugTurnCard(light, Position.FaceDownDefense);
            Assert.IsNull(engine.CheckDirectAttack(alligator), "A face-down monster does not matter.");
            engine.DebugTurnCard(earth, Position.FaceDownDefense);
            Assert.IsNotNull(engine.CheckDirectAttack(alligator), "Only face-down monsters: no direct attack.");
        }

        [Test]
        public void PaleWarden_Destroyed_BringsBackBerfometFromTheGraveyard()
        {
            var chimera = Make("TC109", level: 6, attack: 2100, defense: 1800, type: "Beast");
            var umberLantern = Plain("Umber Lantern", attack: 1400, defense: 1800, type: "Fiend", level: 5);
            var engine = OneVsOne(new[] { chimera, umberLantern }, new Card[0]);
            ToMonsterZone(engine, chimera);
            engine.MoveCard(umberLantern, Zone.Graveyard);

            engine.DebugDestroy(chimera);
            PassUntil(engine, "Special Summon Umber Lantern");
            Choose(engine, umberLantern);
            engine.AnswerPosition(Position.FaceUpDefense);
            PassAll(engine);

            Assert.AreEqual(Zone.MonsterZone, umberLantern.Zone);
            Assert.AreEqual(Position.FaceUpDefense, umberLantern.Position);
        }

        [Test]
        public void CinderWisp_DestroysYourOtherMonsters_AndNobodyCanSummon()
        {
            var warrior = Make("TC028", level: 7, attack: 2350, defense: 2300);
            var mine = Plain("Mine");
            var foe = Plain("Foe");
            var inHand = Plain("In hand");
            var engine = OneVsOne(new[] { warrior, mine, inHand }, new[] { foe });
            ToMonsterZone(engine, mine);
            ToMonsterZone(engine, foe);
            engine.MoveCard(warrior, Zone.Graveyard);
            ToHand(engine, inHand);

            engine.SpecialSummon(warrior, Position.FaceUpAttack);
            engine.RunTriggersIfIdle();
            PassAll(engine);

            Assert.AreEqual(Zone.Graveyard, mine.Zone, "Your other monsters are destroyed.");
            Assert.AreEqual(Zone.MonsterZone, foe.Zone, "Not the opponent's.");
            Assert.AreEqual(Zone.MonsterZone, warrior.Zone);
            StringAssert.Contains("stops all Summons", engine.CheckNormalSummon(inHand));
            Assert.IsNull(engine.CheckNormalSummon(inHand, null, setting: true), "A Set is no Summon.");
        }

        [Test]
        public void CobaltHerald_FlippedInTheOpponentsTurn_KeepsControlUntilItsOwnersNextEndPhase()
        {
            var bagworm = Make("TC113", level: 3, attack: 200, defense: 1400, type: "Insect");
            var machine = Plain("Machine", attack: 1000, type: "Machine");
            var engine = OneVsOne(new[] { bagworm }, new[] { machine });
            ToMonsterZone(engine, bagworm, Position.FaceDownDefense);
            ToMonsterZone(engine, machine);
            NextTurn(engine, Phase.Battle);
            engine.Attack(machine, bagworm);
            PassUntil(engine, "take control");
            Choose(engine, machine);
            PassAll(engine);
            Assert.AreSame(engine.TurnOrder[0], machine.Seat);

            EndTurn(engine);   // the opponent's End Phase: it stays
            PassAll(engine);
            Assert.AreSame(engine.TurnOrder[0], machine.Seat, "Not the opponent's End Phase.");
            EndTurn(engine);   // my End Phase
            PassAll(engine);
            Assert.AreSame(engine.TurnOrder[1], machine.Seat);
        }

        [Test]
        public void SlateKeeper_NegatesEveryEffectOfAFlipMonster_NotOnlyItsFlip()
        {
            var command = Make("TC029");
            var flipper = Plain("Flipper", type: "Fairy");
            flipper.HasFlipEffect = true;
            Assert.IsTrue(EffectRegistry.ApplyTraits(flipper, new[] { new EffectSpec { block = "ChangeLife", side = "you", mode = "gain", amount = 1000, trigger = "yourStandby" } }));
            var engine = OneVsOne(new[] { command, flipper }, new Card[0]);
            ToSpellTrapZone(engine, command, faceUp: true);
            command.Continuous = true;
            ToMonsterZone(engine, flipper);
            NextTurn(engine);
            NextTurn(engine);
            Assert.AreEqual(8000, engine.Teams[0].LifePoints, "Its Standby effect is negated too.");
        }

        // ---------- Second pass (2026-11-21) ----------

        [Test]
        public void LunarBeacon_DoesNotGainForItsOwnSummon()
        {
            var puppeteer = Make("TC091", attack: 1000, defense: 1500);
            var other = Plain("Other");
            var engine = OneVsOne(new[] { puppeteer, other }, new Card[0]);
            ToHand(engine, puppeteer);
            engine.NormalSummon(puppeteer);
            PassAll(engine);
            Assert.AreEqual(8000, engine.Teams[0].LifePoints, "\"If ANOTHER monster is Normal or Flip Summoned\".");
            NextTurn(engine);
            NextTurn(engine);
            ToHand(engine, other);
            engine.NormalSummon(other);
            PassAll(engine);
            Assert.AreEqual(8500, engine.Teams[0].LifePoints);
        }

        [Test]
        public void FrostSprite_AllowsASet_ButNoSummon()
        {
            var jam = Make("TC021");
            var monster = Plain("Monster");
            var engine = OneVsOne(new[] { jam, monster }, new Card[0]);
            ToSpellTrapZone(engine, jam, faceUp: true);
            ToHand(engine, monster);
            Assert.IsNotNull(engine.CheckNormalSummon(monster));
            Assert.IsNull(engine.CheckSet(monster), "\"(but you can Set)\".");
        }

    }
}

using System.Linq;
using NUnit.Framework;
using static DuelChaos.Engine.Tests.TestUtil;

namespace DuelChaos.Engine.Tests
{
    // Cards built from a list of community tag-duel cards (Jad, 2026-10-25). The settings below are the same as in cards.json. One section per batch.
    public class ModBatchTests
    {
        // A Spell / Trap built the way CardFactory does (traits and triggers apart from the activation).
        private static Card Make(string name, CardKind kind, params EffectSpec[] specs)
        {
            var activation = specs.Where(s => !EffectRegistry.IsTrigger(s) && !EffectRegistry.IsTrait(s)).ToList();
            IEffect effect = activation.Count > 0 ? EffectRegistry.Create(activation) : new ContinuousOnly();
            var card = new Card(name, effect, kind);
            Assert.IsTrue(EffectRegistry.ApplyTraits(card, specs.Where(s => EffectRegistry.IsTrigger(s) || EffectRegistry.IsTrait(s))), name + " does not build.");
            card.ActivationWindow = CardTrigger.ParseWindow(specs.Select(s => s.window).FirstOrDefault(w => !string.IsNullOrEmpty(w)));
            card.WindowSeat = specs.Select(s => s.windowSeat).FirstOrDefault(w => !string.IsNullOrEmpty(w));
            card.Continuous = card.IsFieldSpell || kind == CardKind.Trap && specs.Any(s => s.turns > 0);
            return card;
        }

        private static Card Monster(string name, int atk = 1000, string type = "Warrior", string attribute = "Earth") =>
            new Card(name, 4, atk, 1000) { MonsterType = type, Attribute = attribute };

        private static void Choose(DuelEngine engine, params Card[] cards)
        {
            var offered = engine.PendingPrompt.Cards.ToList();
            engine.AnswerCards(cards.Select(c => offered.IndexOf(c)).ToArray());
        }

        private static void PassAll(DuelEngine engine)
        {
            while (engine.PendingPrompt != null) engine.Pass();
        }

        // ---------- Batch L2: Field Spells and Equip Cards ----------

        [Test]
        public void CobaltWisp_RaisesFishAquaThunderSeaSerpent_AndLowersMachinePyro_OnBothSides()
        {
            var cobaltWisp = Make("Cobalt Wisp", CardKind.Spell, new EffectSpec { block = "FieldAura", atk = 200, def = 200, monsterTypes = "Fish|Sea Serpent|Thunder|Aqua" },
                new EffectSpec { block = "FieldAura", atk = -200, def = -200, monsterTypes = "Machine|Pyro" });
            Card fish = Monster("Fish", 1000, "Fish"), robot = Monster("Robot", 1000, "Machine"), foeAqua = Monster("Foe Aqua", 1000, "Aqua"), warrior = Monster("Warrior");
            var engine = OneVsOne(new[] { cobaltWisp, fish, robot, warrior }, new[] { foeAqua });
            foreach (var m in new[] { fish, robot, warrior, foeAqua }) ToMonsterZone(engine, m);
            ToHand(engine, cobaltWisp);
            engine.Activate(cobaltWisp);
            PassAll(engine);

            Assert.AreEqual(1200, fish.Attack);
            Assert.AreEqual(1200, foeAqua.Attack, "Both sides.");
            Assert.AreEqual(800, robot.Attack);
            Assert.AreEqual(1000, warrior.Attack);
        }

        [Test]
        public void EquipByType_OnlyTheTypeCanBeChosen()
        {
            var fangs = Make("Silver Lantern", CardKind.Spell, new EffectSpec { block = "Equip", atk = 300, def = 300, monsterType = "Beast" });
            Card beast = Monster("Beast", 1000, "Beast"), knight = Monster("Knight");
            var engine = OneVsOne(new[] { fangs, beast, knight }, new Card[0]);
            ToMonsterZone(engine, beast);
            ToMonsterZone(engine, knight);
            ToHand(engine, fangs);

            engine.Activate(fangs);
            CollectionAssert.AreEquivalent(new[] { beast }, engine.PendingPrompt.Cards);
            Choose(engine, beast);
            Assert.AreEqual(1300, beast.Attack);
        }

        [Test]
        public void EquipByAttribute_CopperWarden_FireOnly_PlusAtkMinusDef()
        {
            var spear = Make("Copper Warden", CardKind.Spell, new EffectSpec { block = "Equip", atk = 400, def = -200, attribute = "FIRE" });
            Card fire = Monster("Fire", 1000, "Pyro", "Fire"), earth = Monster("Earth");
            var engine = OneVsOne(new[] { spear, fire, earth }, new Card[0]);
            ToMonsterZone(engine, fire);
            ToMonsterZone(engine, earth);
            ToHand(engine, spear);

            engine.Activate(spear);
            CollectionAssert.AreEquivalent(new[] { fire }, engine.PendingPrompt.Cards);
            Choose(engine, fire);
            Assert.AreEqual(1400, fire.Attack);
            Assert.AreEqual(800, fire.Defense);
        }

        [Test]
        public void BrassKeeper_NonMachineOnly_AndTheMonsterCannotAttack()
        {
            var potion = Make("Brass Keeper", CardKind.Spell, new EffectSpec { block = "Equip", mode = "noAttack", exceptType = "Machine" });
            Card knight = Monster("Knight"), robot = Monster("Robot", 1000, "Machine");
            var engine = OneVsOne(new[] { potion, knight, robot }, new[] { Monster("Foe") });
            ToMonsterZone(engine, knight);
            ToMonsterZone(engine, robot);
            ToHand(engine, potion);
            engine.Activate(potion);
            CollectionAssert.AreEquivalent(new[] { knight }, engine.PendingPrompt.Cards, "Not a Machine.");
            Choose(engine, knight);
            NextTurn(engine);
            NextTurn(engine, Phase.Battle);

            Assert.IsNotNull(engine.CheckAttack(knight, null));
        }

        [Test]
        public void UmberGolem_GoesBackOnTopOfTheDeck_WhenItLeavesTheField()
        {
            var horn = Make("Umber Golem", CardKind.Spell, new EffectSpec { block = "Equip", atk = 700, def = 700 }, new EffectSpec { block = "PayToReturnToDeck", trigger = "sentToGraveyard" });
            var knight = Monster("Knight");
            var engine = OneVsOne(new[] { horn, knight }, new Card[0]);
            ToMonsterZone(engine, knight);
            ToHand(engine, horn);
            engine.Activate(horn);
            Choose(engine, knight);
            Assert.AreEqual(1700, knight.Attack);

            engine.DebugDestroy(knight);
            PassAll(engine);

            Assert.AreEqual(Zone.Deck, horn.Zone);
            Assert.AreSame(horn, engine.TurnOrder[0].Deck[engine.TurnOrder[0].Deck.Count - 1], "On top.");
        }

        [Test]
        public void CobaltWarden_OnlyGradius_AndPierces()
        {
            var laser = Make("Cobalt Warden", CardKind.Spell, new EffectSpec { block = "Equip", atk = 300, mode = "piercing", name = "Ashen Golem" });
            Card ashenGolem = Monster("Ashen Golem", 1200, "Machine"), other = Monster("Other");
            var engine = OneVsOne(new[] { laser, ashenGolem, other }, new Card[0]);
            ToMonsterZone(engine, ashenGolem);
            ToMonsterZone(engine, other);
            ToHand(engine, laser);

            engine.Activate(laser);
            CollectionAssert.AreEquivalent(new[] { ashenGolem }, engine.PendingPrompt.Cards);
            Choose(engine, ashenGolem);
            Assert.AreEqual(1500, ashenGolem.Attack);
            Assert.IsTrue(laser.GivesPiercing);
        }

        // ---------- Batch L3: auras of Continuous cards, one-turn changes ----------

        [Test]
        public void QuietWarden_RaisesDefOfDefensePositionMonsters_OnBothSides_AndStaysOnTheField()
        {
            var chorus = Make("Quiet Warden", CardKind.Spell, new EffectSpec { block = "ContinuousAura", def = 500, position = "defense" });
            chorus.Continuous = true;
            Card mine = Monster("Mine"), foe = Monster("Foe"), attacker = Monster("Attacker");
            var engine = OneVsOne(new[] { chorus, mine, attacker }, new[] { foe });
            ToMonsterZone(engine, mine, Position.FaceUpDefense);
            ToMonsterZone(engine, attacker, Position.FaceUpAttack);
            ToMonsterZone(engine, foe, Position.FaceUpDefense);
            ToHand(engine, chorus);
            engine.Activate(chorus);
            PassAll(engine);

            Assert.AreEqual(Zone.SpellTrapZone, chorus.Zone);
            Assert.AreEqual(1500, mine.Defense);
            Assert.AreEqual(1500, foe.Defense);
            Assert.AreEqual(1000, attacker.Defense, "Attack Position: no change.");
        }

        [Test]
        public void GildedLantern_RaisesMonstersThatShareTheirNameWithAnotherMonster()
        {
            var chorus = Make("Gilded Lantern", CardKind.Trap, new EffectSpec { block = "ContinuousAura", atk = 500, def = 500, sameName = true });
            chorus.Continuous = true;
            Card twinA = Monster("Twin"), twinB = Monster("Twin"), single = Monster("Single");
            var engine = OneVsOne(new[] { chorus, twinA, single }, new[] { twinB });
            ToMonsterZone(engine, twinA);
            ToMonsterZone(engine, single);
            ToMonsterZone(engine, twinB);
            ToSpellTrapZone(engine, chorus, faceUp: true);

            Assert.AreEqual(1500, twinA.Attack);
            Assert.AreEqual(1500, twinB.Attack, "On any side of the field.");
            Assert.AreEqual(1000, single.Attack);
        }

        [Test]
        public void VelvetHarrier_ReducesTheDefOfOneMonster_ForTheTurn()
        {
            var fang = Make("Velvet Harrier", CardKind.Trap, new EffectSpec { block = "BoostMonsters", side = "all", count = 1, def = -500 });
            var foe = Monster("Foe");
            var engine = OneVsOne(new[] { fang }, new[] { foe });
            ToMonsterZone(engine, foe);
            ToSpellTrapZone(engine, fang, faceUp: false);
            engine.Activate(fang);
            Choose(engine, foe);
            PassAll(engine);

            Assert.AreEqual(500, foe.Defense);
            EndTurn(engine);
            Assert.AreEqual(1000, foe.Defense, "Only for the turn.");
        }

        [Test]
        public void GildedHerald_AddsAtkPerMonsterInYourGraveyard()
        {
            var deal = Make("Gilded Herald", CardKind.Trap, new EffectSpec { block = "BoostMonsters", side = "all", count = 1, atk = 100, per = "graveyardMonsters" });
            Card mine = Monster("Mine"), dead1 = Monster("Dead 1"), dead2 = Monster("Dead 2"), dead3 = Monster("Dead 3");
            var engine = OneVsOne(new[] { deal, mine, dead1, dead2, dead3 }, new Card[0]);
            ToMonsterZone(engine, mine);
            foreach (var d in new[] { dead1, dead2, dead3 }) engine.MoveCard(d, Zone.Graveyard);
            ToSpellTrapZone(engine, deal, faceUp: false);
            engine.Activate(deal);
            Choose(engine, mine);
            PassAll(engine);

            Assert.AreEqual(1300, mine.Attack);
        }

        [Test]
        public void IvorySprite_DoublesYourMachines_AndDestroysThemAtTheEndOfTheTurn()
        {
            var removal = Make("Ivory Sprite", CardKind.Spell, new EffectSpec { block = "BoostMonsters", side = "you", monsterType = "Machine", atk = 1, per = "doubleAtk", destroyAtEnd = true });
            Card robot = Monster("Robot", 1500, "Machine"), knight = Monster("Knight", 1500);
            var engine = OneVsOne(new[] { removal, robot, knight }, new Card[0]);
            ToMonsterZone(engine, robot);
            ToMonsterZone(engine, knight);
            ToHand(engine, removal);
            engine.Activate(removal);
            PassAll(engine);

            Assert.AreEqual(3000, robot.Attack);
            Assert.AreEqual(1500, knight.Attack);
            EndTurn(engine);
            Assert.AreEqual(Zone.Graveyard, robot.Zone);
            Assert.AreEqual(Zone.MonsterZone, knight.Zone);
        }

        // ---------- Batch L4: summon traps, lasting rules, attack triggers ----------

        private static EffectSpec Rule(string mode, string type = null, int amount = 0) => new EffectSpec { block = "LastingRule", mode = mode, monsterType = type, amount = amount };

        // Player 2 attacks with "attacker" in turn 2 (Battle Phase) while Player 1 has the given Continuous card face-up; returns the engine.
        private static DuelEngine DuelWithRule(Card rule, Card mine, Card attacker, params Card[] moreFoes)
        {
            rule.Continuous = true;
            var engine = OneVsOne(new[] { rule, mine }, new[] { attacker }.Concat(moreFoes).ToArray());
            ToMonsterZone(engine, mine);
            ToMonsterZone(engine, attacker);
            ToSpellTrapZone(engine, rule, faceUp: true);
            NextTurn(engine, Phase.Battle);
            return engine;
        }

        [Test]
        public void AmberSprite_StopsTheOpponentsInsects_NotOtherTypes()
        {
            var barrier = Make("Amber Sprite", CardKind.Spell, Rule("opposingTypeCannotAttack", "Insect"));
            Card mine = Monster("Mine", 1000, "Insect"), bug = Monster("Foe Bug", 1000, "Insect"), knight = Monster("Foe Knight");
            var engine = DuelWithRule(barrier, mine, bug, knight);
            ToMonsterZone(engine, knight);
            StringAssert.Contains("Insect", engine.CheckAttack(bug, mine));
            Assert.IsNull(engine.CheckAttack(knight, mine));
        }

        [Test]
        public void AmberBadger_NoMonsterAttacksInTheTurnItWasSummoned()
        {
            var bog = Make("Amber Badger", CardKind.Spell, Rule("noAttackOnSummonTurn"));
            Card mine = Monster("Mine"), old = Monster("Old"), fresh = Monster("Fresh");
            var engine = OneVsOne(new Card[] { bog, mine }, new[] { old, fresh });
            bog.Continuous = true;
            ToMonsterZone(engine, mine);
            ToMonsterZone(engine, old);
            ToSpellTrapZone(engine, bog, faceUp: true);
            NextTurn(engine);
            ToHand(engine, fresh);
            engine.NormalSummon(fresh);
            GoTo(engine, Phase.Battle);

            Assert.IsNull(engine.CheckAttack(old, mine));
            StringAssert.Contains("summoned", engine.CheckAttack(fresh, mine));
        }

        [Test]
        public void CobaltTotem_EachPlayerAttacksWithOneMonster()
        {
            var door = Make("Cobalt Totem", CardKind.Spell, Rule("oneAttacker"));
            Card mine = Monster("Mine", 100), a = Monster("A", 1500), b = Monster("B", 1500);
            var engine = DuelWithRule(door, mine, a, b);
            ToMonsterZone(engine, b);
            engine.Attack(a, mine);
            while (engine.PendingPrompt != null) engine.Pass();
            Assert.IsNotNull(engine.CheckDirectAttack(b), "B cannot attack after A did.");
            StringAssert.Contains("Cobalt Totem", engine.CheckAttack(b, engine.TurnOrder[0].Monsters.FirstOrDefault() ?? mine));
        }

        [Test]
        public void Toll_AttackingCosts500PerMonster()
        {
            var toll = Make("Night Wisp", CardKind.Spell, Rule("payPerAttack", null, 500));
            Card mine = Monster("Mine", 100), attacker = Monster("Attacker", 1000);
            var engine = DuelWithRule(toll, mine, attacker);
            engine.Attack(attacker, mine);
            while (engine.PendingPrompt != null) engine.Pass();
            Assert.AreEqual(8000 - 500, engine.Teams[1].LifePoints, "The attacker's team paid 500.");
        }

        [Test]
        public void IvoryGolem_NoDiscardAtTheHandLimit()
        {
            var cards = Make("Ivory Golem", CardKind.Spell, Rule("noHandLimit"));
            cards.Continuous = true;
            var fillers = Enumerable.Range(0, 8).Select(i => new Card("F" + i)).ToArray();
            var engine = OneVsOne(new[] { cards }.Concat(fillers).ToArray(), new Card[0]);
            ToSpellTrapZone(engine, cards, faceUp: true);
            foreach (var f in fillers) ToHand(engine, f);
            engine.EndTurn();

            Assert.IsNull(engine.PendingPrompt, "No hand-limit question.");
            Assert.Greater(engine.TurnOrder[0].Hand.Count, DuelEngine.HandLimit);
        }

        [Test]
        public void UmberHerald_AndAdhesiveTape_DestroyAWeakSummonedMonster()
        {
            var eat = Make("Umber Herald", CardKind.Trap, new EffectSpec { block = "DestroySummoned", maxAtk = 500, mode = "normalOrFlip", window = "summoned", windowSeat = "foe" });
            var tape = Make("Willow Golem", CardKind.Trap, new EffectSpec { block = "DestroySummoned", maxAtk = 500, per = "def", mode = "normalOrFlip", window = "summoned", windowSeat = "foe" });
            Card weak = new Card("Weak", 2, 400, 3000);
            var engine = OneVsOne(new[] { weak }, new[] { eat, tape });
            ToSpellTrapZone(engine, eat, faceUp: false);
            ToSpellTrapZone(engine, tape, faceUp: false);
            ToHand(engine, weak);
            engine.NormalSummon(weak);
            CollectionAssert.Contains(engine.PendingPrompt.Cards, eat);
            CollectionAssert.DoesNotContain(engine.PendingPrompt.Cards, tape, "Its DEF is 3000.");
            Choose(engine, eat);
            Assert.AreEqual(Zone.Graveyard, weak.Zone);
        }

        [Test]
        public void MossyHerald_SwitchesDragonsToDefense_AndKeepsThemThere()
        {
            var jar = Make("Mossy Herald", CardKind.Trap, new EffectSpec { block = "SwitchTypeToDefense", monsterType = "Dragon" }, Rule("keepInDefense", "Dragon"));
            jar.Continuous = true;
            Card dragon = Monster("Dragon", 2000, "Dragon"), knight = Monster("Knight");
            var engine = OneVsOne(new[] { jar, dragon, knight }, new Card[0]);
            ToMonsterZone(engine, dragon);
            ToMonsterZone(engine, knight);
            ToSpellTrapZone(engine, jar, faceUp: false);
            engine.Activate(jar);
            while (engine.PendingPrompt != null) engine.Pass();

            Assert.AreEqual(Position.FaceUpDefense, dragon.Position);
            Assert.AreEqual(Position.FaceUpAttack, knight.Position);
            NextTurn(engine);
            NextTurn(engine);
            StringAssert.Contains("Defense", engine.CheckChangePosition(dragon));
        }

        // ---------- Batch L5: hand and Graveyard manipulation ----------

        private static Card Burn(string name) => Make(name, CardKind.Spell, new EffectSpec { block = "ChangeLife", side = "opponent", mode = "damage", amount = 100 });

        [Test]
        public void ThornWarden_Pay1000_LookAtTheHand_DiscardOneCard()
        {
            var conf = Make("Thorn Warden", CardKind.Spell, new EffectSpec { block = "LookAtHand", costLife = 1000 });
            Card x = Monster("X"), y = Monster("Y");
            var engine = OneVsOne(new[] { conf }, new[] { x, y });
            ToHand(engine, conf);
            ToHand(engine, x);
            ToHand(engine, y);
            engine.Activate(conf);
            Choose(engine, y);
            while (engine.PendingPrompt != null) engine.Pass();

            Assert.AreEqual(7000, engine.Teams[0].LifePoints);
            Assert.AreEqual(Zone.Graveyard, y.Zone);
            Assert.AreEqual(Zone.Hand, x.Zone);
        }

        [Test]
        public void AshenWisp_SendsTheChosenCardBackToTheOpponentsDeck()
        {
            var sentry = Make("Ashen Wisp", CardKind.Spell, new EffectSpec { block = "LookAtHand", mode = "toDeck" });
            Card x = Monster("X");
            var engine = OneVsOne(new[] { sentry }, new[] { x });
            ToHand(engine, sentry);
            ToHand(engine, x);
            engine.Activate(sentry);
            Choose(engine, x);
            while (engine.PendingPrompt != null) engine.Pass();

            Assert.AreEqual(Zone.Deck, x.Zone);
            Assert.AreSame(engine.TurnOrder[1], x.Seat);
        }

        [Test]
        public void BrassTotem_AndBrassGolem_RemoveCardsFromPlay()
        {
            var release = Make("Brass Totem", CardKind.Spell, new EffectSpec { block = "RemoveFromGraveyards", side = "all", count = 5 });
            var ghoul = Make("Brass Golem", CardKind.Spell, new EffectSpec { block = "RemoveFromGraveyards", side = "opponent", count = 2, mode = "monsters" });
            Card mine = Monster("Mine"), foe1 = Monster("Foe 1"), foe2 = Monster("Foe 2"), foeSpell = Burn("Foe spell");
            var engine = OneVsOne(new[] { release, ghoul, mine }, new[] { foe1, foe2, foeSpell });
            foreach (var c in new[] { mine, foe1, foe2, foeSpell }) engine.MoveCard(c, Zone.Graveyard);
            ToHand(engine, ghoul);
            engine.Activate(ghoul);
            Choose(engine, foe1, foe2);
            while (engine.PendingPrompt != null) engine.Pass();
            Assert.AreEqual(Zone.Banished, foe1.Zone);
            Assert.AreEqual(Zone.Banished, foe2.Zone);
            CollectionAssert.DoesNotContain(engine.PendingPrompt?.Cards ?? new System.Collections.Generic.List<Card>(), foeSpell);

            ToHand(engine, release);
            engine.Activate(release);
            Choose(engine, mine, foeSpell);
            while (engine.PendingPrompt != null) engine.Pass();
            Assert.AreEqual(Zone.Banished, mine.Zone);
            Assert.AreEqual(Zone.Banished, foeSpell.Zone);
        }

        // ---------- Batch M1: monsters whose stats depend on the field, monster auras ----------

        // A monster built the way CardFactory does: its settings are traits.
        private static Card MonsterWith(string name, int atk, int def, string type, string attribute, params EffectSpec[] specs)
        {
            var card = new Card(name, 4, atk, def) { MonsterType = type, Attribute = attribute };
            Assert.IsTrue(EffectRegistry.ApplyTraits(card, specs), name + " does not build.");
            return card;
        }

        [Test]
        public void PaleGolem_Plus300ForEachFaceUpMossyGolemOnTheField()
        {
            var dragon = MonsterWith("Pale Golem", 2000, 2500, "Dragon", "Wind", new EffectSpec { block = "StatPassive", atk = 300, def = 300, per = "faceUpNamed", name = "Mossy Golem" });
            Card harpie = Monster("Mossy Golem"), foeHarpie = Monster("Mossy Golem"), hidden = Monster("Mossy Golem");
            var engine = OneVsOne(new[] { dragon, harpie, hidden }, new[] { foeHarpie });
            ToMonsterZone(engine, dragon);
            Assert.AreEqual(2000, dragon.Attack);
            ToMonsterZone(engine, harpie);
            ToMonsterZone(engine, foeHarpie);
            ToMonsterZone(engine, hidden, Position.FaceDownDefense);
            Assert.AreEqual(2600, dragon.Attack, "Two face-up Harpie Ladies, on either side; the face-down one does not count.");
            Assert.AreEqual(3100, dragon.Defense);
        }

        [Test]
        public void SwampAndAzureSprite_Plus500ForTheOtherOnYourSide()
        {
            var swamp = MonsterWith("Quiet Totem", 1800, 1500, "Warrior", "Earth", new EffectSpec { block = "StatPassive", atk = 500, per = "ownFaceUpNamed", name = "Azure Sprite" });
            var lava = MonsterWith("Azure Sprite", 1550, 1800, "Warrior", "Earth", new EffectSpec { block = "StatPassive", atk = 500, per = "ownFaceUpNamed", name = "Quiet Totem" });
            var foeLava = MonsterWith("Azure Sprite", 1550, 1800, "Warrior", "Earth");
            var engine = OneVsOne(new[] { swamp, lava }, new[] { foeLava });
            ToMonsterZone(engine, swamp);
            ToMonsterZone(engine, foeLava);
            Assert.AreEqual(1800, swamp.Attack, "A Azure Sprite of the opponent does not count.");
            ToMonsterZone(engine, lava);
            Assert.AreEqual(2300, swamp.Attack);
            Assert.AreEqual(2050, lava.Attack);
        }

        [Test]
        public void BrassHerald_Plus300ForEveryAshenHeraldInEitherGraveyard()
        {
            var girl = MonsterWith("Brass Herald", 2000, 1700, "Spellcaster", "Dark", new EffectSpec { block = "StatPassive", atk = 300, per = "namedInGraveyards", name = "Ashen Herald|Lunar Mantle" });
            Card dm = Monster("Ashen Herald"), mobc = Monster("Lunar Mantle"), other = Monster("Other");
            var engine = OneVsOne(new[] { girl, dm, other }, new[] { mobc });
            ToMonsterZone(engine, girl);
            foreach (var c in new[] { dm, mobc, other }) engine.MoveCard(c, Zone.Graveyard);
            Assert.AreEqual(2600, girl.Attack);
        }

        [Test]
        public void IronTotem_RaisesWaterAndLowersFire_OnBothSides_AtkOnly()
        {
            var boy = MonsterWith("Iron Totem", 550, 500, "Aqua", "Water", new EffectSpec { block = "ContinuousAura", atk = 500, attribute = "WATER" }, new EffectSpec { block = "ContinuousAura", atk = -400, attribute = "FIRE" });
            Card water = Monster("Water", 1000, "Aqua", "Water"), fire = Monster("Fire", 1000, "Pyro", "Fire");
            var engine = OneVsOne(new[] { boy, water }, new[] { fire });
            ToMonsterZone(engine, boy);
            ToMonsterZone(engine, water);
            ToMonsterZone(engine, fire);
            Assert.AreEqual(1500, water.Attack);
            Assert.AreEqual(600, fire.Attack);
            Assert.AreEqual(1000, water.Defense, "ATK only.");
            Assert.AreEqual(1050, boy.Attack, "It raises itself too: it is WATER.");
        }

        [Test]
        public void JadeCrane_LosesAtkAndDefForEveryCardInYourHand()
        {
            var assailant = MonsterWith("Jade Crane", 2000, 2000, "Fiend", "Dark", new EffectSpec { block = "StatPassive", atk = -400, def = -400, per = "cardsInHand" });
            var engine = OneVsOne(new[] { assailant }, new Card[0]);
            ToMonsterZone(engine, assailant);
            int hand = engine.TurnOrder[0].Hand.Count;
            Assert.AreEqual(2000 - 400 * hand, assailant.Attack);
        }

        [Test]
        public void NightMantle_Plus500ForEveryEquipCard_OnTopOfTheirBonus()
        {
            var vailo = MonsterWith("Night Mantle", 1550, 1400, "Spellcaster", "Light", new EffectSpec { block = "StatPassive", atk = 500, per = "equipsOnSelf" });
            var sword = Make("Sword", CardKind.Spell, new EffectSpec { block = "Equip", atk = 300 });
            var engine = OneVsOne(new[] { vailo, sword }, new Card[0]);
            ToMonsterZone(engine, vailo);
            ToHand(engine, sword);
            engine.Activate(sword);
            Choose(engine, vailo);
            Assert.AreEqual(1550 + 300 + 500, vailo.Attack);
        }

        // ---------- Batch M2: FLIP and trigger monsters ----------

        private static Card Flipper(string name, int level, EffectSpec effect, string type = "Warrior", string attribute = "Earth")
        {
            var card = new Card(name, level, 800, 800) { MonsterType = type, Attribute = attribute, IsEffectMonster = true };
            effect.trigger = "flip";
            Assert.IsTrue(EffectRegistry.ApplyTraits(card, new[] { effect }), name + " does not build.");
            return card;
        }

        [Test]
        public void PaleWisp_Flip_ReturnsTwoSpellsOrTrapsToTheirOwnersHands()
        {
            var bird = Flipper("Pale Wisp", 4, new EffectSpec { block = "DestroySpellTrap", side = "all", kind = "any", count = 2, mode = "return" }, "Winged Beast", "Wind");
            Card a = Make("Card A", CardKind.Trap), b = Make("Card B", CardKind.Trap), c = Make("Card C", CardKind.Trap);
            var engine = OneVsOne(new Card[] { bird, a, c }, new Card[] { b });
            ToMonsterZone(engine, bird, Position.FaceDownDefense);
            foreach (var x in new[] { a, b, c }) ToSpellTrapZone(engine, x, faceUp: false);
            NextTurn(engine);
            NextTurn(engine);
            engine.FlipSummon(bird);
            Choose(engine, a, b);
            while (engine.PendingPrompt != null) engine.Pass();

            Assert.AreEqual(Zone.Hand, a.Zone);
            Assert.AreEqual(Zone.Hand, b.Zone);
            Assert.AreSame(engine.TurnOrder[1], b.Seat, "To its owner's hand.");
            Assert.AreEqual(Zone.SpellTrapZone, c.Zone);
        }

        [Test]
        public void EmberGolem_Flip_DestroysTwoFaceDownSpellsOrTraps()
        {
            var kappa = Flipper("Ember Golem", 3, new EffectSpec { block = "DestroySpellTrap", side = "all", kind = "any", count = 2, faceDown = true });
            Card down1 = Make("Down 1", CardKind.Trap), down2 = Make("Down 2", CardKind.Trap), up = Make("Up", CardKind.Spell);
            var engine = OneVsOne(new Card[] { kappa }, new Card[] { down1, down2, up });
            ToMonsterZone(engine, kappa, Position.FaceDownDefense);
            ToSpellTrapZone(engine, down1, faceUp: false);
            ToSpellTrapZone(engine, down2, faceUp: false);
            ToSpellTrapZone(engine, up, faceUp: true);
            NextTurn(engine);
            NextTurn(engine);
            engine.FlipSummon(kappa);
            CollectionAssert.AreEquivalent(new[] { down1, down2 }, engine.PendingPrompt.Cards, "Only face-down cards.");
            Choose(engine, down1, down2);
            while (engine.PendingPrompt != null) engine.Pass();
            Assert.AreEqual(Zone.Graveyard, down1.Zone);
            Assert.AreEqual(Zone.Graveyard, down2.Zone);
            Assert.AreEqual(Zone.SpellTrapZone, up.Zone);
        }

        [Test]
        public void IronKeeper_Flip_500DamagePerSpellAndTrapOfTheOpponent()
        {
            var princess = Flipper("Iron Keeper", 3, new EffectSpec { block = "ChangeLife", side = "opponent", mode = "damage", amount = 500, per = "opposingSpellTrap" });
            Card a = Make("A", CardKind.Trap), b = Make("B", CardKind.Spell);
            var engine = OneVsOne(new Card[] { princess }, new Card[] { a, b });
            ToMonsterZone(engine, princess, Position.FaceDownDefense);
            ToSpellTrapZone(engine, a, faceUp: false);
            ToSpellTrapZone(engine, b, faceUp: true);
            NextTurn(engine);
            NextTurn(engine);
            engine.FlipSummon(princess);
            while (engine.PendingPrompt != null) engine.Pass();
            Assert.AreEqual(8000 - 1000, engine.Teams[1].LifePoints);
        }

        [Test]
        public void LadyAssailant_RemovesThreeCardsFromYourDeckToBurn800()
        {
            var lady = Flipper("Thorn Sprite", 4, new EffectSpec { block = "RemoveForDamage", mode = "deck", count = 3, amount = 800 }, "Pyro", "Fire");
            var engine = OneVsOne(new Card[] { lady }, new Card[0]);
            ToMonsterZone(engine, lady, Position.FaceDownDefense);
            NextTurn(engine);
            NextTurn(engine);
            int deck = engine.TurnOrder[0].Deck.Count;
            engine.FlipSummon(lady);
            while (engine.PendingPrompt != null) engine.Pass();
            Assert.AreEqual(deck - 3, engine.TurnOrder[0].Deck.Count);
            Assert.AreEqual(3, engine.TurnOrder[0].Banished.Count);
            Assert.AreEqual(8000 - 800, engine.Teams[1].LifePoints);
        }

        [Test]
        public void ThornMantle_AndMossyMantle_ReturnTheirKindFromTheGraveyard()
        {
            var mask = Flipper("Thorn Mantle", 2, new EffectSpec { block = "ReturnFromGraveyard", kind = "trap" }, "Fiend", "Dark");
            Card trap = Make("Dead trap", CardKind.Trap), spell = Make("Dead spell", CardKind.Spell);
            var engine = OneVsOne(new Card[] { mask, trap, spell }, new Card[0]);
            ToMonsterZone(engine, mask, Position.FaceDownDefense);
            engine.MoveCard(trap, Zone.Graveyard);
            engine.MoveCard(spell, Zone.Graveyard);
            NextTurn(engine);
            NextTurn(engine);
            engine.FlipSummon(mask);
            CollectionAssert.AreEquivalent(new[] { trap }, engine.PendingPrompt.Cards);
            Choose(engine, trap);
            Assert.AreEqual(Zone.Hand, trap.Zone);
        }

        [Test]
        public void BrassWisp_Gains3000WhenFlipped_AndLoses5000WhenItLeavesAfterwards()
        {
            var flip = new EffectSpec { block = "ChangeLife", side = "you", mode = "gain", amount = 3000, trigger = "flip" };
            var loss = new EffectSpec { block = "ChangeLife", side = "you", mode = "damage", amount = 5000, mode2 = "ifFlipped", trigger = "sentToGraveyard" };
            var immortal = new Card("Brass Wisp", 4, 1500, 1300) { IsEffectMonster = true };
            Assert.IsTrue(EffectRegistry.ApplyTraits(immortal, new[] { flip, loss }));
            var faceDown = new Card("Second Immortal", 4, 1500, 1300) { IsEffectMonster = true };
            Assert.IsTrue(EffectRegistry.ApplyTraits(faceDown, new[] { flip, loss }));
            var engine = OneVsOne(new Card[] { immortal, faceDown }, new Card[0]);
            ToMonsterZone(engine, immortal, Position.FaceDownDefense);
            ToMonsterZone(engine, faceDown, Position.FaceDownDefense);
            NextTurn(engine);
            NextTurn(engine);
            engine.DebugDestroy(faceDown);
            while (engine.PendingPrompt != null) engine.Pass();
            Assert.AreEqual(8000, engine.Teams[0].LifePoints, "Destroyed while face-down: it was never flipped.");

            engine.FlipSummon(immortal);
            while (engine.PendingPrompt != null) engine.Pass();
            Assert.AreEqual(11000, engine.Teams[0].LifePoints);
            engine.DebugDestroy(immortal);
            while (engine.PendingPrompt != null) engine.Pass();
            Assert.AreEqual(6000, engine.Teams[0].LifePoints);
        }

        [Test]
        public void ThornCrane_BurnsAndBringsItsCopies_WhenSentToTheGraveyardByBattle()
        {
            var specs = new[] { new EffectSpec { block = "ChangeLife", side = "opponent", mode = "damage", amount = 500, trigger = "sentByBattle" }, new EffectSpec { block = "SummonSameName", trigger = "sentByBattle" } };
            var germ = new Card("Thorn Crane", 2, 1000, 100) { IsEffectMonster = true, MonsterType = "Fiend" };
            Assert.IsTrue(EffectRegistry.ApplyTraits(germ, specs));
            var copy = new Card("Thorn Crane", 2, 1000, 100) { IsEffectMonster = true, MonsterType = "Fiend" };
            Assert.IsTrue(EffectRegistry.ApplyTraits(copy, specs));
            var attacker = Monster("Attacker", 1800);
            var engine = OneVsOne(new Card[] { germ, copy }, new[] { attacker });
            ToMonsterZone(engine, germ);
            ToMonsterZone(engine, attacker);
            NextTurn(engine, Phase.Battle);
            engine.Attack(attacker, germ);
            while (engine.PendingPrompt != null)
            {
                if (engine.PendingPrompt.Text.Contains("Special Summon up to")) engine.AnswerCards(new[] { engine.PendingPrompt.Cards.ToList().IndexOf(copy) });   // "you can": the player picks
                else engine.Pass();
            }

            Assert.AreEqual(Zone.Graveyard, germ.Zone);
            Assert.AreEqual(Zone.MonsterZone, copy.Zone, "The copy comes from the Deck.");
            Assert.AreEqual(Position.FaceUpAttack, copy.Position);
            Assert.AreEqual(8000 - 500, engine.Teams[1].LifePoints, "500 from the Germ.");
            Assert.AreEqual(8000 - 800, engine.Teams[0].LifePoints, "800 battle damage (1800 - 1000) to the Germ's player.");
        }

        [Test]
        public void NuviaAndAshenWarden_AreDestroyedByANormalSummon_ButNotByAFlipSummon()
        {
            var nuvia = new Card("Crimson Beacon", 4, 2000, 800) { IsEffectMonster = true };
            Assert.IsTrue(EffectRegistry.ApplyTraits(nuvia, new[] { new EffectSpec { block = "DestroySelf", mode = "normalOnly", trigger = "normalSummoned" }, new EffectSpec { block = "StatPassive", atk = -200, per = "opposingMonsters" } }));
            var boar = new Card("Ashen Warden", 4, 2000, 500) { IsEffectMonster = true };
            Assert.IsTrue(EffectRegistry.ApplyTraits(boar, new[] { new EffectSpec { block = "DestroySelf", mode = "normalOnly", trigger = "normalSummoned" }, new EffectSpec { block = "StatPassive", atk = -1000, per = "opposingAny" } }));
            var foe = Monster("Foe");
            var engine = OneVsOne(new Card[] { nuvia, boar }, new[] { foe });
            ToMonsterZone(engine, boar, Position.FaceDownDefense);
            ToMonsterZone(engine, foe);
            ToHand(engine, nuvia);
            engine.NormalSummon(nuvia);
            while (engine.PendingPrompt != null) engine.Pass();
            Assert.AreEqual(Zone.Graveyard, nuvia.Zone, "Normal Summoned: destroyed.");

            NextTurn(engine);
            NextTurn(engine);
            engine.FlipSummon(boar);
            while (engine.PendingPrompt != null) engine.Pass();
            Assert.AreEqual(Zone.MonsterZone, boar.Zone, "A Flip Summon is how it is meant to be summoned.");
            Assert.AreEqual(1000, boar.Attack, "-1000 while the opponent has a monster.");
        }

        [Test]
        public void CobaltMantle_DrawsWhenItInflictsDamage_ButNotWhenAnotherMonsterDoes()
        {
            var sorcerer = new Card("Cobalt Mantle", 4, 900, 1400) { IsEffectMonster = true };
            Assert.IsTrue(EffectRegistry.ApplyTraits(sorcerer, new[] { new EffectSpec { block = "DrawCards", side = "you", amount = 1, trigger = "damageInflicted", onlySelf = true } }));
            var other = Monster("Other", 1500);
            var engine = OneVsOne(new Card[] { sorcerer, other }, new Card[0]);
            ToMonsterZone(engine, sorcerer);
            ToMonsterZone(engine, other);
            NextTurn(engine);
            NextTurn(engine, Phase.Battle);
            var hand = engine.TurnOrder[0].Hand.Count;
            engine.DirectAttack(other);
            while (engine.PendingPrompt != null) engine.Pass();
            Assert.AreEqual(hand, engine.TurnOrder[0].Hand.Count, "Another monster inflicted the damage.");
            engine.DirectAttack(sorcerer);
            while (engine.PendingPrompt != null) engine.Pass();
            Assert.AreEqual(hand + 1, engine.TurnOrder[0].Hand.Count);
        }

        [Test]
        public void UmberWarden_And_QuietHerald_ReactToAPositionChange()
        {
            var crass = new Card("Umber Warden", 4, 1350, 1400) { IsEffectMonster = true };
            Assert.IsTrue(EffectRegistry.ApplyTraits(crass, new[] { new EffectSpec { block = "ReturnToHand", side = "opponent", count = 1, trigger = "changedToAttack" } }));
            var dream = new Card("Quiet Herald", 3, 1200, 900) { IsEffectMonster = true };
            Assert.IsTrue(EffectRegistry.ApplyTraits(dream, new[] { new EffectSpec { block = "DestroyMonsters", side = "opponent", count = 1, trigger = "changedToDefense" } }));
            Card foe1 = Monster("Foe 1"), foe2 = Monster("Foe 2");
            var engine = OneVsOne(new Card[] { crass, dream }, new[] { foe1, foe2 });
            ToMonsterZone(engine, crass, Position.FaceUpDefense);
            ToMonsterZone(engine, dream, Position.FaceUpAttack);
            ToMonsterZone(engine, foe1);
            ToMonsterZone(engine, foe2);
            engine.ChangePosition(crass);
            Choose(engine, foe1);
            while (engine.PendingPrompt != null) engine.Pass();
            Assert.AreEqual(Zone.Hand, foe1.Zone);
            engine.ChangePosition(dream);
            Choose(engine, foe2);
            while (engine.PendingPrompt != null) engine.Pass();
            Assert.AreEqual(Zone.Graveyard, foe2.Zone);
        }

        [Test]
        public void GildedCrane_Burns500EachTimeYouGainLife()
        {
            var princess = new Card("Gilded Crane", 4, 1300, 1500) { IsEffectMonster = true };
            Assert.IsTrue(EffectRegistry.ApplyTraits(princess, new[] { new EffectSpec { block = "ChangeLife", side = "opponent", mode = "damage", amount = 500, trigger = "lifeGained" } }));
            var heal = Make("Heal", CardKind.Spell, new EffectSpec { block = "ChangeLife", side = "you", mode = "gain", amount = 500 });
            var engine = OneVsOne(new Card[] { princess, heal }, new Card[0]);
            ToMonsterZone(engine, princess);
            ToHand(engine, heal);
            engine.Activate(heal);
            while (engine.PendingPrompt != null) engine.Pass();
            Assert.AreEqual(8500, engine.Teams[0].LifePoints);
            Assert.AreEqual(7500, engine.Teams[1].LifePoints);
        }

        // ---------- Batch L6: answers to named cards, class negations, window traps, lasting rules ----------

        [Test]
        public void AmberHarrier_NegatesOtherTraps_ButNotItself()
        {
            var decree = Make("Amber Harrier", CardKind.Trap, Rule("negatesOtherTraps"));
            decree.Continuous = true;
            var other = Make("Other trap", CardKind.Trap, new EffectSpec { block = "ChangeLife", side = "opponent", mode = "damage", amount = 500 });
            var engine = OneVsOne(new[] { decree, other }, new Card[0]);
            ToSpellTrapZone(engine, decree, faceUp: true);
            ToSpellTrapZone(engine, other, faceUp: true);
            Assert.IsTrue(engine.EffectNegated(other));
            Assert.IsFalse(engine.EffectNegated(decree));
        }

        [Test]
        public void FrostLantern_SpellsMustBeSetFirst_AndWaitForALaterTurn()
        {
            var fragrance = Make("Frost Lantern", CardKind.Trap, Rule("setFirst"));
            fragrance.Continuous = true;
            var burn = Make("Burn", CardKind.Spell, new EffectSpec { block = "ChangeLife", side = "opponent", mode = "damage", amount = 100 });
            var engine = OneVsOne(new[] { fragrance, burn }, new Card[0]);
            ToSpellTrapZone(engine, fragrance, faceUp: true);
            ToHand(engine, burn);
            StringAssert.Contains("Set", engine.CheckActivate(burn));
            engine.Set(burn);
            StringAssert.Contains("next turn", engine.CheckActivate(burn));
            NextTurn(engine);
            NextTurn(engine);
            Assert.IsNull(engine.CheckActivate(burn));
        }

        [Test]
        public void JadeLantern_AnswersDamage_With700PlusPerCopyInTheGraveyard()
        {
            var ar = Make("Jade Lantern", CardKind.Trap, new EffectSpec { block = "ChangeLife", side = "opponent", mode = "damage", amount = 700, count = 300, per = "copiesInGraveyard", window = "damageTaken", windowSeat = "own" });
            var copy = Make("Jade Lantern", CardKind.Trap, new EffectSpec { block = "ChangeLife", side = "opponent", mode = "damage", amount = 700, count = 300, per = "copiesInGraveyard" });
            var burn = Make("Burn", CardKind.Spell, new EffectSpec { block = "ChangeLife", side = "opponent", mode = "damage", amount = 500 });
            var engine = OneVsOne(new[] { ar, copy }, new[] { burn });
            engine.MoveCard(copy, Zone.Graveyard);
            ToSpellTrapZone(engine, ar, faceUp: false);
            NextTurn(engine);
            ToHand(engine, burn);
            engine.Activate(burn);
            CollectionAssert.Contains(engine.PendingPrompt.Cards, ar);
            Choose(engine, ar);
            while (engine.PendingPrompt != null) engine.Pass();

            Assert.AreEqual(8000 - 500, engine.Teams[0].LifePoints);
            Assert.AreEqual(8000 - 700 - 300, engine.Teams[1].LifePoints, "700 plus 300 for the other copy in the Graveyard.");
        }

        [Test]
        public void Gust_AnswersTheDestructionOfYourSpell()
        {
            var gust = Make("Hollow Golem", CardKind.Trap, new EffectSpec { block = "DestroySpellTrap", side = "all", kind = "any", count = 1, window = "spellDestroyed", windowSeat = "own" });
            var spell = Make("My spell", CardKind.Spell, new EffectSpec { block = "ChangeLife", side = "you", mode = "gain", amount = 100 });
            spell.Continuous = true;
            var storm = Make("Typhoon", CardKind.Spell, new EffectSpec { block = "DestroySpellTrap", side = "all", kind = "any", count = 1 });
            var target = Make("Foe card", CardKind.Trap);
            var engine = OneVsOne(new[] { gust, spell }, new[] { storm, target });
            ToSpellTrapZone(engine, spell, faceUp: true);
            ToSpellTrapZone(engine, gust, faceUp: false);
            NextTurn(engine);
            ToSpellTrapZone(engine, target, faceUp: false);
            ToHand(engine, storm);
            engine.Activate(storm);
            bool gustUsed = false, typhoonAimed = false;
            while (engine.PendingPrompt != null)
            {
                var prompt = engine.PendingPrompt;
                var cards = prompt.Cards;
                if (prompt.IsResponse && cards != null && cards.Contains(gust) && !gustUsed) { Choose(engine, gust); gustUsed = true; }
                else if (!prompt.IsResponse && !typhoonAimed && cards != null && cards.Contains(spell)) { Choose(engine, spell); typhoonAimed = true; }   // the Typhoon's target
                else if (!prompt.IsResponse && gustUsed && cards != null && cards.Contains(target)) Choose(engine, target);                              // Gust's target
                else engine.Pass();
            }
            Assert.IsTrue(gustUsed, "Gust was offered when the Spell Card was destroyed.");
            Assert.AreEqual(Zone.Graveyard, target.Zone, "Gust destroyed a Spell or Trap Card.");
        }

        [Test]
        public void FrostSprite_MakesAUmberHarrierEachStandby_AndStopsItsControllerFromSummoning()
        {
            var jam = Make("Frost Sprite", CardKind.Spell,
                new EffectSpec { block = "SummonToken", name = "Umber Harrier", atk = 500, def = 500, monsterType = "Aqua", attribute = "WATER", trigger = "yourStandby" }, Rule("controllerCannotSummon"));
            jam.Continuous = true;
            Card a = Monster("A");
            var engine = OneVsOne(new[] { jam, a }, new Card[0]);
            ToSpellTrapZone(engine, jam, faceUp: true);
            ToHand(engine, a);
            StringAssert.Contains("Frost Sprite", engine.CheckNormalSummon(a));
            NextTurn(engine);
            NextTurn(engine);
            Assert.AreEqual(1, engine.TurnOrder[0].Monsters.Count(m => m.Name == "Umber Harrier"));
        }

        [Test]
        public void FluteOfSummoningDragon_SummonsUpToTwoDragonsFromTheHand_WithSlateSprite()
        {
            var flute = Make("Amber Wisp", CardKind.Spell, new EffectSpec { block = "SummonFromHand", monsterType = "Dragon", count = 2, requiresName = "Slate Sprite" });
            var lord = new Card("Slate Sprite", 4, 1200, 1100) { MonsterType = "Spellcaster" };
            Card d1 = Monster("Dragon 1", 2000, "Dragon"), d2 = Monster("Dragon 2", 2000, "Dragon"), d3 = Monster("Dragon 3", 2000, "Dragon");
            var engine = OneVsOne(new[] { flute, lord, d1, d2, d3 }, new Card[0]);
            ToMonsterZone(engine, lord);
            foreach (var c in new[] { flute, d1, d2, d3 }) ToHand(engine, c);
            engine.Activate(flute);
            Choose(engine, d1, d2);
            engine.AnswerOption(0);
            engine.AnswerOption(0);
            while (engine.PendingPrompt != null) engine.Pass();
            Assert.AreEqual(Zone.MonsterZone, d1.Zone);
            Assert.AreEqual(Zone.MonsterZone, d2.Zone);
            Assert.AreEqual(Zone.Hand, d3.Zone);
        }

        // ---------- Batch M3: attack and Standby monsters, tribute-self monsters ----------

        private static Card Eff(string name, int level, int atk, int def, params EffectSpec[] specs)
        {
            var card = new Card(name, level, atk, def) { IsEffectMonster = true, MonsterType = "Warrior", Attribute = "Earth" };
            Assert.IsTrue(EffectRegistry.ApplyTraits(card, specs.Where(s => EffectRegistry.IsTrait(s) || EffectRegistry.IsTrigger(s))), name + " does not build.");
            var activation = specs.Where(s => !EffectRegistry.IsTrait(s) && !EffectRegistry.IsTrigger(s)).ToList();
            if (activation.Count > 0) card.Effect = EffectRegistry.Create(activation);
            card.ActivationWindow = CardTrigger.ParseWindow(specs.Select(s => s.window).FirstOrDefault(w => !string.IsNullOrEmpty(w)));
            card.WindowSeat = specs.Select(s => s.windowSeat).FirstOrDefault(w => !string.IsNullOrEmpty(w));
            return card;
        }

        [Test]
        public void IvoryWarden_NeedsAndPays1000LifePointsToAttack()
        {
            var elf = Eff("Ivory Warden", 4, 2000, 800, new EffectSpec { block = "AttackCost", amount = 1000 });
            var engine = OneVsOne(new Card[] { elf }, new Card[0]);
            ToMonsterZone(engine, elf);
            NextTurn(engine);
            NextTurn(engine, Phase.Battle);
            engine.DirectAttack(elf);
            while (engine.PendingPrompt != null) engine.Pass();
            Assert.AreEqual(8000 - 1000, engine.Teams[0].LifePoints, "1000 paid to attack.");
            Assert.AreEqual(8000 - 2000, engine.Teams[1].LifePoints);
        }

        [Test]
        public void CopperMantle_PiercesDefensePositionMonsters()
        {
            var beast = Eff("Copper Mantle", 4, 1400, 1200, new EffectSpec { block = "PiercingAttacker" });
            var wall = new Card("Wall", 4, 0, 800);
            var engine = OneVsOne(new Card[] { beast }, new Card[] { wall });
            ToMonsterZone(engine, beast);
            ToMonsterZone(engine, wall, Position.FaceUpDefense);
            NextTurn(engine);
            NextTurn(engine, Phase.Battle);
            engine.Attack(beast, wall);
            while (engine.PendingPrompt != null) engine.Pass();
            Assert.AreEqual(Zone.Graveyard, wall.Zone);
            Assert.AreEqual(8000 - 600, engine.Teams[1].LifePoints, "1400 - 800 = 600 piercing damage.");
        }

        [Test]
        public void HollowWisp_ReturnsToTheHandAtTheEndOfYourTurn()
        {
            var worm = Eff("Hollow Wisp", 3, 1400, 700, new EffectSpec { block = "ReturnsToHandAtEnd" });
            var engine = OneVsOne(new Card[] { worm }, new Card[0]);
            ToMonsterZone(engine, worm);
            EndTurn(engine);
            Assert.AreEqual(Zone.Hand, worm.Zone);
        }

        [Test]
        public void LunarBeacon_Gains500ForEveryNormalSummon_OfAnyPlayer()
        {
            var pup = Eff("Lunar Beacon", 4, 1000, 1500, new EffectSpec { block = "ChangeLife", side = "you", mode = "gain", amount = 500, trigger = "anyNormalSummon" });
            Card mine = Monster("Mine"), foe = Monster("Foe");
            var engine = OneVsOne(new Card[] { pup, mine }, new[] { foe });
            ToMonsterZone(engine, pup);
            ToHand(engine, mine);
            engine.NormalSummon(mine);
            while (engine.PendingPrompt != null) engine.Pass();
            Assert.AreEqual(8500, engine.Teams[0].LifePoints);
            NextTurn(engine);
            ToHand(engine, foe);
            engine.NormalSummon(foe);
            while (engine.PendingPrompt != null) engine.Pass();
            Assert.AreEqual(9000, engine.Teams[0].LifePoints, "The opponent's summon counts too.");
        }

        [Test]
        public void RustMantle_GainsLifeInYourStandby_WhileInTheGraveyard()
        {
            var marie = Eff("Rust Mantle", 5, 1700, 1200, new EffectSpec { block = "ChangeLife", side = "you", mode = "gain", amount = 200, trigger = "graveyardStandby" });
            var engine = OneVsOne(new Card[] { marie }, new Card[0]);
            engine.MoveCard(marie, Zone.Graveyard);
            NextTurn(engine);
            NextTurn(engine);
            Assert.AreEqual(8200, engine.Teams[0].LifePoints);
        }

        // ---------- Batch L7 / M4: type and Attribute changes, Azure Keeper, Cinder Warden, control-shift monsters ----------

        [Test]
        public void SevenCompleted_YouChooseAtkOrDef_ForGood()
        {
            var seven = Make("Ashen Lantern", CardKind.Spell, new EffectSpec { block = "Equip", mode = "choice", amount = 700, monsterType = "Machine" });
            Card robot = Monster("Robot", 1000, "Machine");
            var engine = OneVsOne(new[] { seven, robot }, new Card[0]);
            ToMonsterZone(engine, robot);
            ToHand(engine, seven);
            engine.Activate(seven);
            Choose(engine, robot);
            engine.AnswerOption(1);   // DEF
            Assert.AreEqual(1000, robot.Attack);
            Assert.AreEqual(1700, robot.Defense);
        }

        [Test]
        public void PaleHerald_MakesTheWarriorADragon_UntilItLeaves()
        {
            var attack = Make("Pale Herald", CardKind.Spell, new EffectSpec { block = "Equip", atk = 500, def = 500, monsterType = "Warrior", mode = "overrideType", mode2 = "Dragon" });
            Card knight = Monster("Knight");
            var engine = OneVsOne(new[] { attack, knight }, new Card[0]);
            ToMonsterZone(engine, knight);
            ToHand(engine, attack);
            engine.Activate(attack);
            Choose(engine, knight);
            Assert.AreEqual("Dragon", knight.MonsterType);
            Assert.AreEqual(1500, knight.Attack);
            engine.DebugDestroy(attack);
            Assert.AreEqual("Warrior", knight.MonsterType);
        }

        [Test]
        public void DuskHarrier_ChangesTheAttribute()
        {
            var scroll = Make("Dusk Harrier", CardKind.Spell, new EffectSpec { block = "Equip", mode = "chooseAttribute" });
            Card knight = Monster("Knight");
            var engine = OneVsOne(new[] { scroll, knight }, new Card[0]);
            ToMonsterZone(engine, knight);
            ToHand(engine, scroll);
            engine.Activate(scroll);
            Choose(engine, knight);
            engine.AnswerOption(4);   // FIRE
            Assert.AreEqual("FIRE", knight.Attribute);
        }

        [Test]
        public void AzureKeeper_OnlyOnYourSide_AndTheOpponentMustAttackTheEquippedMonster()
        {
            var ring = Make("Azure Keeper", CardKind.Spell, new EffectSpec { block = "Equip", atk = -500, def = -500, mode = "drawAttacks", side = "you" });
            Card bait = Monster("Bait", 1500), other = Monster("Other"), attacker = Monster("Attacker", 1000), foeMonster = Monster("Foe monster");
            var engine = OneVsOne(new[] { ring, bait, other }, new[] { attacker, foeMonster });
            ToMonsterZone(engine, bait);
            ToMonsterZone(engine, other);
            ToMonsterZone(engine, attacker);
            ToMonsterZone(engine, foeMonster);
            ToHand(engine, ring);
            engine.Activate(ring);
            CollectionAssert.AreEquivalent(new[] { bait, other }, engine.PendingPrompt.Cards, "Only your own monsters.");
            Choose(engine, bait);
            NextTurn(engine, Phase.Battle);
            Assert.IsNull(engine.CheckAttack(attacker, bait));
            StringAssert.Contains("must be attacked first", engine.CheckAttack(attacker, other));
            Assert.IsNotNull(engine.CheckDirectAttack(attacker));
        }

        [Test]
        public void AzureHerald_AndMinar_ReactToBeingDiscardedByAnOpponentsEffect()
        {
            var snake = Eff("Azure Herald", 3, 800, 900, new EffectSpec { block = "DrawCards", side = "you", amount = 2, trigger = "discardedByFoe" });
            var cinderBeacon = Eff("Cinder Beacon", 3, 850, 750, new EffectSpec { block = "ChangeLife", side = "opponent", mode = "damage", amount = 1000, trigger = "discardedByFoe" });
            var thornWarden = Make("Thorn Warden", CardKind.Spell, new EffectSpec { block = "LookAtHand" });
            var engine = OneVsOne(new Card[] { thornWarden }, new Card[] { snake, cinderBeacon });
            ToHand(engine, thornWarden);
            ToHand(engine, snake);
            ToHand(engine, cinderBeacon);
            var foe = engine.TurnOrder[1];
            foreach (var c in foe.Hand.Where(c => c != snake && c != cinderBeacon).ToList()) engine.MoveCard(c, Zone.Deck);
            int hand = foe.Hand.Count;
            engine.Activate(thornWarden);
            Choose(engine, cinderBeacon);
            while (engine.PendingPrompt != null) engine.Pass();
            Assert.AreEqual(8000 - 1000, engine.Teams[0].LifePoints, "Cinder Beacon hurt the player who discarded it.");
        }

        // ---------- Batch S1: monsters with a Special Summon procedure ----------

        private static EffectSpec Procedure(string mode, string name = null, int count = 0, string attribute = null, string type = null, int turns = 0, bool fromHand = false) =>
            new EffectSpec { block = "SpecialSummonProcedure", mode = mode, name = name, count = count, attribute = attribute, monsterType = type, turns = turns, fromHand = fromHand };

        [Test]
        public void QuietCrane_NeedsThreeNamedMonsters_AsTributes_AndCannotBePlayedNormally()
        {
            var gate = Eff("Quiet Crane", 11, 3750, 3400, Procedure("tribute", "Brass Harrier|Opal Sprite|Opal Totem"));
            Card sanga = Monster("Brass Harrier"), opalSprite = Monster("Opal Sprite"), opalTotem = Monster("Opal Totem");
            var engine = OneVsOne(new Card[] { gate, sanga, opalSprite, opalTotem }, new Card[0]);
            ToHand(engine, gate);
            StringAssert.Contains("Brass Harrier", engine.CheckSpecialSummonProcedure(gate));
            StringAssert.Contains("Special Summoned", engine.CheckNormalSummon(gate));
            StringAssert.Contains("Special Summoned", engine.CheckSet(gate));
            foreach (var god in new[] { sanga, opalSprite, opalTotem }) ToMonsterZone(engine, god);
            Assert.IsNull(engine.CheckSpecialSummonProcedure(gate));

            engine.SpecialSummonProcedure(gate);
            Choose(engine, sanga);
            Choose(engine, opalSprite);
            Choose(engine, opalTotem);
            engine.AnswerOption(0);
            while (engine.PendingPrompt != null) engine.Pass();
            Assert.AreEqual(Zone.MonsterZone, gate.Zone);
            Assert.AreEqual(Zone.Graveyard, sanga.Zone);
            Assert.AreEqual(Position.FaceUpAttack, gate.Position);
            Assert.AreEqual(0, engine.TurnOrder[0].NormalSummonedOnTurn, "A Special Summon does not use the Normal Summon of the turn.");
        }

        [Test]
        public void FrostTotem_Plus300DuringYourBattlePhaseOnly()
        {
            var spirit = Eff("Frost Totem", 4, 1700, 1000, Procedure("banish", count: 1, attribute: "FIRE"), new EffectSpec { block = "ContinuousAura", atk = 300, side = "self", mode = "ownBattle" });
            var engine = OneVsOne(new Card[] { spirit }, new Card[0]);
            ToMonsterZone(engine, spirit);
            Assert.AreEqual(1700, spirit.Attack);
            GoTo(engine, Phase.Battle);
            Assert.AreEqual(2000, spirit.Attack);
        }

        // ---------- Batch F1: Fusion and Ritual ----------

        private static Card FusionMonster(string name, string materials, int level = 5, int atk = 1900, int def = 1400)
        {
            var card = new Card(name, level, atk, def) { IsEffectMonster = false, MonsterType = "Thunder", Attribute = "Wind" };
            Assert.IsTrue(EffectRegistry.ApplyTraits(card, new[] { new EffectSpec { block = "FusionMonster", name = materials } }));
            return card;
        }

        // A duel where player 1 owns the given Fusion Monsters in the Fusion Deck.
        private static DuelEngine FusionDuel(Card[] main, Card[] fusions, Card[] foe = null)
        {
            var decks = new[] { new[] { MakeDeck(main) }, new[] { MakeDeck(foe ?? new Card[0]) } };
            var extra = new[] { new[] { fusions.ToList() }, new[] { new System.Collections.Generic.List<Card>() } };
            var engine = new DuelEngine(decks, 8000, 0, 0, DuelEngine.MinDeckSize, false, extra);
            engine.Start();
            return engine;
        }

        private static Card Poly() => Make("Frost Keeper", CardKind.Spell, new EffectSpec { block = "FusionSummon" });

        [Test]
        public void FrostKeeper_FusesTheMaterialsFromHandAndField_IntoTheFusionMonster()
        {
            var kaminari = FusionMonster("Mossy Sprite", "Ivory Beacon|Crimson Mantle");
            Card ivoryBeacon = Monster("Ivory Beacon"), ball = Monster("Crimson Mantle");
            var poly = Poly();
            var engine = FusionDuel(new[] { poly, ivoryBeacon, ball }, new[] { kaminari });
            ToHand(engine, poly);
            ToHand(engine, ivoryBeacon);
            ToMonsterZone(engine, ball);
            Assert.AreEqual(Zone.ExtraDeck, kaminari.Zone);
            engine.Activate(poly);
            Choose(engine, kaminari);
            Choose(engine, ivoryBeacon);
            Choose(engine, ball);
            engine.AnswerOption(0);
            while (engine.PendingPrompt != null) engine.Pass();

            Assert.AreEqual(Zone.MonsterZone, kaminari.Zone);
            Assert.AreEqual(Position.FaceUpAttack, kaminari.Position);
            Assert.AreEqual(Zone.Graveyard, ivoryBeacon.Zone);
            Assert.AreEqual(Zone.Graveyard, ball.Zone);
            Assert.AreEqual(0, engine.TurnOrder[0].NormalSummonedOnTurn, "A Special Summon.");
        }

        [Test]
        public void FrostKeeper_CannotBeUsedWithoutEveryMaterial()
        {
            var kaminari = FusionMonster("Mossy Sprite", "Ivory Beacon|Crimson Mantle");
            Card ivoryBeacon = Monster("Ivory Beacon");
            var poly = Poly();
            var engine = FusionDuel(new[] { poly, ivoryBeacon }, new[] { kaminari });
            ToHand(engine, poly);
            ToHand(engine, ivoryBeacon);
            Assert.IsNotNull(engine.CheckActivate(poly));
        }

        [Test]
        public void FusionSubstitute_StandsForOneMaterial_ButNotForTwo()
        {
            var kaminari = FusionMonster("Mossy Sprite", "Ivory Beacon|Crimson Mantle");
            var king = Monster("Thorn Lantern");
            king.IsFusionSubstitute = true;
            var king2 = Monster("Rust Beacon");
            king2.IsFusionSubstitute = true;
            Card ivoryBeacon = Monster("Ivory Beacon");
            var poly = Poly();
            var engine = FusionDuel(new[] { poly, king, king2, ivoryBeacon }, new[] { kaminari });
            ToHand(engine, poly);
            ToHand(engine, king);
            ToMonsterZone(engine, king2);
            Assert.IsNotNull(engine.CheckActivate(poly), "Two substitutes cannot stand for both materials.");
            ToHand(engine, ivoryBeacon);
            Assert.IsNull(engine.CheckActivate(poly), "Ivory Beacon + a substitute.");
        }

        [Test]
        public void AFusionMonster_NeverGoesToTheHandOrTheDeck_ItReturnsToTheFusionDeck()
        {
            var kaminari = FusionMonster("Mossy Sprite", "Ivory Beacon|Crimson Mantle");
            var bounce = Make("Bounce", CardKind.Spell, new EffectSpec { block = "ReturnToHand", side = "all", count = 1 });
            var engine = FusionDuel(new[] { bounce }, new[] { kaminari });
            engine.SpecialSummon(kaminari, Position.FaceUpAttack);
            ToHand(engine, bounce);
            engine.Activate(bounce);
            Choose(engine, kaminari);
            while (engine.PendingPrompt != null) engine.Pass();
            Assert.AreEqual(Zone.ExtraDeck, kaminari.Zone);
            Assert.IsTrue(engine.TurnOrder[0].ExtraDeck.Contains(kaminari));
            Assert.IsFalse(engine.TurnOrder[0].Hand.Contains(kaminari));
        }

        [Test]
        public void PaleBadger_Pays5000_ToSummonAFusionMonsterWithoutMaterials()
        {
            var kaminari = FusionMonster("Mossy Sprite", "Ivory Beacon|Crimson Mantle");
            var stein = new Card("Azure Warden", 2, 700, 500) { IsEffectMonster = true };
            stein.Effect = EffectRegistry.Create(new[] { new EffectSpec { block = "SummonFromExtraDeck", costLife = 5000 } });
            var engine = FusionDuel(new Card[] { stein }, new[] { kaminari });
            ToMonsterZone(engine, stein);
            engine.Activate(stein);
            Choose(engine, kaminari);
            while (engine.PendingPrompt != null) engine.Pass();
            Assert.AreEqual(3000, engine.Teams[0].LifePoints);
            Assert.AreEqual(Zone.MonsterZone, kaminari.Zone);
        }

        [Test]
        public void RitualSpell_SummonsTheRitualMonster_ForTributesOfEnoughLevelStars()
        {
            var ritualMonster = new Card("Azure Golem", 6, 2000, 1850) { MonsterType = "Fiend", Attribute = "Dark" };
            Assert.IsTrue(EffectRegistry.ApplyTraits(ritualMonster, new[] { new EffectSpec { block = "RitualMonster" } }));
            var spell = Make("Jade Golem", CardKind.Spell, new EffectSpec { block = "RitualSummon", name = "Azure Golem", amount = 6 });
            Card four = new Card("Four", 4, 1000, 1000), three = new Card("Three", 3, 1000, 1000);
            var engine = OneVsOne(new[] { spell, ritualMonster, four, three }, new Card[0]);
            ToHand(engine, spell);
            ToHand(engine, ritualMonster);
            ToHand(engine, four);
            foreach (var c in engine.TurnOrder[0].Hand.Where(c => c != spell && c != ritualMonster && c != four).ToList()) engine.MoveCard(c, Zone.Deck);   // only these cards in the hand
            Assert.IsNotNull(engine.CheckActivate(spell), "4 Level Stars are not enough.");
            ToMonsterZone(engine, three);
            Assert.IsNull(engine.CheckActivate(spell), "4 + 3 = 7 >= 6.");

            engine.Activate(spell);
            Choose(engine, three);   // 3 Stars: not enough, asked again
            Choose(engine, three, four);
            engine.AnswerOption(0);
            while (engine.PendingPrompt != null) engine.Pass();
            Assert.AreEqual(Zone.MonsterZone, ritualMonster.Zone);
            Assert.AreEqual(Zone.Graveyard, four.Zone);
            Assert.AreEqual(Zone.Graveyard, three.Zone);
        }

        [Test]
        public void AmberBeacon_Plus300_AndHalfTheTargetsAtkWhenAttacking()
        {
            var amberBeacon = Make("Amber Beacon", CardKind.Trap, new EffectSpec { block = "Equip", atk = 300, def = 300, mode = "halfTargetAtk" });
            Card knight = Monster("Knight", 1500), target = Monster("Target", 2000);
            var engine = OneVsOne(new[] { amberBeacon, knight }, new[] { target });
            ToMonsterZone(engine, knight);
            ToMonsterZone(engine, target);
            ToSpellTrapZone(engine, amberBeacon, faceUp: false);
            engine.Activate(amberBeacon);
            Choose(engine, knight);
            while (engine.PendingPrompt != null) engine.Pass();
            Assert.AreEqual(1800, knight.Attack);
            NextTurn(engine);
            NextTurn(engine, Phase.Battle);
            engine.Attack(knight, target);
            while (engine.PendingPrompt != null) engine.Pass();
            Assert.AreEqual(Zone.Graveyard, target.Zone, "1800 + half of 2000 = 2800 beats 2000.");
            Assert.AreEqual(1800, knight.Attack, "The bonus lasts for the battle only.");
        }

        [Test]
        public void EquipTributeSummon_BringsTheNamedMonsterOutOfTheDeck()
        {
            var amberBeacon = Make("Amber Beacon", CardKind.Trap, new EffectSpec { block = "Equip", atk = 300, def = 300, mode = "halfTargetAtk" });
            var jadeBadger = new Card("Jade Badger", 6, 2600, 1900) { MonsterType = "Fiend", Attribute = "Dark" };
            var ashenBeacon = new Card("Ashen Beacon", 8, 3000, 2300) { MonsterType = "Machine", Attribute = "Dark", IsEffectMonster = true };
            Assert.IsTrue(EffectRegistry.ApplyTraits(ashenBeacon, new[] { new EffectSpec { block = "SpecialSummonProcedure", mode = "equipTribute", name = "Jade Badger|Amber Beacon" } }));
            var engine = OneVsOne(new[] { amberBeacon, jadeBadger, ashenBeacon }, new Card[0]);
            ToMonsterZone(engine, jadeBadger);
            ToSpellTrapZone(engine, amberBeacon, faceUp: false);
            engine.Activate(amberBeacon);
            Choose(engine, jadeBadger);
            while (engine.PendingPrompt != null) engine.Pass();
            Assert.IsTrue(engine.EquipTributeCandidatesFor(amberBeacon));
            Assert.IsNull(engine.CheckEquipTributeSummon(amberBeacon));

            engine.EquipTributeSummon(amberBeacon);
            engine.AnswerOption(0);
            while (engine.PendingPrompt != null) engine.Pass();
            Assert.AreEqual(Zone.MonsterZone, ashenBeacon.Zone);
            Assert.AreEqual(Zone.Graveyard, jadeBadger.Zone);
            Assert.AreEqual(Zone.Graveyard, amberBeacon.Zone);
        }

        // ---------- Batch R1: the rest of the cards that need no change of the board ----------

        [Test]
        public void CrimsonWarden_Gains1000OnlyInDefensePosition()
        {
            var fairy = Eff("Crimson Warden", 4, 1700, 1000, new EffectSpec { block = "ChangeLife", side = "you", mode = "gain", amount = 1000, trigger = "yourStandby", onlyDefensePosition = true });
            var engine = OneVsOne(new Card[] { fairy }, new Card[0]);
            ToMonsterZone(engine, fairy, Position.FaceUpAttack);
            EndTurn(engine);
            EndTurn(engine);
            Assert.AreEqual(8000, engine.Teams[0].LifePoints, "Attack Position: nothing.");
            engine.DebugTurnCard(fairy, Position.FaceUpDefense);
            EndTurn(engine);
            EndTurn(engine);
            Assert.AreEqual(9000, engine.Teams[0].LifePoints);
        }

        [Test]
        public void ThornHarrier_Plus500WhenFlipped_AndTheDestroyerLoses500()
        {
            var slate = Eff("Thorn Harrier", 4, 1900, 400, new EffectSpec { block = "BoostSelf", atk = 500, def = 500, trigger = "flip" }, new EffectSpec { block = "ReduceStats", amount = 500, trigger = "sentByBattle" });
            Card attacker = Monster("Attacker", 3000);
            var engine = OneVsOne(new Card[] { slate }, new[] { attacker });
            ToMonsterZone(engine, slate, Position.FaceDownDefense);
            ToMonsterZone(engine, attacker);
            NextTurn(engine, Phase.Battle);
            engine.Attack(attacker, slate);
            while (engine.PendingPrompt != null) engine.Pass();
            Assert.AreEqual(Zone.Graveyard, slate.Zone, "1900 + 500 = 2400 loses to 3000.");
            Assert.AreEqual(2500, attacker.Attack, "The monster that destroyed it loses 500 ATK.");
        }

        [Test]
        public void Zombyra_CannotAttackDirectly_AndLoses200AtkPerKill()
        {
            var zombyra = Eff("Lunar Badger", 4, 2100, 500, new EffectSpec { block = "NoDirectAttack" }, new EffectSpec { block = "ReduceSelf", amount = 200, trigger = "killedInBattle" });
            Card victim = Monster("Victim", 500);
            var engine = OneVsOne(new Card[] { zombyra }, new[] { victim });
            ToMonsterZone(engine, zombyra);
            NextTurn(engine);
            NextTurn(engine, Phase.Battle);
            StringAssert.Contains("directly", engine.CheckDirectAttack(zombyra));
            ToMonsterZone(engine, victim);
            engine.Attack(zombyra, victim);
            while (engine.PendingPrompt != null) engine.Pass();
            Assert.AreEqual(Zone.Graveyard, victim.Zone);
            Assert.AreEqual(1900, zombyra.Attack);
        }

        [Test]
        public void WillowHerald_TheAttackerCannotAttackInItsFollowingTurn_UnlessZombie()
        {
            var lizard = Eff("Willow Herald", 3, 850, 800, new EffectSpec { block = "LocksAttackerNextTurn", exceptType = "Zombie" });
            Card warrior = Monster("Warrior", 700), zombie = Monster("Zombie", 700, "Zombie");
            var engine = OneVsOne(new Card[] { lizard }, new[] { warrior, zombie });
            ToMonsterZone(engine, lizard, Position.FaceUpDefense);
            ToMonsterZone(engine, warrior);
            ToMonsterZone(engine, zombie);
            NextTurn(engine, Phase.Battle);
            engine.Attack(warrior, lizard);
            while (engine.PendingPrompt != null) engine.Pass();
            engine.Attack(zombie, lizard);
            while (engine.PendingPrompt != null) engine.Pass();
            NextTurn(engine);
            NextTurn(engine, Phase.Battle);   // the following turn of the opponent
            StringAssert.Contains("locks its attacker", engine.CheckDirectAttack(warrior) ?? engine.CheckAttack(warrior, lizard) ?? "");
        }

        [Test]
        public void PaleLantern_EveryCardSentToTheGraveyardIsRemovedFromPlay()
        {
            var banisher = Eff("Pale Lantern", 3, 100, 2000, new EffectSpec { block = "LastingRule", mode = "graveyardToBanished" });
            Card dying = Monster("Dying");
            var burn = Make("Burn", CardKind.Spell, new EffectSpec { block = "ChangeLife", side = "opponent", mode = "damage", amount = 100 });
            var engine = OneVsOne(new Card[] { banisher, dying, burn }, new Card[0]);
            ToMonsterZone(engine, banisher);
            ToMonsterZone(engine, dying);
            engine.DebugDestroy(dying);
            Assert.AreEqual(Zone.Banished, dying.Zone);
            ToHand(engine, burn);
            engine.Activate(burn);
            while (engine.PendingPrompt != null) engine.Pass();
            Assert.AreEqual(Zone.Banished, burn.Zone, "A used Spell is removed from play too.");
        }

        [Test]
        public void BrassBadger_SendsTheAttackerBackToTheHand()
        {
            var wall = Eff("Brass Badger", 4, 1000, 1850, new EffectSpec { block = "ReturnsAttacker" });
            Card attacker = Monster("Attacker", 1000);
            var engine = OneVsOne(new Card[] { wall }, new[] { attacker });
            ToMonsterZone(engine, wall, Position.FaceUpDefense);
            ToMonsterZone(engine, attacker);
            NextTurn(engine, Phase.Battle);
            engine.Attack(attacker, wall);
            while (engine.PendingPrompt != null) engine.Pass();
            Assert.AreEqual(Zone.Hand, attacker.Zone);
        }

        [Test]
        public void LunarHerald_BothAreRemovedFromPlay()
        {
            var warrior = Eff("Lunar Herald", 4, 1200, 1000, new EffectSpec { block = "BanishesInBattle" });
            Card attacker = Monster("Attacker", 1000);
            var engine = OneVsOne(new Card[] { warrior }, new[] { attacker });
            ToMonsterZone(engine, warrior);
            ToMonsterZone(engine, attacker);
            NextTurn(engine, Phase.Battle);
            engine.Attack(attacker, warrior);
            while (engine.PendingPrompt != null) engine.Pass();
            Assert.AreEqual(Zone.Banished, warrior.Zone);
            Assert.AreEqual(Zone.Banished, attacker.Zone);
        }

        [Test]
        public void PaleSprite_Plus2000OnlyAgainstWarriors_AndOnlyDuringTheBattle()
        {
            var kinetic = Eff("Pale Sprite", 3, 1350, 1800, new EffectSpec { block = "BattleBonus", atk = 2000, def = 2000, monsterType = "Warrior" });
            kinetic.MonsterType = "Machine";
            Card hero = Monster("Hero", 3000);
            var engine = OneVsOne(new Card[] { kinetic }, new[] { hero });
            ToMonsterZone(engine, kinetic);
            ToMonsterZone(engine, hero);
            NextTurn(engine, Phase.Battle);
            engine.Attack(hero, kinetic);
            while (engine.PendingPrompt != null) engine.Pass();
            Assert.AreEqual(Zone.Graveyard, hero.Zone, "1350 + 2000 = 3350 beats 3000.");
            Assert.AreEqual(1350, kinetic.Attack, "The bonus is gone after the battle.");
        }

        // ---------- Batch R3 ----------

        [Test]
        public void SlateTotem_NeedsNoTribute_WhenOutnumberedByTwo()
        {
            var fiend = Eff("Slate Totem", 6, 2200, 1200, new EffectSpec { block = "FreeSummonWhenOutnumbered" });
            var a = Monster("A", 100); var b = Monster("B", 100);
            var engine = OneVsOne(new Card[] { fiend }, new[] { a, b });
            ToMonsterZone(engine, a); ToMonsterZone(engine, b);
            Assert.AreEqual(0, fiend.TributesNeeded);
        }

        [Test]
        public void AshenKeeper_AttacksOnlyAfterTributingAnotherMonster()
        {
            var panther = Eff("Ashen Keeper", 4, 2000, 1600, new EffectSpec { block = "AttackNeedsTribute" });
            var other = Monster("Other", 100);
            var engine = OneVsOne(new Card[] { panther, other }, new Card[0]);
            ToMonsterZone(engine, panther);
            NextTurn(engine); NextTurn(engine, Phase.Battle);
            Assert.IsNotNull(engine.CheckDirectAttack(panther), "no other monster to offer");
            ToMonsterZone(engine, other);
            Assert.IsNull(engine.CheckDirectAttack(panther));
            engine.DirectAttack(panther);
            Choose(engine, other);
            while (engine.PendingPrompt != null) engine.Pass();
            Assert.AreEqual(Zone.Graveyard, other.Zone);
        }
    }
}

using System.Linq;
using NUnit.Framework;
using static DuelChaos.Engine.Tests.TestUtil;

namespace DuelChaos.Engine.Tests
{
    // Batches (2026-10-18): Umber Crane, Lunar Golem, Night Sprite, Azure Crane, Willow Sprite, Velvet Herald,
    // Rust Sprite, Slate Herald, Azure Harrier. The settings are the same as in cards.json.
    public class GraveyardSummonAndFlipEffectTests
    {
        private static readonly EffectSpec[] UmberCrane = { new EffectSpec { block = "SummonFromDeck", attribute = "EARTH", maxAtk = 1500, position = "attack", optional = true, trigger = "sentByBattle" } };
        private static readonly EffectSpec[] OpalBadger = { new EffectSpec { block = "ReturnToHand", side = "all", count = 1, trigger = "flip" } };
        private static readonly EffectSpec[] AzureCrane = { new EffectSpec { block = "DefenseAfterAttack" } };
        private static readonly EffectSpec[] WillowSprite = { new EffectSpec { block = "SummonFromDeck", maxAtk = 1500, mode = "afterLoss" } };
        private static readonly EffectSpec[] VelvetHerald = { new EffectSpec { block = "Equip", mode = "ekibyo", turns = 2 } };
        private static readonly EffectSpec[] SlateHerald = { new EffectSpec { block = "ChangeLife", side = "you", mode = "gain", per = "attackerAtk", window = "attackDeclared", windowSeat = "foe" } };
        private static readonly EffectSpec[] AzureHarrier = { new EffectSpec { block = "NegateAction", costHalfLife = true, window = "summoned", windowSeat = "foe", alsoInChain = true } };
        private static readonly EffectSpec[] StoneWisp = { new EffectSpec { block = "DestroySummoned", amount = 1000, mode = "normalOrFlip", window = "summoned", windowSeat = "foe" } };

        // A monster built the way CardFactory does (traits and triggers from its settings; the rest is its own effect).
        private static Card Monster(string name, int attack, EffectSpec[] specs = null, string type = null, string attribute = null, int defense = 1000, bool effect = false)
        {
            var card = new Card(name, 4, attack, defense) { MonsterType = type, Attribute = attribute, IsEffectMonster = effect || specs != null };
            if (specs != null)
            {
                Assert.IsTrue(EffectRegistry.ApplyTraits(card, specs), name + " does not build.");
                var own = specs.Where(spec => !EffectRegistry.IsTrait(spec)).ToList();
                if (own.Count > 0) card.Effect = EffectRegistry.Create(own);
            }
            return card;
        }

        // A Spell / Trap built the way CardFactory does.
        private static Card Spell(string name, CardKind kind, EffectSpec[] specs)
        {
            var activation = specs.Where(spec => !EffectRegistry.IsTrigger(spec) && !EffectRegistry.IsTrait(spec)).ToList();
            var card = new Card(name, activation.Count > 0 ? EffectRegistry.Create(activation) : new ContinuousOnly(), kind);
            Assert.IsTrue(EffectRegistry.ApplyTraits(card, specs.Where(spec => EffectRegistry.IsTrigger(spec) || EffectRegistry.IsTrait(spec))), name + " does not build.");
            card.ActivationWindow = CardTrigger.ParseWindow(specs.Select(spec => spec.window).FirstOrDefault(w => !string.IsNullOrEmpty(w)));
            card.WindowSeat = specs.Select(spec => spec.windowSeat).FirstOrDefault(w => !string.IsNullOrEmpty(w));
            card.AlsoInChain = specs.Any(spec => spec.alsoInChain);
            return card;
        }

        private static void Choose(DuelEngine engine, params Card[] cards)
        {
            var offered = engine.PendingPrompt.Cards.ToList();
            engine.AnswerCards(cards.Select(c => offered.IndexOf(c)).ToArray());
        }

        private static void ToDeck(DuelEngine engine, Card card)
        {
            if (card.Zone != Zone.Deck) engine.MoveCard(card, Zone.Deck);
        }

        // Player 2's monster attacks Player 1's monster in Player 2's Battle Phase (turn 2).
        private static void Player2Attacks(DuelEngine engine, Card attacker, Card target)
        {
            NextTurn(engine, Phase.Battle);
            engine.Attack(attacker, target);
        }

        // ---------- Umber Crane ----------

        [Test]
        public void UmberCrane_SentByBattle_SummonsAnEarthMonsterWith1500AtkOrLess()
        {
            var rat = Monster("Umber Crane", 1400, UmberCrane, "Beast", "EARTH", 1450);
            var earth = Monster("Earth monster", 1200, null, "Rock", "EARTH");
            var strongEarth = Monster("Too strong", 1800, null, "Rock", "EARTH");
            var water = Monster("Water monster", 1000, null, "Fish", "WATER");
            var attacker = Monster("Attacker", 2000);
            var engine = OneVsOne(new[] { rat, earth, strongEarth, water }, new[] { attacker });
            foreach (var card in new[] { earth, strongEarth, water }) ToDeck(engine, card);
            ToMonsterZone(engine, rat);
            ToMonsterZone(engine, attacker);

            Player2Attacks(engine, attacker, rat);

            CollectionAssert.AreEquivalent(new[] { earth }, engine.PendingPrompt.Cards, "Only an EARTH monster with 1500 ATK or less.");
            Choose(engine, earth);
            Assert.AreEqual(Zone.Graveyard, rat.Zone);
            Assert.AreEqual(Zone.MonsterZone, earth.Zone);
            Assert.AreEqual(Position.FaceUpAttack, earth.Position);
        }

        // ---------- Lunar Golem ----------

        [Test]
        public void OpalBadger_Flip_ReturnsAnyMonsterOnTheField_EvenAFaceDownOne_ToItsOwnersHand()
        {
            var hane = Monster("Lunar Golem", 450, OpalBadger, "Beast", "EARTH", 500);
            var foeSet = Monster("Face-down foe", 1500);
            var foeUp = Monster("Face-up foe", 1200);
            var engine = OneVsOne(new[] { hane }, new[] { foeSet, foeUp });
            ToMonsterZone(engine, hane, Position.FaceDownDefense);
            ToMonsterZone(engine, foeSet, Position.FaceDownDefense);
            ToMonsterZone(engine, foeUp);

            engine.FlipSummon(hane);

            CollectionAssert.AreEquivalent(new[] { hane, foeSet, foeUp }, engine.PendingPrompt.Cards, "'Regardless of position': every monster on the field, Lunar Golem too.");
            Choose(engine, foeSet);
            Assert.AreEqual(Zone.Hand, foeSet.Zone);
            Assert.AreSame(engine.TurnOrder[1], foeSet.Seat, "To its owner's hand.");
            Assert.AreEqual(Zone.MonsterZone, foeUp.Zone);
        }

        // Jad, 2026-10-19: a FLIP monster destroyed by battle stays on the field, marked as destroyed, until its FLIP effect has resolved (rulebook: Damage Step
        // moments 4 and 5). Nothing can choose it meanwhile, so Lunar Golem can not return itself.
        [Test]
        public void OpalBadger_FlippedByAttackAndDestroyed_StaysUntilItsEffectIsDone_AndCanNotChooseItself()
        {
            var hane = Monster("Lunar Golem", 450, OpalBadger, "Beast", "EARTH", 500);
            var attacker = Monster("Attacker", 2000);
            var engine = OneVsOne(new[] { hane }, new[] { attacker });
            ToMonsterZone(engine, hane, Position.FaceDownDefense);
            ToMonsterZone(engine, attacker);

            Player2Attacks(engine, attacker, hane);

            Assert.IsNotNull(engine.PendingPrompt, "The FLIP effect asks which monster to return.");
            CollectionAssert.AreEquivalent(new[] { attacker }, engine.PendingPrompt.Cards, "Lunar Golem is destroyed already: it can not choose itself.");
            Assert.AreEqual(Zone.MonsterZone, hane.Zone, "It is still on the field while its effect is waiting.");
            Assert.IsTrue(hane.DestroyedByBattle, "...marked as destroyed.");
            Choose(engine, attacker);
            Assert.AreEqual(Zone.Hand, attacker.Zone);
            Assert.AreEqual(Zone.Graveyard, hane.Zone, "After its effect it goes to the Graveyard.");
            Assert.IsFalse(hane.DestroyedByBattle);
        }

        [Test]
        public void OpalBadger_FlippedByAttackAndSurvives_CanChooseItself()
        {
            var hane = Monster("Lunar Golem", 450, OpalBadger, "Beast", "EARTH", 500);
            var attacker = Monster("Weak attacker", 400);
            var engine = OneVsOne(new[] { hane }, new[] { attacker });
            ToMonsterZone(engine, hane, Position.FaceDownDefense);
            ToMonsterZone(engine, attacker);

            Player2Attacks(engine, attacker, hane);

            CollectionAssert.AreEquivalent(new[] { hane, attacker }, engine.PendingPrompt.Cards, "It was not destroyed: it is a normal choice.");
            Choose(engine, hane);
            Assert.AreEqual(Zone.Hand, hane.Zone);
        }

        [Test]
        public void OpalBadger_ReturningAMonsterSendsItsEquipCardsToTheGraveyard()
        {
            var hane = Monster("Lunar Golem", 450, OpalBadger, "Beast", "EARTH", 500);
            var foe = Monster("Foe", 1500);
            var sword = Spell("Sword", CardKind.Spell, new[] { new EffectSpec { block = "Equip", atk = 500 } });
            var engine = OneVsOne(new[] { hane }, new[] { foe, sword });
            ToMonsterZone(engine, hane, Position.FaceDownDefense);
            ToMonsterZone(engine, foe);
            ToSpellTrapZone(engine, sword, faceUp: true);
            sword.EquippedTo = foe;
            foe.Equips.Add(sword);

            engine.FlipSummon(hane);
            Choose(engine, foe);

            Assert.AreEqual(Zone.Hand, foe.Zone);
            Assert.AreEqual(Zone.Graveyard, sword.Zone, "An Equip Card is destroyed when its monster leaves the field.");
        }

        // ---------- Azure Crane ----------

        [Test]
        public void AzureCrane_AfterAttacking_IsInDefenseAtTheEndOfTheBattlePhase_AndCannotChangeNextTurn()
        {
            var foeMonster = Monster("Target", 500);
            var goblin = Monster("Azure Crane", 2300, AzureCrane, "Warrior", "EARTH", 0);
            var engine = OneVsOne(new[] { foeMonster }, new[] { goblin });   // the Goblin is Player 2's: it attacks in turn 2
            ToMonsterZone(engine, foeMonster);
            ToMonsterZone(engine, goblin);
            NextTurn(engine, Phase.Battle);   // turn 2: Player 2

            engine.Attack(goblin, foeMonster);
            Assert.AreEqual(Position.FaceUpAttack, goblin.Position, "Still in Attack Position during the Battle Phase.");
            engine.GoToPhase(Phase.Main2);

            Assert.AreEqual(Position.FaceUpDefense, goblin.Position, "Changed to Defense at the end of the Battle Phase.");
            StringAssert.Contains("next turn", engine.CheckChangePosition(goblin));
            EndTurn(engine);   // turn 3
            EndTurn(engine);   // turn 4: its controller's next turn
            Assert.AreEqual(4, engine.TurnNumber);
            StringAssert.Contains("next turn", engine.CheckChangePosition(goblin), "'Cannot be changed during your next turn'.");
            EndTurn(engine);
            EndTurn(engine);   // turn 6
            Assert.IsNull(engine.CheckChangePosition(goblin), "Free again after that.");
        }

        [Test]
        public void AzureCrane_EndingTheTurnInTheBattlePhase_AlsoSwitchesIt()
        {
            var foeMonster = Monster("Target", 500);
            var goblin = Monster("Azure Crane", 2300, AzureCrane, "Warrior", "EARTH", 0);
            var engine = OneVsOne(new[] { foeMonster }, new[] { goblin });
            ToMonsterZone(engine, foeMonster);
            ToMonsterZone(engine, goblin);
            NextTurn(engine, Phase.Battle);
            engine.Attack(goblin, foeMonster);

            EndTurn(engine);   // straight from the Battle Phase

            Assert.AreEqual(Position.FaceUpDefense, goblin.Position);
        }

        [Test]
        public void AzureCrane_ThatDidNotAttack_StaysInAttackPosition()
        {
            var goblin = Monster("Azure Crane", 2300, AzureCrane, "Warrior", "EARTH", 0);
            var engine = OneVsOne(new[] { goblin }, new Card[0]);
            ToMonsterZone(engine, goblin);
            NextTurn(engine);
            NextTurn(engine, Phase.Battle);   // turn 3, Player 1: no attack

            engine.GoToPhase(Phase.Main2);

            Assert.AreEqual(Position.FaceUpAttack, goblin.Position);
        }

        // ---------- Willow Sprite ----------

        [Test]
        public void WillowSprite_NeedsAMonsterOfYoursSentToTheGraveyardThisTurn_ThenSummonsFromTheDeck()
        {
            var will = Spell("Willow Sprite", CardKind.Spell, WillowSprite);
            var victim = Monster("Victim", 1000);
            var small = Monster("Small", 1400);
            var big = Monster("Big", 1800);
            var engine = OneVsOne(new[] { will, victim, small, big }, new Card[0]);
            ToDeck(engine, small);
            ToDeck(engine, big);
            ToMonsterZone(engine, victim);
            ToHand(engine, will);
            StringAssert.Contains("Graveyard", engine.CheckActivate(will), "No monster of yours was sent to the Graveyard this turn.");

            engine.DebugDestroy(victim);
            Assert.IsNull(engine.CheckActivate(will));
            engine.Activate(will);

            CollectionAssert.Contains(engine.PendingPrompt.Cards, small);
            CollectionAssert.DoesNotContain(engine.PendingPrompt.Cards, big, "ATK 1500 or less.");
            Choose(engine, small);
            engine.AnswerOption(0);   // the position
            Assert.AreEqual(Zone.MonsterZone, small.Zone);
        }

        [Test]
        public void WillowSprite_OnlyCountsTheTurnYouPlayIt()
        {
            var will = Spell("Willow Sprite", CardKind.Spell, WillowSprite);
            var victim = Monster("Victim", 1000);
            var small = Monster("Small", 1400);
            var engine = OneVsOne(new[] { will, victim, small }, new Card[0]);
            ToDeck(engine, small);
            ToMonsterZone(engine, victim);
            engine.DebugDestroy(victim);
            ToHand(engine, will);
            EndTurn(engine);
            EndTurn(engine);   // turn 3: yours again

            Assert.IsNotNull(engine.CheckActivate(will), "'During the turn that you've played this card': the loss of an earlier turn does not count.");
        }

        [Test]
        public void WillowSprite_InTag_ATeammatesMonsterLossCounts_AndTheSummonComesFromYourOwnDeck()
        {
            var will = Spell("Willow Sprite", CardKind.Spell, WillowSprite);
            var mateMonster = Monster("Mate monster", 1000);
            var mine = Monster("Monster in my Deck", 1400);
            var mates = Monster("Monster in the teammate's Deck", 1300);
            var engine = TwoVsTwo(new[] { will, mine }, new[] { mateMonster, mates }, new Card[0], new Card[0]);
            ToDeck(engine, mine);
            ToDeck(engine, mates);
            ToHand(engine, will);
            Assert.IsNotNull(engine.CheckActivate(will), "No monster of the team was lost yet.");
            ToMonsterZone(engine, mateMonster);   // 1B's monster
            engine.DebugDestroy(mateMonster);

            Assert.IsNull(engine.CheckActivate(will), "2v2: \"a monster you control\" = a monster of the team.");
            engine.Activate(will);

            CollectionAssert.Contains(engine.PendingPrompt.Cards, mine);
            CollectionAssert.DoesNotContain(engine.PendingPrompt.Cards, mates, "Each player keeps their own Deck.");
        }

        // ---------- Velvet Herald ----------

        [Test]
        public void VelvetHerald_TheMonsterCannotAttack_IsDestroyedAtTheEndOfItsControllersSecondTurn_AndTheCardReturnsToTheHand()
        {
            var ekibyo = Spell("Velvet Herald", CardKind.Spell, VelvetHerald);
            var foe = Monster("Foe", 1500);
            var mine = Monster("Mine", 1000);
            var engine = OneVsOne(new[] { ekibyo, mine }, new[] { foe });
            ToMonsterZone(engine, foe);
            ToMonsterZone(engine, mine);
            ToHand(engine, ekibyo);

            engine.Activate(ekibyo);   // turn 1: Player 1 equips Player 2's monster
            Choose(engine, foe);
            EndTurn(engine);           // the activation turn does not count (Jad)
            Assert.AreEqual(Zone.MonsterZone, foe.Zone);

            GoTo(engine, Phase.Battle);   // turn 2 is Player 2's: its monster cannot attack
            Assert.AreEqual(2, engine.TurnNumber);
            StringAssert.Contains("cannot attack", engine.CheckAttack(foe, mine) ?? "");
            EndTurn(engine);                   // turn 2 ends: the first of its controller's turns
            Assert.AreEqual(Zone.MonsterZone, foe.Zone);
            EndTurn(engine);                   // turn 3 (the other player's turn)
            Assert.AreEqual(Zone.MonsterZone, foe.Zone, "The opponent's turn does not count.");
            EndTurn(engine);                   // turn 4 ends: the 2nd turn of its controller

            Assert.AreEqual(Zone.Graveyard, foe.Zone, "Destroyed at the end of the controller's 2nd turn.");
            Assert.AreEqual(Zone.Hand, ekibyo.Zone, "...and the card returns to its owner's hand.");
            Assert.AreSame(engine.TurnOrder[0], ekibyo.Seat);
        }

        [Test]
        public void VelvetHerald_InTag_CountsTheTurnsOfTheControllersWholeTeam()
        {
            var ekibyo = Spell("Velvet Herald", CardKind.Spell, VelvetHerald);
            var foe = Monster("Foe of 2A", 1500);
            var engine = TwoVsTwo(new[] { ekibyo }, new Card[0], new[] { foe }, new Card[0]);
            ToMonsterZone(engine, foe);
            ToHand(engine, ekibyo);

            engine.Activate(ekibyo);   // turn 1: 1A equips the monster of 2A
            Choose(engine, foe);
            EndTurn(engine);           // turn 1 ends (does not count)
            EndTurn(engine);           // turn 2 (2A) ends: the team's 1st turn
            Assert.AreEqual(Zone.MonsterZone, foe.Zone);
            EndTurn(engine);           // turn 3 (1B) ends: not its team
            Assert.AreEqual(Zone.MonsterZone, foe.Zone);
            EndTurn(engine);           // turn 4 (2B) ends: the team's 2nd turn

            Assert.AreEqual(Zone.Graveyard, foe.Zone, "The turns of 2A's team count, 2B's too (D7).");
            Assert.AreEqual(Zone.Hand, ekibyo.Zone);
        }

        // ---------- Slate Herald ----------

        [Test]
        public void SlateHerald_GainsAsMuchAsTheAttackersAtk()
        {
            var javelin = Spell("Slate Herald", CardKind.Trap, SlateHerald);
            var defender = Monster("Defender", 2500);
            var attacker = Monster("Attacker", 1800);
            var engine = OneVsOne(new[] { javelin, defender }, new[] { attacker });
            ToSpellTrapZone(engine, javelin, faceUp: false);
            ToMonsterZone(engine, defender);
            ToMonsterZone(engine, attacker);

            Player2Attacks(engine, attacker, defender);
            Choose(engine, javelin);

            Assert.AreEqual(8000 + 1800, engine.Teams[0].LifePoints);
            Assert.AreEqual(Zone.Graveyard, attacker.Zone, "The battle went on: the weaker attacker is destroyed.");
        }

        // ---------- Azure Harrier ----------

        [Test]
        public void AzureHarrier_NegatesASummon_AndPaysHalfOfTheLifePoints()
        {
            var solemn = Spell("Azure Harrier", CardKind.CounterTrap, AzureHarrier);
            var summoned = Monster("Summoned", 1500);
            var engine = OneVsOne(new[] { summoned }, new[] { solemn });
            ToSpellTrapZone(engine, solemn, faceUp: false);
            ToHand(engine, summoned);

            engine.NormalSummon(summoned);
            Assert.IsTrue(engine.PendingPrompt.IsResponse);
            Choose(engine, solemn);

            Assert.AreEqual(Zone.Graveyard, summoned.Zone, "The summon is negated and the monster destroyed.");
            Assert.AreEqual(4000, engine.Teams[1].LifePoints, "Half of 8000.");
            Assert.AreEqual(Zone.Graveyard, solemn.Zone);
        }

        [Test]
        public void AzureHarrier_NegatesASpellActivation()
        {
            var solemn = Spell("Azure Harrier", CardKind.CounterTrap, AzureHarrier);
            var burn = new Card("Burn Spell", new DamageOpponents());
            var engine = OneVsOne(new[] { burn }, new[] { solemn });
            ToSpellTrapZone(engine, solemn, faceUp: false);
            ToHand(engine, burn);

            engine.Activate(burn);
            Choose(engine, solemn);

            Assert.AreEqual(Zone.Graveyard, burn.Zone, "The Spell is negated and destroyed.");
            Assert.AreEqual(4000, engine.Teams[1].LifePoints, "Only the cost was paid: the damage never happened.");
            Assert.AreEqual(8000, engine.Teams[0].LifePoints);
        }

        [Test]
        public void AzureHarrier_NegatesATrapActivation_ThePlayerOfTheSummonKeepsHisMonster()
        {
            var solemn = Spell("Azure Harrier", CardKind.CounterTrap, AzureHarrier);
            var stoneWisp = Spell("Stone Wisp", CardKind.Trap, StoneWisp);
            var summoned = Monster("Summoned", 1500);
            var engine = OneVsOne(new[] { summoned, solemn }, new[] { stoneWisp });   // Player 1 summons; Player 2 has Stone Wisp, Player 1 Azure Harrier
            ToSpellTrapZone(engine, stoneWisp, faceUp: false);
            ToSpellTrapZone(engine, solemn, faceUp: false);
            ToHand(engine, summoned);

            engine.NormalSummon(summoned);
            Choose(engine, stoneWisp);                 // Player 2 answers the summon with Stone Wisp
            Assert.IsTrue(engine.PendingPrompt.IsResponse, "Player 1 may answer the Trap.");
            Choose(engine, solemn);                   // ...with Azure Harrier, which negates the Trap

            Assert.AreEqual(Zone.MonsterZone, summoned.Zone, "Stone Wisp was negated.");
            Assert.AreEqual(Zone.Graveyard, stoneWisp.Zone);
        }

        [Test]
        public void AzureHarrier_IsNotOfferedForYourOwnActions()
        {
            var solemn = Spell("Azure Harrier", CardKind.CounterTrap, AzureHarrier);
            var summoned = Monster("Summoned", 1500);
            var burn = new Card("Burn Spell", new DamageOpponents());
            var engine = OneVsOne(new[] { summoned, solemn, burn }, new Card[0]);
            ToSpellTrapZone(engine, solemn, faceUp: false);
            ToHand(engine, summoned);
            ToHand(engine, burn);

            engine.NormalSummon(summoned);
            Assert.IsNull(engine.PendingPrompt, "Not for your own summon.");
            engine.Activate(burn);
            Assert.IsNull(engine.PendingPrompt, "Not for your own Spell.");
        }
    }
}

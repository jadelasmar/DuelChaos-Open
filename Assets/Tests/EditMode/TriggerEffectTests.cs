using System.Linq;
using NUnit.Framework;
using static DuelChaos.Engine.Tests.TestUtil;

namespace DuelChaos.Engine.Tests
{
    // Batch J1 (Jad's deck): triggered effects (flip, sent to the Graveyard by battle, Standby Phase, draw, direct damage),
    // Continuous Spells / Traps, stat bonuses and Equip Spells. The settings below are the same as in cards.json
    // (a PlayMode test checks that every card of the file builds).
    public class TriggerEffectTests
    {
        // ---------- The settings of the batch ----------

        private static readonly EffectSpec[] QuietMantle = { new EffectSpec { block = "DestroyMonsters", side = "all", count = 1, trigger = "flip" } };
        private static readonly EffectSpec[] WillowWarden = { new EffectSpec { block = "ChangeLife", side = "you", mode = "gain", amount = 800, trigger = "yourStandby" } };
        private static readonly EffectSpec[] HollowBeacon = { new EffectSpec { block = "SummonFromDeck", attribute = "WATER", maxAtk = 1500, position = "attack", optional = true, trigger = "sentByBattle" } };
        private static readonly EffectSpec[] CobaltHarrier = { new EffectSpec { block = "ChangeLife", side = "you", mode = "gain", amount = 500, trigger = "youDraw" } };
        private static readonly EffectSpec[] FrostHarrier = { new EffectSpec { block = "ChangeLife", side = "you", mode = "gain", per = "triggerAmount", window = "directDamage", windowSeat = "own" } };
        private static readonly EffectSpec[] IronBeacon = { new EffectSpec { block = "StatPassive", atk = 300, def = 300, per = "cardsInHand" } };
        private static readonly EffectSpec[] WeakenTheDestroyer = { new EffectSpec { block = "ReduceStats", amount = 500, trigger = "sentByBattle" } };
        private static readonly EffectSpec[] DuskMantle = { new EffectSpec { block = "Equip", atk = 500, def = 500, per = "spellTrapOnYourSide" } };
        private static readonly EffectSpec[] QuietBeacon = { new EffectSpec { block = "Equip", atk = 300, def = 300, monsterType = "Beast-Warrior" } };

        // Builds a card the way CardFactory does.
        private static Card Monster(string name, int attack, EffectSpec[] specs = null, string type = null, string attribute = null, int level = 4)
        {
            var card = new Card(name, level, attack, 1000) { MonsterType = type, Attribute = attribute };
            if (specs != null)
            {
                Assert.IsTrue(EffectRegistry.ApplyTraits(card, specs), name + " does not build.");
                var activation = specs.Where(spec => !EffectRegistry.IsTrait(spec)).ToList();
                if (activation.Count > 0) card.Effect = EffectRegistry.Create(activation);
            }
            return card;
        }

        private static Card Spell(string name, EffectSpec[] specs, CardKind kind = CardKind.Spell, bool continuous = false)
        {
            var activation = specs.Where(spec => !EffectRegistry.IsTrigger(spec)).ToList();
            var card = new Card(name, activation.Count > 0 ? EffectRegistry.Create(activation) : new ContinuousOnly(), kind) { Continuous = continuous };
            var window = CardTrigger.ParseWindow(specs.Select(spec => spec.window).FirstOrDefault(w => !string.IsNullOrEmpty(w)));
            if (window != null) { card.ActivationWindow = window; card.WindowSeat = specs.Select(spec => spec.windowSeat).FirstOrDefault(w => !string.IsNullOrEmpty(w)); }   // like CardFactory: a card with a window is a one-time Spell
            Assert.IsTrue(EffectRegistry.ApplyTraits(card, specs.Where(EffectRegistry.IsTrigger)), name + " does not build.");
            return card;
        }

        private static void Choose(DuelEngine engine, params Card[] cards)
        {
            var offered = engine.PendingPrompt.Cards.ToList();
            engine.AnswerCards(cards.Select(c => offered.IndexOf(c)).ToArray());
        }

        // Player 2's monster attacks Player 1's monster in Player 2's Battle Phase.
        private static void Player2Attacks(DuelEngine engine, Card attacker, Card target)
        {
            NextTurn(engine, Phase.Battle);
            engine.Attack(attacker, target);
        }

        // ---------- FLIP effects ----------

        [Test]
        public void Flip_ByFlipSummon_QuietMantleDestroysAMonster()
        {
            var bug = Monster("Quiet Mantle", 450, QuietMantle);
            var foe = Monster("Foe", 1000);
            var engine = OneVsOne(new[] { bug }, new[] { foe });
            ToMonsterZone(engine, bug, Position.FaceDownDefense);
            ToMonsterZone(engine, foe);

            engine.FlipSummon(bug);
            Assert.AreEqual(PromptType.ChooseCards, engine.PendingPrompt.Type, "The owner chooses the monster to destroy.");
            Choose(engine, foe);

            Assert.AreEqual(Zone.Graveyard, foe.Zone);
            Assert.AreEqual(Zone.MonsterZone, bug.Zone);
            Assert.IsNull(engine.PendingPrompt);
        }

        [Test]
        public void Flip_QuietMantle_AloneOnTheField_ThePlayerStillChooses_AndDestroysItself()
        {
            var bug = Monster("Quiet Mantle", 450, QuietMantle);
            var engine = OneVsOne(new[] { bug }, new Card[0]);
            ToMonsterZone(engine, bug, Position.FaceDownDefense);

            engine.FlipSummon(bug);
            CollectionAssert.AreEqual(new[] { bug }, engine.PendingPrompt.Cards, "Only one monster fits, but the player is asked (Docs/rules.md 12.17).");
            Choose(engine, bug);

            Assert.AreEqual(Zone.Graveyard, bug.Zone);
        }

        // Rulebook p.41: the face-down monster is flipped face-up BEFORE damage calculation; its FLIP effect resolves AFTER it
        // and can not target a monster that was destroyed in that battle (which stays on the field, marked, until the effect is done).
        [Test]
        public void Flip_WhenAttacked_FlipsBeforeDamage_AndTheEffectResolvesAfterIt()
        {
            var bug = Monster("Quiet Mantle", 450, QuietMantle);
            var attacker = Monster("Attacker", 2000);
            var other = Monster("Other", 800);
            var engine = OneVsOne(new[] { bug }, new[] { attacker, other });
            ToMonsterZone(engine, bug, Position.FaceDownDefense);
            ToMonsterZone(engine, attacker);
            ToMonsterZone(engine, other);

            Player2Attacks(engine, attacker, bug);   // 2000 ATK beats the Bug's 1000 DEF: it is destroyed in the damage calculation

            Assert.AreEqual(Zone.MonsterZone, bug.Zone, "Destroyed by the damage calculation, but it stays on the field until its FLIP effect is done (Jad, 2026-10-19).");
            Assert.IsTrue(bug.DestroyedByBattle);
            Assert.IsNotNull(engine.PendingPrompt, "The FLIP effect still activates, after the damage calculation.");
            CollectionAssert.AreEquivalent(new[] { attacker, other }, engine.PendingPrompt.Cards, "It can not target the monster that was destroyed in the battle.");
            Choose(engine, attacker);

            Assert.AreEqual(Zone.Graveyard, attacker.Zone);
            Assert.AreEqual(Zone.Graveyard, bug.Zone, "After its effect the destroyed monster leaves the field.");
            Assert.AreEqual(8000, engine.Teams[0].LifePoints, "ATK against DEF: no damage.");

            int Index(System.Func<DuelMessage, bool> match) => engine.Log.Select((m, i) => (m, i)).First(x => match(x.m)).i;
            int flipped = Index(m => m is PositionChangedMessage p && p.Card == bug && p.Position == Position.FaceUpDefense);
            int bugDestroyed = Index(m => m is CardMovedMessage c && c.Card == bug && c.To == Zone.Graveyard);
            int attackerDestroyed = Index(m => m is CardMovedMessage c && c.Card == attacker && c.To == Zone.Graveyard);
            Assert.Less(flipped, bugDestroyed, "The monster is flipped face-up first.");
            Assert.Less(attackerDestroyed, bugDestroyed, "The FLIP effect resolves after the damage calculation and before the destroyed monster leaves.");
        }

        [Test]
        public void Flip_WhenAttacked_ASurvivingMonsterFlipsFirst_ThenTheDamageIsDealt()
        {
            var wall = Monster("Wall", 100, QuietMantle);   // DEF 1000 beats the attacker's 600 ATK: the attacker's team takes 400
            var attacker = Monster("Attacker", 600);
            var engine = OneVsOne(new[] { wall }, new[] { attacker });
            ToMonsterZone(engine, wall, Position.FaceDownDefense);
            ToMonsterZone(engine, attacker);

            Player2Attacks(engine, attacker, wall);
            Choose(engine, wall);   // the flip effect: the Wall may only target a monster still on the field (itself or the attacker)

            int flipped = engine.Log.ToList().FindIndex(m => m is PositionChangedMessage p && p.Card == wall);
            int damage = engine.Log.ToList().FindIndex(m => m is LifeChangedMessage);
            Assert.Greater(flipped, -1);
            Assert.Less(flipped, damage, "Flip first, then the damage number.");
            Assert.AreEqual(7600, engine.Teams[1].LifePoints);
        }

        [Test]
        public void Flip_RevealingOnly_DoesNotStartTheFlipEffect()
        {
            // Ember Harrier only looks at the face-down cards: "RevealFaceDown" turns them with activateFlip = false.
            var bug = Monster("Quiet Mantle", 450, QuietMantle);
            var seal = Spell("Seal", new[] { new EffectSpec { block = "RevealFaceDown", side = "opponent" } });
            var engine = OneVsOne(new[] { seal }, new[] { bug });
            ToMonsterZone(engine, bug, Position.FaceDownDefense);
            ToHand(engine, seal);

            engine.Activate(seal);
            engine.AnswerOption(0);   // OK

            Assert.IsNull(engine.PendingPrompt, "No flip effect may ask anything.");
            Assert.AreEqual(Zone.MonsterZone, bug.Zone);
        }

        // ---------- Sent to the Graveyard by battle ----------

        [Test]
        public void SentByBattle_HollowBeaconSummonsAWaterMonster()
        {
            var grizzly = Monster("Hollow Beacon", 1400, HollowBeacon, "Beast-Warrior", "EARTH");
            var water = Monster("Water monster", 1200, null, "Fish", "WATER");
            var strongWater = Monster("Too strong", 1800, null, "Fish", "WATER");
            var fire = Monster("Fire monster", 1000, null, "Pyro", "FIRE");
            var attacker = Monster("Attacker", 2000);
            var engine = OneVsOne(new[] { grizzly, water, strongWater, fire }, new[] { attacker });
            foreach (var card in new[] { water, strongWater, fire }) engine.MoveCard(card, Zone.Deck);
            ToMonsterZone(engine, grizzly);
            ToMonsterZone(engine, attacker);

            Player2Attacks(engine, attacker, grizzly);
            CollectionAssert.AreEquivalent(new[] { water }, engine.PendingPrompt.Cards, "Only a WATER monster with 1500 ATK or less.");
            Choose(engine, water);

            Assert.AreEqual(Zone.Graveyard, grizzly.Zone);
            Assert.AreEqual(Zone.MonsterZone, water.Zone);
            Assert.AreEqual(Position.FaceUpAttack, water.Position);
        }

        [Test]
        public void SentByBattle_HollowBeacon_CanDecline_AndIgnoresEffectDestruction()
        {
            var grizzly = Monster("Hollow Beacon", 1400, HollowBeacon, "Beast-Warrior", "EARTH");
            var water = Monster("Water monster", 1200, null, "Fish", "WATER");
            var attacker = Monster("Attacker", 2000);
            var engine = OneVsOne(new[] { grizzly, water }, new[] { attacker });
            engine.MoveCard(water, Zone.Deck);
            ToMonsterZone(engine, grizzly);
            ToMonsterZone(engine, attacker);

            // Destroyed by an effect, not by battle: no trigger.
            engine.MoveCard(grizzly, Zone.Graveyard, MoveCause.Destroyed);
            Assert.IsNull(engine.PendingPrompt);
            engine.MoveCard(grizzly, Zone.Hand);
            ToMonsterZone(engine, grizzly);

            Player2Attacks(engine, attacker, grizzly);
            engine.AnswerCards();   // "you may": choose nothing

            Assert.AreEqual(Zone.Graveyard, grizzly.Zone);
            Assert.AreEqual(Zone.Deck, water.Zone);
        }

        [Test]
        public void SentByBattle_ReduceStats_TheDestroyerLoses500AtkAndDef()
        {
            var rigras = Monster("Weakening Monster", 1600, WeakenTheDestroyer);
            var attacker = Monster("Attacker", 2000);
            var engine = OneVsOne(new[] { rigras }, new[] { attacker });
            ToMonsterZone(engine, rigras);
            ToMonsterZone(engine, attacker);

            Player2Attacks(engine, attacker, rigras);

            Assert.AreEqual(Zone.Graveyard, rigras.Zone);
            Assert.AreEqual(1500, attacker.Attack);
            Assert.AreEqual(500, attacker.Defense);
        }

        // ---------- Standby Phase ----------

        [Test]
        public void Standby_WillowWarden_Gains800InYourOwnStandbyPhaseOnly()
        {
            var mermaid = Monster("Willow Warden", 1500, WillowWarden);
            var engine = OneVsOne(new[] { mermaid }, new Card[0]);
            ToMonsterZone(engine, mermaid);

            EndTurn(engine);   // the opponent's Standby Phase
            Assert.AreEqual(8000, engine.Teams[0].LifePoints);
            EndTurn(engine);   // my Standby Phase
            Assert.AreEqual(8800, engine.Teams[0].LifePoints);
        }

        [Test]
        public void Standby_WillowWarden_FaceDown_DoesNothing()
        {
            var mermaid = Monster("Willow Warden", 1500, WillowWarden);
            var engine = OneVsOne(new[] { mermaid }, new Card[0]);
            ToMonsterZone(engine, mermaid, Position.FaceDownDefense);

            EndTurn(engine);
            EndTurn(engine);
            Assert.AreEqual(8000, engine.Teams[0].LifePoints);
        }

        // ---------- Draw ----------

        [Test]
        public void Draw_CobaltHarrier_Gains500ForTheDrawPhase_AndOnceForSeveralCards()
        {
            var wishes = Spell("Cobalt Harrier", CobaltHarrier, CardKind.Trap, continuous: true);
            var draw3 = Spell("Draw 3", new[] { new EffectSpec { block = "DrawCards", side = "you", amount = 3 } });
            var engine = OneVsOne(new[] { wishes, draw3 }, new Card[0]);
            ToSpellTrapZone(engine, wishes, faceUp: true);

            EndTurn(engine);
            EndTurn(engine);   // my Draw Phase
            Assert.AreEqual(8500, engine.Teams[0].LifePoints);

            ToHand(engine, draw3);
            engine.Activate(draw3);
            Assert.AreEqual(9000, engine.Teams[0].LifePoints, "Three cards drawn by one effect count as one draw.");
        }

        [Test]
        public void Draw_TheOpeningHand_DoesNotCount()
        {
            var wishes = Spell("Cobalt Harrier", CobaltHarrier, CardKind.Trap, continuous: true);
            var engine = OneVsOne(new[] { wishes }, new Card[0]);
            Assert.AreEqual(8000, engine.Teams[0].LifePoints);
            Assert.AreEqual(0, engine.Log.OfType<LifeChangedMessage>().Count());
        }

        // ---------- Continuous Spells and Traps ----------

        [Test]
        public void Continuous_StaysFaceUpOnTheField_ButNotWhenNegated()
        {
            var wishes = Spell("Cobalt Harrier", CobaltHarrier, CardKind.Trap, continuous: true);
            var counter = new Card("Counter", new NegatePrevious(), CardKind.CounterTrap);
            var second = Spell("Cobalt Harrier 2", CobaltHarrier, CardKind.Trap, continuous: true);
            var engine = OneVsOne(new[] { wishes, second }, new[] { counter });
            ToSpellTrapZone(engine, wishes, faceUp: false);
            ToSpellTrapZone(engine, counter, faceUp: false);

            engine.Activate(wishes);
            Assert.IsTrue(engine.PendingPrompt.IsResponse);
            engine.Pass();   // nobody responds this time

            Assert.AreEqual(Zone.SpellTrapZone, wishes.Zone, "A Continuous Trap stays on the field.");
            Assert.IsTrue(wishes.IsFaceUp);

            ToSpellTrapZone(engine, second, faceUp: false);
            engine.Activate(second);
            Choose(engine, counter);   // the opponent negates it
            while (engine.PendingPrompt != null) engine.Pass();

            Assert.AreEqual(Zone.Graveyard, second.Zone, "A negated Continuous card goes to the Graveyard.");
        }

        // ---------- Direct damage ----------

        [Test]
        public void DirectDamage_FrostHarrier_IsActivatedRightAfterTheDirectDamage_AndGainsIt()
        {
            var sebek = Spell("Frost Harrier", FrostHarrier);
            var attacker = Monster("Attacker", 1200);
            var engine = OneVsOne(new[] { sebek, attacker }, new Card[0]);
            ToHand(engine, sebek);
            ToMonsterZone(engine, attacker);
            StringAssert.Contains("direct damage", engine.CheckActivate(sebek), "It can not be played in the Main Phase.");

            NextTurn(engine);
            NextTurn(engine, Phase.Battle);
            engine.DirectAttack(attacker);
            Assert.AreEqual(6800, engine.Teams[1].LifePoints);
            Assert.IsTrue(engine.PendingPrompt.IsResponse, "The window right after the damage.");
            CollectionAssert.Contains(engine.PendingPrompt.Cards, sebek);
            Choose(engine, sebek);

            Assert.AreEqual(9200, engine.Teams[0].LifePoints, "As much as the direct damage.");
            Assert.AreEqual(Zone.Graveyard, sebek.Zone, "A one-time Spell: it is not Continuous.");
            Assert.IsNull(engine.PendingPrompt);
        }

        [Test]
        public void DirectDamage_FrostHarrier_CanBeDeclined_AndStaysInTheHand()
        {
            var sebek = Spell("Frost Harrier", FrostHarrier);
            var attacker = Monster("Attacker", 1200);
            var engine = OneVsOne(new[] { sebek, attacker }, new Card[0]);
            ToHand(engine, sebek);
            ToMonsterZone(engine, attacker);

            NextTurn(engine);
            NextTurn(engine, Phase.Battle);
            engine.DirectAttack(attacker);
            engine.AnswerCards();   // not now

            Assert.AreEqual(8000, engine.Teams[0].LifePoints);
            Assert.AreEqual(Zone.Hand, sebek.Zone);
            StringAssert.Contains("direct damage", engine.CheckActivate(sebek), "The window is closed again.");
        }

        [Test]
        public void DirectDamage_FrostHarrier_NotOfferedAfterBattleDamage()
        {
            var sebek = Spell("Frost Harrier", FrostHarrier);
            var attacker = Monster("Attacker", 1500);
            var foe = Monster("Foe", 1000);
            var engine = OneVsOne(new[] { sebek, attacker }, new[] { foe });
            ToHand(engine, sebek);
            ToMonsterZone(engine, attacker);
            ToMonsterZone(engine, foe);

            NextTurn(engine);
            NextTurn(engine, Phase.Battle);
            engine.Attack(attacker, foe);

            Assert.IsNull(engine.PendingPrompt, "Battle damage is not direct damage.");
            Assert.AreEqual(7500, engine.Teams[1].LifePoints);
            Assert.AreEqual(8000, engine.Teams[0].LifePoints);
        }

        // ---------- Stat bonuses ----------

        [Test]
        public void StatPassive_IronBeacon_300ForEveryCardInYourHand()
        {
            var muka = Monster("Iron Beacon", 600, IronBeacon, level: 2);
            var engine = OneVsOne(new[] { muka }, new Card[0]);
            var seat = engine.TurnOrder[0];
            Assert.AreEqual(600, muka.Attack, "In the Deck it has its printed ATK.");

            ToMonsterZone(engine, muka);
            Assert.AreEqual(600 + 300 * seat.Hand.Count, muka.Attack);
            Assert.AreEqual(1000 + 300 * seat.Hand.Count, muka.Defense);

            engine.MoveCard(seat.Hand[0], Zone.Graveyard);
            Assert.AreEqual(600 + 300 * seat.Hand.Count, muka.Attack, "It follows the hand.");

            muka.Position = Position.FaceDownDefense;
            Assert.AreEqual(600, muka.Attack, "Face-down it has no bonus.");
        }

        // ---------- Equip Spells ----------

        [Test]
        public void Equip_DuskMantle_500PerSpellAndTrap_ItselfIncluded()
        {
            var target = Monster("Target", 1000);
            var power = Spell("Dusk Mantle", DuskMantle);
            var setCard = new Card("Set card", new DamageOpponents(), CardKind.Trap);
            var engine = OneVsOne(new[] { target, power, setCard }, new Card[0]);
            ToMonsterZone(engine, target);
            ToHand(engine, power);

            engine.Activate(power);
            Choose(engine, target);   // the only monster: still the player's choice (Docs/rules.md 12.17)
            Assert.AreEqual(1500, target.Attack, "Dusk Mantle counts itself: 1 Spell / Trap.");
            Assert.AreEqual(1500, target.Defense);
            Assert.AreEqual(Zone.SpellTrapZone, power.Zone);
            Assert.AreSame(target, power.EquippedTo);

            ToSpellTrapZone(engine, setCard, faceUp: false);
            Assert.AreEqual(2000, target.Attack, "A face-down card on your side counts too.");
        }

        [Test]
        public void Equip_FallsOffWhenTheMonsterLeavesTheField()
        {
            var target = Monster("Target", 1000);
            var power = Spell("Dusk Mantle", DuskMantle);
            var engine = OneVsOne(new[] { target, power }, new Card[0]);
            ToMonsterZone(engine, target);
            ToHand(engine, power);
            engine.Activate(power);
            Choose(engine, target);

            engine.MoveCard(target, Zone.Graveyard, MoveCause.Destroyed);

            Assert.AreEqual(Zone.Graveyard, power.Zone);
            Assert.IsNull(power.EquippedTo);
        }

        [Test]
        public void Equip_ChoosesAmongSeveralMonsters_EvenTheOpponents()
        {
            var mine = Monster("Mine", 1000);
            var theirs = Monster("Theirs", 1000);
            var power = Spell("Dusk Mantle", DuskMantle);
            var engine = OneVsOne(new[] { mine, power }, new[] { theirs });
            ToMonsterZone(engine, mine);
            ToMonsterZone(engine, theirs);
            ToHand(engine, power);

            engine.Activate(power);
            CollectionAssert.AreEquivalent(new[] { mine, theirs }, engine.PendingPrompt.Cards);
            Choose(engine, theirs);

            Assert.AreEqual(1500, theirs.Attack);
            Assert.AreEqual(1000, mine.Attack);
            var affected = engine.Log.OfType<CardAffectedMessage>().Single();
            Assert.AreEqual(AffectKind.Equipped, affected.Kind, "The screen is told what was equipped to which monster.");
            Assert.AreSame(power, affected.Source);
            Assert.AreSame(theirs, affected.Target);
            Assert.AreEqual(500, affected.Amount, "Dusk Mantle counts itself: +500 ATK.");
        }

        [Test]
        public void Equip_QuietBeacon_OnlyABeastWarrior()
        {
            var warrior = Monster("Warrior", 1000, null, "Warrior");
            var beastWarrior = Monster("Beast-Warrior", 1000, null, "Beast-Warrior");
            var moon = Spell("Quiet Beacon", QuietBeacon);
            var engine = OneVsOne(new[] { warrior, beastWarrior, moon }, new Card[0]);
            ToHand(engine, moon);
            ToMonsterZone(engine, warrior);
            StringAssert.Contains("no monster", engine.CheckActivate(moon));

            ToMonsterZone(engine, beastWarrior);
            engine.Activate(moon);
            CollectionAssert.AreEqual(new[] { beastWarrior }, engine.PendingPrompt.Cards, "Only the Beast-Warrior is offered.");
            Choose(engine, beastWarrior);

            Assert.AreEqual(1300, beastWarrior.Attack);
            Assert.AreEqual(1300, beastWarrior.Defense);
            Assert.AreEqual(1000, warrior.Attack);
        }

        [Test]
        public void Equip_VelvetSprite_OnlyAnInsect_Plus300()
        {
            var warrior = Monster("Warrior", 1000, null, "Warrior");
            var insect = Monster("Insect", 450, null, "Insect");
            var armor = Spell("Velvet Sprite", new[] { new EffectSpec { block = "Equip", atk = 300, def = 300, monsterType = "Insect" } });
            var engine = OneVsOne(new[] { warrior, insect, armor }, new Card[0]);
            ToHand(engine, armor);
            ToMonsterZone(engine, warrior);
            StringAssert.Contains("no monster", engine.CheckActivate(armor));

            ToMonsterZone(engine, insect);
            engine.Activate(armor);
            CollectionAssert.AreEqual(new[] { insect }, engine.PendingPrompt.Cards, "Only the Insect is offered.");
            Choose(engine, insect);

            Assert.AreEqual(750, insect.Attack);
            Assert.AreEqual(1000, warrior.Attack);
        }

        [Test]
        public void Equip_Negated_NothingIsEquipped()
        {
            var target = Monster("Target", 1000);
            var power = Spell("Dusk Mantle", DuskMantle);
            var counter = new Card("Counter", new NegatePrevious(), CardKind.CounterTrap);
            var engine = OneVsOne(new[] { target, power }, new[] { counter });
            ToMonsterZone(engine, target);
            ToHand(engine, power);
            ToSpellTrapZone(engine, counter, faceUp: false);

            engine.Activate(power);
            Choose(engine, target);   // the target is chosen with the activation (Docs/rules.md 12.34)
            Choose(engine, counter);
            while (engine.PendingPrompt != null) engine.Pass();

            Assert.AreEqual(Zone.Graveyard, power.Zone);
            Assert.AreEqual(1000, target.Attack);
        }
    }
}

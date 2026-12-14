using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using static DuelChaos.Engine.Tests.TestUtil;

namespace DuelChaos.Engine.Tests
{
    // Batch (2026-10-18): lasting rules and control. Hollow Sprite, Crimson Golem, Dusk Golem, Umber Beacon, Mossy Beacon, Willow Harrier,
    // Gilded Mantle, Copper Beacon, Ember Warden. The settings below are the same as in cards.json.
    public class LastingRulesAndControlTests
    {
        private static readonly EffectSpec[] HollowSprite = { new EffectSpec { block = "NegatesTraps" } };
        private static readonly EffectSpec[] CrimsonGolem = { new EffectSpec { block = "NegatesSpells" }, new EffectSpec { block = "PayOrDestroy", amount = 700, trigger = "yourStandby" } };
        private static readonly EffectSpec[] DuskGolem = { new EffectSpec { block = "BlocksHighLevelAttackers", amount = 4 } };
        private static readonly EffectSpec[] UmberBeacon = { new EffectSpec { block = "BlocksAllAttacks" }, new EffectSpec { block = "StayForTurns", turns = 2 } };
        private static readonly EffectSpec[] GildedMantle = { new EffectSpec { block = "ChangeLife", side = "opponent", mode = "damage", amount = 500, trigger = "foeDiscard" } };
        private static readonly EffectSpec[] CopperBeacon =
        {
            new EffectSpec { block = "ActivateIfFoeLifeAtMost", amount = 3000 },
            new EffectSpec { block = "ChangeLife", side = "opponent", mode = "damage", amount = 500, trigger = "foeStandby" },
        };
        private static readonly EffectSpec[] EmberWarden = { new EffectSpec { block = "ReviveWithLink" } };

        // Plain effects to put in cards that only need to DO something.
        private static readonly EffectSpec[] DrawTwo = { new EffectSpec { block = "DrawCards", side = "you", amount = 2 } };
        private static readonly EffectSpec[] CureMe = { new EffectSpec { block = "ChangeLife", side = "you", mode = "gain", amount = 800, trigger = "yourStandby" } };
        private static readonly EffectSpec[] NegateAttack = { new EffectSpec { block = "NegateAttack", window = "attackDeclared", windowSeat = "foe" } };

        private static Card Monster(string name, int attack, EffectSpec[] specs = null, int defense = 1000, int level = 4)
        {
            var card = new Card(name, level, attack, defense);
            if (specs != null) Assert.IsTrue(EffectRegistry.ApplyTraits(card, specs), name + " does not build.");
            return card;
        }

        // A Spell / Trap built the way CardFactory does. stays: a Continuous card (a card that stays for turns stays too).
        private static Card Make(string name, CardKind kind, bool stays, params EffectSpec[] specs)
        {
            var activation = specs.Where(s => !EffectRegistry.IsTrigger(s) && !EffectRegistry.IsTrait(s)).ToList();
            IEffect effect = activation.Count > 0 ? EffectRegistry.Create(activation) : new ContinuousOnly();
            var card = new Card(name, effect, kind) { Continuous = stays || specs.Any(s => s.turns > 0) };
            Assert.IsTrue(EffectRegistry.ApplyTraits(card, specs.Where(s => EffectRegistry.IsTrigger(s) || EffectRegistry.IsTrait(s))), name + " does not build.");
            var window = CardTrigger.ParseWindow(specs.Select(s => s.window).FirstOrDefault(w => !string.IsNullOrEmpty(w)));
            if (window != null) { card.ActivationWindow = window; card.WindowSeat = specs.Select(s => s.windowSeat).FirstOrDefault(w => !string.IsNullOrEmpty(w)); }
            return card;
        }

        private static void Choose(DuelEngine engine, params Card[] cards)
        {
            var offered = engine.PendingPrompt.Cards.ToList();
            engine.AnswerCards(cards.Select(c => offered.IndexOf(c)).ToArray());
        }

        private static void PassAll(DuelEngine engine)
        {
            while (engine.PendingPrompt != null) engine.Pass();
        }

        // ---------- Hollow Sprite ----------

        [Test]
        public void HollowSprite_FaceUp_NoTrapCanBeActivated()
        {
            var hollowSprite = Monster("Hollow Sprite", 2400, HollowSprite, 1500, 6);
            var trap = Make("Trap", CardKind.Trap, false, DrawTwo);
            var counter = Make("Counter Trap", CardKind.CounterTrap, false, DrawTwo);
            var engine = OneVsOne(new[] { hollowSprite, trap, counter }, new Card[0]);
            ToSpellTrapZone(engine, trap, faceUp: false);
            ToSpellTrapZone(engine, counter, faceUp: false);
            Assert.IsNull(engine.CheckActivate(trap), "Without Hollow Sprite it can be activated.");

            ToMonsterZone(engine, hollowSprite);

            StringAssert.Contains("Hollow Sprite", engine.CheckActivate(trap));
            StringAssert.Contains("Hollow Sprite", engine.CheckActivate(counter));
        }

        [Test]
        public void HollowSprite_FaceDown_DoesNothingUntilItIsFlipped()
        {
            var hollowSprite = Monster("Hollow Sprite", 2400, HollowSprite, 1500, 6);
            var trap = Make("Trap", CardKind.Trap, false, DrawTwo);
            var engine = OneVsOne(new[] { hollowSprite, trap }, new Card[0]);
            ToSpellTrapZone(engine, trap, faceUp: false);
            ToMonsterZone(engine, hollowSprite, Position.FaceDownDefense);

            Assert.IsNull(engine.CheckActivate(trap), "'As long as this card remains face-up'.");
            engine.FlipSummon(hollowSprite);
            StringAssert.Contains("Hollow Sprite", engine.CheckActivate(trap));
        }

        [Test]
        public void HollowSprite_StopsTheOpponentsSetTrapToo_AndTellsWhy()
        {
            var hollowSprite = Monster("Hollow Sprite", 2400, HollowSprite, 1500, 6);
            var attacker = Monster("Attacker", 2500);
            var negate = Make("Thorn Beacon", CardKind.CounterTrap, false, NegateAttack);
            var target = Monster("Target", 1000);
            var engine = OneVsOne(new[] { negate, target }, new[] { hollowSprite, attacker });
            ToMonsterZone(engine, target);
            ToSpellTrapZone(engine, negate, faceUp: false);
            ToMonsterZone(engine, hollowSprite);
            ToMonsterZone(engine, attacker);
            NextTurn(engine, Phase.Battle);

            engine.Attack(attacker, target);

            Assert.IsNull(engine.PendingPrompt, "Thorn Beacon is not offered: Trap Cards cannot be activated.");
            Assert.AreEqual(Zone.Graveyard, target.Zone);
            Assert.IsTrue(engine.Log.OfType<CardNotUsableMessage>().Any(m => m.Card == negate && m.Reason.Contains("Hollow Sprite")), "The player is told why.");
        }

        [Test]
        public void HollowSprite_NegatesTheEffectsOfFaceUpTraps_UntilItLeavesTheField()
        {
            var hollowSprite = Monster("Hollow Sprite", 2400, HollowSprite, 1500, 6);
            var bind = Make("Dusk Golem", CardKind.Trap, true, DuskGolem);
            var attacker = Monster("Attacker", 1500);
            var engine = OneVsOne(new[] { bind, attacker }, new[] { hollowSprite });
            ToSpellTrapZone(engine, bind, faceUp: true);
            ToMonsterZone(engine, attacker);
            NextTurn(engine);
            NextTurn(engine, Phase.Battle);   // turn 3: Player 1's Battle Phase
            StringAssert.Contains("Dusk Golem", engine.CheckDirectAttack(attacker));

            ToMonsterZone(engine, hollowSprite);
            Assert.IsNull(engine.CheckAttack(attacker, hollowSprite), "Its effect is negated.");

            engine.DebugDestroy(hollowSprite);
            StringAssert.Contains("Dusk Golem", engine.CheckDirectAttack(attacker));
        }

        [Test]
        public void HollowSprite_NegatesTheTriggersOfFaceUpTraps()
        {
            var hollowSprite = Monster("Hollow Sprite", 2400, HollowSprite, 1500, 6);
            var cure = Make("Cure Trap", CardKind.Trap, true, CureMe);
            var engine = OneVsOne(new[] { cure }, new[] { hollowSprite });
            ToSpellTrapZone(engine, cure, faceUp: true);
            ToMonsterZone(engine, hollowSprite);

            NextTurn(engine);
            NextTurn(engine);   // turn 3: Player 1's Standby Phase
            Assert.AreEqual(8000, engine.Teams[0].LifePoints, "Its trigger is negated.");

            engine.DebugDestroy(hollowSprite);
            NextTurn(engine);
            NextTurn(engine);   // turn 5
            Assert.AreEqual(8800, engine.Teams[0].LifePoints);
        }

        [Test]
        public void HollowSprite_ATrapAlreadyOnTheChain_IsNegatedWhenJinzoArrivesBeforeItResolves()
        {
            var hollowSprite = Monster("Hollow Sprite", 2400, HollowSprite, 1500, 6);
            var trap = Make("Trap", CardKind.Trap, false, DrawTwo);
            var summoner = new Card("Summon Hollow Sprite", new SummonCard(hollowSprite), CardKind.QuickSpell);
            var engine = OneVsOne(new[] { trap }, new[] { summoner, hollowSprite });
            ToSpellTrapZone(engine, trap, faceUp: false);
            ToSpellTrapZone(engine, summoner, faceUp: false);
            engine.MoveCard(hollowSprite, Zone.Graveyard);
            int handBefore = engine.TurnOrder[0].Hand.Count;

            engine.Activate(trap);                 // link 1: Player 1's Trap
            Assert.IsTrue(engine.PendingPrompt.IsResponse);
            Choose(engine, summoner);              // link 2: Player 2's Quick-Play Spell puts Hollow Sprite on the field
            PassAll(engine);

            Assert.AreEqual(Zone.MonsterZone, hollowSprite.Zone);
            Assert.AreEqual(handBefore, engine.TurnOrder[0].Hand.Count, "The Trap resolved after Hollow Sprite arrived: nothing was drawn.");
            Assert.AreEqual(Zone.Graveyard, trap.Zone);
            Assert.IsTrue(engine.Log.OfType<EffectNegatedMessage>().Any(m => m.Negated == trap), "The screen is told that Hollow Sprite negated it.");
        }

        // A test effect: Special Summon this monster to the field of the card's controller.
        private class SummonCard : IEffect
        {
            private readonly Card monster;
            public SummonCard(Card monster) { this.monster = monster; }
            public string CheckActivate(DuelEngine engine, Card card) => null;

            public IEnumerator<Prompt> Resolve(DuelEngine engine, Card card)
            {
                engine.SpecialSummon(monster, Position.FaceUpAttack, card.Seat);
                yield break;
            }
        }

        // ---------- Crimson Golem ----------

        [Test]
        public void CrimsonGolem_PaysEachOfYourStandbyPhases_AndIsDestroyedWhenItCannotPay()
        {
            var order = Make("Crimson Golem", CardKind.Trap, true, CrimsonGolem);
            var engine = OneVsOne(new[] { order }, new Card[0]);
            ToSpellTrapZone(engine, order, faceUp: true);

            NextTurn(engine);
            Assert.AreEqual(8000, engine.Teams[0].LifePoints, "The opponent's Standby Phase costs nothing.");
            NextTurn(engine);   // turn 3: Player 1's Standby Phase
            Assert.AreEqual(7300, engine.Teams[0].LifePoints);

            engine.DebugSetLifePoints(engine.Teams[0], 700);
            NextTurn(engine);
            NextTurn(engine);   // turn 5
            Assert.AreEqual(Zone.Graveyard, order.Zone, "It could not pay 700 with 700 life points left.");
        }

        [Test]
        public void CrimsonGolem_ASpellIsStillActivated_ButItsEffectDoesNothing()
        {
            var order = Make("Crimson Golem", CardKind.Trap, true, CrimsonGolem);
            var draw = Make("Draw Spell", CardKind.Spell, false, DrawTwo);
            var engine = OneVsOne(new[] { order, draw }, new Card[0]);
            ToSpellTrapZone(engine, order, faceUp: true);
            ToHand(engine, draw);
            int handBefore = engine.TurnOrder[0].Hand.Count;

            Assert.IsNull(engine.CheckActivate(draw), "'Negate the effects', not the activation.");
            engine.Activate(draw);

            Assert.AreEqual(handBefore - 1, engine.TurnOrder[0].Hand.Count, "The Spell left the hand and nothing was drawn.");
            Assert.AreEqual(Zone.Graveyard, draw.Zone);
            Assert.IsTrue(engine.Log.OfType<EffectNegatedMessage>().Any(m => m.Negated == draw));
        }

        [Test]
        public void CrimsonGolem_ASpellStillDoesItsWork_WhenTheOrderIsGone()
        {
            var order = Make("Crimson Golem", CardKind.Trap, true, CrimsonGolem);
            var draw = Make("Draw Spell", CardKind.Spell, false, DrawTwo);
            var engine = OneVsOne(new[] { order, draw }, new Card[0]);
            ToHand(engine, draw);
            int handBefore = engine.TurnOrder[0].Hand.Count;

            engine.Activate(draw);

            Assert.AreEqual(handBefore + 1, engine.TurnOrder[0].Hand.Count, "Control: without Crimson Golem the Spell draws 2.");
        }

        [Test]
        public void CrimsonGolem_NegatesTheLastingEffectsOfFaceUpSpells_NotOfTraps()
        {
            var order = Make("Crimson Golem", CardKind.Trap, true, CrimsonGolem);
            var pendant = Make("Equip Spell", CardKind.Spell, false, new EffectSpec { block = "Equip", atk = 500 });
            var peace = Make("Slate Mantle", CardKind.Spell, true, new EffectSpec { block = "BlocksStrongAttackers", amount = 1500 });
            var bind = Make("Dusk Golem", CardKind.Trap, true, DuskGolem);
            var fighter = Monster("Fighter", 1500);
            var engine = OneVsOne(new[] { order, pendant, peace, bind, fighter }, new Card[0]);
            ToMonsterZone(engine, fighter);
            ToHand(engine, pendant);
            engine.Activate(pendant);
            Choose(engine, fighter);
            ToSpellTrapZone(engine, peace, faceUp: true);
            Assert.AreEqual(2000, fighter.Attack, "The Equip Spell works.");

            ToSpellTrapZone(engine, order, faceUp: true);

            Assert.AreEqual(1500, fighter.Attack, "The bonus of a face-up Equip Spell is negated...");
            NextTurn(engine);
            NextTurn(engine, Phase.Battle);   // turn 3
            Assert.IsNull(engine.CheckDirectAttack(fighter), "...so is Slate Mantle's attack block (1500 ATK).");

            ToSpellTrapZone(engine, bind, faceUp: true);
            StringAssert.Contains("Dusk Golem", engine.CheckDirectAttack(fighter), "Traps are not negated by Crimson Golem.");

            engine.DebugDestroy(order);
            Assert.AreEqual(2000, fighter.Attack, "The bonus is back when Crimson Golem is gone.");
        }

        [Test]
        public void CrimsonGolem_ANegatedFieldSpellGivesNoBonus()
        {
            var order = Make("Crimson Golem", CardKind.Trap, true, CrimsonGolem);
            var field = Make("Field Spell", CardKind.Spell, true, new EffectSpec { block = "FieldAura", atk = 500, def = -400, attribute = "WATER" });
            var fish = new Card("Fish", 4, 1500, 1000) { Attribute = "WATER" };
            var engine = OneVsOne(new[] { order, field, fish }, new Card[0]);
            ToMonsterZone(engine, fish);
            field.Position = Position.FaceUpAttack;
            engine.MoveCard(field, Zone.FieldZone);
            Assert.AreEqual(2000, fish.Attack);

            ToSpellTrapZone(engine, order, faceUp: true);

            Assert.AreEqual(1500, fish.Attack);
            Assert.AreEqual(1000, fish.Defense);
        }

        [Test]
        public void CrimsonGolem_IsItselfNegatedByJinzo_SoSpellsWorkAgain()
        {
            var order = Make("Crimson Golem", CardKind.Trap, true, CrimsonGolem);
            var hollowSprite = Monster("Hollow Sprite", 2400, HollowSprite, 1500, 6);
            var draw = Make("Draw Spell", CardKind.Spell, false, DrawTwo);
            var engine = OneVsOne(new[] { order, draw }, new[] { hollowSprite });
            ToSpellTrapZone(engine, order, faceUp: true);
            ToMonsterZone(engine, hollowSprite);
            ToHand(engine, draw);
            int handBefore = engine.TurnOrder[0].Hand.Count;

            engine.Activate(draw);

            Assert.AreEqual(handBefore + 1, engine.TurnOrder[0].Hand.Count, "Hollow Sprite negates the effects of the face-up Trap Crimson Golem.");
        }

        // ---------- Dusk Golem ----------

        [Test]
        public void DuskGolem_Level4OrHigherCannotAttack_OnEitherSide_ButLowerLevelsCan_AndPositionsStillChange()
        {
            var bind = Make("Dusk Golem", CardKind.Trap, true, DuskGolem);
            var level4 = Monster("Level 4", 1500, null, 1000, 4);
            var level3 = Monster("Level 3", 1200, null, 1000, 3);
            var foeLevel7 = Monster("Foe level 7", 2800, null, 1000, 7);
            var engine = OneVsOne(new[] { bind, level4, level3 }, new[] { foeLevel7 });
            ToSpellTrapZone(engine, bind, faceUp: true);
            ToMonsterZone(engine, level4);
            ToMonsterZone(engine, level3);
            ToMonsterZone(engine, foeLevel7);
            NextTurn(engine);
            NextTurn(engine, Phase.Battle);   // turn 3: Player 1's Battle Phase

            StringAssert.Contains("Dusk Golem", engine.CheckAttack(level4, foeLevel7));
            Assert.IsNull(engine.CheckAttack(level3, foeLevel7), "Level 3 may attack.");

            EndTurn(engine);
            GoTo(engine, Phase.Battle);   // turn 4: Player 2
            StringAssert.Contains("Dusk Golem", engine.CheckAttack(foeLevel7, level4), "Both sides.");
        }

        [Test]
        public void DuskGolem_PositionsCanStillBeChanged()
        {
            var bind = Make("Dusk Golem", CardKind.Trap, true, DuskGolem);
            var level4 = Monster("Level 4", 1500, null, 1000, 4);
            var engine = OneVsOne(new[] { bind, level4 }, new Card[0]);
            ToSpellTrapZone(engine, bind, faceUp: true);
            ToMonsterZone(engine, level4);

            Assert.IsNull(engine.CheckChangePosition(level4));
        }

        // ---------- Umber Beacon ----------

        [Test]
        public void UmberBeacon_NoMonsterCanAttackForTwoOfTheOpponentsTurns_ThenItIsDestroyed()
        {
            var cage = Make("Umber Beacon", CardKind.Spell, false, UmberBeacon);
            var mine = Monster("Mine", 1500);
            var foe = Monster("Foe", 1500);
            var engine = OneVsOne(new[] { cage, mine }, new[] { foe });
            ToMonsterZone(engine, mine);
            ToMonsterZone(engine, foe);
            NextTurn(engine);
            NextTurn(engine);   // turn 3: Player 1, Main Phase 1
            ToHand(engine, cage);

            engine.Activate(cage);
            Assert.AreEqual(Zone.SpellTrapZone, cage.Zone, "It stays on the field.");
            GoTo(engine, Phase.Battle);
            StringAssert.Contains("Umber Beacon", engine.CheckAttack(mine, foe), "Turn 3 (mine): nobody attacks.");

            NextTurn(engine, Phase.Battle);   // turn 4: the opponent's 1st turn
            StringAssert.Contains("Umber Beacon", engine.CheckAttack(foe, mine), "All monsters on the field: the opponent's too.");
            NextTurn(engine, Phase.Battle);   // turn 5: mine
            StringAssert.Contains("Umber Beacon", engine.CheckAttack(mine, foe));
            Assert.AreEqual(Zone.SpellTrapZone, cage.Zone);

            NextTurn(engine, Phase.Battle);   // turn 6: the opponent's 2nd turn
            StringAssert.Contains("Umber Beacon", engine.CheckAttack(foe, mine));
            EndTurn(engine);                  // gone after the second turn
            Assert.AreEqual(Zone.Graveyard, cage.Zone);

            GoTo(engine, Phase.Battle);       // turn 7
            Assert.IsNull(engine.CheckAttack(mine, foe), "Attacks work again.");
        }

        [Test]
        public void UmberBeacon_InTag_OneOpposingTurnIsTheTurnOfBothOpposingPlayers()
        {
            var cage = Make("Umber Beacon", CardKind.Spell, false, UmberBeacon);
            var engine = TwoVsTwo(new[] { cage }, new Card[0], new Card[0], new Card[0]);
            ToHand(engine, cage);
            engine.Activate(cage);
            Assert.AreEqual(2, cage.TurnsLeft);

            EndTurn(engine);   // turn 1 (1A) ends
            EndTurn(engine);   // turn 2 (2A) ends: half of the opponents' 1st turn
            Assert.AreEqual(2, cage.TurnsLeft);
            EndTurn(engine);   // turn 3 (1B): the teammate's turn does not count
            EndTurn(engine);   // turn 4 (2B) ends: the opponents' 1st turn is full (Jad, 2026-10-25)
            Assert.AreEqual(1, cage.TurnsLeft);
            EndTurn(engine);   // 1A
            EndTurn(engine);   // 2A
            Assert.AreEqual(Zone.SpellTrapZone, cage.Zone);
            EndTurn(engine);   // 1B
            EndTurn(engine);   // 2B ends: the opponents' 2nd turn is full
            Assert.AreEqual(Zone.Graveyard, cage.Zone);
        }

        // ---------- Gilded Mantle ----------

        [Test]
        public void GildedMantle_500DamagePerCardTheOpponentDiscardsByAnEffect_NotForYourOwn()
        {
            var thorn = Make("Gilded Mantle", CardKind.Trap, true, GildedMantle);
            var destruction = Make("Gilded Warden", CardKind.Spell, false, new EffectSpec { block = "RefreshHands", side = "all" });
            var engine = OneVsOne(new[] { thorn, destruction }, new Card[0]);
            ToSpellTrapZone(engine, thorn, faceUp: true);
            ToHand(engine, destruction);
            int foeHand = engine.TurnOrder[1].Hand.Count;
            Assert.AreEqual(5, foeHand);

            engine.Activate(destruction);

            Assert.AreEqual(8000 - 500 * foeHand, engine.Teams[1].LifePoints, "500 for each card the opponent discarded.");
            Assert.AreEqual(8000, engine.Teams[0].LifePoints, "Your own discards do not hurt you.");
        }

        [Test]
        public void GildedMantle_TheHandLimitIsNotAnEffect()
        {
            var thorn = Make("Gilded Mantle", CardKind.Trap, true, GildedMantle);
            var engine = OneVsOne(new[] { thorn }, new Card[0]);
            ToSpellTrapZone(engine, thorn, faceUp: true);
            NextTurn(engine);   // turn 2: Player 2 draws to 6 cards
            foreach (var extra in engine.TurnOrder[1].Deck.Take(3).ToList()) ToHand(engine, extra);

            EndTurn(engine);    // Player 2 discards down to 6

            Assert.AreEqual(8000, engine.Teams[1].LifePoints);
        }

        [Test]
        public void GildedMantle_WorksForWhoeverOwnsIt_AgainstTheOtherPlayersDiscards()
        {
            // Player 2 owns the Thorn: it hurts Player 1 for the cards Player 1 discards, and Player 2's own discards (same Gilded Warden) cost nothing.
            var thorn = Make("Gilded Mantle", CardKind.Trap, true, GildedMantle);
            var destruction = Make("Gilded Warden", CardKind.Spell, false, new EffectSpec { block = "RefreshHands", side = "all" });
            var engine = OneVsOne(new[] { destruction }, new[] { thorn });
            ToSpellTrapZone(engine, thorn, faceUp: true);   // Player 2's Thorn
            ToHand(engine, destruction);
            int myHand = engine.TurnOrder[0].Hand.Count - 1;   // (the Spell leaves the hand when it is activated)

            engine.Activate(destruction);

            Assert.AreEqual(8000 - 500 * myHand, engine.Teams[0].LifePoints, "Player 2's Thorn hurts Player 1 for Player 1's cards.");
            Assert.AreEqual(8000, engine.Teams[1].LifePoints);
        }

        // ---------- Copper Beacon ----------

        [Test]
        public void CopperBeacon_CanOnlyBeActivatedWhenTheOpponentHas3000LifePointsOrLess()
        {
            var goblin = Make("Copper Beacon", CardKind.Trap, true, CopperBeacon);
            var engine = OneVsOne(new[] { goblin }, new Card[0]);
            ToSpellTrapZone(engine, goblin, faceUp: false);

            StringAssert.Contains("3000", engine.CheckActivate(goblin));
            engine.DebugSetLifePoints(engine.Teams[1], 3001);
            StringAssert.Contains("3000", engine.CheckActivate(goblin));
            engine.DebugSetLifePoints(engine.Teams[1], 3000);
            Assert.IsNull(engine.CheckActivate(goblin));
        }

        [Test]
        public void CopperBeacon_500DamageAtEachOfTheOpponentsStandbyPhases_EvenIfTheyRiseAbove3000()
        {
            var goblin = Make("Copper Beacon", CardKind.Trap, true, CopperBeacon);
            var engine = OneVsOne(new[] { goblin }, new Card[0]);
            ToSpellTrapZone(engine, goblin, faceUp: false);
            engine.DebugSetLifePoints(engine.Teams[1], 3000);
            engine.Activate(goblin);
            Assert.AreEqual(Zone.SpellTrapZone, goblin.Zone);

            NextTurn(engine);   // turn 2: Player 2's Standby Phase
            Assert.AreEqual(2500, engine.Teams[1].LifePoints);
            NextTurn(engine);   // turn 3: Player 1's Standby Phase: nothing
            Assert.AreEqual(2500, engine.Teams[1].LifePoints);
            engine.DebugSetLifePoints(engine.Teams[1], 6000);
            NextTurn(engine);   // turn 4
            Assert.AreEqual(5500, engine.Teams[1].LifePoints, "The 3000 only matters when it is activated.");
        }

        [Test]
        public void CopperBeacon_InTag_UsesTheTeamPoolAndEveryOpposingStandby()
        {
            var goblin = Make("Copper Beacon", CardKind.Trap, true, CopperBeacon);
            var engine = TwoVsTwo(new[] { goblin }, new Card[0], new Card[0], new Card[0]);
            ToSpellTrapZone(engine, goblin, faceUp: false);
            engine.DebugSetLifePoints(engine.Teams[1], 3000);
            engine.Activate(goblin);

            NextTurn(engine);   // turn 2: 2A
            NextTurn(engine);   // turn 3: 1B
            NextTurn(engine);   // turn 4: 2B

            Assert.AreEqual(2000, engine.Teams[1].LifePoints, "500 at each opposing player's Standby (Docs/rules.md).");
        }

        // ---------- Ember Warden ----------

        [Test]
        public void EmberWarden_RevivesAMonsterFaceUpInAttackPosition_AndLinksTheTwo()
        {
            var call = Make("Ember Warden", CardKind.Trap, true, EmberWarden);
            var dead = Monster("Dead monster", 1800);
            var engine = OneVsOne(new[] { call, dead }, new Card[0]);
            engine.MoveCard(dead, Zone.Graveyard);
            ToSpellTrapZone(engine, call, faceUp: false);

            engine.Activate(call);
            Choose(engine, dead);
            PassAll(engine);

            Assert.AreEqual(Zone.MonsterZone, dead.Zone);
            Assert.AreEqual(Position.FaceUpAttack, dead.Position);
            Assert.AreEqual(Zone.SpellTrapZone, call.Zone, "A Continuous Trap stays on the field.");

            engine.DebugDestroy(call);
            Assert.AreEqual(Zone.Graveyard, dead.Zone, "When Ember Warden is destroyed the summoned monster is destroyed.");
        }

        [Test]
        public void EmberWarden_IfTheMonsterIsDestroyed_TheTrapIsDestroyedToo()
        {
            var call = Make("Ember Warden", CardKind.Trap, true, EmberWarden);
            var dead = Monster("Dead monster", 1800);
            var engine = OneVsOne(new[] { call, dead }, new Card[0]);
            engine.MoveCard(dead, Zone.Graveyard);
            ToSpellTrapZone(engine, call, faceUp: false);
            engine.Activate(call);
            Choose(engine, dead);
            PassAll(engine);

            engine.DebugDestroy(dead);

            Assert.AreEqual(Zone.Graveyard, call.Zone);
        }

        [Test]
        public void EmberWarden_NeedsAMonsterInYourGraveyardAndAFreeZone()
        {
            var call = Make("Ember Warden", CardKind.Trap, true, EmberWarden);
            var dead = Monster("Dead monster", 1800);
            var engine = OneVsOne(new[] { call, dead }, new Card[0]);
            ToSpellTrapZone(engine, call, faceUp: false);
            StringAssert.Contains("Graveyard", engine.CheckActivate(call));

            engine.MoveCard(dead, Zone.Graveyard);
            Assert.IsNull(engine.CheckActivate(call));

            for (int i = 0; i < Seat.MonsterZoneCount; i++) engine.DebugPlace(Monster("Filler monster " + i, 100), engine.TurnOrder[0], Zone.MonsterZone);
            StringAssert.Contains("full", engine.CheckActivate(call));
        }

        [Test]
        public void EmberWarden_NotTheOpponentsGraveyard()
        {
            var call = Make("Ember Warden", CardKind.Trap, true, EmberWarden);
            var foeDead = Monster("Foe's dead monster", 1800);
            var engine = OneVsOne(new[] { call }, new[] { foeDead });
            engine.MoveCard(foeDead, Zone.Graveyard);
            ToSpellTrapZone(engine, call, faceUp: false);

            StringAssert.Contains("Graveyard", engine.CheckActivate(call), "'From your Graveyard'.");
        }

        [Test]
        public void EmberWarden_InTag_MayTakeFromTheTeammatesGraveyard_ToYourField()
        {
            var call = Make("Ember Warden", CardKind.Trap, true, EmberWarden);
            var mates = Monster("Teammate's dead monster", 1800);
            var engine = TwoVsTwo(new[] { call }, new[] { mates }, new Card[0], new Card[0]);
            engine.MoveCard(mates, Zone.Graveyard);
            ToSpellTrapZone(engine, call, faceUp: false);

            engine.Activate(call);
            Choose(engine, mates);
            PassAll(engine);

            Assert.AreSame(engine.TurnOrder[0], mates.Seat, "It stands on the field of the player who played the Trap...");
            Assert.AreSame(engine.TurnOrder[2], mates.Owner, "...but belongs to its owner, the teammate.");
        }
    }
}

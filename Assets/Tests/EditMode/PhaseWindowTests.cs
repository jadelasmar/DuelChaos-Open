using System.Linq;
using NUnit.Framework;
using static DuelChaos.Engine.Tests.TestUtil;

namespace DuelChaos.Engine.Tests
{
    // Jad's decisions of 2026-10-12 (Docs/rules.md):
    //   - phase windows: after the draw (3 s), after the Standby effects (1 s) and in the End Phase (1 s) a player with a usable card is asked;
    //   - an attack is answered with ONE chain only;
    //   - Ember Herald: discard 2, then a face-up monster is turned face-down Defense (its Equip Cards are destroyed).
    public class PhaseWindowTests
    {
        private static readonly EffectSpec Burn = new EffectSpec { block = "ChangeLife", side = "opponent", mode = "damage", amount = 500 };

        // A 1v1 duel with the phase windows switched on (they are off in the other engine tests).
        private static DuelEngine WithPhaseWindows(Card[] team1Cards, Card[] team2Cards)
        {
            var engine = new DuelEngine(new[] { new[] { MakeDeck(team1Cards) }, new[] { MakeDeck(team2Cards) } }, 8000) { PhaseWindows = true };
            engine.Start();
            return engine;
        }

        // A Spell / Trap built the way CardFactory does, with its window if it has one.
        private static Card Make(string name, CardKind kind, params EffectSpec[] specs)
        {
            var card = new Card(name, EffectRegistry.Create(specs), kind);
            var window = CardTrigger.ParseWindow(specs.Select(s => s.window).FirstOrDefault(w => !string.IsNullOrEmpty(w)));
            if (window != null) { card.ActivationWindow = window; card.WindowSeat = specs.Select(s => s.windowSeat).FirstOrDefault(w => !string.IsNullOrEmpty(w)); }
            return card;
        }

        private static void Choose(DuelEngine engine, params Card[] cards)
        {
            var offered = engine.PendingPrompt.Cards.ToList();
            engine.AnswerCards(cards.Select(c => offered.IndexOf(c)).ToArray());
        }

        // Player 1 Sets a Trap in turn 1 (it can't be used in that turn, so the End Phase of turn 1 asks nothing) and ends the turn.
        private static (DuelEngine engine, Card trap) TrapSetInTurnOne()
        {
            var trap = new Card("Burn trap", EffectRegistry.Create(new[] { Burn }), CardKind.Trap);
            var engine = WithPhaseWindows(new[] { trap }, new Card[0]);
            ToHand(engine, trap);
            engine.Set(trap);
            EndTurn(engine);
            return (engine, trap);
        }

        [Test]
        public void PhaseWindow_AfterTheDraw_TheOpponentMayActivateASetTrap()
        {
            var (engine, trap) = TrapSetInTurnOne();

            Assert.AreEqual(2, engine.TurnNumber);
            Assert.AreEqual(Phase.Draw, engine.CurrentPhase, "The game waits in the Draw Phase.");
            Assert.IsNotNull(engine.PendingPrompt);
            Assert.IsTrue(engine.PendingPrompt.IsResponse);
            Assert.AreEqual(engine.TurnOrder[0], engine.PendingPrompt.Seat, "Player 1 owns the Trap.");

            Choose(engine, trap);
            while (engine.PendingPrompt != null) engine.Pass();

            Assert.AreEqual(7500, engine.Teams[1].LifePoints);
            Assert.AreEqual(Zone.Graveyard, trap.Zone);
            Assert.AreEqual(Phase.Main1, engine.CurrentPhase, "Then the turn goes on to Main Phase 1.");
        }

        [Test]
        public void PhaseWindow_Passing_AsksAgainInTheStandbyAndEndPhase()
        {
            var (engine, trap) = TrapSetInTurnOne();

            engine.Pass();   // not after the draw
            Assert.AreEqual(Phase.Standby, engine.CurrentPhase);
            engine.Pass();
            Assert.AreEqual(Phase.Main1, engine.CurrentPhase);
            Assert.IsNull(engine.PendingPrompt);

            engine.EndTurn();
            Assert.AreEqual(Phase.Main1, engine.CurrentPhase, "First the end of Main Phase 1 (Docs/rules.md 12.18).");
            engine.Pass();
            Assert.AreEqual(Phase.End, engine.CurrentPhase, "The last chance in the turn: the End Phase.");
            engine.Pass();
            Assert.AreEqual(3, engine.TurnNumber);
            Assert.AreEqual(Zone.SpellTrapZone, trap.Zone, "Nobody used it.");
        }

        [Test]
        public void PhaseWindow_EnteringTheBattlePhase_AsksAtTheStartStep()
        {
            var (engine, trap) = TrapSetInTurnOne();
            while (engine.PendingPrompt != null) engine.Pass();   // the draw and Standby windows of turn 2
            Assert.AreEqual(Phase.Main1, engine.CurrentPhase);

            engine.GoToPhase(Phase.Battle);
            Assert.AreEqual(Phase.Main1, engine.CurrentPhase, "The end of Main Phase 1 comes first.");
            engine.Pass();
            Assert.AreEqual(Phase.Battle, engine.CurrentPhase);
            Assert.IsNotNull(engine.PendingPrompt, "The Start Step of the Battle Phase.");
            Assert.AreEqual(engine.TurnOrder[0], engine.PendingPrompt.Seat, "Player 1 owns the Trap.");

            Choose(engine, trap);
            while (engine.PendingPrompt != null) engine.Pass();
            Assert.AreEqual(7500, engine.Teams[1].LifePoints);
            Assert.AreEqual(Phase.Battle, engine.CurrentPhase, "The Battle Phase goes on.");
        }

        [Test]
        public void PhaseWindow_LeavingTheBattlePhase_AsksBeforeMainPhase2()
        {
            var (engine, trap) = TrapSetInTurnOne();
            while (engine.PendingPrompt != null) engine.Pass();
            engine.GoToPhase(Phase.Battle);
            while (engine.PendingPrompt != null) engine.Pass();

            engine.GoToPhase(Phase.Main2);
            Assert.AreEqual(Phase.Battle, engine.CurrentPhase, "The end of the Battle Phase: still in it.");
            StringAssert.Contains("Battle Phase", engine.PendingPrompt.Text);
            Choose(engine, trap);
            while (engine.PendingPrompt != null) engine.Pass();

            Assert.AreEqual(7500, engine.Teams[1].LifePoints);
            Assert.AreEqual(Phase.Main2, engine.CurrentPhase, "Then Main Phase 2 starts.");
        }

        [Test]
        public void PhaseWindow_NoUsableCard_NoQuestion()
        {
            var windowOnly = Make("Thorn Beacon", CardKind.CounterTrap, new EffectSpec { block = "NegateAttack", window = "attackDeclared", windowSeat = "foe" });
            var engine = WithPhaseWindows(new[] { windowOnly }, new Card[0]);
            ToHand(engine, windowOnly);
            engine.Set(windowOnly);   // it only works when an attack is declared: never in a phase window

            EndTurn(engine);

            Assert.AreEqual(2, engine.TurnNumber);
            Assert.AreEqual(Phase.Main1, engine.CurrentPhase, "No waiting when nobody could activate anything.");
            Assert.IsNull(engine.PendingPrompt);
            engine.GoToPhase(Phase.Battle);
            Assert.AreEqual(Phase.Battle, engine.CurrentPhase, "No window at the end of Main Phase 1 or in the Start Step either.");
            Assert.IsNull(engine.PendingPrompt);
        }

        [Test]
        public void AttackWindow_IsOneChainOnly()
        {
            var boost = Make("Stone Keeper", CardKind.Trap, new EffectSpec { block = "BoostAtk", amount = 500, window = "attackDeclared" });
            var negate = Make("Thorn Beacon", CardKind.CounterTrap, new EffectSpec { block = "NegateAttack", window = "attackDeclared", windowSeat = "foe" });
            var defender = new Card("Defender", 4, 1000, 1000);
            var attacker = new Card("Attacker", 4, 2000, 1000);
            var engine = OneVsOne(new[] { boost, negate, defender }, new[] { attacker });
            ToSpellTrapZone(engine, boost, faceUp: false);
            ToSpellTrapZone(engine, negate, faceUp: false);
            ToMonsterZone(engine, defender);
            ToMonsterZone(engine, attacker);

            NextTurn(engine, Phase.Battle);
            engine.Attack(attacker, defender);
            Choose(engine, boost);   // the one chain that answers the attack
            Choose(engine, defender);         // +500 ATK: 1500
            Assert.IsNull(engine.PendingPrompt, "After that chain nobody is asked again: Thorn Beacon can no longer answer this attack.");

            Assert.AreEqual(Zone.Graveyard, defender.Zone, "The battle went on: 2000 beats 1500.");
            Assert.AreEqual(8000 - 500, engine.Teams[0].LifePoints);
            Assert.AreEqual(Zone.SpellTrapZone, negate.Zone);
            Assert.IsFalse(negate.IsFaceUp);
        }

        [Test]
        public void ADiscardCost_IsPaidAfterTheTargetIsChosen_WithTheActivation()
        {
            var spell = Make("Costly Shift", CardKind.Spell, new EffectSpec { block = "ChangeMonsterPosition", side = "opponent", count = 1, mode = "defense", costDiscard = 2 });
            var monster = new Card("Target", 4, 1800, 1000);
            var engine = OneVsOne(new[] { spell }, new[] { monster });
            ToMonsterZone(engine, monster);
            ToHand(engine, spell);
            int hand = engine.TurnOrder[0].Hand.Count;

            engine.Activate(spell);
            Choose(engine, monster);   // the only face-up monster, still the player's choice (Docs/rules.md 12.17); chosen with the activation (12.34)
            Assert.AreEqual(PromptType.ChooseCards, engine.PendingPrompt.Type, "The cost: discard 2 cards.");
            engine.AnswerCards(0, 1);
            while (engine.PendingPrompt != null) engine.Pass();

            Assert.AreEqual(Position.FaceUpDefense, monster.Position);
            Assert.AreEqual(Zone.Graveyard, spell.Zone);
            Assert.AreEqual(hand - 3, engine.TurnOrder[0].Hand.Count, "the Spell and the 2 discarded cards left the hand");
        }

        [Test]
        public void AMonsterTurnedFaceDown_LosesItsEquipCards()
        {
            var monster = new Card("Target", 4, 1800, 1000);
            var equip = Make("Equip", CardKind.Spell, new EffectSpec { block = "Equip", atk = 500 });
            var engine = OneVsOne(new Card[0], new[] { monster, equip });
            ToMonsterZone(engine, monster);
            ToSpellTrapZone(engine, equip, faceUp: true);
            equip.EquippedTo = monster;   // as if Player 2 had equipped it
            monster.Equips.Add(equip);

            engine.SetPosition(monster, Position.FaceDownDefense);

            Assert.AreEqual(Zone.Graveyard, equip.Zone, "A face-down monster can't be equipped.");
        }
    }
}

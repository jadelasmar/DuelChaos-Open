using System.Linq;
using NUnit.Framework;
using static DuelChaos.Engine.Tests.TestUtil;

namespace DuelChaos.Engine.Tests
{
    // Batch (2026-10-18): Hollow Harrier, Stone Herald, Gilded Badger (Rust Wisp came with the summon window).
    // The settings below are the same as in cards.json.
    public class TrapNegationTests
    {
        private static readonly EffectSpec[] SevenTools = { new EffectSpec { block = "NegateSpell", kind = "trap", costLife = 1000 } };
        private static readonly EffectSpec[] StoneHerald = { new EffectSpec { block = "DestroySpellTrap", side = "all", kind = "any", count = 1, window = "trapDestroyed", windowSeat = "own" } };

        private static readonly EffectSpec[] DrawTwo = { new EffectSpec { block = "DrawCards", side = "you", amount = 2 } };
        private static readonly EffectSpec[] DestroyOne = { new EffectSpec { block = "DestroySpellTrap", side = "all", kind = "any", count = 1 } };
        private static readonly EffectSpec[] NegateAttack = { new EffectSpec { block = "NegateAttack", window = "attackDeclared", windowSeat = "foe" } };

        // A Spell / Trap built the way CardFactory does. stays: a Continuous card.
        private static Card Make(string name, CardKind kind, bool stays, params EffectSpec[] specs)
        {
            var activation = specs.Where(s => !EffectRegistry.IsTrigger(s) && !EffectRegistry.IsTrait(s)).ToList();
            IEffect effect = activation.Count > 0 ? EffectRegistry.Create(activation) : new ContinuousOnly();
            var card = new Card(name, effect, kind) { Continuous = stays };
            Assert.IsTrue(EffectRegistry.ApplyTraits(card, specs.Where(s => EffectRegistry.IsTrigger(s) || EffectRegistry.IsTrait(s))), name + " does not build.");
            var window = CardTrigger.ParseWindow(specs.Select(s => s.window).FirstOrDefault(w => !string.IsNullOrEmpty(w)));
            if (window != null) { card.ActivationWindow = window; card.WindowSeat = specs.Select(s => s.windowSeat).FirstOrDefault(w => !string.IsNullOrEmpty(w)); }
            return card;
        }

        private static Card Monster(string name, int attack, int defense = 1000)
        {
            return new Card(name, 4, attack, defense);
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

        // ---------- Hollow Harrier ----------

        [Test]
        public void SevenTools_PaysLife_NegatesTheActivationOfATrap_AndDestroysIt()
        {
            var trap = Make("Draw Trap", CardKind.Trap, false, DrawTwo);
            var tools = Make("Hollow Harrier", CardKind.CounterTrap, false, SevenTools);
            var engine = OneVsOne(new[] { trap }, new[] { tools });
            ToSpellTrapZone(engine, trap, faceUp: false);
            ToSpellTrapZone(engine, tools, faceUp: false);
            int handBefore = engine.TurnOrder[0].Hand.Count;

            engine.Activate(trap);
            Assert.IsTrue(engine.PendingPrompt.IsResponse);
            Choose(engine, tools);
            PassAll(engine);

            Assert.AreEqual(7000, engine.Teams[1].LifePoints, "Player 2 paid 1000.");
            Assert.AreEqual(handBefore, engine.TurnOrder[0].Hand.Count, "The Trap's effect never happened.");
            Assert.AreEqual(Zone.Graveyard, trap.Zone, "...and the Trap is destroyed.");
            Assert.AreEqual(Zone.Graveyard, tools.Zone);
        }

        [Test]
        public void SevenTools_IsNotOfferedAgainstASpell()
        {
            var spell = Make("Draw Spell", CardKind.Spell, false, DrawTwo);
            var tools = Make("Hollow Harrier", CardKind.CounterTrap, false, SevenTools);
            var engine = OneVsOne(new[] { spell }, new[] { tools });
            ToSpellTrapZone(engine, tools, faceUp: false);
            ToHand(engine, spell);
            int handBefore = engine.TurnOrder[0].Hand.Count;

            engine.Activate(spell);

            Assert.IsNull(engine.PendingPrompt, "A Trap Card is needed as the link to negate.");
            Assert.AreEqual(handBefore + 1, engine.TurnOrder[0].Hand.Count, "The Spell drew its 2 cards (and left the hand).");
            Assert.AreEqual(8000, engine.Teams[1].LifePoints);
        }

        [Test]
        public void SevenTools_NeedsMoreThan1000LifePoints()
        {
            var trap = Make("Draw Trap", CardKind.Trap, false, DrawTwo);
            var tools = Make("Hollow Harrier", CardKind.CounterTrap, false, SevenTools);
            var engine = OneVsOne(new[] { trap }, new[] { tools });
            ToSpellTrapZone(engine, trap, faceUp: false);
            ToSpellTrapZone(engine, tools, faceUp: false);
            engine.DebugSetLifePoints(engine.Teams[1], 1000);

            engine.Activate(trap);

            Assert.IsNull(engine.PendingPrompt, "It cannot be paid: 1000 life points are not MORE than 1000 (rulebook section 14).");
            Assert.AreEqual(Zone.Graveyard, trap.Zone, "The Trap resolved as usual.");
        }

        [Test]
        public void SevenTools_StopsATrapActivatedInAnAttackWindow()
        {
            var negate = Make("Thorn Beacon", CardKind.CounterTrap, false, NegateAttack);
            var target = Monster("Target", 1000);
            var attacker = Monster("Attacker", 2500);
            var tools = Make("Hollow Harrier", CardKind.CounterTrap, false, SevenTools);
            var engine = OneVsOne(new[] { negate, target }, new[] { attacker, tools });
            ToMonsterZone(engine, target);
            ToSpellTrapZone(engine, negate, faceUp: false);
            ToMonsterZone(engine, attacker);
            ToSpellTrapZone(engine, tools, faceUp: false);
            NextTurn(engine, Phase.Battle);

            engine.Attack(attacker, target);
            Choose(engine, negate);        // Player 1 answers the attack with Thorn Beacon...
            Choose(engine, tools);         // ...and Player 2 answers that with Seven Tools
            PassAll(engine);

            Assert.AreEqual(Zone.Graveyard, negate.Zone);
            Assert.AreEqual(Zone.Graveyard, target.Zone, "Thorn Beacon was negated: the attack goes on.");
            Assert.AreEqual(7000, engine.Teams[1].LifePoints);
        }

        [Test]
        public void SevenTools_InTag_ThePriceComesFromTheTeamPool()
        {
            var trap = Make("Draw Trap", CardKind.Trap, false, DrawTwo);
            var tools = Make("Hollow Harrier", CardKind.CounterTrap, false, SevenTools);
            var engine = TwoVsTwo(new[] { trap }, new Card[0], new[] { tools }, new Card[0]);
            ToSpellTrapZone(engine, trap, faceUp: false);
            ToSpellTrapZone(engine, tools, faceUp: false);

            engine.Activate(trap);
            Choose(engine, tools);
            PassAll(engine);

            Assert.AreEqual(16000 - 1000, engine.Teams[1].LifePoints);
        }

        // ---------- Stone Herald ----------

        [Test]
        public void StoneHerald_WhenYourTrapIsDestroyedByAnOpponentsEffect_YouMayDestroyASpellOrTrap()
        {
            var snow = Make("Stone Herald", CardKind.Trap, false, StoneHerald);
            var bind = Make("My Continuous Trap", CardKind.Trap, true, new EffectSpec { block = "BlocksHighLevelAttackers", amount = 4 });
            var destroyer = Make("Destroyer", CardKind.Spell, false, DestroyOne);
            var foeSet = Make("Foe's Set card", CardKind.Trap, false, NegateAttack);   // (waits for an attack: it cannot answer Stone Herald)
            var engine = OneVsOne(new[] { snow, bind }, new[] { destroyer, foeSet });
            ToSpellTrapZone(engine, snow, faceUp: false);
            ToSpellTrapZone(engine, bind, faceUp: true);
            ToSpellTrapZone(engine, foeSet, faceUp: false);
            ToHand(engine, destroyer);
            NextTurn(engine);   // turn 2: Player 2

            engine.Activate(destroyer);
            Choose(engine, bind);                       // Player 2 destroys Player 1's Trap
            Assert.IsTrue(engine.PendingPrompt.IsResponse, "Player 1 may answer: a Trap of theirs was destroyed by an opponent's effect.");
            Assert.AreSame(engine.TurnOrder[0], engine.PendingPrompt.Seat);
            Choose(engine, snow);
            Choose(engine, foeSet);                     // Stone Herald destroys 1 Spell or Trap Card on the field
            PassAll(engine);

            Assert.AreEqual(Zone.Graveyard, bind.Zone);
            Assert.AreEqual(Zone.Graveyard, foeSet.Zone);
            Assert.AreEqual(Zone.Graveyard, snow.Zone);
        }

        [Test]
        public void StoneHerald_IsNotOfferedForYourOwnEffects_OrForSpells_OrForCardsThatLeaveInAnotherWay()
        {
            var snow = Make("Stone Herald", CardKind.Trap, false, StoneHerald);
            var bind = Make("My Continuous Trap", CardKind.Trap, true, new EffectSpec { block = "BlocksHighLevelAttackers", amount = 4 });
            var spell = Make("My Continuous Spell", CardKind.Spell, true, new EffectSpec { block = "BlocksTributes" });
            var mine = Make("My own destroyer", CardKind.Spell, false, DestroyOne);
            var engine = OneVsOne(new[] { snow, bind, spell, mine }, new Card[0]);
            ToSpellTrapZone(engine, snow, faceUp: false);
            ToSpellTrapZone(engine, bind, faceUp: true);
            ToSpellTrapZone(engine, spell, faceUp: true);
            ToHand(engine, mine);

            engine.Activate(mine);
            Choose(engine, bind);   // Player 1 destroys its own Trap with its own card
            Assert.IsNull(engine.PendingPrompt, "'A card effect your OPPONENT controls'.");

            engine.DebugDestroy(spell);   // (the Card Lab's Destroy tool is not an opponent's effect either)
            Assert.IsNull(engine.PendingPrompt);
        }

        [Test]
        public void StoneHerald_TheCardLabsDestroy_IsNoOpponentsEffect_EvenRightAfterAnOpponentsTrigger()
        {
            var snow = Make("Stone Herald", CardKind.Trap, false, StoneHerald);
            var bind = Make("My Continuous Trap", CardKind.Trap, true, new EffectSpec { block = "BlocksHighLevelAttackers", amount = 4 });
            var foeCard = Make("Foe's Standby card", CardKind.Spell, true, new EffectSpec { block = "ChangeLife", side = "you", mode = "gain", amount = 100, trigger = "yourStandby" });
            var engine = OneVsOne(new[] { snow, bind }, new[] { foeCard });
            ToSpellTrapZone(engine, snow, faceUp: false);
            ToSpellTrapZone(engine, bind, faceUp: true);
            ToSpellTrapZone(engine, foeCard, faceUp: true);
            NextTurn(engine);   // turn 2: Player 2's Standby card was the last one whose effect resolved
            Assert.AreEqual(8100, engine.Teams[1].LifePoints);

            engine.DebugDestroy(bind);

            Assert.IsNull(engine.PendingPrompt, "Nothing of the opponent is resolving: no question for Stone Herald.");
        }

        [Test]
        public void StoneHerald_IsNotOfferedWhenASpellIsDestroyed()
        {
            var snow = Make("Stone Herald", CardKind.Trap, false, StoneHerald);
            var spell = Make("My Continuous Spell", CardKind.Spell, true, new EffectSpec { block = "BlocksTributes" });
            var destroyer = Make("Destroyer", CardKind.Spell, false, DestroyOne);
            var engine = OneVsOne(new[] { snow, spell }, new[] { destroyer });
            ToSpellTrapZone(engine, snow, faceUp: false);
            ToSpellTrapZone(engine, spell, faceUp: true);
            ToHand(engine, destroyer);
            NextTurn(engine);

            engine.Activate(destroyer);
            Choose(engine, spell);

            Assert.IsNull(engine.PendingPrompt, "Only a Trap Card counts.");
            Assert.AreEqual(Zone.SpellTrapZone, snow.Zone);
        }

        [Test]
        public void StoneHerald_InTag_TheTeammatesSetCardCanAnswerToo()
        {
            var snow = Make("Stone Herald", CardKind.Trap, false, StoneHerald);
            var bind = Make("My Continuous Trap", CardKind.Trap, true, new EffectSpec { block = "BlocksHighLevelAttackers", amount = 4 });
            var destroyer = Make("Destroyer", CardKind.Spell, false, DestroyOne);
            var foeSet = Make("Foe's Set card", CardKind.Trap, false, NegateAttack);   // (waits for an attack: it cannot answer Stone Herald)
            var engine = TwoVsTwo(new[] { bind }, new[] { snow }, new[] { destroyer, foeSet }, new Card[0]);   // Stone Herald belongs to the teammate (1B)
            ToSpellTrapZone(engine, snow, faceUp: false);
            ToSpellTrapZone(engine, bind, faceUp: true);
            ToSpellTrapZone(engine, foeSet, faceUp: false);
            ToHand(engine, destroyer);
            NextTurn(engine);   // turn 2: Player 2A

            engine.Activate(destroyer);
            Choose(engine, bind);
            Assert.IsNotNull(engine.PendingPrompt, "'1 or more of YOUR Trap Cards': the team's, so the teammate may answer.");
            CollectionAssert.Contains(engine.PendingPrompt.Cards, snow);
            Choose(engine, snow);
            Choose(engine, foeSet);
            PassAll(engine);

            Assert.AreEqual(Zone.Graveyard, foeSet.Zone);
        }
    }
}

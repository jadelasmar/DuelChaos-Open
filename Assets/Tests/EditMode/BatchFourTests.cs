using System.Linq;
using NUnit.Framework;
using static DuelChaos.Engine.Tests.TestUtil;

namespace DuelChaos.Engine.Tests
{
    // Jad's deck, batch 4 (the last cards of the deck): rules that last a while.
    // Jade Totem, Slate Golem, a name-declaring card. The settings below are the same as in cards.json.
    // Jad's answers to how they work: Docs/rules.md.
    public class BatchFourTests
    {
        private static readonly EffectSpec[] JadeTotem = { new EffectSpec { block = "DoomsAttacker", turns = 2, exceptType = "Machine" } };
        private static readonly EffectSpec[] SlateGolem = { new EffectSpec { block = "DismissSummoned", amount = 3 } };
        private static readonly EffectSpec[] BrassBeacon = { new EffectSpec { block = "DestroyMonsters", side = "all", count = 1, window = "monsterLeftField", windowSeat = "own" } };

        // A Spell / Trap built the way CardFactory does. continuous: it stays on the field after it resolved (the data says "Continuous").
        private static Card Make(string name, CardKind kind, bool continuous, params EffectSpec[] specs)
        {
            var activation = specs.Where(s => !EffectRegistry.IsTrigger(s) && !EffectRegistry.IsTrait(s)).ToList();
            IEffect effect = activation.Count > 0 ? EffectRegistry.Create(activation) : new ContinuousOnly();
            Assert.IsNotNull(effect, name + " does not build.");
            var card = new Card(name, effect, kind) { Continuous = continuous };
            Assert.IsTrue(EffectRegistry.ApplyTraits(card, specs.Where(s => EffectRegistry.IsTrigger(s) || EffectRegistry.IsTrait(s))), name + " does not build.");
            var window = CardTrigger.ParseWindow(specs.Select(s => s.window).FirstOrDefault(w => !string.IsNullOrEmpty(w)));
            if (window != null) { card.ActivationWindow = window; card.WindowSeat = specs.Select(s => s.windowSeat).FirstOrDefault(w => !string.IsNullOrEmpty(w)); }
            return card;
        }

        private static Card Monster(string name, int level, int attack, int defense = 1000, string type = "Warrior", params EffectSpec[] specs)
        {
            var card = new Card(name, level, attack, defense) { MonsterType = type };
            if (specs.Length > 0) Assert.IsTrue(EffectRegistry.ApplyTraits(card, specs), name + " does not build.");
            return card;
        }

        private static void Choose(DuelEngine engine, params Card[] cards)
        {
            var offered = engine.PendingPrompt.Cards.ToList();
            engine.AnswerCards(cards.Select(c => offered.IndexOf(c)).ToArray());
        }

        // ---------- Jade Totem ----------

        [Test]
        public void JadeTotem_ANonMachineAttacker_IsDestroyedAtTheEndOfItsTeamsSecondTurnAfterTheAttack()
        {
            var scorpion = Monster("Jade Totem", 1, 250, 300, "Machine", JadeTotem);
            var attacker = Monster("Attacker", 4, 1500);
            var engine = OneVsOne(new[] { scorpion }, new[] { attacker });
            ToMonsterZone(engine, scorpion);
            ToMonsterZone(engine, attacker);

            NextTurn(engine, Phase.Battle);   // turn 2: Player 2 attacks
            engine.Attack(attacker, scorpion);
            Assert.AreEqual(Zone.Graveyard, scorpion.Zone, "Jade Totem is destroyed in the battle, its effect still applies.");
            Assert.AreEqual(8000 - 1250, engine.Teams[0].LifePoints);

            EndTurn(engine);   // end of turn 2: the attack turn does not count
            EndTurn(engine);   // turn 3: Player 1's turn does not count
            EndTurn(engine);   // end of turn 4: Player 2's 1st turn after the attack
            Assert.AreEqual(Zone.MonsterZone, attacker.Zone, "Still there after its team's 1st turn after the attack.");
            EndTurn(engine);   // turn 5: Player 1
            Assert.AreEqual(6, engine.TurnNumber);
            Assert.AreEqual(Zone.MonsterZone, attacker.Zone, "Still there during its team's 2nd turn after the attack.");
            EndTurn(engine);   // End Phase of turn 6: Player 2's 2nd turn after the attack
            Assert.AreEqual(Zone.Graveyard, attacker.Zone);
            var move = engine.Log.OfType<CardMovedMessage>().Last(m => m.Card == attacker);
            Assert.AreEqual(MoveCause.Destroyed, move.Cause);
        }

        [Test]
        public void JadeTotem_AMachineAttackerIsSpared_AndAFaceDownScorpionStillMarksItsAttacker()
        {
            var scorpion = Monster("Jade Totem", 1, 250, 300, "Machine", JadeTotem);
            var hiddenScorpion = Monster("Jade Totem", 1, 250, 300, "Machine", JadeTotem);
            var machine = Monster("Machine Attacker", 4, 1500, 1000, "Machine");
            var beast = Monster("Beast Attacker", 4, 1000, 1000, "Beast");
            var engine = OneVsOne(new[] { scorpion, hiddenScorpion }, new[] { machine, beast });
            ToMonsterZone(engine, scorpion);
            ToMonsterZone(engine, hiddenScorpion, Position.FaceDownDefense);
            ToMonsterZone(engine, machine);
            ToMonsterZone(engine, beast);

            NextTurn(engine, Phase.Battle);
            engine.Attack(machine, scorpion);
            engine.Attack(beast, hiddenScorpion);   // flipped face-up in the Damage Step: its effect applies (1000 ATK beats 300 DEF)
            Assert.AreEqual(Zone.Graveyard, hiddenScorpion.Zone);

            for (int i = 0; i < 5; i++) EndTurn(engine);   // up to the End Phase of turn 6

            Assert.AreEqual(Zone.MonsterZone, machine.Zone, "A Machine is not affected.");
            Assert.AreEqual(Zone.Graveyard, beast.Zone);
        }

        [Test]
        public void JadeTotem_TheMarkEnds_WhenTheAttackerLeavesTheField()
        {
            var scorpion = Monster("Jade Totem", 1, 250, 300, "Machine", JadeTotem);
            var attacker = Monster("Attacker", 4, 1500);
            var engine = OneVsOne(new[] { scorpion }, new[] { attacker });
            ToMonsterZone(engine, scorpion);
            ToMonsterZone(engine, attacker);

            NextTurn(engine, Phase.Battle);
            engine.Attack(attacker, scorpion);
            EndTurn(engine);   // turn 3: the attacker goes to the Graveyard and comes back (as with Frost Beacon)
            engine.MoveCard(attacker, Zone.Graveyard);
            ToMonsterZone(engine, attacker);

            for (int i = 0; i < 4; i++) EndTurn(engine);   // up to the End Phase of turn 6

            Assert.AreEqual(Zone.MonsterZone, attacker.Zone, "A card that left the field is a new card: the mark is gone.");
        }

        // ---------- Slate Golem ----------

        [Test]
        public void SlateGolem_DestroysLevel3OrLowerMonstersNormalOrFlipSummonedThisTurn_OfBothPlayers()
        {
            var dismissal = Make("Slate Golem", CardKind.Trap, true, SlateGolem);
            var small = Monster("Small", 3, 1000);
            var specialSummoned = Monster("Brought back", 2, 500);
            var flipper = Monster("Flipper", 2, 800);
            var big = Monster("Big", 4, 1800);
            var engine = OneVsOne(new[] { dismissal, small, specialSummoned }, new[] { flipper, big });
            ToSpellTrapZone(engine, dismissal, faceUp: true);
            ToHand(engine, small);
            ToMonsterZone(engine, specialSummoned);   // not a Normal or Flip Summon (like a Special Summon)
            ToMonsterZone(engine, flipper, Position.FaceDownDefense);
            ToHand(engine, big);

            engine.NormalSummon(small);
            EndTurn(engine);
            Assert.AreEqual(Zone.Graveyard, small.Zone, "Normal Summoned this turn, Level 3: destroyed in the End Phase.");
            Assert.AreEqual(Zone.MonsterZone, specialSummoned.Zone, "Not Normal or Flip Summoned: it stays.");

            engine.FlipSummon(flipper);   // turn 2: the opponent's monsters too
            engine.NormalSummon(big);
            EndTurn(engine);
            Assert.AreEqual(Zone.Graveyard, flipper.Zone, "Flip Summoned this turn, Level 2: destroyed.");
            Assert.AreEqual(Zone.MonsterZone, big.Zone, "Level 4 stays.");
            Assert.AreEqual(Zone.SpellTrapZone, dismissal.Zone, "A Continuous Trap: it stays and works every turn.");
        }

        [Test]
        public void SlateGolem_SetFaceDown_DoesNothing_AndASetMonsterIsNotASummon()
        {
            var dismissal = Make("Slate Golem", CardKind.Trap, true, SlateGolem);
            var first = Monster("First", 3, 1000);
            var setOne = Monster("Set one", 3, 1000);
            var engine = OneVsOne(new[] { dismissal, first, setOne }, new Card[0]);
            ToSpellTrapZone(engine, dismissal, faceUp: false);
            ToHand(engine, first);
            ToHand(engine, setOne);

            engine.NormalSummon(first);
            EndTurn(engine);
            Assert.AreEqual(Zone.MonsterZone, first.Zone, "The trap is still face-down: nothing happens.");

            EndTurn(engine);   // turn 3: Player 1 activates it, then Sets a Level 3 monster
            engine.Activate(dismissal);
            Assert.IsNull(engine.PendingPrompt);
            Assert.IsTrue(dismissal.IsFaceUp);
            engine.Set(setOne);
            EndTurn(engine);
            Assert.AreEqual(Zone.MonsterZone, setOne.Zone, "A Set is not a summon.");
            Assert.AreEqual(Zone.MonsterZone, first.Zone, "Summoned on an earlier turn.");
            Assert.AreEqual(Zone.SpellTrapZone, dismissal.Zone);
        }

        [Test]
        public void SlateGolem_AMonsterDestroyedInTheEndPhase_OpensMichizuresWindowInThatEndPhase()
        {
            var dismissal = Make("Slate Golem", CardKind.Trap, true, SlateGolem);
            var brassBeacon = Make("Brass Beacon", CardKind.Trap, false, BrassBeacon);
            var small = Monster("Small", 3, 1000);
            var target = Monster("Target", 4, 1800);
            var engine = OneVsOne(new[] { dismissal, brassBeacon, small }, new[] { target });
            ToSpellTrapZone(engine, dismissal, faceUp: true);
            ToSpellTrapZone(engine, brassBeacon, faceUp: false);
            ToMonsterZone(engine, target);
            ToHand(engine, small);

            engine.NormalSummon(small);
            engine.EndTurn();

            Assert.AreEqual(Zone.Graveyard, small.Zone);
            Assert.IsNotNull(engine.PendingPrompt, "Brass Beacon's window opens for the destroyed monster.");
            Assert.IsTrue(engine.PendingPrompt.IsResponse);
            Assert.AreEqual(engine.TurnOrder[0], engine.PendingPrompt.Seat);
            Assert.AreEqual(1, engine.TurnNumber, "Still in the End Phase of the same turn.");
            Assert.AreEqual(Phase.End, engine.CurrentPhase);

            Choose(engine, brassBeacon);
            // Brass Beacon destroys 1 monster: "Small" is already in the Graveyard, so "Target" is the only candidate (still asked, Docs/rules.md 12.17).
            while (engine.PendingPrompt != null && engine.PendingPrompt.IsResponse) engine.Pass();
            Choose(engine, target);
            while (engine.PendingPrompt != null && engine.PendingPrompt.IsResponse) engine.Pass();

            Assert.AreEqual(Zone.Graveyard, target.Zone);
            Assert.AreEqual(2, engine.TurnNumber, "Then the turn passes.");
        }

    }
}

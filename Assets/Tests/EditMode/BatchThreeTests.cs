using System.Linq;
using NUnit.Framework;
using static DuelChaos.Engine.Tests.TestUtil;

namespace DuelChaos.Engine.Tests
{
    // Jad's deck, batch 3: response windows (attack declared, monster left the field, destroyed in battle, monster Set) and lasting rules:
    // Thorn Beacon, Hollow Mantle, an attack-boost trap, Opal Totem, Brass Beacon, Lunar Wisp, Jade Harrier, Frost Mantle, Slate Keeper, Thorn Totem.
    // The settings below are the same as in cards.json.
    public class BatchThreeTests
    {
        private static readonly EffectSpec[] NegateAttack = { new EffectSpec { block = "NegateAttack", window = "attackDeclared", windowSeat = "foe" } };
        private static readonly EffectSpec[] AttackBoost = { new EffectSpec { block = "BoostAtk", amount = 500, window = "attackDeclared" } };
        private static readonly EffectSpec[] BrassBeacon = { new EffectSpec { block = "DestroyMonsters", side = "all", count = 1, window = "monsterLeftField", windowSeat = "own" } };
        private static readonly EffectSpec[] FlipUpTheSet = { new EffectSpec { block = "ChangeMonsterPosition", side = "opponent", count = 1, mode = "attack", window = "monsterSet", windowSeat = "foe" } };
        private static readonly EffectSpec[] FrostMantle = { new EffectSpec { block = "NegateSpell", costDiscard = 1 } };
        private static readonly EffectSpec[] SlateKeeper = { new EffectSpec { block = "NegatesFlipEffects" } };
        private static readonly EffectSpec[] ThornTotem = { new EffectSpec { block = "BlocksAttacks" }, new EffectSpec { block = "RevealOpponentMonsters", turns = 3 } };
        private static readonly EffectSpec[] FlipGain = { new EffectSpec { block = "ChangeLife", side = "you", mode = "gain", amount = 500, trigger = "flip" } };

        // Builds a card the way CardFactory does.
        private static Card Make(string name, CardKind kind, params EffectSpec[] specs)
        {
            var activation = specs.Where(s => !EffectRegistry.IsTrigger(s) && !EffectRegistry.IsTrait(s)).ToList();
            IEffect effect = activation.Count > 0 ? EffectRegistry.Create(activation) : new ContinuousOnly();
            var card = new Card(name, effect, kind);
            Assert.IsTrue(EffectRegistry.ApplyTraits(card, specs.Where(s => EffectRegistry.IsTrigger(s) || EffectRegistry.IsTrait(s))), name + " does not build.");
            var window = CardTrigger.ParseWindow(specs.Select(s => s.window).FirstOrDefault(w => !string.IsNullOrEmpty(w)));
            if (window != null) { card.ActivationWindow = window; card.WindowSeat = specs.Select(s => s.windowSeat).FirstOrDefault(w => !string.IsNullOrEmpty(w)); }
            card.Continuous = window == null && specs.Any(s => s.turns > 0);
            return card;
        }

        private static Card Monster(string name, int attack, int defense = 1000, params EffectSpec[] specs)
        {
            var card = new Card(name, 4, attack, defense);
            if (specs.Length > 0)
            {
                Assert.IsTrue(EffectRegistry.ApplyTraits(card, specs));
                var activation = specs.Where(s => !EffectRegistry.IsTrait(s)).ToList();
                if (activation.Count > 0) card.Effect = EffectRegistry.Create(activation);
                var window = CardTrigger.ParseWindow(specs.Select(s => s.window).FirstOrDefault(w => !string.IsNullOrEmpty(w)));
                if (window != null) { card.ActivationWindow = window; card.WindowSeat = specs.Select(s => s.windowSeat).FirstOrDefault(w => !string.IsNullOrEmpty(w)); }
            }
            return card;
        }

        private static void Choose(DuelEngine engine, params Card[] cards)
        {
            var offered = engine.PendingPrompt.Cards.ToList();
            engine.AnswerCards(cards.Select(c => offered.IndexOf(c)).ToArray());
        }

        // Player 2's turn, Battle Phase (Player 1 waits with its set cards).
        private static void Player2Battle(DuelEngine engine) => NextTurn(engine, Phase.Battle);

        // ---------- Thorn Beacon ----------

        [Test]
        public void NegateAttack_NegatesTheAttack_EndsTheBattlePhase_AndOnlyWorksInTheWindow()
        {
            var negate = Make("Thorn Beacon", CardKind.CounterTrap, NegateAttack);
            var target = Monster("Target", 1000);
            var attacker = Monster("Attacker", 2500);
            var engine = OneVsOne(new[] { negate, target }, new[] { attacker });
            ToMonsterZone(engine, target);
            ToSpellTrapZone(engine, negate, faceUp: false);
            ToMonsterZone(engine, attacker);
            StringAssert.Contains("attack is declared", engine.CheckActivate(negate));

            Player2Battle(engine);
            engine.Attack(attacker, target);
            Assert.IsTrue(engine.PendingPrompt.IsResponse, "The defender may respond to the attack declaration.");
            Assert.AreEqual(engine.TurnOrder[0], engine.PendingPrompt.Seat);
            Choose(engine, negate);
            while (engine.PendingPrompt != null) engine.Pass();

            Assert.AreEqual(Zone.MonsterZone, target.Zone, "The attack is negated: no damage step.");
            Assert.AreEqual(8000, engine.Teams[0].LifePoints);
            Assert.AreEqual(Phase.Main2, engine.CurrentPhase, "The Battle Phase ended.");
            Assert.AreEqual(Zone.Graveyard, negate.Zone);
            var affected = engine.Log.OfType<CardAffectedMessage>().Single();
            Assert.AreSame(negate, affected.Source, "The screen is told which card stopped the attack...");
            Assert.AreSame(attacker, affected.Target, "...and which monster it stopped.");
            Assert.AreEqual(AffectKind.Stopped, affected.Kind);
        }

        [Test]
        public void NegateAttack_Declined_TheBattleGoesOn()
        {
            var negate = Make("Thorn Beacon", CardKind.CounterTrap, NegateAttack);
            var target = Monster("Target", 1000);
            var attacker = Monster("Attacker", 2500);
            var engine = OneVsOne(new[] { negate, target }, new[] { attacker });
            ToMonsterZone(engine, target);
            ToSpellTrapZone(engine, negate, faceUp: false);
            ToMonsterZone(engine, attacker);

            Player2Battle(engine);
            engine.Attack(attacker, target);
            engine.AnswerCards();   // not now

            Assert.AreEqual(Zone.Graveyard, target.Zone);
            Assert.AreEqual(6500, engine.Teams[0].LifePoints);
        }

        // ---------- AttackBoost ----------

        [Test]
        public void AttackBoost_Plus500AtkUntilTheEndOfTheTurn()
        {
            var boost = Make("Stone Keeper", CardKind.Trap, AttackBoost);
            var defender = Monster("Defender", 1000);
            var attacker = Monster("Attacker", 1200);
            var engine = OneVsOne(new[] { boost, defender }, new[] { attacker });
            ToMonsterZone(engine, defender);
            ToSpellTrapZone(engine, boost, faceUp: false);
            ToMonsterZone(engine, attacker);

            Player2Battle(engine);
            engine.Attack(attacker, defender);
            Choose(engine, boost);
            Choose(engine, defender);   // either face-up monster can be chosen
            while (engine.PendingPrompt != null) engine.Pass();

            Assert.AreEqual(Zone.Graveyard, attacker.Zone, "1500 ATK beats the attacker's 1200.");
            Assert.AreEqual(1500, defender.Attack);
            var affected = engine.Log.OfType<CardAffectedMessage>().Single();
            Assert.AreSame(boost, affected.Source);
            Assert.AreSame(defender, affected.Target);
            Assert.AreEqual(AffectKind.Boosted, affected.Kind);
            Assert.AreEqual(500, affected.Amount, "The screen shows +500 ATK.");
            EndTurn(engine);
            Assert.AreEqual(1000, defender.Attack, "The bonus ends with the turn.");
        }

        // ---------- Brass Beacon ----------

        [Test]
        public void BrassBeacon_WhenYourMonsterGoesToTheGraveyard_DestroysAMonster()
        {
            var brassBeacon = Make("Brass Beacon", CardKind.Trap, BrassBeacon);
            var mine = Monster("Mine", 1000);
            var attacker = Monster("Attacker", 2000);
            var engine = OneVsOne(new[] { brassBeacon, mine }, new[] { attacker });
            ToMonsterZone(engine, mine);
            ToSpellTrapZone(engine, brassBeacon, faceUp: false);
            ToMonsterZone(engine, attacker);

            Player2Battle(engine);
            engine.Attack(attacker, mine);
            Assert.IsNotNull(engine.PendingPrompt, "The window of the attack declaration (nothing to use) is skipped, then Brass Beacon's window opens.");
            Assert.IsTrue(engine.PendingPrompt.IsResponse);
            Choose(engine, brassBeacon);
            while (engine.PendingPrompt.IsResponse) engine.Pass();
            Choose(engine, attacker);   // the only monster left, still the player's choice
            while (engine.PendingPrompt != null) engine.Pass();

            Assert.AreEqual(Zone.Graveyard, mine.Zone);
            Assert.AreEqual(Zone.Graveyard, attacker.Zone, "The only monster left on the field is destroyed.");
        }

        [Test]
        public void BrassBeacon_IsNotOfferedWhenTheOpponentsMonsterGoesToTheGraveyard()
        {
            var brassBeacon = Make("Brass Beacon", CardKind.Trap, BrassBeacon);
            var attacker = Monster("Attacker", 2000);
            var victim = Monster("Their monster", 1000);
            var engine = OneVsOne(new[] { brassBeacon, attacker }, new[] { victim });
            ToMonsterZone(engine, attacker);
            ToSpellTrapZone(engine, brassBeacon, faceUp: false);
            ToMonsterZone(engine, victim);

            NextTurn(engine);          // Player 2's turn
            NextTurn(engine, Phase.Battle);   // Player 1's turn 3: Player 1 attacks
            engine.Attack(attacker, victim);

            Assert.IsNull(engine.PendingPrompt, "\"Your monster\" only: Brass Beacon is not offered for the opponent's monster.");
            Assert.AreEqual(Zone.Graveyard, victim.Zone);
        }

        // ---------- Jade Harrier ----------

        [Test]
        public void TheMonsterSetWindow_OpensForTheOpponent_AndATrapThereCanTurnTheSetMonsterFaceUp()
        {
            var shadow = Make("Set Watcher", CardKind.Trap, FlipUpTheSet);
            var flipper = Monster("Set monster", 1000, 1000);
            var engine = OneVsOne(new[] { shadow }, new[] { flipper });
            ToSpellTrapZone(engine, shadow, faceUp: false);

            NextTurn(engine);   // Player 2's turn
            ToHand(engine, flipper);
            engine.Set(flipper);
            Assert.IsTrue(engine.PendingPrompt.IsResponse);
            Assert.AreEqual(engine.TurnOrder[0], engine.PendingPrompt.Seat, "The opponent of the player who Set may respond.");
            Choose(engine, shadow);
            Choose(engine, flipper);   // its target, picked with the activation
            while (engine.PendingPrompt != null) engine.Pass();

            Assert.AreEqual(Position.FaceUpAttack, flipper.Position);
        }

        // ---------- Frost Mantle ----------

        [Test]
        public void FrostMantle_DiscardsACard_NegatesTheSpell_AndDestroysIt()
        {
            var spell = new Card("Spell", EffectRegistry.Create(new[] { new EffectSpec { block = "ChangeLife", side = "opponent", mode = "damage", amount = 1000 } }));
            var jammer = Make("Frost Mantle", CardKind.CounterTrap, FrostMantle);
            var engine = OneVsOne(new[] { spell }, new[] { jammer });
            ToSpellTrapZone(engine, jammer, faceUp: false);
            ToHand(engine, spell);
            int foeHand = engine.TurnOrder[1].Hand.Count;

            engine.Activate(spell);
            Assert.IsTrue(engine.PendingPrompt.IsResponse);
            Choose(engine, jammer);
            Assert.AreEqual(PromptType.ChooseCards, engine.PendingPrompt.Type, "The cost: discard 1 card.");
            engine.AnswerCards(0);
            while (engine.PendingPrompt != null) engine.Pass();

            Assert.AreEqual(8000, engine.Teams[1].LifePoints, "The Spell did nothing.");
            Assert.AreEqual(Zone.Graveyard, spell.Zone);
            Assert.AreEqual(foeHand - 1, engine.TurnOrder[1].Hand.Count, "One card was discarded as the cost.");
            Assert.AreEqual(Zone.Graveyard, jammer.Zone);
        }

        [Test]
        public void FrostMantle_OnlyAnswersASpell()
        {
            var jammer = Make("Frost Mantle", CardKind.CounterTrap, FrostMantle);
            var trap = new Card("A trap", new DamageOpponents(), CardKind.Trap);
            var engine = OneVsOne(new[] { trap }, new[] { jammer });
            ToSpellTrapZone(engine, jammer, faceUp: false);
            ToSpellTrapZone(engine, trap, faceUp: false);

            engine.Activate(trap);   // a Trap, not a Spell

            Assert.IsNull(engine.PendingPrompt, "Frost Mantle is not offered against a Trap.");
        }

        // ---------- Slate Keeper ----------

        [Test]
        public void SlateKeeper_FlipEffectsAreNegated_WhileItIsFaceUp()
        {
            var command = Make("Slate Keeper", CardKind.Trap, SlateKeeper);
            command.Continuous = true;
            var flipper = Monster("Flipper", 1000, 1000);
            Assert.IsTrue(EffectRegistry.ApplyTraits(flipper, FlipGain));
            var engine = OneVsOne(new[] { flipper }, new[] { command });
            ToSpellTrapZone(engine, command, faceUp: true);
            ToMonsterZone(engine, flipper, Position.FaceDownDefense);

            engine.FlipSummon(flipper);
            Assert.AreEqual(Position.FaceUpAttack, flipper.Position, "The monster still flips.");
            Assert.AreEqual(8000, engine.Teams[0].LifePoints, "...but its FLIP effect is negated.");
        }

        [Test]
        public void SlateKeeper_ASetOneDoesNothingYet()
        {
            var command = Make("Slate Keeper", CardKind.Trap, SlateKeeper);
            var flipper = Monster("Flipper", 1000, 1000);
            Assert.IsTrue(EffectRegistry.ApplyTraits(flipper, FlipGain));
            var engine = OneVsOne(new[] { flipper }, new[] { command });
            ToSpellTrapZone(engine, command, faceUp: false);
            ToMonsterZone(engine, flipper, Position.FaceDownDefense);

            engine.FlipSummon(flipper);

            Assert.AreEqual(8500, engine.Teams[0].LifePoints, "A face-down Slate Keeper has no effect.");
        }

        // ---------- Thorn Totem ----------

        [Test]
        public void Swords_RevealsTheOpponentsMonsters_AndTheirFlipEffectsStart()
        {
            var swords = Make("Thorn Totem", CardKind.Spell, ThornTotem);
            var flipper = Monster("Flipper", 1000, 1000);
            Assert.IsTrue(EffectRegistry.ApplyTraits(flipper, FlipGain));
            var plain = Monster("Plain", 1000);
            var engine = OneVsOne(new[] { swords }, new[] { flipper, plain });
            ToMonsterZone(engine, flipper, Position.FaceDownDefense);
            ToMonsterZone(engine, plain, Position.FaceDownDefense);
            ToHand(engine, swords);

            engine.Activate(swords);

            Assert.AreEqual(Position.FaceUpDefense, flipper.Position, "Turned face-up, but they stay in Defense Position.");
            Assert.AreEqual(Position.FaceUpDefense, plain.Position);
            Assert.AreEqual(8500, engine.Teams[1].LifePoints, "The Flip Effect is activated at once.");
            Assert.AreEqual(Zone.SpellTrapZone, swords.Zone, "It stays on the field.");
            Assert.AreEqual(3, swords.TurnsLeft);
        }

        [Test]
        public void Swords_TheOpponentCanNotAttackForThreeOfItsTurns_ThenTheCardGoesToTheGraveyard()
        {
            var swords = Make("Thorn Totem", CardKind.Spell, ThornTotem);
            var mine = Monster("Mine", 1000);
            var attacker = Monster("Attacker", 2000);
            var engine = OneVsOne(new[] { swords, mine }, new[] { attacker });
            ToMonsterZone(engine, mine);
            ToMonsterZone(engine, attacker);
            ToHand(engine, swords);
            engine.Activate(swords);

            for (int opponentTurn = 1; opponentTurn <= 3; opponentTurn++)
            {
                EndTurn(engine);   // the opponent's turn
                Assert.AreEqual(Zone.SpellTrapZone, swords.Zone, "Still there during the opponent's turn " + opponentTurn);
                GoTo(engine, Phase.Battle);
                StringAssert.Contains("stops your monsters", engine.CheckAttack(attacker, mine));
                EndTurn(engine);   // its End Phase counts one of the three turns
            }
            Assert.AreEqual(Zone.Graveyard, swords.Zone, "After the opponent's third turn it goes to the Graveyard.");
            var move = engine.Log.OfType<CardMovedMessage>().Last(m => m.Card == swords);
            Assert.AreEqual(MoveCause.Destroyed, move.Cause, "It is destroyed, not just 'resolved' (Docs/rules.md, Destroy).");
        }
    }
}

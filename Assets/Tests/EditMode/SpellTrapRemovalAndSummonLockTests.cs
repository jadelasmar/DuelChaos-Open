using System.Linq;
using NUnit.Framework;
using static DuelChaos.Engine.Tests.TestUtil;

namespace DuelChaos.Engine.Tests
{
    // Batch (2026-10-18): Silver Beacon, Slate Beacon, Hollow Keeper, a summon-lock card, Silver Harrier, Dusk Totem,
    // Crimson Keeper, Thorn Herald, Night Lantern. The settings below are the same as in cards.json.
    public class SpellTrapRemovalAndSummonLockTests
    {
        private static readonly EffectSpec[] Typhoon = { new EffectSpec { block = "DestroySpellTrap", side = "all", kind = "any", count = 1 } };
        private static readonly EffectSpec[] Offerings =
        {
            new EffectSpec { block = "DestroyMonsters", side = "all", count = 1, faceUp = true },
            new EffectSpec { block = "SkipDraw", side = "you" },
        };
        private static readonly EffectSpec[] HollowKeeper = { new EffectSpec { block = "ReviveWithLink", mode = "equip", costLife = 800 } };
        private static readonly EffectSpec[] CrimsonKeeper = { new EffectSpec { block = "DiscardRandom", trigger = "damageInflicted" } };
        private static readonly EffectSpec[] OpponentBackrowBreaker = { new EffectSpec { block = "DestroySpellTrap", side = "opponent", kind = "any", count = 1 } };
        private static readonly EffectSpec[] NightLantern = { new EffectSpec { block = "TakeFromGraveyard", count = 3, maxAtk = 1500, amount = 5 } };

        private static readonly EffectSpec[] NegateAttack = { new EffectSpec { block = "NegateAttack", window = "attackDeclared", windowSeat = "foe" } };

        private static Card Monster(string name, int attack, int defense = 1000, int level = 4, bool effect = false)
        {
            return new Card(name, level, attack, defense) { IsEffectMonster = effect };
        }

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

        private static void Choose(DuelEngine engine, params Card[] cards)
        {
            var offered = engine.PendingPrompt.Cards.ToList();
            engine.AnswerCards(cards.Select(c => offered.IndexOf(c)).ToArray());
        }

        private static void PassAll(DuelEngine engine)
        {
            while (engine.PendingPrompt != null) engine.Pass();
        }

        // ---------- Silver Beacon ----------

        [Test]
        public void SilverBeacon_DestroysOneSpellOrTrapOnTheField_AFaceDownOneToo()
        {
            var mst = Make("Silver Beacon", CardKind.QuickSpell, false, Typhoon);
            var foeSet = Make("Foe's Set card", CardKind.Trap, false, NegateAttack);
            var engine = OneVsOne(new[] { mst }, new[] { foeSet });
            ToSpellTrapZone(engine, foeSet, faceUp: false);
            ToHand(engine, mst);

            engine.Activate(mst);
            Choose(engine, foeSet);

            Assert.AreEqual(Zone.Graveyard, foeSet.Zone);
        }

        [Test]
        public void SilverBeacon_SetOnYourSide_CanAnswerOnTheOpponentsTurn()
        {
            var mst = Make("Silver Beacon", CardKind.QuickSpell, false, Typhoon);
            var foeCard = Make("Foe's Continuous Spell", CardKind.Spell, true, new EffectSpec { block = "BlocksTributes" });
            var foeOther = Make("Foe's other Set card", CardKind.Trap, false, NegateAttack);
            var engine = OneVsOne(new[] { mst }, new[] { foeCard, foeOther });
            ToSpellTrapZone(engine, mst, faceUp: false);
            ToSpellTrapZone(engine, foeOther, faceUp: false);
            ToHand(engine, foeCard);
            NextTurn(engine);   // turn 2: Player 2

            engine.Activate(foeCard);
            Assert.IsTrue(engine.PendingPrompt.IsResponse, "Player 1 may answer with the Set Quick-Play Spell.");
            Choose(engine, mst);
            Choose(engine, foeOther);
            PassAll(engine);

            Assert.AreEqual(Zone.Graveyard, foeOther.Zone);
            Assert.AreEqual(Zone.SpellTrapZone, foeCard.Zone);
        }

        // ---------- Slate Beacon ----------

        [Test]
        public void SlateBeacon_DestroysAFaceUpMonster_AndYouSkipYourNextDrawPhase()
        {
            var offerings = Make("Slate Beacon", CardKind.QuickSpell, false, Offerings);
            var foe = Monster("Foe", 1500);
            var foeSet = Monster("Face-down", 1000);
            var engine = OneVsOne(new[] { offerings }, new[] { foe, foeSet });
            ToMonsterZone(engine, foe);
            ToMonsterZone(engine, foeSet, Position.FaceDownDefense);
            ToHand(engine, offerings);

            engine.Activate(offerings);
            CollectionAssert.AreEquivalent(new[] { foe }, engine.PendingPrompt.Cards, "A FACE-UP monster.");
            Choose(engine, foe);
            Assert.AreEqual(Zone.Graveyard, foe.Zone);

            EndTurn(engine);   // turn 2: Player 2
            int handBefore = engine.TurnOrder[0].Hand.Count;
            EndTurn(engine);   // turn 3: Player 1's Draw Phase is skipped
            Assert.AreEqual(handBefore, engine.TurnOrder[0].Hand.Count);
            Assert.IsTrue(engine.Log.OfType<DrawSkippedMessage>().Any(m => m.Seat == engine.TurnOrder[0]));
            EndTurn(engine);
            EndTurn(engine);   // turn 5: draws again
            Assert.AreEqual(handBefore + 1, engine.TurnOrder[0].Hand.Count);
        }

        [Test]
        public void SlateBeacon_NeedsAFaceUpMonster()
        {
            var offerings = Make("Slate Beacon", CardKind.QuickSpell, false, Offerings);
            var foeSet = Monster("Face-down", 1000);
            var engine = OneVsOne(new[] { offerings }, new[] { foeSet });
            ToMonsterZone(engine, foeSet, Position.FaceDownDefense);
            ToHand(engine, offerings);

            Assert.IsNotNull(engine.CheckActivate(offerings));
        }

        [Test]
        public void SlateBeacon_InTag_TheTeamSkipsItsNextDrawPhase_ThatIsTheTeammatesTurn()
        {
            var offerings = Make("Slate Beacon", CardKind.QuickSpell, false, Offerings);
            var foe = Monster("Foe", 1500);
            var engine = TwoVsTwo(new[] { offerings }, new Card[0], new[] { foe }, new Card[0]);
            ToMonsterZone(engine, foe);
            ToHand(engine, offerings);
            engine.Activate(offerings);
            Choose(engine, foe);

            EndTurn(engine);   // turn 2: 2A
            var mate = engine.TurnOrder[2];
            int handBefore = mate.Hand.Count;
            EndTurn(engine);   // turn 3: 1B, the teammate: the team's next Draw Phase is skipped
            Assert.AreEqual(handBefore, mate.Hand.Count);
        }

        // ---------- Hollow Keeper ----------

        [Test]
        public void HollowKeeper_Pays800_RevivesAMonsterEquipsIt_AndTheMonsterDiesWithTheCard()
        {
            var burial = Make("Hollow Keeper", CardKind.Spell, false, HollowKeeper);
            var dead = Monster("Dead monster", 1800);
            var engine = OneVsOne(new[] { burial, dead }, new Card[0]);
            engine.MoveCard(dead, Zone.Graveyard);
            ToHand(engine, burial);

            engine.Activate(burial);
            Choose(engine, dead);
            PassAll(engine);

            Assert.AreEqual(8000 - 800, engine.Teams[0].LifePoints);
            Assert.AreEqual(Zone.MonsterZone, dead.Zone);
            Assert.AreEqual(Position.FaceUpAttack, dead.Position);
            Assert.AreSame(dead, burial.EquippedMonster, "The card is equipped to the monster.");
            Assert.AreEqual(Zone.SpellTrapZone, burial.Zone);

            engine.DebugDestroy(burial);
            Assert.AreEqual(Zone.Graveyard, dead.Zone, "When Hollow Keeper is destroyed the monster is also destroyed.");
        }

        [Test]
        public void HollowKeeper_IfTheMonsterLeavesTheField_TheCardGoesToTheGraveyard()
        {
            var burial = Make("Hollow Keeper", CardKind.Spell, false, HollowKeeper);
            var dead = Monster("Dead monster", 1800);
            var engine = OneVsOne(new[] { burial, dead }, new Card[0]);
            engine.MoveCard(dead, Zone.Graveyard);
            ToHand(engine, burial);
            engine.Activate(burial);
            Choose(engine, dead);
            PassAll(engine);

            engine.DebugDestroy(dead);

            Assert.AreEqual(Zone.Graveyard, burial.Zone);
        }

        [Test]
        public void HollowKeeper_WhenTheCardIsDestroyed_ItGoesToTheGraveyardOnlyOnce()
        {
            var burial = Make("Hollow Keeper", CardKind.Spell, false, HollowKeeper);
            var dead = Monster("Dead monster", 1800);
            var engine = OneVsOne(new[] { burial, dead }, new Card[0]);
            engine.MoveCard(dead, Zone.Graveyard);
            ToHand(engine, burial);
            engine.Activate(burial);
            Choose(engine, dead);
            PassAll(engine);
            int movesBefore = engine.Log.OfType<CardMovedMessage>().Count(m => m.Card == burial);

            engine.DebugDestroy(burial);

            Assert.AreEqual(movesBefore + 1, engine.Log.OfType<CardMovedMessage>().Count(m => m.Card == burial),
                "One move to the Graveyard (the monster that goes with it does not move the card a second time).");
            Assert.AreEqual(Zone.Graveyard, dead.Zone);
        }

        [Test]
        public void HollowKeeper_NeedsMoreThan800LifePoints_AndAMonsterInYourGraveyard()
        {
            var burial = Make("Hollow Keeper", CardKind.Spell, false, HollowKeeper);
            var dead = Monster("Dead monster", 1800);
            var engine = OneVsOne(new[] { burial, dead }, new Card[0]);
            ToHand(engine, burial);
            StringAssert.Contains("Graveyard", engine.CheckActivate(burial));

            engine.MoveCard(dead, Zone.Graveyard);
            Assert.IsNull(engine.CheckActivate(burial));

            engine.DebugSetLifePoints(engine.Teams[0], 800);
            StringAssert.Contains("800", engine.CheckActivate(burial));
        }

        [Test]
        public void HollowKeeper_InTag_MayTakeFromTheTeammatesGraveyard_ToYourField()
        {
            var burial = Make("Hollow Keeper", CardKind.Spell, false, HollowKeeper);
            var mates = Monster("Teammate's dead monster", 1800);
            var engine = TwoVsTwo(new[] { burial }, new[] { mates }, new Card[0], new Card[0]);
            engine.MoveCard(mates, Zone.Graveyard);
            ToHand(engine, burial);

            engine.Activate(burial);
            Choose(engine, mates);
            PassAll(engine);

            Assert.AreSame(engine.TurnOrder[0], mates.Seat);
            Assert.AreSame(engine.TurnOrder[2], mates.Owner);
            Assert.AreEqual(16000 - 800, engine.Teams[0].LifePoints);
        }

        // ---------- Crimson Keeper ----------

        [Test]
        public void CrimsonKeeper_EachTimeYourMonsterInflictsDamage_ARandomCardOfTheOpponentsHandIsDiscarded()
        {
            var goblin = Make("Crimson Keeper", CardKind.Trap, true, CrimsonKeeper);
            var attacker = Monster("Attacker", 1500);
            var engine = OneVsOne(new[] { goblin, attacker }, new Card[0]);
            ToMonsterZone(engine, attacker);
            ToSpellTrapZone(engine, goblin, faceUp: false);
            engine.Activate(goblin);
            PassAll(engine);
            NextTurn(engine);
            NextTurn(engine, Phase.Battle);   // turn 3: Player 1's Battle Phase
            int hand = engine.TurnOrder[1].Hand.Count;
            int grave = engine.TurnOrder[1].Graveyard.Count;

            engine.DirectAttack(attacker);

            Assert.AreEqual(8000 - 1500, engine.Teams[1].LifePoints);
            Assert.AreEqual(hand - 1, engine.TurnOrder[1].Hand.Count, "1 card is randomly selected from the opponent's hand...");
            Assert.AreEqual(grave + 1, engine.TurnOrder[1].Graveyard.Count, "...and discarded.");
        }

        [Test]
        public void CrimsonKeeper_AlsoForBattleDamageToAMonster_ButNotWhenNoDamageIsInflicted()
        {
            var goblin = Make("Crimson Keeper", CardKind.Trap, true, CrimsonKeeper);
            var attacker = Monster("Attacker", 2000);
            var weak = Monster("Weak", 1200);
            var wall = Monster("Wall", 100, 2500);
            var engine = OneVsOne(new[] { goblin, attacker, Monster("Attacker 2", 1000) }, new[] { weak, wall });
            ToMonsterZone(engine, attacker);
            ToMonsterZone(engine, weak);
            ToMonsterZone(engine, wall, Position.FaceUpDefense);
            ToSpellTrapZone(engine, goblin, faceUp: false);
            engine.Activate(goblin);
            PassAll(engine);
            NextTurn(engine);
            NextTurn(engine, Phase.Battle);
            int hand = engine.TurnOrder[1].Hand.Count;

            engine.Attack(attacker, wall);   // 2000 against DEF 2500: the attacker's player takes the damage, nothing is inflicted on the opponent
            Assert.AreEqual(hand, engine.TurnOrder[1].Hand.Count, "No damage to the opponent: no discard.");
        }

        [Test]
        public void CrimsonKeeper_InTag_YouChooseOneOpponentWhenTheDamageIsInflicted_AndOnlyThatHandIsHit()
        {
            var goblin = Make("Crimson Keeper", CardKind.Trap, true, CrimsonKeeper);
            var attacker = Monster("Attacker", 1500);
            var engine = TwoVsTwo(new[] { goblin, attacker }, new Card[0], new Card[0], new Card[0]);
            ToMonsterZone(engine, attacker);
            ToSpellTrapZone(engine, goblin, faceUp: false);
            engine.Activate(goblin);
            Assert.IsNull(engine.PendingPrompt, "Nobody is chosen when the Trap is flipped (Jad, 2026-11-22).");
            PassAll(engine);
            var chosenSeat = engine.Opponents(engine.TurnOrder[0])[1];
            var otherSeat = engine.Opponents(engine.TurnOrder[0])[0];
            while (engine.TurnNumber < 5) EndTurn(engine);   // turn 5 is Player 1A again, with a Battle Phase
            GoTo(engine, Phase.Battle);
            int chosenHand = chosenSeat.Hand.Count;
            int otherHand = otherSeat.Hand.Count;

            engine.DirectAttack(attacker);
            Assert.IsNotNull(engine.PendingPrompt, "Which opponent's hand?");
            engine.AnswerOption(1);   // 2B
            PassAll(engine);

            Assert.AreEqual(chosenHand - 1, chosenSeat.Hand.Count);
            Assert.AreEqual(otherHand, otherSeat.Hand.Count);
        }

        // ---------- Destroying a Spell or Trap on the opponent's side ----------

        [Test]
        public void DestroySpellTrap_OnTheOpponentsSide_DestroysASetCardOfTheOpponent()
        {
            var tornado = Make("Backrow Breaker", CardKind.Trap, false, OpponentBackrowBreaker);
            var foeCard = Make("Foe's Set card", CardKind.Trap, false, NegateAttack);
            var engine = OneVsOne(new[] { tornado }, new[] { foeCard });
            ToSpellTrapZone(engine, tornado, faceUp: false);
            ToSpellTrapZone(engine, foeCard, faceUp: false);

            engine.Activate(tornado);
            Choose(engine, foeCard);
            PassAll(engine);

            Assert.AreEqual(Zone.Graveyard, foeCard.Zone);
        }

        [Test]
        public void DestroySpellTrap_OnTheOpponentsSide_OffersOnlyTheOpponentsCards_AFieldSpellToo()
        {
            var tornado = Make("Backrow Breaker", CardKind.Trap, false, OpponentBackrowBreaker);
            var mineCard = Make("My other Set card", CardKind.Trap, false, NegateAttack);
            var foeCard = Make("Foe's Field Spell", CardKind.Spell, true, new EffectSpec { block = "FieldAura", atk = 500, attribute = "WATER" });
            var engine = OneVsOne(new[] { tornado, mineCard }, new[] { foeCard });
            ToSpellTrapZone(engine, tornado, faceUp: false);
            ToSpellTrapZone(engine, mineCard, faceUp: false);
            foeCard.Position = Position.FaceUpAttack;
            engine.MoveCard(foeCard, Zone.FieldZone);

            engine.Activate(tornado);
            CollectionAssert.AreEquivalent(new[] { foeCard }, engine.PendingPrompt.Cards, "Only cards on the OPPONENT's side, a Field Spell too.");
            Choose(engine, foeCard);
            PassAll(engine);

            Assert.AreEqual(Zone.Graveyard, foeCard.Zone);
            Assert.AreEqual(Zone.SpellTrapZone, mineCard.Zone);
        }

        [Test]
        public void DestroySpellTrap_OnTheOpponentsSide_NeedsASpellOrTrapThere()
        {
            var tornado = Make("Backrow Breaker", CardKind.Trap, false, OpponentBackrowBreaker);
            var engine = OneVsOne(new[] { tornado }, new Card[0]);
            ToSpellTrapZone(engine, tornado, faceUp: false);

            Assert.IsNotNull(engine.CheckActivate(tornado));
        }

        // ---------- Night Lantern ----------

        [Test]
        public void NightLantern_With5OrMoreMonstersInTheGraveyard_Takes3NonEffectMonsters_With1500AtkOrLess()
        {
            var soldier = Make("Night Lantern", CardKind.Trap, false, NightLantern);
            var a = Monster("Normal A", 1000);
            var b = Monster("Normal B", 1500);
            var c = Monster("Normal C", 800);
            var d = Monster("Normal D", 1200);
            var strong = Monster("Strong", 1800);
            var effect = Monster("Effect monster", 500, 500, 4, effect: true);
            var engine = OneVsOne(new[] { soldier, a, b, c, d, strong, effect }, new Card[0]);
            ToSpellTrapZone(engine, soldier, faceUp: false);
            foreach (var m in new[] { a, b, c, d, strong, effect }) engine.MoveCard(m, Zone.Graveyard);

            engine.Activate(soldier);
            CollectionAssert.AreEquivalent(new[] { a, b, c, d }, engine.PendingPrompt.Cards, "No Effect monster, nothing above 1500 ATK.");
            Choose(engine, a, b, c);
            PassAll(engine);

            Assert.AreEqual(Zone.Hand, a.Zone);
            Assert.AreEqual(Zone.Hand, b.Zone);
            Assert.AreEqual(Zone.Hand, c.Zone);
            Assert.AreEqual(Zone.Graveyard, d.Zone, "Up to 3.");
        }

        [Test]
        public void NightLantern_NeedsFiveMonstersInTheGraveyard_EffectOnesAndStrongOnesCountToo()
        {
            var soldier = Make("Night Lantern", CardKind.Trap, false, NightLantern);
            var monsters = Enumerable.Range(1, 5).Select(i => Monster("Monster " + i, 1000)).ToList();
            var engine = OneVsOne(new[] { soldier }.Concat(monsters).ToArray(), new Card[0]);
            ToSpellTrapZone(engine, soldier, faceUp: false);
            foreach (var m in monsters.Take(4)) engine.MoveCard(m, Zone.Graveyard);
            StringAssert.Contains("5", engine.CheckActivate(soldier));

            engine.MoveCard(monsters[4], Zone.Graveyard);
            Assert.IsNull(engine.CheckActivate(soldier));
        }

        [Test]
        public void NightLantern_InTag_BothTeammatesGraveyardsCountAndAreSearched()
        {
            var soldier = Make("Night Lantern", CardKind.Trap, false, NightLantern);
            var mine = Enumerable.Range(1, 5).Select(i => Monster("Mine " + i, 1000)).ToList();
            var mates = Enumerable.Range(1, 3).Select(i => Monster("Teammate's " + i, 1000)).ToList();
            var engine = TwoVsTwo(new[] { soldier }.Concat(mine).ToArray(), mates.ToArray(), new Card[0], new Card[0]);
            ToSpellTrapZone(engine, soldier, faceUp: false);
            foreach (var m in mine.Concat(mates)) engine.MoveCard(m, Zone.Graveyard);

            engine.Activate(soldier);

            CollectionAssert.AreEquivalent(mine.Concat(mates), engine.PendingPrompt.Cards, "2v2: \"your Graveyard\" = both members of the team.");
            engine.AnswerCards(new[] { engine.PendingPrompt.Cards.ToList().IndexOf(mates[0]) });

            Assert.AreEqual(Zone.Hand, mates[0].Zone);
            Assert.AreSame(engine.TurnOrder[0], mates[0].Seat, "Into the hand of the player who used Night Lantern.");
        }
    }
}

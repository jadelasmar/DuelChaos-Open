using System.Linq;
using NUnit.Framework;
using static DuelChaos.Engine.Tests.TestUtil;

namespace DuelChaos.Engine.Tests
{
    // Group G1, part 2: destroy, return, discard, search, Special Summon and "show" effects.
    // The settings come from Step0Cards (checked against cards.json by Step0CardDataTests).
    public class Step0BoardCardsTests
    {
        private static Card Plain(string name, int attack = 1000, string type = "Warrior", int level = 4) => new Card(name, level, attack, 1000) { MonsterType = type };
        private static Card Dummy(string name, CardKind kind = CardKind.Spell) => new Card(name, EffectRegistry.Create(new[] { new EffectSpec { block = "DrawCards", side = "you", amount = 1 } }), kind);
        private static Card FieldSpell(string name)
        {
            var card = Dummy(name);
            Assert.IsTrue(EffectRegistry.ApplyTraits(card, new[] { new EffectSpec { block = "FieldAura", atk = 100 } }));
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

        // Nobody answers a response window (a Set Trap of the opponent could).
        private static void PassResponses(DuelEngine engine)
        {
            while (engine.PendingPrompt != null && engine.PendingPrompt.IsResponse) engine.Pass();
        }

        // Empties the hand (the opening hand is random), so a test knows exactly what the seat holds.
        private static void ClearHand(DuelEngine engine, Seat seat)
        {
            foreach (var card in seat.Hand.ToList()) engine.MoveCard(card, Zone.Deck);
        }

        private static Seat Foe(DuelEngine engine) => engine.Teams[1].Seats[0];

        // ---------- Iron Wisp ----------

        [Test]
        public void IronWisp_DestroysOneOpposingMonster_WhileYouHaveAFaceUpAshenHerald()
        {
            var knives = Step0Cards.Make("TC065");
            var magician = Plain("Ashen Herald", 2500, "Spellcaster", 7);
            var foeA = Plain("Foe A");
            var foeB = Plain("Foe B");
            var engine = OneVsOne(new[] { knives, magician }, new[] { foeA, foeB });
            ToMonsterZone(engine, magician);
            engine.DebugPlace(foeA, Foe(engine), Zone.MonsterZone);
            engine.DebugPlace(foeB, Foe(engine), Zone.MonsterZone, Position.FaceDownDefense);
            ToHand(engine, knives);

            Assert.IsNull(engine.CheckActivate(knives));
            engine.Activate(knives);
            Choose(engine, foeB);   // any opposing monster, a face-down one too
            PassAll(engine);

            Assert.AreEqual(Zone.Graveyard, foeB.Zone);
            Assert.AreEqual(Zone.MonsterZone, foeA.Zone, "only ONE monster is destroyed");
            Assert.AreEqual(Zone.MonsterZone, magician.Zone);
        }

        [Test]
        public void IronWisp_IsRefused_WithoutAFaceUpAshenHerald()
        {
            var knives = Step0Cards.Make("TC065");
            var magician = Plain("Ashen Herald", 2500, "Spellcaster", 7);
            var foe = Plain("Foe");
            var engine = OneVsOne(new[] { knives, magician }, new[] { foe });
            engine.DebugPlace(foe, Foe(engine), Zone.MonsterZone);
            ToHand(engine, knives);
            Assert.IsNotNull(engine.CheckActivate(knives), "no Ashen Herald at all");

            ToMonsterZone(engine, magician, Position.FaceDownDefense);
            Assert.IsNotNull(engine.CheckActivate(knives), "a face-down one does not count");

            engine.DebugRemove(magician);
            engine.DebugPlace(Plain("Ashen Herald", 2500, "Spellcaster", 7), Foe(engine), Zone.MonsterZone);
            Assert.IsNotNull(engine.CheckActivate(knives), "the opponent's Ashen Herald is not yours");
        }

        [Test]
        public void IronWisp_IsRefused_WhenTheOpponentHasNoMonster()
        {
            var knives = Step0Cards.Make("TC065");
            var magician = Plain("Ashen Herald", 2500, "Spellcaster", 7);
            var engine = OneVsOne(new[] { knives, magician }, new Card[0]);
            ToMonsterZone(engine, magician);
            ToHand(engine, knives);

            StringAssert.Contains("no monster", engine.CheckActivate(knives));
        }

        [Test]
        public void IronWisp_In2v2_AcceptsTheTeammatesAshenHerald_AndHitsEitherOpponent()
        {
            var knives = Step0Cards.Make("TC065");
            var magician = Plain("Ashen Herald", 2500, "Spellcaster", 7);
            var foeOnB = Plain("Foe on the second opposing seat");
            var engine = TwoVsTwo(new[] { knives }, new Card[0], new Card[0], new Card[0]);
            engine.DebugPlace(magician, engine.Teams[0].Seats[1], Zone.MonsterZone);
            engine.DebugPlace(foeOnB, engine.Teams[1].Seats[1], Zone.MonsterZone);
            ToHand(engine, knives);

            Assert.IsNull(engine.CheckActivate(knives));
            engine.Activate(knives);
            Choose(engine, foeOnB);
            PassAll(engine);

            Assert.AreEqual(Zone.Graveyard, foeOnB.Zone);
        }

        // ---------- Willow Wisp ----------

        [Test]
        public void WillowWisp_Destroys2OfYourMonstersAnd1OfTheOpponents()
        {
            var trap = Step0Cards.Make("TC093");
            var mineA = Plain("Mine A");
            var mineB = Plain("Mine B");
            var mineC = Plain("Mine C");
            var foeA = Plain("Foe A");
            var foeB = Plain("Foe B");
            var engine = OneVsOne(new[] { trap, mineA, mineB, mineC }, new[] { foeA, foeB });
            foreach (var m in new[] { mineA, mineB, mineC }) ToMonsterZone(engine, m);
            engine.DebugPlace(foeA, Foe(engine), Zone.MonsterZone);
            engine.DebugPlace(foeB, Foe(engine), Zone.MonsterZone);
            ToSpellTrapZone(engine, trap, faceUp: false);

            engine.Activate(trap);
            Choose(engine, mineA, mineC);
            Choose(engine, foeB);
            PassAll(engine);

            Assert.AreEqual(Zone.Graveyard, mineA.Zone);
            Assert.AreEqual(Zone.Graveyard, mineC.Zone);
            Assert.AreEqual(Zone.MonsterZone, mineB.Zone, "only 2 of yours");
            Assert.AreEqual(Zone.Graveyard, foeB.Zone);
            Assert.AreEqual(Zone.MonsterZone, foeA.Zone, "only 1 of theirs");
        }

        [Test]
        public void WillowWisp_IsRefused_WithFewerThanTwoOfYourMonstersOrNoneOfTheirs()
        {
            var trap = Step0Cards.Make("TC093");
            var mineA = Plain("Mine A");
            var mineB = Plain("Mine B");
            var foe = Plain("Foe");
            var engine = OneVsOne(new[] { trap, mineA, mineB }, new[] { foe });
            ToSpellTrapZone(engine, trap, faceUp: false);
            engine.DebugPlace(foe, Foe(engine), Zone.MonsterZone);
            ToMonsterZone(engine, mineA);
            Assert.IsNotNull(engine.CheckActivate(trap), "one monster of yours");

            ToMonsterZone(engine, mineB);
            Assert.IsNull(engine.CheckActivate(trap));

            engine.DebugRemove(foe);
            Assert.IsNotNull(engine.CheckActivate(trap), "none of theirs");
        }

        // ---------- Amber Crane ----------

        [Test]
        public void AmberCrane_DestroysEveryFaceUpFiend_OnBothSides_AndNothingElse()
        {
            var exile = Step0Cards.Make("TC100");
            var mineFiend = Plain("Mine Fiend", type: "Fiend");
            var mineHiddenFiend = Plain("Mine face-down Fiend", type: "Fiend");
            var mineWarrior = Plain("Mine Warrior");
            var foeFiend = Plain("Foe Fiend", type: "Fiend");
            var engine = OneVsOne(new[] { exile, mineFiend, mineHiddenFiend, mineWarrior }, new[] { foeFiend });
            ToMonsterZone(engine, mineFiend);
            ToMonsterZone(engine, mineHiddenFiend, Position.FaceDownDefense);
            ToMonsterZone(engine, mineWarrior);
            engine.DebugPlace(foeFiend, Foe(engine), Zone.MonsterZone);
            ToHand(engine, exile);

            engine.Activate(exile);
            PassAll(engine);

            Assert.AreEqual(Zone.Graveyard, mineFiend.Zone);
            Assert.AreEqual(Zone.Graveyard, foeFiend.Zone);
            Assert.AreEqual(Zone.MonsterZone, mineHiddenFiend.Zone, "face-down: not 'face-up'");
            Assert.AreEqual(Zone.MonsterZone, mineWarrior.Zone, "not a Fiend");
        }

        // ---------- Opal Golem ----------

        [Test]
        public void FeatherDuster_DestroysEveryOpposingSpellAndTrap_FaceDownAndFieldSpellToo_AndNoneOfYours()
        {
            var duster = Step0Cards.Make("TC087");
            var mine = Dummy("My Trap", CardKind.Trap);
            var foeSpell = Dummy("Foe Spell");
            var foeSet = Dummy("Foe Set Trap", CardKind.Trap);
            var foeField = FieldSpell("Foe Field");
            var engine = OneVsOne(new[] { duster, mine }, new Card[0]);
            ToSpellTrapZone(engine, mine, faceUp: true);
            engine.DebugPlace(foeSpell, Foe(engine), Zone.SpellTrapZone);
            engine.DebugPlace(foeSet, Foe(engine), Zone.SpellTrapZone, Position.FaceDownDefense);
            engine.DebugPlace(foeField, Foe(engine), Zone.FieldZone);
            ToHand(engine, duster);

            engine.Activate(duster);
            PassAll(engine);

            Assert.AreEqual(Zone.Graveyard, foeSpell.Zone);
            Assert.AreEqual(Zone.Graveyard, foeSet.Zone);
            Assert.AreEqual(Zone.Graveyard, foeField.Zone);
            Assert.AreEqual(Zone.SpellTrapZone, mine.Zone, "your own are not touched");
        }

        [Test]
        public void FeatherDuster_In2v2_ReachesBothOpponents()
        {
            var duster = Step0Cards.Make("TC087");
            var onA = Dummy("On opponent A");
            var onB = Dummy("On opponent B");
            var engine = TwoVsTwo(new[] { duster }, new Card[0], new Card[0], new Card[0]);
            engine.DebugPlace(onA, engine.Teams[1].Seats[0], Zone.SpellTrapZone);
            engine.DebugPlace(onB, engine.Teams[1].Seats[1], Zone.SpellTrapZone);
            ToHand(engine, duster);

            engine.Activate(duster);
            PassAll(engine);

            Assert.AreEqual(Zone.Graveyard, onA.Zone);
            Assert.AreEqual(Zone.Graveyard, onB.Zone);
        }

        // ---------- Thorn Keeper ----------

        [Test]
        public void ThornKeeper_DestroysOneFaceUpTrap_OfEitherSide_NotASpellNorAFaceDownTrap()
        {
            var remove = Step0Cards.Make("TC097");
            var faceUpTrap = Dummy("Face-up Trap", CardKind.Trap);
            var setTrap = Dummy("Set Trap", CardKind.Trap);
            var spell = Dummy("Face-up Spell");
            var engine = OneVsOne(new[] { remove }, new Card[0]);
            engine.DebugPlace(faceUpTrap, Foe(engine), Zone.SpellTrapZone);
            engine.DebugPlace(setTrap, Foe(engine), Zone.SpellTrapZone, Position.FaceDownDefense);
            engine.DebugPlace(spell, Foe(engine), Zone.SpellTrapZone);
            ToHand(engine, remove);

            engine.Activate(remove);
            PassResponses(engine);
            Assert.AreEqual(1, engine.PendingPrompt.Cards.Count, "only the face-up Trap is offered");
            Choose(engine, faceUpTrap);
            PassAll(engine);

            Assert.AreEqual(Zone.Graveyard, faceUpTrap.Zone);
            Assert.AreEqual(Zone.SpellTrapZone, setTrap.Zone);
            Assert.AreEqual(Zone.SpellTrapZone, spell.Zone);
        }

        [Test]
        public void ThornKeeper_CanDestroyYourOwnFaceUpTrap_AndIsRefusedWithoutAnyFaceUpTrap()
        {
            var remove = Step0Cards.Make("TC097");
            var mine = Dummy("My face-up Trap", CardKind.Trap);
            var setTrap = Dummy("Set Trap", CardKind.Trap);
            var engine = OneVsOne(new[] { remove, mine }, new Card[0]);
            engine.DebugPlace(setTrap, Foe(engine), Zone.SpellTrapZone, Position.FaceDownDefense);
            ToHand(engine, remove);
            Assert.IsNotNull(engine.CheckActivate(remove), "a face-down Trap is not a face-up Trap");

            ToSpellTrapZone(engine, mine, faceUp: true);
            Assert.IsNull(engine.CheckActivate(remove), "'on the field' includes your own side");
        }

        // ---------- Unnegatable card ----------

        [Test]
        public void Unnegatable_ReturnsOneOpposingSpellOrTrapToItsOwnersHand()
        {
            var unnegatable = Step0Cards.Make("TC031");
            var foeA = Dummy("Foe A", CardKind.Trap);
            var foeB = Dummy("Foe B");
            var mine = Dummy("Mine");
            var engine = OneVsOne(new[] { unnegatable, mine }, new Card[0]);
            ToSpellTrapZone(engine, mine, faceUp: true);
            engine.DebugPlace(foeA, Foe(engine), Zone.SpellTrapZone, Position.FaceDownDefense);
            engine.DebugPlace(foeB, Foe(engine), Zone.SpellTrapZone);
            ToHand(engine, unnegatable);

            engine.Activate(unnegatable);
            PassResponses(engine);
            Assert.IsFalse(engine.PendingPrompt.Cards.Contains(mine), "your own card is not offered");
            Choose(engine, foeA);
            PassAll(engine);

            Assert.AreEqual(Zone.Hand, foeA.Zone);
            Assert.AreSame(Foe(engine), foeA.Seat, "it goes to its owner's hand");
            Assert.AreEqual(Zone.SpellTrapZone, foeB.Zone, "only ONE card");
            Assert.AreEqual(Zone.SpellTrapZone, mine.Zone);
        }

        [Test]
        public void Unnegatable_IsRefused_WhenTheOpponentHasNoSpellOrTrap()
        {
            var unnegatable = Step0Cards.Make("TC031");
            var engine = OneVsOne(new[] { unnegatable }, new Card[0]);
            ToHand(engine, unnegatable);

            Assert.IsNotNull(engine.CheckActivate(unnegatable));
        }

        [Test]
        public void Unnegatable_CannotBeNegated_ByACounterTrap()
        {
            var unnegatable = Step0Cards.Make("TC031");
            var target = Dummy("Target");
            var counter = new Card("Counter", new NegatePrevious(), CardKind.CounterTrap);
            var engine = OneVsOne(new[] { unnegatable }, new[] { counter });
            engine.DebugPlace(target, Foe(engine), Zone.SpellTrapZone);
            engine.DebugPlace(counter, Foe(engine), Zone.SpellTrapZone, Position.FaceDownDefense);
            ToHand(engine, unnegatable);

            engine.Activate(unnegatable);
            Choose(engine, counter);   // the response window comes before the effect resolves
            PassResponses(engine);
            Choose(engine, target);
            PassAll(engine);

            Assert.AreEqual(Zone.Hand, target.Zone, "the negation did nothing");
            Assert.AreEqual(Zone.Graveyard, counter.Zone, "the Counter Trap is used up");
        }

        [Test]
        public void Unnegatable_CannotBeNegated_ByAFaceUpSpellNegator()
        {
            var unnegatable = Step0Cards.Make("TC031");
            var target = Dummy("Target");
            var order = Dummy("Spell negator", CardKind.Trap);
            Assert.IsTrue(EffectRegistry.ApplyTraits(order, new[] { new EffectSpec { block = "NegatesSpells" } }));
            var engine = OneVsOne(new[] { unnegatable }, new Card[0]);
            engine.DebugPlace(target, Foe(engine), Zone.SpellTrapZone);
            engine.DebugPlace(order, Foe(engine), Zone.SpellTrapZone);
            ToHand(engine, unnegatable);
            Assert.IsNull(engine.NegatorOf(unnegatable));

            engine.Activate(unnegatable);
            PassResponses(engine);
            Choose(engine, target);
            PassAll(engine);

            Assert.AreEqual(Zone.Hand, target.Zone);
        }

        [Test]
        public void AnotherReturnSpell_IsNegatedByTheSameCounterTrap()
        {
            var plain = new Card("Same spell without the text", EffectRegistry.Create(new[] { new EffectSpec { block = "DestroySpellTrap", side = "opponent", kind = "any", count = 1, mode = "return" } }));
            var target = Dummy("Target");
            var counter = new Card("Counter", new NegatePrevious(), CardKind.CounterTrap);
            var engine = OneVsOne(new[] { plain }, new[] { counter });
            engine.DebugPlace(target, Foe(engine), Zone.SpellTrapZone);
            engine.DebugPlace(counter, Foe(engine), Zone.SpellTrapZone, Position.FaceDownDefense);
            ToHand(engine, plain);

            engine.Activate(plain);
            Choose(engine, counter);
            PassAll(engine);

            Assert.AreEqual(Zone.SpellTrapZone, target.Zone, "the control case: a card without the text can be negated");
        }

        // ---------- Azure Totem ----------

        [Test]
        public void CheerfulCoffin_DiscardsUpTo3MonsterCards_NotSpells_AndMayDiscardFewer()
        {
            var coffin = Step0Cards.Make("TC047");
            var monsters = Enumerable.Range(1, 4).Select(i => Plain("Monster " + i)).ToList();
            var spell = Dummy("A Spell in hand");
            var engine = OneVsOne(new[] { coffin, spell }.Concat(monsters).ToArray(), new Card[0]);
            var seat = engine.Teams[0].Seats[0];
            ClearHand(engine, seat);
            foreach (var card in new[] { coffin, spell }.Concat(monsters)) ToHand(engine, card);

            engine.Activate(coffin);
            var prompt = engine.PendingPrompt;
            Assert.AreEqual(0, prompt.Min, "'up to': none is allowed");
            Assert.AreEqual(3, prompt.Max, "at most 3");
            CollectionAssert.AreEquivalent(monsters, prompt.Cards, "monster cards only");
            Choose(engine, monsters[0], monsters[2]);   // fewer than 3
            PassAll(engine);

            Assert.AreEqual(Zone.Graveyard, monsters[0].Zone);
            Assert.AreEqual(Zone.Graveyard, monsters[2].Zone);
            Assert.AreEqual(Zone.Hand, monsters[1].Zone);
            Assert.AreEqual(Zone.Hand, spell.Zone);
        }

        [Test]
        public void CheerfulCoffin_IsRefused_WithoutAMonsterCardInTheHand()
        {
            var coffin = Step0Cards.Make("TC047");
            var spell = Dummy("A Spell in hand");
            var engine = OneVsOne(new[] { coffin, spell }, new Card[0]);
            ClearHand(engine, engine.Teams[0].Seats[0]);
            ToHand(engine, coffin);
            ToHand(engine, spell);

            StringAssert.Contains("no monster", engine.CheckActivate(coffin));
        }

        // ---------- Ember Crane ----------

        [Test]
        public void EmberCrane_Discards5OtherCards_ThenDestroysEveryCardOnTheField()
        {
            var destiny = Step0Cards.Make("TC056");
            var mine = Plain("Mine");
            var mySet = Dummy("My Set Trap", CardKind.Trap);
            var myField = FieldSpell("My Field");
            var foe = Plain("Foe", type: "Fiend");
            var foeHidden = Plain("Foe face-down");
            var foeTrap = Dummy("Foe Trap", CardKind.Trap);
            var engine = OneVsOne(new[] { destiny, mine, mySet, myField }, new[] { foe, foeHidden, foeTrap });
            var seat = engine.Teams[0].Seats[0];
            ClearHand(engine, seat);
            ToHand(engine, destiny);
            var discards = Enumerable.Range(1, 5).Select(i => new Card("Discard " + i)).ToList();
            foreach (var card in discards) engine.DebugAddToHand(seat, card);
            ToMonsterZone(engine, mine);
            ToSpellTrapZone(engine, mySet, faceUp: false);
            engine.DebugPlace(myField, seat, Zone.FieldZone);
            engine.DebugPlace(foe, Foe(engine), Zone.MonsterZone);
            engine.DebugPlace(foeHidden, Foe(engine), Zone.MonsterZone, Position.FaceDownDefense);
            engine.DebugPlace(foeTrap, Foe(engine), Zone.SpellTrapZone, Position.FaceDownDefense);

            Assert.IsNull(engine.CheckActivate(destiny));
            engine.Activate(destiny);
            Choose(engine, discards.ToArray());
            PassAll(engine);

            foreach (var card in discards) Assert.AreEqual(Zone.Graveyard, card.Zone, "the cost");
            foreach (var card in new[] { mine, mySet, myField, foe, foeHidden, foeTrap })
                Assert.AreEqual(Zone.Graveyard, card.Zone, card.Name + " is destroyed");
            Assert.AreEqual(Zone.Graveyard, destiny.Zone);
        }

        [Test]
        public void EmberCrane_IsRefused_WithFewerThan5OtherCardsInTheHand()
        {
            var destiny = Step0Cards.Make("TC056");
            var engine = OneVsOne(new[] { destiny }, new Card[0]);
            var seat = engine.Teams[0].Seats[0];
            ClearHand(engine, seat);
            ToHand(engine, destiny);
            for (int i = 0; i < 4; i++) engine.DebugAddToHand(seat, new Card("Other " + i));
            StringAssert.Contains("5", engine.CheckActivate(destiny), "4 others + itself is not enough: it cannot pay for itself");

            engine.DebugAddToHand(seat, new Card("Other 5"));
            Assert.IsNull(engine.CheckActivate(destiny));
        }

        // ---------- Iron Herald ----------

        [Test]
        public void IronHerald_Pays1000_DiscardsOneRandomCard_ThenTheOpponentChoosesAnother()
        {
            var duo = Step0Cards.Make("TC057");
            var engine = OneVsOne(new[] { duo }, new Card[0]);
            var foeSeat = Foe(engine);
            ClearHand(engine, foeSeat);
            var hand = Enumerable.Range(1, 4).Select(i => new Card("Foe card " + i)).ToList();
            foreach (var card in hand) engine.DebugAddToHand(foeSeat, card);
            ToHand(engine, duo);

            engine.Activate(duo);
            Assert.AreEqual(7000, engine.Teams[0].LifePoints, "the cost is paid first");
            Assert.AreSame(foeSeat, engine.PendingPrompt.Seat, "the OPPONENT chooses the second discard");
            Assert.AreEqual(3, foeSeat.Hand.Count, "one card was already discarded at random");
            var pick = foeSeat.Hand.Last();
            Choose(engine, pick);
            PassAll(engine);

            Assert.AreEqual(2, foeSeat.Hand.Count);
            Assert.AreEqual(Zone.Graveyard, pick.Zone);
            Assert.AreEqual(2, foeSeat.Graveyard.Count);
        }

        [Test]
        public void IronHerald_WithAOneCardHand_DiscardsThatCardAndAsksNothing()
        {
            var duo = Step0Cards.Make("TC057");
            var engine = OneVsOne(new[] { duo }, new Card[0]);
            var foeSeat = Foe(engine);
            ClearHand(engine, foeSeat);
            engine.DebugAddToHand(foeSeat, new Card("Only card"));
            ToHand(engine, duo);

            engine.Activate(duo);
            PassAll(engine);

            Assert.AreEqual(0, foeSeat.Hand.Count);
            Assert.AreEqual(1, foeSeat.Graveyard.Count);
            Assert.AreEqual(7000, engine.Teams[0].LifePoints);
        }

        [Test]
        public void IronHerald_WithAnEmptyOpposingHand_StillCostsTheLife_AndDoesNothingElse()
        {
            var duo = Step0Cards.Make("TC057");
            var engine = OneVsOne(new[] { duo }, new Card[0]);
            ClearHand(engine, Foe(engine));
            ToHand(engine, duo);

            engine.Activate(duo);
            PassAll(engine);

            Assert.AreEqual(7000, engine.Teams[0].LifePoints);
            Assert.AreEqual(0, Foe(engine).Graveyard.Count);
        }

        [Test]
        public void IronHerald_NeedsMoreThan1000LifePoints()
        {
            var duo = Step0Cards.Make("TC057");
            var engine = OneVsOne(new[] { duo }, new Card[0]);
            ToHand(engine, duo);
            engine.DebugSetLifePoints(engine.Teams[0], 1000);

            StringAssert.Contains("more than 1000", engine.CheckActivate(duo));
            engine.DebugSetLifePoints(engine.Teams[0], 1001);
            Assert.IsNull(engine.CheckActivate(duo));
        }

        [Test]
        public void IronHerald_In2v2_BothDiscardsHitTheOneOpponentTheActivatorPicks()
        {
            var duo = Step0Cards.Make("TC057");
            var engine = TwoVsTwo(new[] { duo }, new Card[0], new Card[0], new Card[0]);
            var first = engine.Teams[1].Seats[0];
            var second = engine.Teams[1].Seats[1];
            ToHand(engine, duo);
            int firstHand = first.Hand.Count, secondHand = second.Hand.Count;

            engine.Activate(duo);
            engine.AnswerOption(1);   // the second opposing player
            Assert.AreSame(second, engine.PendingPrompt.Seat, "the chosen opponent picks the second discard");
            engine.AnswerCards(0);
            PassAll(engine);

            Assert.AreEqual(firstHand, first.Hand.Count, "the other opponent is untouched");
            Assert.AreEqual(secondHand - 2, second.Hand.Count);
        }

        // ---------- Night Crane ----------

        [Test]
        public void NightCrane_AddsOneNamedCardFromTheDeckToTheHand()
        {
            var sage = Step0Cards.Make("TC107");
            var copyA = new Card("Frost Keeper", EffectRegistry.Create(new[] { new EffectSpec { block = "DrawCards", side = "you", amount = 1 } }));
            var copyB = new Card("Frost Keeper", EffectRegistry.Create(new[] { new EffectSpec { block = "DrawCards", side = "you", amount = 1 } }));
            var other = new Card("Not it");
            var engine = OneVsOne(new[] { sage, copyA, copyB, other }, new Card[0]);
            var seat = engine.Teams[0].Seats[0];
            ClearHand(engine, seat);
            ToHand(engine, sage);
            int copiesInHandBefore = seat.Hand.Count(c => c.Name == "Frost Keeper");

            engine.Activate(sage);
            PassAll(engine);

            Assert.AreEqual(copiesInHandBefore + 1, seat.Hand.Count(c => c.Name == "Frost Keeper"), "exactly one copy");
            Assert.AreEqual(1, seat.Deck.Count(c => c.Name == "Frost Keeper"), "the other copy stays in the Deck");
        }

        [Test]
        public void NightCrane_IsRefused_WhenTheDeckHasNoNamedCard()
        {
            var sage = Step0Cards.Make("TC107");
            var engine = OneVsOne(new[] { sage }, new Card[0]);
            ToHand(engine, sage);

            StringAssert.Contains("Frost Keeper", engine.CheckActivate(sage));
        }

        // ---------- Ashen Sprite ----------

        private static DuelEngine InsectDuel(out Card imitation, out Card tribute, out Card bug, out Card wrongType, out Card wrongLevel)
        {
            imitation = Step0Cards.Make("TC076");
            tribute = Plain("Tribute", level: 3, type: "Warrior");
            bug = Plain("Level 4 Insect", type: "Insect", level: 4);
            wrongType = Plain("Level 4 Warrior", type: "Warrior", level: 4);
            wrongLevel = Plain("Level 5 Insect", type: "Insect", level: 5);
            var engine = OneVsOne(new[] { imitation, tribute, bug, wrongType, wrongLevel }, new Card[0]);
            ToMonsterZone(engine, tribute);
            ToHand(engine, imitation);
            return engine;
        }

        [Test]
        public void AshenSprite_OffersTheMonster_AndSummonsAnInsectOfLevelPlusOne_InTheChosenPosition()
        {
            var engine = InsectDuel(out var imitation, out var tribute, out var bug, out var wrongType, out var wrongLevel);

            engine.Activate(imitation);
            Choose(engine, tribute);
            CollectionAssert.AreEqual(new[] { bug }, engine.PendingPrompt.Cards, "only an Insect of Level 4 (3 + 1)");
            Choose(engine, bug);
            engine.AnswerOption(1);   // face-down Defense Position
            PassAll(engine);

            Assert.AreEqual(Zone.Graveyard, tribute.Zone);
            Assert.AreEqual(Zone.MonsterZone, bug.Zone);
            Assert.AreEqual(Position.FaceDownDefense, bug.Position);
            Assert.AreEqual(Zone.Deck, wrongType.Zone);
            Assert.AreEqual(Zone.Deck, wrongLevel.Zone);
        }

        [Test]
        public void AshenSprite_CanSummonInFaceUpAttackPosition()
        {
            var engine = InsectDuel(out var imitation, out var tribute, out var bug, out _, out _);

            engine.Activate(imitation);
            Choose(engine, tribute);
            Choose(engine, bug);
            engine.AnswerOption(0);
            PassAll(engine);

            Assert.AreEqual(Position.FaceUpAttack, bug.Position);
        }

        [Test]
        public void AshenSprite_IsRefused_WithoutAMonsterToOffer()
        {
            var imitation = Step0Cards.Make("TC076");
            var engine = OneVsOne(new[] { imitation }, new Card[0]);
            ToHand(engine, imitation);

            StringAssert.Contains("Tribute", engine.CheckActivate(imitation));
        }

        // ---------- Ember Harrier ----------

        [Test]
        public void EmberHarrier_Pays1000_ShowsEveryOpposingFaceDownCard_ThenTurnsThemBackWithoutTheirEffects()
        {
            var seal = Step0Cards.Make("TC112");
            var flip = Plain("Foe FLIP monster");
            Assert.IsTrue(EffectRegistry.ApplyTraits(flip, new[] { new EffectSpec { block = "ChangeLife", side = "you", mode = "gain", amount = 500, trigger = "flip" } }));
            var foeTrap = Dummy("Foe Set Trap", CardKind.Trap);
            var foeFaceUp = Plain("Foe face-up");
            var mineHidden = Plain("My face-down monster");
            var engine = OneVsOne(new[] { seal, mineHidden }, new Card[0]);
            engine.DebugPlace(flip, Foe(engine), Zone.MonsterZone, Position.FaceDownDefense);
            engine.DebugPlace(foeTrap, Foe(engine), Zone.SpellTrapZone, Position.FaceDownDefense);
            engine.DebugPlace(foeFaceUp, Foe(engine), Zone.MonsterZone);
            ToMonsterZone(engine, mineHidden, Position.FaceDownDefense);
            ToHand(engine, seal);

            engine.Activate(seal);
            while (engine.PendingPrompt != null && engine.PendingPrompt.IsResponse) engine.Pass();
            Assert.AreEqual(7000, engine.Teams[0].LifePoints, "the cost");
            Assert.IsNotNull(engine.PendingPrompt, "the player looks at the cards and presses OK");
            Assert.IsTrue(flip.IsFaceUp, "shown while the player looks");
            Assert.IsTrue(foeTrap.IsFaceUp);
            Assert.IsFalse(mineHidden.IsFaceUp, "your own face-down cards are not turned");
            engine.AnswerOption(0);
            PassAll(engine);

            Assert.IsFalse(flip.IsFaceUp, "returned to the original position");
            Assert.AreEqual(Position.FaceDownDefense, flip.Position);
            Assert.IsFalse(foeTrap.IsFaceUp);
            Assert.IsTrue(foeFaceUp.IsFaceUp, "a face-up card is left alone");
            Assert.AreEqual(8000, engine.Teams[1].LifePoints, "the FLIP effect was not activated");
        }

        [Test]
        public void EmberHarrier_NeedsMoreThan1000LifePoints()
        {
            var seal = Step0Cards.Make("TC112");
            var engine = OneVsOne(new[] { seal }, new Card[0]);
            ToHand(engine, seal);
            engine.DebugSetLifePoints(engine.Teams[0], 1000);

            StringAssert.Contains("more than 1000", engine.CheckActivate(seal));
        }
    }
}

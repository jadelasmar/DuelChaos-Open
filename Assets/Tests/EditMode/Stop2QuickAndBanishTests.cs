using System.Linq;
using NUnit.Framework;
using static DuelChaos.Engine.Tests.TestUtil;

namespace DuelChaos.Engine.Tests
{
    // Stop 2, part 1: Silver Mantle (a Quick effect of a monster), Silver Sprite (the banish lock),
    // Ashen Sprite's refusal (Jad's ruling 1) and the check of the three Normal Traps in the opponent's turn (Jad's ruling 4: check only).
    public class Stop2QuickAndBanishTests
    {
        private static Card Plain(string name, int attack = 1000, string type = "Warrior", int level = 4) => new Card(name, level, attack, 1000) { MonsterType = type };
        private static Card Spell(string name, CardKind kind = CardKind.Spell) =>
            new Card(name, EffectRegistry.Create(new[] { new EffectSpec { block = "DrawCards", side = "you", amount = 1 } }), kind);

        private static void Choose(DuelEngine engine, params Card[] cards)
        {
            var offered = engine.PendingPrompt.Cards.ToList();
            engine.AnswerCards(cards.Select(c => offered.IndexOf(c)).ToArray());
        }

        private static void PassAll(DuelEngine engine)
        {
            while (engine.PendingPrompt != null) engine.Pass();
        }

        private static Seat Foe(DuelEngine engine) => engine.Teams[1].Seats[0];

        private static void ClearHand(DuelEngine engine, Seat seat)
        {
            foreach (var card in seat.Hand.ToList()) engine.MoveCard(card, Zone.Deck);
        }

        private static bool Offers(DuelEngine engine, Card card) => engine.PendingPrompt != null && engine.PendingPrompt.IsResponse && engine.PendingPrompt.Cards.Contains(card);

        // ---------- Silver Mantle ----------

        // It is the foe's turn (team 2); Silver Mantle stands face-up on the field of team 1; the foe holds a Spell.
        private static DuelEngine FoeTurn(out Card silverMantle, out Card foeSpell)
        {
            silverMantle = Stop2Cards.Make("TC027", 3, 900);
            foeSpell = Spell("Foe Spell");
            var engine = OneVsOne(new[] { silverMantle }, new[] { foeSpell });
            ToMonsterZone(engine, silverMantle);
            NextTurn(engine);
            var seat = Foe(engine);
            ClearHand(engine, seat);
            ToHand(engine, foeSpell);
            return engine;
        }

        [Test]
        public void SilverMantle_AnswersAFoeSpell_OfferingItself_AndNegatesAndDestroysTheSpell()
        {
            var engine = FoeTurn(out var silverMantle, out var foeSpell);

            engine.Activate(foeSpell);
            Assert.IsTrue(Offers(engine, silverMantle), "a face-up Silver Mantle may answer the Spell");
            Choose(engine, silverMantle);
            PassAll(engine);

            Assert.AreEqual(Zone.Graveyard, silverMantle.Zone, "offered as a Tribute: the cost");
            Assert.AreEqual(Zone.Graveyard, foeSpell.Zone, "negated and destroyed");
            Assert.AreEqual(0, Foe(engine).Hand.Count, "the Spell's draw never happened");
        }

        [Test]
        public void SilverMantle_CostStaysPaid_WhenItsOwnEffectIsNegated()
        {
            var engine = FoeTurn(out var silverMantle, out var foeSpell);
            var counter = new Card("Counter", new NegatePrevious(), CardKind.CounterTrap);
            engine.DebugPlace(counter, Foe(engine), Zone.SpellTrapZone, Position.FaceDownDefense);

            engine.Activate(foeSpell);
            Choose(engine, silverMantle);
            Choose(engine, counter);   // the foe negates Silver Mantle's effect
            PassAll(engine);

            Assert.AreEqual(Zone.Graveyard, silverMantle.Zone, "the Tribute is not given back");
            Assert.AreEqual(1, Foe(engine).Hand.Count, "the foe's Spell resolved after all");
        }

        [Test]
        public void SilverMantle_IsNotOffered_ForAFoeTrap()
        {
            var silverMantle = Stop2Cards.Make("TC027", 3, 900);
            var trap = Spell("Foe Trap", CardKind.Trap);
            var engine = OneVsOne(new[] { silverMantle }, new[] { trap });
            ToMonsterZone(engine, silverMantle);
            NextTurn(engine);
            engine.DebugPlace(trap, Foe(engine), Zone.SpellTrapZone, Position.FaceDownDefense);

            engine.Activate(trap);

            Assert.IsFalse(Offers(engine, silverMantle), "only a Spell Card can be negated by it");
        }

        [Test]
        public void SilverMantle_IsNotOffered_WhileFaceDown()
        {
            var engine = FoeTurn(out var silverMantle, out var foeSpell);
            engine.DebugTurnCard(silverMantle, Position.FaceDownDefense);

            engine.Activate(foeSpell);

            Assert.IsFalse(Offers(engine, silverMantle));
        }

        [Test]
        public void SilverMantle_CannotBeUsedInItsOwnersTurn_EvenAgainstAFoeQuickSpell()
        {
            var silverMantle = Stop2Cards.Make("TC027", 3, 900);
            var mine = Spell("My Spell");
            var quick = Spell("Foe Quick-Play", CardKind.QuickSpell);
            var engine = OneVsOne(new[] { silverMantle, mine }, new[] { quick });
            ToMonsterZone(engine, silverMantle);
            ToHand(engine, mine);
            engine.DebugPlace(quick, Foe(engine), Zone.SpellTrapZone, Position.FaceDownDefense);   // a Quick-Play Spell answers from the Set position

            engine.Activate(mine);
            Choose(engine, quick);   // the foe answers my Spell with a Quick-Play Spell

            Assert.IsFalse(Offers(engine, silverMantle), "'only during your opponent's turn'");
            Assert.AreEqual(Zone.MonsterZone, silverMantle.Zone);
        }

        [Test]
        public void SilverMantle_CannotOpenAChain_ItOnlyAnswers()
        {
            var silverMantle = Stop2Cards.Make("TC027", 3, 900);
            var engine = OneVsOne(new[] { silverMantle }, new Card[0]);
            ToMonsterZone(engine, silverMantle);
            NextTurn(engine);   // the foe's turn

            Assert.IsNotNull(engine.CheckActivate(silverMantle));
        }

        [Test]
        public void SilverMantle_IsNotOffered_WhileTributesAreBlocked()
        {
            var engine = FoeTurn(out var silverMantle, out var foeSpell);
            var restrict = Spell("Velvet Mantle", CardKind.Trap);
            Assert.IsTrue(EffectRegistry.ApplyTraits(restrict, new[] { new EffectSpec { block = "BlocksTributes" } }));
            engine.DebugPlace(restrict, Foe(engine), Zone.SpellTrapZone);

            engine.Activate(foeSpell);

            Assert.IsFalse(Offers(engine, silverMantle), "it cannot be offered as a Tribute");
        }

        [Test]
        public void SilverMantle_In2v2_OnlyAnswersTheSpellOfAnOpponent_NotOfItsOwnTeam()
        {
            var silverMantle = Stop2Cards.Make("TC027", 3, 900);
            var foeSpell = Spell("Foe Spell");
            var myQuick = Spell("My Quick-Play", CardKind.QuickSpell);
            var engine = TwoVsTwo(new Card[0], new Card[0], new[] { foeSpell }, new Card[0]);
            var a = engine.Teams[0].Seats[0];
            var b = engine.Teams[0].Seats[1];
            engine.DebugPlace(silverMantle, b, Zone.MonsterZone);
            engine.DebugPlace(myQuick, a, Zone.SpellTrapZone, Position.FaceDownDefense);
            NextTurn(engine);   // team 2, first seat
            var foeSeat = engine.Teams[1].Seats[0];
            ClearHand(engine, foeSeat);
            ToHand(engine, foeSpell);

            engine.Activate(foeSpell);
            Assert.IsTrue(Offers(engine, silverMantle), "the teammate's Silver Mantle may answer a foe's Spell");
            Choose(engine, myQuick);   // my team answers with its own Quick-Play Spell instead
            while (engine.PendingPrompt != null && engine.PendingPrompt.IsResponse && !engine.PendingPrompt.Cards.Contains(silverMantle)) engine.Pass();

            Assert.IsFalse(Offers(engine, silverMantle), "the last link is my team's own Spell: not an opponent's");
        }

        // ---------- Silver Sprite ----------

        // Turn 3 of team 1 in the Battle Phase; Kycoo (1800 ATK) faces a weak foe monster; the foe's Graveyard holds a monster, a Spell and a Trap.
        private static DuelEngine KycooAttackDuel(out Card kycoo, out Card victim, out Card[] yard)
        {
            kycoo = Stop2Cards.Make("TC025", 4, 1800);
            victim = Plain("Victim", 500);
            var engine = OneVsOne(new[] { kycoo }, new[] { victim });
            NextTurn(engine);
            NextTurn(engine);
            ToMonsterZone(engine, kycoo);
            engine.DebugPlace(victim, Foe(engine), Zone.MonsterZone);
            yard = new[] { Plain("Dead monster"), Spell("Dead Spell"), Spell("Dead Trap", CardKind.Trap) };
            foreach (var card in yard) engine.DebugPlace(card, Foe(engine), Zone.Graveyard);
            engine.GoToPhase(Phase.Battle);
            return engine;
        }

        [Test]
        public void Kycoo_AfterBattleDamage_MayRemoveUpTo2CardsOfAnyKind_FromTheOpponentsGraveyard()
        {
            var engine = KycooAttackDuel(out var kycoo, out var victim, out var yard);

            engine.Attack(kycoo, victim);
            var prompt = engine.PendingPrompt;
            Assert.AreEqual(0, prompt.Min, "'you can': it may remove none");
            Assert.AreEqual(2, prompt.Max, "'up to 2'");
            CollectionAssert.IsSubsetOf(yard, prompt.Cards, "monsters, Spells and Traps are all offered");
            Choose(engine, yard[1], yard[2]);
            PassAll(engine);

            Assert.AreEqual(Zone.Banished, yard[1].Zone);
            Assert.AreEqual(Zone.Banished, yard[2].Zone);
            Assert.AreEqual(Zone.Graveyard, yard[0].Zone);
        }

        [Test]
        public void Kycoo_MayChooseOneCard_OrNone()
        {
            var engine = KycooAttackDuel(out var kycoo, out var victim, out var yard);
            engine.Attack(kycoo, victim);
            Choose(engine, yard[0]);
            PassAll(engine);
            Assert.AreEqual(Zone.Banished, yard[0].Zone);
            Assert.AreEqual(Zone.Graveyard, yard[1].Zone);

            var engine2 = KycooAttackDuel(out var kycoo2, out var victim2, out var yard2);
            engine2.Attack(kycoo2, victim2);
            engine2.AnswerCards();   // none
            PassAll(engine2);
            Assert.AreEqual(Zone.Graveyard, yard2[0].Zone);
        }

        [Test]
        public void Kycoo_NoQuestion_WhenTheOpponentsGraveyardIsEmpty_OrWhenItsOwnTeamTakesTheDamage()
        {
            var kycoo = Stop2Cards.Make("TC025", 4, 1800);
            var wall = Plain("Strong foe", 2500);
            var engine = OneVsOne(new[] { kycoo }, new[] { wall });
            NextTurn(engine);
            NextTurn(engine);
            ToMonsterZone(engine, kycoo);
            engine.DebugPlace(wall, Foe(engine), Zone.MonsterZone);
            engine.DebugPlace(Plain("Dead"), Foe(engine), Zone.Graveyard);
            engine.GoToPhase(Phase.Battle);

            engine.Attack(kycoo, wall);   // Kycoo loses: its own team takes the damage, the opponent does not

            Assert.IsNull(engine.PendingPrompt, "damage to Kycoo's own team does not start it");
        }

        [Test]
        public void Kycoo_NotStartedByDamageFromAnEffect()
        {
            var kycoo = Stop2Cards.Make("TC025", 4, 1800);
            var burn = new Card("Burn", EffectRegistry.Create(new[] { new EffectSpec { block = "ChangeLife", side = "opponent", mode = "damage", amount = 500 } }));
            var engine = OneVsOne(new[] { kycoo, burn }, new Card[0]);
            ToMonsterZone(engine, kycoo);
            engine.DebugPlace(Plain("Dead"), Foe(engine), Zone.Graveyard);
            ToHand(engine, burn);

            engine.Activate(burn);
            PassAll(engine);

            Assert.AreEqual(7500, engine.Teams[1].LifePoints);
            Assert.IsNull(engine.PendingPrompt);
        }

        // The lock: every way for the OTHER team to remove a card of a Graveyard from play.
        private static Card Remover(string block, string side, string mode = null, int count = 1) =>
            new Card("Remover " + block, EffectRegistry.Create(new[] { new EffectSpec { block = block, side = side, mode = mode, count = count } }));

        [Test]
        public void Kycoo_StopsTheOpponentFromRemovingCardsFromEitherGraveyard_ByEffect()
        {
            var kycoo = Stop2Cards.Make("TC025", 4, 1800);
            var digger = Remover("RemoveFromGraveyards", "opponent", "monsters", 2);   // Brass Golem
            var soul = Remover("RemoveFromGraveyards", "all", null, 5);                 // Brass Totem
            var engine = OneVsOne(new[] { kycoo }, new[] { digger, soul });
            ToMonsterZone(engine, kycoo);
            engine.DebugPlace(Plain("My dead"), engine.Teams[0].Seats[0], Zone.Graveyard);
            engine.DebugPlace(Plain("Their dead"), Foe(engine), Zone.Graveyard);
            NextTurn(engine);
            ClearHand(engine, Foe(engine));
            ToHand(engine, digger);
            ToHand(engine, soul);

            Assert.IsNotNull(engine.CheckActivate(digger), "their cards");
            Assert.IsNotNull(engine.CheckActivate(soul), "'either Graveyard': also their own");
        }

        [Test]
        public void Kycoo_DoesNotStopItsOwnTeam()
        {
            var kycoo = Stop2Cards.Make("TC025", 4, 1800);
            var digger = Remover("RemoveFromGraveyards", "opponent", "monsters", 2);
            var engine = OneVsOne(new[] { kycoo, digger }, new Card[0]);
            ToMonsterZone(engine, kycoo);
            engine.DebugPlace(Plain("Their dead"), Foe(engine), Zone.Graveyard);
            ToHand(engine, digger);

            Assert.IsNull(engine.CheckActivate(digger));
        }

        [Test]
        public void Kycoo_StopsTheLockOnlyWhileFaceUpOnTheField()
        {
            var kycoo = Stop2Cards.Make("TC025", 4, 1800);
            var digger = Remover("RemoveFromGraveyards", "opponent", "monsters", 2);
            var engine = OneVsOne(new[] { kycoo }, new[] { digger });
            ToMonsterZone(engine, kycoo, Position.FaceDownDefense);
            engine.DebugPlace(Plain("My dead"), engine.Teams[0].Seats[0], Zone.Graveyard);
            NextTurn(engine);
            ClearHand(engine, Foe(engine));
            ToHand(engine, digger);
            Assert.IsNull(engine.CheckActivate(digger), "face-down: no lock");

            engine.DebugTurnCard(kycoo, Position.FaceUpAttack);
            Assert.IsNotNull(engine.CheckActivate(digger), "face-up: locked");

            engine.DebugDestroy(kycoo);
            Assert.IsNull(engine.CheckActivate(digger), "off the field: no lock");
        }

        [Test]
        public void Kycoo_StopsTheSpecialSummonProceduresThatRemoveCardsFromPlay_OfTheOpponent()
        {
            var kycoo = Stop2Cards.Make("TC025", 4, 1800);
            var banishSummon = new Card("Banish summon", 8, 2200, 2800) { MonsterType = "Fiend" };
            Assert.IsTrue(EffectRegistry.ApplyTraits(banishSummon, new[] { new EffectSpec { block = "SpecialSummonProcedure", mode = "banish", count = 1, monsterType = "Fiend" } }));
            var engine = OneVsOne(new[] { kycoo }, new[] { banishSummon });
            ToMonsterZone(engine, kycoo);
            NextTurn(engine);   // the foe's turn
            var foe = Foe(engine);
            engine.DebugPlace(Plain("Fiend in the Graveyard", 1000, "Fiend"), foe, Zone.Graveyard);
            ToHand(engine, banishSummon);

            Assert.IsNotNull(engine.CheckSpecialSummonProcedure(banishSummon), "a procedure that removes monsters from play");

            engine.DebugDestroy(kycoo);
            Assert.IsNull(engine.CheckSpecialSummonProcedure(banishSummon));
        }

        // ---------- Ashen Sprite (Jad's ruling 1: refuse when the Deck has no Insect of the right Level) ----------

        [Test]
        public void AshenSprite_IsRefused_WhenTheDeckHasNoInsectOfTheRightLevel_LikeNightCrane()
        {
            var imitation = Step0Cards.Make("TC076");
            var tribute = Plain("Tribute", level: 3);
            var wrongLevel = Plain("Level 5 Insect", type: "Insect", level: 5);
            var wrongType = Plain("Level 4 Warrior", type: "Warrior", level: 4);
            var engine = OneVsOne(new[] { imitation, tribute, wrongLevel, wrongType }, new Card[0]);
            ToMonsterZone(engine, tribute);
            ToHand(engine, imitation);

            StringAssert.Contains("Deck", engine.CheckActivate(imitation));
        }

        [Test]
        public void AshenSprite_IsAllowed_WhenOneOfYourMonstersHasAnInsectOfLevelPlusOneInTheDeck()
        {
            var imitation = Step0Cards.Make("TC076");
            var tribute = Plain("Tribute", level: 3);
            var bug = Plain("Level 4 Insect", type: "Insect", level: 4);
            var engine = OneVsOne(new[] { imitation, tribute, bug }, new Card[0]);
            ToMonsterZone(engine, tribute);
            ToHand(engine, imitation);

            Assert.IsNull(engine.CheckActivate(imitation));
        }

        [Test]
        public void AshenSprite_OffersOnlyTheTributesThatHaveAnInsectOfTheNextLevel()
        {
            var imitation = Step0Cards.Make("TC076");
            var good = Plain("Level 3 Tribute", level: 3);
            var bad = Plain("Level 6 Tribute", level: 6);
            var bug = Plain("Level 4 Insect", type: "Insect", level: 4);
            var engine = OneVsOne(new[] { imitation, good, bad, bug }, new Card[0]);
            ToMonsterZone(engine, good);
            ToMonsterZone(engine, bad);
            ToHand(engine, imitation);

            engine.Activate(imitation);

            CollectionAssert.AreEqual(new[] { good }, engine.PendingPrompt.Cards, "a Level 6 Tribute has no Level 7 Insect: never offered");
        }

        // ---------- Jad's ruling 4: the three Normal Traps in the opponent's turn (check only, nothing changed) ----------

        [TestCase("TC024")]
        [TestCase("TC068")]
        public void NormalTrap_SetEarlier_CanAnswerAFoeSpell_InTheFoesTurn(string code)
        {
            var trap = Step0Cards.Make(code);
            var foeSpell = Spell("Foe Spell");
            var engine = OneVsOne(new[] { trap }, new[] { foeSpell });
            ToSpellTrapZone(engine, trap, faceUp: false);
            NextTurn(engine);
            ClearHand(engine, Foe(engine));
            ToHand(engine, foeSpell);

            engine.Activate(foeSpell);

            Assert.IsTrue(Offers(engine, trap), "the engine lets a Normal Trap answer a chain link of the opponent");
        }

        [TestCase("TC024")]
        [TestCase("TC068")]
        public void NormalTrap_CannotStartAChainByItself_InTheFoesTurn(string code)
        {
            var trap = Step0Cards.Make(code);
            var engine = OneVsOne(new[] { trap }, new Card[0]);
            ToSpellTrapZone(engine, trap, faceUp: false);
            NextTurn(engine);

            Assert.IsNotNull(engine.CheckActivate(trap), "Activate is for the player whose turn it is");
        }

        [TestCase("TC024")]
        [TestCase("TC068")]
        public void NormalTrap_IsOfferedInThePhaseWindows_OfTheFoesTurn(string code)
        {
            var trap = Step0Cards.Make(code);
            var engine = OneVsOne(new[] { trap }, new Card[0]);
            ToSpellTrapZone(engine, trap, faceUp: false);
            engine.PhaseWindows = true;

            engine.EndTurn();   // the foe's Draw Phase window

            Assert.IsTrue(Offers(engine, trap));
        }

        [Test]
        public void WillowWisp_IsOfferedInTheFoesTurn_WhenItCanBePaid()
        {
            var trap = Step0Cards.Make("TC093");
            var mineA = Plain("Mine A");
            var mineB = Plain("Mine B");
            var foeMonster = Plain("Foe");
            var foeSpell = Spell("Foe Spell");
            var engine = OneVsOne(new[] { trap, mineA, mineB }, new[] { foeMonster, foeSpell });
            ToSpellTrapZone(engine, trap, faceUp: false);
            ToMonsterZone(engine, mineA);
            ToMonsterZone(engine, mineB);
            NextTurn(engine);
            engine.DebugPlace(foeMonster, Foe(engine), Zone.MonsterZone);
            ClearHand(engine, Foe(engine));
            ToHand(engine, foeSpell);

            engine.Activate(foeSpell);

            Assert.IsTrue(Offers(engine, trap));
        }
    }
}

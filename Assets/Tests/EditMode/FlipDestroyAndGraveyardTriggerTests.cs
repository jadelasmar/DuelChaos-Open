using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using static DuelChaos.Engine.Tests.TestUtil;

namespace DuelChaos.Engine.Tests
{
    // Batch (2026-10-18): Amber Lantern, Cinder Harrier, Rust Lantern, Ivory Keeper, Thorn Wisp, Brass Harrier,
    // Pale Harrier, Gilded Beacon, Dusk Keeper. The settings below are the same as in cards.json.
    public class FlipDestroyAndGraveyardTriggerTests
    {
        private static readonly EffectSpec[] Ladybug = { new EffectSpec { block = "DestroyMonsters", side = "opponent", faceUp = true, level = 4, trigger = "flip" } };
        private static readonly EffectSpec[] CinderHarrier = { new EffectSpec { block = "SearchDeck", maxAtk = 1500, trigger = "sentToGraveyard" } };
        private static readonly EffectSpec[] ThornWisp = { new EffectSpec { block = "DestroySpellTrap", side = "all", kind = "trap", count = 1, flipCheck = true, trigger = "flip" } };
        private static readonly EffectSpec[] PaleHarrier = { new EffectSpec { block = "SummonFromDeck", attribute = "LIGHT", maxAtk = 1500, position = "attack", optional = true, trigger = "sentByBattle" } };
        private static readonly EffectSpec[] GildedBeacon = { new EffectSpec { block = "RefreshHands", side = "all", amount = 5, trigger = "flip" } };

        // Harmless cards to lie in the Spell & Trap Zones, and a card that gains life points whenever its player draws (like Cobalt Harrier).
        private static readonly EffectSpec[] AnyCard = { new EffectSpec { block = "DrawCards", side = "you", amount = 1 } };
        private static readonly EffectSpec[] DrawWatcher = { new EffectSpec { block = "ChangeLife", side = "you", mode = "gain", amount = 500, trigger = "youDraw" } };

        // A monster built the way CardFactory does (traits and triggers from its settings; the rest is its own effect).
        private static Card Monster(string name, int attack, EffectSpec[] specs = null, int defense = 1000, int level = 4, string attribute = null)
        {
            var card = new Card(name, level, attack, defense) { Attribute = attribute };
            if (specs != null)
            {
                Assert.IsTrue(EffectRegistry.ApplyTraits(card, specs), name + " does not build.");
                var own = specs.Where(spec => !EffectRegistry.IsTrait(spec)).ToList();
                if (own.Count > 0)
                {
                    card.Effect = EffectRegistry.Create(own);
                    card.ActivationWindow = CardTrigger.ParseWindow(own.Select(spec => spec.window).FirstOrDefault(w => !string.IsNullOrEmpty(w)));
                    card.WindowSeat = own.Select(spec => spec.windowSeat).FirstOrDefault(w => !string.IsNullOrEmpty(w));
                }
            }
            return card;
        }

        private static Card Spell(string name, CardKind kind, params EffectSpec[] specs)
        {
            var activation = specs.Where(spec => !EffectRegistry.IsTrigger(spec) && !EffectRegistry.IsTrait(spec)).ToList();
            var card = new Card(name, activation.Count > 0 ? EffectRegistry.Create(activation) : new ContinuousOnly(), kind);
            Assert.IsTrue(EffectRegistry.ApplyTraits(card, specs.Where(spec => EffectRegistry.IsTrigger(spec) || EffectRegistry.IsTrait(spec))), name + " does not build.");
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

        // ---------- Amber Lantern ----------

        [Test]
        public void Ladybug_Flip_DestroysEveryFaceUpLevel4MonsterOfTheOpponent_OnlyThose()
        {
            var ladybug = Monster("Amber Lantern", 800, Ladybug, 1200, 3);
            var foeLevel4 = Monster("Foe level 4", 1500);
            var foeLevel4b = Monster("Foe level 4 (2)", 1200);
            var foeLevel5 = Monster("Foe level 5", 2000, null, 1000, 5);
            var foeSet = Monster("Face-down level 4", 1000);
            var mineLevel4 = Monster("Mine level 4", 1000);
            var engine = OneVsOne(new[] { ladybug, mineLevel4 }, new[] { foeLevel4, foeLevel4b, foeLevel5, foeSet });
            ToMonsterZone(engine, ladybug, Position.FaceDownDefense);
            ToMonsterZone(engine, mineLevel4);
            ToMonsterZone(engine, foeLevel4);
            ToMonsterZone(engine, foeLevel4b);
            ToMonsterZone(engine, foeLevel5);
            ToMonsterZone(engine, foeSet, Position.FaceDownDefense);

            engine.FlipSummon(ladybug);

            Assert.AreEqual(Zone.Graveyard, foeLevel4.Zone);
            Assert.AreEqual(Zone.Graveyard, foeLevel4b.Zone);
            Assert.AreEqual(Zone.MonsterZone, foeLevel5.Zone, "Only Level 4.");
            Assert.AreEqual(Zone.MonsterZone, foeSet.Zone, "Only face-up monsters.");
            Assert.AreEqual(Zone.MonsterZone, mineLevel4.Zone, "Only the opponent's side.");
        }

        [Test]
        public void Ladybug_InTag_DestroysTheLevel4MonstersOfBothOpponents()
        {
            var ladybug = Monster("Amber Lantern", 800, Ladybug, 1200, 3);
            var foeA = Monster("Foe A", 1500);
            var foeB = Monster("Foe B", 1200);
            var engine = TwoVsTwo(new[] { ladybug }, new Card[0], new[] { foeA }, new[] { foeB });
            ToMonsterZone(engine, ladybug, Position.FaceDownDefense);
            ToMonsterZone(engine, foeA);
            ToMonsterZone(engine, foeB);

            engine.FlipSummon(ladybug);

            Assert.AreEqual(Zone.Graveyard, foeA.Zone);
            Assert.AreEqual(Zone.Graveyard, foeB.Zone, "'Your opponent's side' = the whole opposing team.");
        }

        // ---------- Cinder Harrier ----------

        [Test]
        public void CinderHarrier_SentFromTheFieldToTheGraveyard_AddsAMonsterWith1500AtkOrLessFromTheDeck()
        {
            var cinderHarrier = Monster("Cinder Harrier", 1000, CinderHarrier, 600, 3);
            var small = Monster("Small", 1500);
            var big = Monster("Big", 1800);
            var engine = OneVsOne(new[] { cinderHarrier, small, big }, new Card[0]);
            ToDeck(engine, small);
            ToDeck(engine, big);
            ToMonsterZone(engine, cinderHarrier);

            engine.DebugDestroy(cinderHarrier);

            CollectionAssert.Contains(engine.PendingPrompt.Cards, small);
            CollectionAssert.DoesNotContain(engine.PendingPrompt.Cards, big, "ATK 1500 or less.");
            Choose(engine, small);
            Assert.AreEqual(Zone.Hand, small.Zone);
            Assert.IsTrue(engine.Log.OfType<DeckShuffledMessage>().Any(), "The Deck is shuffled.");
        }

        [Test]
        public void CinderHarrier_DiscardedFromTheHand_DoesNothing()
        {
            var cinderHarrier = Monster("Cinder Harrier", 1000, CinderHarrier, 600, 3);
            var engine = OneVsOne(new[] { cinderHarrier }, new Card[0]);
            ToHand(engine, cinderHarrier);

            engine.MoveCard(cinderHarrier, Zone.Graveyard);

            Assert.IsNull(engine.PendingPrompt, "'Sent from the field to the Graveyard'.");
        }

        [Test]
        public void CinderHarrier_DestroyedInBattle_AddsAMonsterToo()
        {
            var cinderHarrier = Monster("Cinder Harrier", 1000, CinderHarrier, 600, 3);
            var small = Monster("Small", 1200);
            var attacker = Monster("Attacker", 2000);
            var engine = OneVsOne(new[] { cinderHarrier, small }, new[] { attacker });
            ToDeck(engine, small);
            ToMonsterZone(engine, cinderHarrier);
            ToMonsterZone(engine, attacker);
            NextTurn(engine, Phase.Battle);

            engine.Attack(attacker, cinderHarrier);
            Choose(engine, small);

            Assert.AreEqual(Zone.Hand, small.Zone, "Sent from the field to the Graveyard, whatever the cause.");
        }

        // ---------- Thorn Wisp ----------

        [Test]
        public void ThornWisp_Flip_FlipsAFaceDownCard_AndDestroysItIfItIsATrap()
        {
            var master = Monster("Thorn Wisp", 500, ThornWisp, 1100, 3);
            var setTrap = Spell("Set Trap", CardKind.Trap, AnyCard);
            var engine = OneVsOne(new[] { master }, new[] { setTrap });
            ToMonsterZone(engine, master, Position.FaceDownDefense);
            ToSpellTrapZone(engine, setTrap, faceUp: false);

            engine.FlipSummon(master);
            Choose(engine, setTrap);

            Assert.AreEqual(Zone.Graveyard, setTrap.Zone, "A Trap is destroyed.");
        }

        [Test]
        public void ThornWisp_Flip_ASetSpell_GoesBackFaceDown()
        {
            var master = Monster("Thorn Wisp", 500, ThornWisp, 1100, 3);
            var setSpell = Spell("Set Spell", CardKind.Spell, AnyCard);
            var engine = OneVsOne(new[] { master }, new[] { setSpell });
            ToMonsterZone(engine, master, Position.FaceDownDefense);
            ToSpellTrapZone(engine, setSpell, faceUp: false);

            engine.FlipSummon(master);
            Choose(engine, setSpell);

            Assert.AreEqual(Zone.SpellTrapZone, setSpell.Zone, "A Spell is not a Trap: it is returned to its face-down position, not activated.");
            Assert.IsFalse(setSpell.IsFaceUp);
        }

        [Test]
        public void ThornWisp_Flip_OffersFaceDownCardsAndFaceUpTrapsOnBothSides_NotFaceUpSpells()
        {
            var master = Monster("Thorn Wisp", 500, ThornWisp, 1100, 3);
            var mySetSpell = Spell("My set Spell", CardKind.Spell, AnyCard);
            var foeUpTrap = Spell("Foe's face-up Trap", CardKind.Trap, AnyCard);
            var foeUpSpell = Spell("Foe's face-up Spell", CardKind.Spell, AnyCard);
            var foeSetTrap = Spell("Foe's set Trap", CardKind.Trap, AnyCard);
            var engine = OneVsOne(new[] { master, mySetSpell }, new[] { foeUpTrap, foeUpSpell, foeSetTrap });
            ToMonsterZone(engine, master, Position.FaceDownDefense);
            ToSpellTrapZone(engine, mySetSpell, faceUp: false);
            ToSpellTrapZone(engine, foeUpTrap, faceUp: true);
            ToSpellTrapZone(engine, foeUpSpell, faceUp: true);
            ToSpellTrapZone(engine, foeSetTrap, faceUp: false);

            engine.FlipSummon(master);

            CollectionAssert.AreEquivalent(new[] { mySetSpell, foeUpTrap, foeSetTrap }, engine.PendingPrompt.Cards);
        }

        // ---------- Pale Harrier ----------

        [Test]
        public void PaleHarrier_SentByBattle_SummonsALightMonsterWith1500AtkOrLess()
        {
            var angel = Monster("Pale Harrier", 1400, PaleHarrier, 800, 4, "LIGHT");
            var light = Monster("Light monster", 1200, null, 1000, 4, "LIGHT");
            var strongLight = Monster("Too strong", 1800, null, 1000, 4, "LIGHT");
            var dark = Monster("Dark monster", 1000, null, 1000, 4, "DARK");
            var attacker = Monster("Attacker", 2000);
            var engine = OneVsOne(new[] { angel, light, strongLight, dark }, new[] { attacker });
            foreach (var c in new[] { light, strongLight, dark }) ToDeck(engine, c);
            ToMonsterZone(engine, angel);
            ToMonsterZone(engine, attacker);
            NextTurn(engine, Phase.Battle);

            engine.Attack(attacker, angel);

            CollectionAssert.AreEquivalent(new[] { light }, engine.PendingPrompt.Cards, "Only a LIGHT monster with 1500 ATK or less.");
            Choose(engine, light);
            Assert.AreEqual(Zone.MonsterZone, light.Zone);
            Assert.AreEqual(Position.FaceUpAttack, light.Position);
        }

        [Test]
        public void PaleHarrier_MayChooseNotToSummon()
        {
            var angel = Monster("Pale Harrier", 1400, PaleHarrier, 800, 4, "LIGHT");
            var light = Monster("Light monster", 1200, null, 1000, 4, "LIGHT");
            var attacker = Monster("Attacker", 2000);
            var engine = OneVsOne(new[] { angel, light }, new[] { attacker });
            ToDeck(engine, light);
            ToMonsterZone(engine, angel);
            ToMonsterZone(engine, attacker);
            NextTurn(engine, Phase.Battle);

            engine.Attack(attacker, angel);
            engine.AnswerCards();   // "you can": not now

            Assert.AreEqual(Zone.Deck, light.Zone);
        }

        // ---------- Gilded Beacon ----------

        [Test]
        public void GildedBeacon_Flip_BothPlayersDiscardTheirHandsAndDraw5()
        {
            var jar = Monster("Gilded Beacon", 700, GildedBeacon, 600, 2);
            var engine = OneVsOne(new[] { jar }, new Card[0]);
            ToMonsterZone(engine, jar, Position.FaceDownDefense);
            var mineBefore = engine.TurnOrder[0].Hand.ToList();
            var foeBefore = engine.TurnOrder[1].Hand.ToList();
            engine.MoveCard(foeBefore[0], Zone.Deck);   // the opponent holds 4 cards: it still draws 5
            foeBefore.RemoveAt(0);

            engine.FlipSummon(jar);

            Assert.IsTrue(mineBefore.All(c => c.Zone == Zone.Graveyard), "Your old hand is discarded.");
            Assert.IsTrue(foeBefore.All(c => c.Zone == Zone.Graveyard), "So is the opponent's.");
            Assert.AreEqual(5, engine.TurnOrder[0].Hand.Count);
            Assert.AreEqual(5, engine.TurnOrder[1].Hand.Count, "'Draw 5 cards', whatever the hand held.");
        }

        [Test]
        public void GildedBeacon_TheFiveCardsAreOneDraw_ForCardsThatWaitForDraws()
        {
            var jar = Monster("Gilded Beacon", 700, GildedBeacon, 600, 2);
            var watcher = Spell("Draw watcher", CardKind.Spell, DrawWatcher);
            var engine = OneVsOne(new[] { jar, watcher }, new Card[0]);
            ToMonsterZone(engine, jar, Position.FaceDownDefense);
            ToSpellTrapZone(engine, watcher, faceUp: true);

            engine.FlipSummon(jar);

            Assert.AreEqual(8000 + 500, engine.Teams[0].LifePoints, "Five cards drawn by one effect are ONE draw (Docs/rules.md, Trigger).");
        }

        [Test]
        public void GildedBeacon_InTag_AllFourPlayersRefreshTheirHands()
        {
            var jar = Monster("Gilded Beacon", 700, GildedBeacon, 600, 2);
            var engine = TwoVsTwo(new[] { jar }, new Card[0], new Card[0], new Card[0]);
            ToMonsterZone(engine, jar, Position.FaceDownDefense);
            var activator = engine.TurnOrder[0];
            var before = engine.TurnOrder.ToDictionary(seat => seat, seat => seat.Hand.ToList());

            engine.FlipSummon(jar);
            Assert.IsNull(engine.PendingPrompt, "\"Both players\" = everyone: nobody is asked (Jad, 2026-10-21).");

            foreach (var seat in engine.TurnOrder)
            {
                Assert.IsTrue(before[seat].All(c => c.Zone == Zone.Graveyard), seat + " discarded.");
                Assert.AreEqual(5, seat.Hand.Count, seat + " drew 5.");
            }
        }

        // ---------- Dusk Keeper ----------

        // An effect that sends the top card of a Deck to the Graveyard (no card of the four decks does, but the Knight waits for it).
        private class MillTopCard : IEffect
        {
            private readonly bool ownDeck;
            public MillTopCard(bool ownDeck) { this.ownDeck = ownDeck; }

            public string CheckActivate(DuelEngine engine, Card card) => null;

            public IEnumerator<Prompt> Resolve(DuelEngine engine, Card card)
            {
                var deck = (ownDeck ? card.Seat : engine.Opponents(card.Seat)[0]).Deck;
                engine.SendFromDeckToGraveyard(deck[deck.Count - 1], card);
                yield break;
            }
        }
    }
}

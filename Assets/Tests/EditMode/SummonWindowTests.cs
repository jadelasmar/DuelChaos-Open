using System.Linq;
using NUnit.Framework;
using static DuelChaos.Engine.Tests.TestUtil;

namespace DuelChaos.Engine.Tests
{
    // The response window after a summon (Docs/rules.md and 11: after a Normal / Flip / Special Summon the opponents may answer first,
    // then the summoner's side) and the cards that wait for it: Stone Wisp, Rust Wisp. The settings are the same as in cards.json.
    public class SummonWindowTests
    {
        private static readonly EffectSpec StoneWispSpec = new EffectSpec { block = "DestroySummoned", amount = 1000, mode = "normalOrFlip", window = "summoned", windowSeat = "foe" };
        private static readonly EffectSpec RustWispSpec = new EffectSpec { block = "DestroyMonsters", side = "all", window = "summoned" };

        // A Spell / Trap built the way CardFactory does (a card that waits for a window gets it).
        private static Card Make(string name, CardKind kind, params EffectSpec[] specs)
        {
            var card = new Card(name, EffectRegistry.Create(specs), kind);
            card.ActivationWindow = CardTrigger.ParseWindow(specs.Select(s => s.window).FirstOrDefault(w => !string.IsNullOrEmpty(w)));
            card.WindowSeat = specs.Select(s => s.windowSeat).FirstOrDefault(w => !string.IsNullOrEmpty(w));
            return card;
        }

        private static Card Monster(string name, int attack) => new Card(name, 4, attack, 1000);

        // A card that must be in its Deck (the opening hands are dealt at random).
        private static void ToDeck(DuelEngine engine, Card card)
        {
            if (card.Zone != Zone.Deck) engine.MoveCard(card, Zone.Deck);
        }

        private static void Choose(DuelEngine engine, params Card[] cards)
        {
            var offered = engine.PendingPrompt.Cards.ToList();
            engine.AnswerCards(cards.Select(c => offered.IndexOf(c)).ToArray());
        }

        // ---------- Stone Wisp ----------

        [Test]
        public void StoneWisp_AfterTheOpponentsNormalSummon_DestroysTheMonster()
        {
            var summoned = Monster("Summoned", 1500);
            var trap = Make("Stone Wisp", CardKind.Trap, StoneWispSpec);
            var engine = OneVsOne(new[] { summoned }, new[] { trap });
            ToSpellTrapZone(engine, trap, faceUp: false);
            ToHand(engine, summoned);

            engine.NormalSummon(summoned);

            Assert.IsNotNull(engine.PendingPrompt, "A window opens after the summon.");
            Assert.IsTrue(engine.PendingPrompt.IsResponse);
            Assert.AreSame(engine.TurnOrder[1], engine.PendingPrompt.Seat, "The opponent answers.");
            CollectionAssert.Contains(engine.PendingPrompt.Cards, trap);
            Choose(engine, trap);
            Assert.IsNull(engine.PendingPrompt);

            Assert.AreEqual(Zone.Graveyard, summoned.Zone, "Stone Wisp destroys a monster with 1000 ATK or more.");
            Assert.AreEqual(Zone.Graveyard, trap.Zone);
        }

        [Test]
        public void StoneWisp_IsNotOfferedForAWeakMonster()
        {
            var weak = Monster("Weak", 900);
            var trap = Make("Stone Wisp", CardKind.Trap, StoneWispSpec);
            var engine = OneVsOne(new[] { weak }, new[] { trap });
            ToSpellTrapZone(engine, trap, faceUp: false);
            ToHand(engine, weak);

            engine.NormalSummon(weak);

            Assert.IsNull(engine.PendingPrompt, "900 ATK is below 1000: nothing to ask.");
            Assert.AreEqual(Zone.MonsterZone, weak.Zone);
        }

        [Test]
        public void StoneWisp_IsNotOfferedForYourOwnSummon()
        {
            var summoned = Monster("Summoned", 1500);
            var trap = Make("Stone Wisp", CardKind.Trap, StoneWispSpec);
            var engine = OneVsOne(new[] { summoned, trap }, new Card[0]);
            ToSpellTrapZone(engine, trap, faceUp: false);
            ToHand(engine, summoned);

            engine.NormalSummon(summoned);

            Assert.IsNull(engine.PendingPrompt, "'A monster summoned by your opponent': never your own.");
            Assert.AreEqual(Zone.MonsterZone, summoned.Zone);
        }

        [Test]
        public void StoneWisp_AnswersAFlipSummon()
        {
            var flipped = Monster("Flipped", 1600);
            var trap = Make("Stone Wisp", CardKind.Trap, StoneWispSpec);
            var engine = OneVsOne(new[] { flipped }, new[] { trap });
            ToSpellTrapZone(engine, trap, faceUp: false);
            ToMonsterZone(engine, flipped, Position.FaceDownDefense);

            engine.FlipSummon(flipped);

            Assert.IsNotNull(engine.PendingPrompt, "A Flip Summon opens the window too.");
            Choose(engine, trap);
            Assert.AreEqual(Zone.Graveyard, flipped.Zone);
        }

        [Test]
        public void StoneWisp_DoesNotAnswerASpecialSummon()
        {
            var special = Monster("Special", 1800);
            var summon = Make("Summon Spell", CardKind.Spell, new EffectSpec { block = "SummonFromDeck", position = "attack" });
            var trap = Make("Stone Wisp", CardKind.Trap, StoneWispSpec);
            var engine = OneVsOne(new[] { summon, special }, new[] { trap });
            ToSpellTrapZone(engine, trap, faceUp: false);
            ToDeck(engine, special);
            ToHand(engine, summon);

            engine.Activate(summon);
            // (the foe may answer the Spell itself: it has no card for that; the summoner picks the monster)
            Choose(engine, special);

            Assert.IsNull(engine.PendingPrompt, "Stone Wisp: 'excluding Special Summon'.");
            Assert.AreEqual(Zone.MonsterZone, special.Zone);
        }

        [Test]
        public void SetMonster_DoesNotOpenTheSummonWindow()
        {
            var set = Monster("Set", 1500);
            var trap = Make("Stone Wisp", CardKind.Trap, StoneWispSpec);
            var engine = OneVsOne(new[] { set }, new[] { trap });
            ToSpellTrapZone(engine, trap, faceUp: false);
            ToHand(engine, set);

            engine.Set(set);

            Assert.IsNull(engine.PendingPrompt, "A Set monster is not summoned (the window for a Set monster is another one).");
        }

        [Test]
        public void TributeSummon_OpensTheWindowAfterTheTributesWerePaid()
        {
            var big = new Card("Big", 5, 2400, 1000);
            var tribute = Monster("Tribute", 500);
            var trap = Make("Stone Wisp", CardKind.Trap, StoneWispSpec);
            var engine = OneVsOne(new[] { big, tribute }, new[] { trap });
            ToSpellTrapZone(engine, trap, faceUp: false);
            ToMonsterZone(engine, tribute);
            ToHand(engine, big);

            engine.NormalSummon(big);
            Choose(engine, tribute);   // the Tribute question comes first

            Assert.IsTrue(engine.PendingPrompt.IsResponse, "Then the window.");
            Assert.AreEqual(Zone.Graveyard, tribute.Zone);
            Choose(engine, trap);
            Assert.AreEqual(Zone.Graveyard, big.Zone);
        }

        // ---------- Rust Wisp ----------

        [Test]
        public void RustWisp_AnswersAnySummon_AndDestroysEveryMonster()
        {
            var mine = Monster("Mine", 1200);
            var summoned = Monster("Summoned", 1500);
            var foe = Monster("Foe", 1300);
            var torrential = Make("Rust Wisp", CardKind.Trap, RustWispSpec);
            var engine = OneVsOne(new[] { mine, summoned }, new[] { foe, torrential });
            ToSpellTrapZone(engine, torrential, faceUp: false);
            ToMonsterZone(engine, mine);
            ToMonsterZone(engine, foe);
            ToHand(engine, summoned);

            engine.NormalSummon(summoned);
            Choose(engine, torrential);

            Assert.IsTrue(new[] { mine, summoned, foe }.All(m => m.Zone == Zone.Graveyard), "All monsters on the field, the summoned one and both sides'.");
        }

        [Test]
        public void RustWisp_AlsoAnswersASummonOfItsOwnController()
        {
            var summoned = Monster("Summoned", 1500);
            var torrential = Make("Rust Wisp", CardKind.Trap, RustWispSpec);
            var engine = OneVsOne(new[] { summoned, torrential }, new Card[0]);
            ToSpellTrapZone(engine, torrential, faceUp: false);
            ToHand(engine, summoned);

            engine.NormalSummon(summoned);

            Assert.IsNotNull(engine.PendingPrompt, "'When a monster is Summoned': any monster, yours too.");
            CollectionAssert.Contains(engine.PendingPrompt.Cards, torrential);
        }

        [Test]
        public void RustWisp_AnswersASpecialSummon()
        {
            var special = Monster("Special", 1800);
            var summon = Make("Summon Spell", CardKind.Spell, new EffectSpec { block = "SummonFromDeck", position = "attack" });
            var torrential = Make("Rust Wisp", CardKind.Trap, RustWispSpec);
            var engine = OneVsOne(new[] { summon, special }, new[] { torrential });
            ToSpellTrapZone(engine, torrential, faceUp: false);
            ToDeck(engine, special);
            ToHand(engine, summon);

            engine.Activate(summon);
            Choose(engine, special);

            Assert.IsNotNull(engine.PendingPrompt, "The Special Summon opens the window after the chain.");
            Choose(engine, torrential);
            Assert.AreEqual(Zone.Graveyard, special.Zone);
        }

        // ---------- 2v2 ----------

        [Test]
        public void Tag_TheOpposingTeamIsAskedFirst_AndTheSummonersTeammatesStoneWispIsNotOffered()
        {
            var summoned = Monster("Summoned", 1500);
            var trapOpponent = Make("Stone Wisp 2A", CardKind.Trap, StoneWispSpec);
            var trapTeammate = Make("Stone Wisp 1B", CardKind.Trap, StoneWispSpec);
            var engine = TwoVsTwo(new[] { summoned }, new[] { trapTeammate }, new[] { trapOpponent }, new Card[0]);
            ToSpellTrapZone(engine, trapOpponent, faceUp: false);
            ToSpellTrapZone(engine, trapTeammate, faceUp: false);
            ToHand(engine, summoned);

            engine.NormalSummon(summoned);

            Assert.AreEqual("2A", engine.PendingPrompt.Seat.Label, "The other team answers first.");
            CollectionAssert.AreEqual(new[] { trapOpponent }, engine.PendingPrompt.Cards, "Your teammate's Stone Wisp waits for an OPPONENT's summon.");
        }
    }
}

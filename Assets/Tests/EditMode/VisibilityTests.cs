using System.Collections.Generic;
using System.Linq;
using DuelChaos.Engine;
using NUnit.Framework;

namespace DuelChaos.Tests
{
    // Hidden information, stop 1: who may know what a card is, for every zone and position and every viewer, in 1v1 and 2v2, and the opaque
    // handles a server names cards by. DuelEngine.CanSee is the one place that says it; the screen, the server's filter and these tests all ask it.
    public class VisibilityTests
    {
        private static Card Plain(string name) => new Card(name, 4, 1500, 1200);

        private static List<Card> Deck(string owner) => Enumerable.Range(0, 40).Select(i => Plain($"{owner}-{i}")).ToList();

        // started: the opening hands are dealt. The handles are made BEFORE the start (like CardNumbers), when every card still lies in its Deck.
        private static DuelEngine Duel(bool tag, bool started = true)
        {
            var decks = tag
                ? new[] { new[] { Deck("1A"), Deck("1B") }, new[] { Deck("2A"), Deck("2B") } }
                : new[] { new[] { Deck("P1") }, new[] { Deck("P2") } };
            var extras = tag
                ? new[] { new[] { new List<Card> { Plain("1A-fusion") }, new List<Card>() }, new[] { new List<Card>(), new List<Card>() } }
                : new[] { new[] { new List<Card> { Plain("P1-fusion") } }, new[] { new List<Card>() } };
            var engine = new DuelEngine(decks, tag ? 16000 : 8000, 5, 0, 40, false, extras);
            if (started) engine.Start();
            return engine;
        }

        private static Card Placed(DuelEngine engine, Seat seat, Zone zone, Position position = Position.FaceUpAttack)
        {
            var card = Plain("placed");
            engine.DebugPlace(card, seat, zone, position);
            return card;
        }

        // seats in turn order: 2v2 = 1A, 2A, 1B, 2B; 1v1 = P1, P2. The owner is seat 0.
        private static bool[] Seen(DuelEngine engine, Card card) => engine.TurnOrder.Select(viewer => engine.CanSee(card, viewer)).ToArray();

        [Test]
        public void A_hand_is_seen_by_its_owners_team_only_in_2v2()
        {
            var engine = Duel(true);
            var card = engine.TurnOrder[0].Hand[0];
            CollectionAssert.AreEqual(new[] { true, false, true, false }, Seen(engine, card), "1A and the teammate 1B see it; 2A and 2B do not");
        }

        [Test]
        public void A_hand_is_seen_by_its_owner_only_in_1v1()
        {
            var engine = Duel(false);
            CollectionAssert.AreEqual(new[] { true, false }, Seen(engine, engine.TurnOrder[0].Hand[0]));
            CollectionAssert.AreEqual(new[] { false, true }, Seen(engine, engine.TurnOrder[1].Hand[0]));
        }

        [Test]
        public void A_Deck_is_seen_by_nobody_but_its_owner_not_even_the_teammate()
        {
            var engine = Duel(true);
            CollectionAssert.AreEqual(new[] { true, false, false, false }, Seen(engine, engine.TurnOrder[0].Deck[0]));
            CollectionAssert.AreEqual(new[] { false, false, true, false }, Seen(engine, engine.TurnOrder[2].Deck[0]));
        }

        [Test]
        public void The_Fusion_Deck_is_the_owners_alone_even_from_the_teammate()
        {
            var engine = Duel(true);
            var fusion = engine.TurnOrder[0].ExtraDeck[0];
            Assert.AreEqual(Zone.ExtraDeck, fusion.Zone);
            CollectionAssert.AreEqual(new[] { true, false, false, false }, Seen(engine, fusion));
        }

        [TestCase(true)] [TestCase(false)]
        public void A_face_down_monster_or_a_Set_card_is_the_controllers_teams_to_see(bool tag)
        {
            var engine = Duel(tag);
            var me = engine.TurnOrder[0];
            var monster = Placed(engine, me, Zone.MonsterZone, Position.FaceDownDefense);
            var set = Placed(engine, me, Zone.SpellTrapZone, Position.FaceDownDefense);
            var expected = tag ? new[] { true, false, true, false } : new[] { true, false };
            CollectionAssert.AreEqual(expected, Seen(engine, monster));
            CollectionAssert.AreEqual(expected, Seen(engine, set));
        }

        [TestCase(true)] [TestCase(false)]
        public void A_face_up_card_on_the_field_is_everybodys(bool tag)
        {
            var engine = Duel(tag);
            var me = engine.TurnOrder[0];
            foreach (var card in new[] { Placed(engine, me, Zone.MonsterZone), Placed(engine, me, Zone.SpellTrapZone) })
                Assert.IsTrue(Seen(engine, card).All(seen => seen), "everybody sees a face-up card");
        }

        [Test]
        public void The_Graveyard_and_the_banished_cards_are_everybodys()
        {
            var engine = Duel(true);
            var me = engine.TurnOrder[0];
            var gone = Placed(engine, me, Zone.MonsterZone);
            engine.DebugMove(gone, Zone.Graveyard);
            Assert.AreEqual(Zone.Graveyard, gone.Zone);
            Assert.IsTrue(Seen(engine, gone).All(seen => seen));
            var banished = Placed(engine, me, Zone.Banished);
            Assert.AreEqual(Zone.Banished, banished.Zone);
            Assert.IsTrue(Seen(engine, banished).All(seen => seen));
        }

        [Test]
        public void A_card_that_turns_face_up_becomes_everybodys_and_one_that_is_set_again_stops_being()
        {
            var engine = Duel(false);
            var set = Placed(engine, engine.TurnOrder[0], Zone.SpellTrapZone, Position.FaceDownDefense);
            Assert.IsFalse(engine.CanSee(set, engine.TurnOrder[1]));
            set.Position = Position.FaceUpAttack;
            Assert.IsTrue(engine.CanSee(set, engine.TurnOrder[1]));
            set.Position = Position.FaceDownDefense;
            Assert.IsFalse(engine.CanSee(set, engine.TurnOrder[1]));
        }

        [Test]
        public void A_face_up_card_that_shows_a_hand_makes_that_hand_visible_to_the_entitled_team_and_only_while_it_lies_there()
        {
            var engine = Duel(false);
            var me = engine.TurnOrder[0]; var foe = engine.TurnOrder[1];
            var myCard = me.Hand[0];
            Assert.IsFalse(engine.CanSee(myCard, foe));
            var bell = Placed(engine, me, Zone.SpellTrapZone);   // "bell": the controller and the picked opponent show their hands to each other
            bell.RevealMode = "bell";
            bell.ChosenSeat = foe;
            Assert.IsTrue(engine.CanSee(myCard, foe), "the opponent sees my hand while the card is face-up");
            Assert.IsTrue(engine.CanSee(foe.Hand[0], me), "and I see theirs");
            bell.Position = Position.FaceDownDefense;
            Assert.IsFalse(engine.CanSee(myCard, foe), "a card that is set again shows nothing");
        }

        [Test]
        public void A_one_way_reveal_shows_only_the_picked_opponents_hand_to_the_controllers_team()
        {
            var engine = Duel(true);
            var one = engine.TurnOrder[0]; var twoA = engine.TurnOrder[1]; var oneB = engine.TurnOrder[2]; var twoB = engine.TurnOrder[3];
            var eye = Placed(engine, one, Zone.SpellTrapZone);
            eye.RevealMode = "eye";
            eye.ChosenSeat = twoA;
            Assert.IsTrue(engine.CanSee(twoA.Hand[0], one) && engine.CanSee(twoA.Hand[0], oneB), "the controller's team sees the picked hand");
            Assert.IsFalse(engine.CanSee(twoB.Hand[0], one), "not the other opponent's");
            Assert.IsFalse(engine.CanSee(one.Hand[0], twoA), "and it does not show the controller's hand back");
        }

        [Test]
        public void Handles_are_unique_cover_every_card_of_the_decks_and_find_their_card_again()
        {
            var engine = Duel(true, started: false);
            var handles = new CardHandles(engine, 99);
            var all = engine.TurnOrder.SelectMany(s => s.Deck.Concat(s.ExtraDeck)).ToList();
            Assert.AreEqual(161, all.Count);
            Assert.AreEqual(161, handles.Count);
            var numbers = all.Select(handles.HandleOf).ToList();
            Assert.AreEqual(161, numbers.Distinct().Count(), "no two cards share a handle");
            Assert.IsTrue(numbers.All(n => n > 0));
            foreach (var card in all) Assert.AreSame(card, handles.CardOf(handles.HandleOf(card)));
            Assert.IsNull(handles.CardOf(-1)); Assert.IsFalse(handles.Knows(0));
        }

        [Test]
        public void A_handle_does_not_follow_the_position_in_the_deck_and_changes_with_the_seed()
        {
            var a = Duel(false, false); var b = Duel(false, false);
            var ha = new CardHandles(a, 1); var hb = new CardHandles(b, 2);
            var cardNumbers = new CardNumbers(Duel(false, false));
            var first = a.TurnOrder.SelectMany(s => s.Deck).Select(ha.HandleOf).ToList();
            var second = b.TurnOrder.SelectMany(s => s.Deck).Select(hb.HandleOf).ToList();
            Assert.Greater(first.Zip(second, (x, y) => x != y).Count(d => d), 70, "another seed, other handles");
            // not the positions 0, 1, 2 ... that CardNumbers gives (the unshuffled order anyone can work out)
            Assert.Less(first.Select((h, i) => h == i).Count(same => same), 3);
            Assert.AreEqual(80, cardNumbers.Count);
            Assert.AreNotEqual(Enumerable.Range(0, 80).ToList(), first.OrderBy(h => h).ToList());
        }

        [Test]
        public void The_same_seed_gives_the_same_handles_and_a_card_that_appears_later_is_named_when_first_asked_for()
        {
            var engine = Duel(false, false);
            var handles = new CardHandles(engine, 7);
            var again = new CardHandles(engine, 7);
            Assert.AreEqual(handles.HandleOf(engine.TurnOrder[0].Deck[3]), again.HandleOf(engine.TurnOrder[0].Deck[3]));
            var token = Plain("token");
            int count = handles.Count;
            int handle = handles.HandleOf(token);
            Assert.AreEqual(count + 1, handles.Count);
            Assert.AreEqual(handle, handles.HandleOf(token), "asking again gives the same handle");
            Assert.AreSame(token, handles.CardOf(handle));
        }
    }
}

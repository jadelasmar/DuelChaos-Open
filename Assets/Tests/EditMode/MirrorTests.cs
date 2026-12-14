using System;
using System.Linq;
using DuelChaos.Engine;
using NUnit.Framework;
using Harness = DuelChaos.Tests.ViewFilterTests.Harness;

namespace DuelChaos.Tests
{
    // Hidden information, stop 3: a mirror that is fed nothing but the text of the events its seat is sent must hold exactly
    // what the server's snapshot for that seat says, after every action of a seeded random duel, 1v1 and 2v2; and a mirror started from a snapshot in the middle of a duel (a seat
    // that comes back) must stay equal to the one that watched from the start.
    public class MirrorTests
    {
        [TestCase(false, 1)] [TestCase(false, 2)] [TestCase(false, 3)] [TestCase(false, 4)] [TestCase(false, 5)] [TestCase(false, 6)]
        [TestCase(true, 1)] [TestCase(true, 2)] [TestCase(true, 3)] [TestCase(true, 4)]
        public void A_mirror_fed_only_the_text_of_its_events_equals_the_servers_snapshot_after_every_action(bool tag, int seed)
        {
            var h = new Harness(tag, seed) { CheckMirrors = true };
            h.Play(seed, 500);
            Assert.Greater(h.Wire[0].Count, 100);
            Assert.IsEmpty(h.Mismatches, string.Join("\n", h.Mismatches));
            Assert.IsEmpty(h.Violations, string.Join("\n", h.Violations.Take(3)));
        }

        // Known issue (Docs/project-status.md): a hand shown by a card (RevealHand) is not sent as an event, so the other machines keep it hidden while the server's snapshot
        // shows it. The full-information lockstep path is unaffected. Remove the Ignore when the hand-shown event exists.
        [Ignore("Known issue: a hand shown by a card is not mirrored to other machines yet; the full-information lockstep path is unaffected")]
        [TestCase(false, 1)] [TestCase(true, 2)]
        public void A_mirror_learns_a_hand_that_a_card_shows(bool tag, int seed)
        {
            var h = new Harness(tag, seed, shownHands: true) { CheckMirrors = true };
            h.Play(seed, 500);
            Assert.IsEmpty(h.Mismatches, string.Join(Environment.NewLine, h.Mismatches.Take(3)));
        }

        [TestCase(false, 2)] [TestCase(true, 3)]
        public void A_mirror_started_from_a_snapshot_in_the_middle_of_a_duel_stays_equal_to_the_one_that_watched_from_the_start(bool tag, int seed)
        {
            var h = new Harness(tag, seed) { CheckMirrors = true };
            h.Engine.Start();
            var rng = new Random(seed);
            Mirror[] late = null;
            for (int i = 0; i < 400 && !h.Engine.IsOver; i++)
            {
                try { RandomBot.Act(h.Engine, rng); } catch (InvalidOperationException) { }
                h.Settle();
                if (i == 120)   // the seats come back: each gets the snapshot as text
                {
                    late = h.Mirrors.Select((_, s) => { var m = new Mirror(s); m.Load(ViewSnapshot.Parse(h.Filters[s].Snapshot().ToText())); return m; }).ToArray();
                    for (int s = 0; s < late.Length; s++) Assert.AreEqual(h.Mirrors[s].ToSnapshot().ToText(), late[s].ToSnapshot().ToText(), "a mirror from a snapshot equals the running one");
                }
            }
            Assert.IsNotNull(late, "the duel lasted past the moment");
            Assert.IsEmpty(h.Mismatches, string.Join("\n", h.Mismatches));
        }

        [Test]
        public void An_event_and_a_snapshot_survive_being_written_as_text_and_read_back()
        {
            var h = new Harness(true, 5);
            h.Play(5, 250);
            foreach (var line in h.Wire[0].Where(l => !l.StartsWith("turn ")))
                Assert.AreEqual(line, ViewEvent.Parse(line).ToText());
            foreach (var seat in new[] { 0, 1, 2, 3 })
            {
                string text = h.Filters[seat].Snapshot().ToText();
                Assert.AreEqual(text, ViewSnapshot.Parse(text).ToText(), "seat " + seat);
            }
        }

        [Test]
        public void A_card_with_a_name_that_has_awkward_characters_travels_in_text_unharmed()
        {
            var card = new ViewCard { Handle = 7, Zone = "MonsterZone", Seat = 1, Slot = 2, FaceUp = true, Position = "FaceUpAttack", Code = "A:B|C;D,E F", Attack = 1800, Defense = 100, EquippedTo = 3, TurnsLeft = 2, Negated = true, Token = true };
            var back = ViewCard.Parse(card.ToText());
            Assert.AreEqual(card.ToText(), back.ToText());
            Assert.AreEqual("A:B|C;D,E F", back.Code);
            var e = new ViewEvent { Type = "Prompt", Text = "Choose | a; card: yes", Card = card, Options = { "Yes; please", "No|thanks" } };
            e.Cards.Add(card);
            var read = ViewEvent.Parse(e.ToText());
            Assert.AreEqual("Choose | a; card: yes", read.Text);
            CollectionAssert.AreEqual(new[] { "Yes; please", "No|thanks" }, read.Options);
            Assert.AreEqual(e.ToText(), read.ToText());
            Assert.IsTrue(ViewCard.Parse(new ViewCard { Handle = 1 }.ToText()).Masked);
            Assert.Throws<FormatException>(() => ViewEvent.Parse("not|an|event"));
        }
    }
}

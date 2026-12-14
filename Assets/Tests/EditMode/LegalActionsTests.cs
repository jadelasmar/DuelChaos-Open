using System;
using System.Linq;
using DuelChaos.Engine;
using NUnit.Framework;
using Harness = DuelChaos.Tests.ViewFilterTests.Harness;

namespace DuelChaos.Tests
{
    // Hidden information, stop 3: the card menu of a seat as data (LegalActions). A client with no engine draws a button for each entry and sends back the command it names, so the
    // list must say exactly what the engine says: an entry with a reason is refused with that very reason, an entry without one is accepted. The commands here carry handles only.
    public class LegalActionsTests
    {
        [TestCase(false, 1)] [TestCase(false, 2)] [TestCase(false, 3)] [TestCase(false, 4)] [TestCase(true, 1)] [TestCase(true, 2)] [TestCase(true, 3)]
        public void An_entry_with_a_reason_is_refused_with_that_reason_and_an_entry_without_one_is_accepted(bool tag, int seed)
        {
            var h = new Harness(tag, seed);
            h.Engine.Start();
            var rng = new Random(seed * 13 + 1);
            int refused = 0, accepted = 0;
            for (int step = 0; step < 450 && !h.Engine.IsOver; step++)
            {
                var seat = h.Engine.ActiveSeat;
                var list = LegalActions.ForSeat(h.Engine, seat, h.Handles);
                if (h.Engine.PendingPrompt == null)
                {
                    foreach (var entry in list.Where(a => !a.Allowed))
                    {
                        var ex = Assert.Throws<InvalidOperationException>(() => DuelCommand.Of(entry).Apply(h.Engine, h.Handles.CardOf), $"{entry.Label} was listed as refused: {entry.Reason}");
                        Assert.AreEqual(entry.Reason, ex.Message, entry.Label);
                        refused++;
                    }
                    var allowed = list.Where(a => a.Allowed && a.Op != "GoToPhase").ToList();
                    if (allowed.Count > 0 && rng.Next(3) > 0)
                    {
                        var pick = allowed[rng.Next(allowed.Count)];
                        Assert.DoesNotThrow(() => DuelCommand.Of(pick).Apply(h.Engine, h.Handles.CardOf), $"{pick.Label} of {pick.Card} was listed as allowed");
                        accepted++;
                        continue;
                    }
                }
                try { RandomBot.Act(h.Engine, rng); } catch (InvalidOperationException) { }
            }
            Assert.Greater(refused, 100, "the lists contain refused entries");
            Assert.Greater(accepted, 30, "and allowed ones, which were run");
        }

        [Test]
        public void A_seat_that_is_not_to_decide_or_that_is_being_asked_a_question_is_offered_nothing()
        {
            var h = new Harness(false, 5);
            h.Engine.Start();
            Assert.IsNotEmpty(LegalActions.ForSeat(h.Engine, h.Engine.ActiveSeat, h.Handles));
            Assert.IsEmpty(LegalActions.ForSeat(h.Engine, h.Engine.Opponents(h.Engine.ActiveSeat)[0], h.Handles), "it is not their turn");
            h.Engine.DebugAddToHand(h.Engine.ActiveSeat, new Card("Trap", EffectRegistry.Create(new[] { new EffectSpec { block = "NegateAttack", window = "attackDeclared" } }), CardKind.Trap));
            var rng = new Random(1);
            for (int i = 0; i < 300 && h.Engine.PendingPrompt == null; i++) { try { RandomBot.Act(h.Engine, rng); } catch (InvalidOperationException) { } }
            if (h.Engine.PendingPrompt != null) Assert.IsEmpty(LegalActions.ForSeat(h.Engine, h.Engine.ActiveSeat, h.Handles), "a question waits: every action is refused");
        }

        [Test]
        public void A_legal_action_travels_as_text_and_becomes_a_command_that_names_handles()
        {
            var action = new LegalAction { Label = "Attack", Op = "Attack", Card = 123456, Target = 654321, Reason = "It: can't; attack | now." };
            var read = LegalAction.Parse(action.ToText());
            Assert.AreEqual(action.ToText(), read.ToText());
            Assert.AreEqual("It: can't; attack | now.", read.Reason);
            Assert.IsFalse(read.Allowed);
            var command = DuelCommand.Of(read);
            Assert.AreEqual("Attack", command.Op);
            CollectionAssert.AreEqual(new[] { 123456, 654321 }, command.Ids);
            var phase = DuelCommand.Of(new LegalAction { Op = "GoToPhase", N = 3 });
            Assert.AreEqual(0, phase.Ids.Length); Assert.AreEqual(3, phase.N);
            Assert.IsTrue(LegalAction.Parse(new LegalAction { Op = "Set", Card = 5 }.ToText()).Allowed);
            Assert.Throws<FormatException>(() => LegalAction.Parse("a|b"));
        }

        [Test]
        public void A_command_naming_a_handle_that_means_nothing_is_a_refusal_and_not_a_crash()
        {
            var h = new Harness(false, 6);
            h.Engine.Start();
            var ex = Assert.Throws<InvalidOperationException>(() => new DuelCommand { Op = "Set", Ids = new[] { -42 } }.Apply(h.Engine, h.Handles.CardOf));
            StringAssert.Contains("no such card", ex.Message);
        }
    }
}

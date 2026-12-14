using System;
using System.Collections.Generic;
using System.Linq;
using DuelChaos.Engine;
using NUnit.Framework;

namespace DuelChaos.Tests
{
    // Replays: a duel is its setup plus the commands run on it, so a recorded duel must play out again to the identical message log, a
    // command the engine refused must be refused again, and the text file must round-trip. The duels here are seeded random play over plain test cards (no card
    // data is needed, so this runs without Unity); the stored duels of the real decks are the EditMode tests of the game assembly.
    public class ReplayTests
    {
        // A card code of these tests is "m:<level>:<attack>:<defense>"; the name is the code, so the message log shows which card it was.
        private static Card MakeCard(string code)
        {
            var p = code.Split(':');
            return new Card(code, int.Parse(p[1]), int.Parse(p[2]), int.Parse(p[3]));
        }

        private static List<string> Deck(int salt)
        {
            var list = new List<string>();
            for (int i = 0; i < 40; i++) list.Add($"m:{1 + (i * 3 + salt) % 7}:{800 + 100 * ((i * 7 + salt) % 14)}:{600 + 100 * ((i * 5 + salt) % 12)}");
            return list;
        }

        private static ReplayLog Setup(bool tag, int seed)
        {
            var log = new ReplayLog { Tag = tag, Seed = seed, PhaseWindows = seed % 2 == 1, LifePoints = tag ? 16000 : 8000, MinDeckSize = 40, Build = "test-build", Catalog = "test-catalog", RecordedAt = "2026-11-25T12:00:00Z" };
            for (int chair = 0; chair < (tag ? 4 : 2); chair++) log.Seats.Add(new ReplaySeat { Name = "P" + (chair + 1), Main = Deck(chair * 11 + seed) });
            return log;
        }

        // Plays `steps` random actions (and answers every question at random) and records every call. Refused calls are tried on purpose: they are part of the record.
        private static (ReplayLog log, List<string> messages, List<string> refusals) Record(bool tag, int seed, int steps, bool surrenderAtEnd = false)
        {
            var log = Setup(tag, seed);
            var runner = new ReplayRunner(log, MakeCard);
            var engine = runner.Engine;
            var refusals = new List<string>();
            log.Tap(engine, runner.Numbers);
            runner.Start();
            var rng = new Random(seed * 7919 + 13);
            for (int i = 0; i < steps && !engine.IsOver; i++)
            {
                int before = log.Commands.Count;
                log.BeginCall();
                string text = "";
                try { RandomAction(engine, rng); }
                catch (InvalidOperationException refused) { text = refused.Message; }
                if (log.Commands.Count > before) refusals.Add(text);   // one entry for each command that was recorded
            }
            if (surrenderAtEnd && !engine.IsOver)
            {
                log.BeginCall();
                engine.Surrender(engine.Teams[seed % 2]);
                refusals.Add("");
            }
            log.Finish(engine);
            return (log, engine.Log.Select(m => m.ToString()).ToList(), refusals);
        }

        private static void RandomAction(DuelEngine engine, Random rng)
        {
            var prompt = engine.PendingPrompt;
            if (prompt != null)
            {
                switch (prompt.Type)
                {
                    case PromptType.YesNo: engine.AnswerYesNo(rng.Next(2) == 0); return;
                    case PromptType.ChooseOption: engine.AnswerOption(rng.Next(Math.Max(1, prompt.Options.Count))); return;
                    case PromptType.ChoosePosition: engine.AnswerPosition(rng.Next(2) == 0 ? Position.FaceUpAttack : Position.FaceUpDefense); return;
                    default:
                        int count = Math.Min(prompt.Max, prompt.Min + rng.Next(2));
                        int available = prompt.Type == PromptType.ChooseZones ? prompt.Zones.Count : prompt.Cards.Count;
                        engine.AnswerCards(Enumerable.Range(0, available).OrderBy(_ => rng.Next()).Take(Math.Min(count, available)).ToArray());
                        return;
                }
            }
            var seat = engine.ActiveSeat;
            var monsters = seat.Monsters.ToList();
            switch (rng.Next(10))
            {
                case 0: case 1: case 2: case 3:
                    if (seat.Hand.Count > 0) engine.NormalSummon(seat.Hand[rng.Next(seat.Hand.Count)], rng.Next(3) == 0 && monsters.Count > 0 ? monsters.Take(2).ToList() : null);
                    break;
                case 4:
                    if (seat.Hand.Count > 0) engine.Set(seat.Hand[rng.Next(seat.Hand.Count)]);
                    break;
                case 5:
                    if (monsters.Count > 0) engine.ChangePosition(monsters[rng.Next(monsters.Count)]);
                    break;
                case 6:
                case 7:
                    if (engine.CurrentPhase != Phase.Battle) engine.GoToPhase(Phase.Battle);
                    else if (monsters.Count > 0)
                    {
                        var foes = engine.Opponents(seat).SelectMany(o => o.Monsters).ToList();
                        if (foes.Count > 0) engine.Attack(monsters[rng.Next(monsters.Count)], foes[rng.Next(foes.Count)]);
                        else engine.DirectAttack(monsters[rng.Next(monsters.Count)]);
                    }
                    else engine.GoToPhase(Phase.Main2);
                    break;
                case 8: engine.GoToPhase(Phase.Main2); break;
                default: engine.EndTurn(); break;
            }
        }

        private static (List<string> messages, List<string> refusals, ReplayRunner runner) Play(ReplayLog log)
        {
            var runner = new ReplayRunner(log, MakeCard);
            runner.Start();
            var refusals = new List<string>();
            while (!runner.Finished)
            {
                runner.Step(out string refusal);
                refusals.Add(refusal);
            }
            return (runner.Engine.Log.Select(m => m.ToString()).ToList(), refusals, runner);
        }

        [TestCase(false, 1)] [TestCase(false, 2)] [TestCase(false, 3)] [TestCase(false, 4)] [TestCase(false, 5)]
        [TestCase(true, 1)] [TestCase(true, 2)] [TestCase(true, 3)]
        public void A_recorded_duel_plays_out_again_to_the_identical_message_log(bool tag, int seed)
        {
            var (log, messages, _) = Record(tag, seed, 600);
            Assert.Greater(log.Commands.Count, 50, "the random play did something");
            Assert.Greater(messages.Count, 100);
            var (replayed, _, _) = Play(log);
            CollectionAssert.AreEqual(messages, replayed);
        }

        [TestCase(false, 7)] [TestCase(true, 8)]
        public void It_still_does_after_the_file_has_been_written_and_read_back(bool tag, int seed)
        {
            var (log, messages, _) = Record(tag, seed, 400);
            string text = log.ToText();
            var read = ReplayLog.Parse(text, out string problem);
            Assert.IsNotNull(read, problem);
            Assert.AreEqual(text, read.ToText(), "the text round-trips exactly");
            Assert.AreEqual(log.Commands.Count, read.Commands.Count);
            var (replayed, _, _) = Play(read);
            CollectionAssert.AreEqual(messages, replayed);
        }

        [Test]
        public void A_command_the_engine_refused_is_refused_again_for_the_same_reason()
        {
            var (log, _, refusalsWhenRecorded) = Record(false, 11, 500);
            Assert.IsTrue(refusalsWhenRecorded.Any(r => r != ""), "random play makes refused calls");
            var (_, refusalsWhenReplayed, _) = Play(log);
            Assert.AreEqual(refusalsWhenRecorded.Count, log.Commands.Count, "every call, refused or not, is one command");   // (one top-level call at a time)
            CollectionAssert.AreEqual(refusalsWhenRecorded, refusalsWhenReplayed);
        }

        [Test]
        public void A_duel_that_ends_keeps_who_won_and_how_and_the_replay_ends_the_same_way()
        {
            var (log, _, _) = Record(false, 5, 40, surrenderAtEnd: true);
            Assert.AreEqual("Surrender", log.Result);
            Assert.AreEqual(1 - (5 % 2), log.Winner, "the other team wins a surrender");
            var read = ReplayLog.Parse(log.ToText(), out _);
            Assert.AreEqual(log.Winner, read.Winner);
            var (_, _, runner) = Play(read);
            Assert.IsTrue(runner.Engine.IsOver);
            Assert.AreEqual(log.Winner, runner.Engine.Winner.Index);
            Assert.IsTrue(runner.Finished);
        }

        [Test]
        public void The_header_keeps_the_setup_the_build_and_the_chairs()
        {
            var log = Setup(true, 3);
            log.Winner = 1; log.Result = "LifePointsZero"; log.Turns = 12;
            log.Seats[2].Extra = new List<string> { "m:7:2500:2100" };
            log.Seats[0].Name = "Ann|the\nGreat";   // a bar or a line break in a name must not break the file
            var read = ReplayLog.Parse(log.ToText(), out string problem);
            Assert.IsNotNull(read, problem);
            Assert.IsTrue(read.Tag); Assert.AreEqual(3, read.Seed); Assert.AreEqual(16000, read.LifePoints); Assert.AreEqual(40, read.MinDeckSize);
            Assert.AreEqual(log.PhaseWindows, read.PhaseWindows);
            Assert.AreEqual("test-build", read.Build); Assert.AreEqual("test-catalog", read.Catalog); Assert.AreEqual("2026-11-25T12:00:00Z", read.RecordedAt);
            Assert.AreEqual(1, read.Winner); Assert.AreEqual("LifePointsZero", read.Result); Assert.AreEqual(12, read.Turns);
            Assert.AreEqual(4, read.Seats.Count);
            Assert.AreEqual("Ann the Great", read.Seats[0].Name);
            CollectionAssert.AreEqual(log.Seats[1].Main, read.Seats[1].Main);
            CollectionAssert.AreEqual(new[] { "m:7:2500:2100" }, read.Seats[2].Extra);
        }

        [Test]
        public void A_file_that_is_not_a_replay_is_refused_with_a_reason()
        {
            Assert.IsNull(ReplayLog.Parse(null, out string a)); Assert.AreEqual("empty file", a);
            Assert.IsNull(ReplayLog.Parse("hello", out string b)); StringAssert.Contains("not a replay", b);
            Assert.IsNull(ReplayLog.Parse("duelchaos-replay 99\nmode tag\ncommands\n", out string c)); StringAssert.Contains("not a replay", c);
            string good = Setup(false, 1).ToText();
            Assert.IsNull(ReplayLog.Parse(good.Replace("commands\n", ""), out string d)); StringAssert.Contains("no commands", d);
            Assert.IsNull(ReplayLog.Parse(good + "this is not a command\n", out string e)); StringAssert.Contains("not a command", e);
            Assert.IsNull(ReplayLog.Parse(good.Replace("mode normal", "mode tag"), out string f)); StringAssert.Contains("chairs", f);
            Assert.IsNull(ReplayLog.Parse(good.Replace("seed 1", "seed x"), out string g)); StringAssert.Contains("seed", g);
        }

        [Test]
        public void A_command_is_one_line_that_reads_back_as_itself()
        {
            var command = new DuelCommand { Op = "NormalSummon", N = 3, Ids = new[] { 5, 17, 40 } };
            Assert.AreEqual("NormalSummon;3;5,17,40", command.ToLine());
            var read = DuelCommand.Parse(command.ToLine());
            Assert.AreEqual("NormalSummon", read.Op); Assert.AreEqual(3, read.N); CollectionAssert.AreEqual(new[] { 5, 17, 40 }, read.Ids);
            var bare = DuelCommand.Parse("GoToPhase;2;");
            Assert.AreEqual(0, bare.Ids.Length); Assert.AreEqual(2, bare.N);
            Assert.IsNull(DuelCommand.Parse("")); Assert.IsNull(DuelCommand.Parse("a;b;c")); Assert.IsNull(DuelCommand.Parse("a;1")); Assert.IsNull(DuelCommand.Parse("a;1;x"));
        }

        [Test]
        public void An_unknown_command_is_a_refusal_and_not_a_crash()
        {
            var runner = new ReplayRunner(Setup(false, 1), MakeCard);
            runner.Start();
            var command = new DuelCommand { Op = "NoSuchThing" };
            var ex = Assert.Throws<InvalidOperationException>(() => command.Apply(runner.Engine, runner.Numbers));
            StringAssert.Contains("Unknown command", ex.Message);
        }

        [Test]
        public void The_cards_are_numbered_from_the_unshuffled_decks_in_turn_order_so_every_machine_agrees()
        {
            var log = Setup(true, 4);
            var a = new ReplayRunner(log, MakeCard); var b = new ReplayRunner(log, MakeCard);
            Assert.AreEqual(160, a.Numbers.Count);
            for (int i = 0; i < 160; i++) Assert.AreEqual(a.Numbers.At(i).Name, b.Numbers.At(i).Name);
            // seat 0 = 1A, then 2A, 1B, 2B: the first 40 numbers are chair 0's deck, top to bottom
            CollectionAssert.AreEqual(log.Seats[0].Main, Enumerable.Range(0, 40).Select(i => a.Numbers.At(i).Name).ToList());
            CollectionAssert.AreEqual(log.Seats[2].Main, Enumerable.Range(80, 40).Select(i => a.Numbers.At(i).Name).ToList(), "chair 2 is the second seat of team 1: 1B");
        }
    }
}

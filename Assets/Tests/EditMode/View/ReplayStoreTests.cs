using System.IO;
using System.Linq;
using DuelChaos.Engine;
using NUnit.Framework;

namespace DuelChaos.View.Tests
{
    // The saved replays of a device (ReplayStore) and the recorder that makes them (ReplayRecorder): the files, their order, the limit, a damaged file, the build check,
    // and a recorded setup of REAL decks that plays through ReplayRunner. The engine side (identical message log) is in the engine tests (ReplayTests).
    public class ReplayStoreTests
    {
        private string folder;

        [SetUp] public void UseATempFolder() { folder = Path.Combine(Path.GetTempPath(), "duelchaos-replays-" + System.Guid.NewGuid().ToString("N")); ReplayStore.FolderOverride = folder; }

        [TearDown]
        public void Clean()
        {
            ReplayStore.FolderOverride = null;
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
        }

        private static ReplayLog Log(string recordedAt, string winnerName = "A")
        {
            var log = new ReplayLog { Build = BuildIdentity.Current, Catalog = CatalogFingerprint.Current, RecordedAt = recordedAt, Seed = 5, LifePoints = 8000, Result = "Surrender", Winner = 1 };
            log.Seats.Add(new ReplaySeat { Name = winnerName }); log.Seats.Add(new ReplaySeat { Name = "B" });
            log.Commands.Add(new DuelCommand { Op = "Surrender", N = 0 });
            return log;
        }

        [Test]
        public void A_saved_replay_is_listed_and_reads_back()
        {
            Assert.IsEmpty(ReplayStore.List(), "no folder yet: nothing, not an error");
            string path = ReplayStore.Save(Log("2026-11-25T10:00:00Z"));
            Assert.IsTrue(File.Exists(path));
            StringAssert.EndsWith(".replay", path);
            var entry = ReplayStore.List().Single();
            Assert.AreEqual(path, entry.Path);
            Assert.IsNotNull(entry.Log, entry.Problem);
            Assert.AreEqual("Surrender", entry.Log.Result);
            Assert.AreEqual(1, entry.Log.Commands.Count);
        }

        [Test]
        public void The_newest_replay_comes_first_and_two_in_the_same_second_both_stay()
        {
            ReplayStore.Save(Log("2026-11-25T10:00:00Z", "old"));
            ReplayStore.Save(Log("2026-11-26T10:00:00Z", "new"));
            ReplayStore.Save(Log("2026-11-26T10:00:00Z", "new2"));
            var names = ReplayStore.List().Select(e => e.Log.Seats[0].Name).ToList();
            Assert.AreEqual(3, names.Count);
            Assert.AreEqual("old", names[2], "the oldest is last");
            CollectionAssert.AreEquivalent(new[] { "new", "new2" }, names.Take(2));
        }

        [Test]
        public void Only_the_newest_thirty_are_kept()
        {
            for (int i = 0; i < ReplayStore.Keep + 5; i++) ReplayStore.Save(Log($"2026-11-{1 + i / 24:00}T{i % 24:00}:00:00Z", "g" + i));
            var all = ReplayStore.List();
            Assert.AreEqual(ReplayStore.Keep, all.Count);
            Assert.AreEqual("g" + (ReplayStore.Keep + 4), all[0].Log.Seats[0].Name, "the newest is kept");
            Assert.IsFalse(all.Any(e => e.Log.Seats[0].Name == "g0"), "the oldest went");
        }

        [Test]
        public void A_damaged_file_is_listed_with_its_problem_and_can_be_deleted()
        {
            Directory.CreateDirectory(folder);
            string bad = Path.Combine(folder, "29990101-000000.replay");
            File.WriteAllText(bad, "this is not a replay");
            var entry = ReplayStore.List().Single();
            Assert.IsNull(entry.Log);
            StringAssert.Contains("not a replay", entry.Problem);
            Assert.IsTrue(ReplayStore.Delete(bad));
            Assert.IsEmpty(ReplayStore.List());
            Assert.IsTrue(ReplayStore.Delete(bad), "deleting what is already gone is fine");
        }

        [Test]
        public void A_replay_plays_only_on_the_build_and_the_card_set_that_recorded_it()
        {
            var log = Log("2026-11-25T10:00:00Z");
            Assert.AreEqual("", ReplayStore.WhyNot(log));
            log.Build = "another";
            StringAssert.Contains("another version", ReplayStore.WhyNot(log));
            log.Build = BuildIdentity.Current; log.Catalog = "another";
            StringAssert.Contains("card set", ReplayStore.WhyNot(log));
            Assert.IsNotEmpty(ReplayStore.WhyNot(null));
        }

        [Test]
        public void The_recorder_saves_the_finished_duel_once_with_who_won()
        {
            using (var account = TempDecks.WithStarterDecks())
            {
                var recorder = new ReplayRecorder(DuelMode.Normal, account.Setup(0, 1), 5);
                recorder.Add(new DuelCommand { Op = "Surrender", N = 1 });
                var runner = new ReplayRunner(recorder.Log, CardFactory.FromCode);
                runner.Start();
                runner.RunToEnd();
                string path = recorder.Finish(runner.Engine);
                Assert.IsTrue(File.Exists(path));
                Assert.AreEqual("", recorder.Finish(runner.Engine), "a second Finish saves nothing");
                recorder.Add(new DuelCommand { Op = "GoToPhase" });
                Assert.AreEqual(1, recorder.Log.Commands.Count, "nothing is added after the end");
                var entry = ReplayStore.List().Single();
                Assert.AreEqual(0, entry.Log.Winner, "team 2 surrendered, so team 1 won");
                Assert.AreEqual("Surrender", entry.Log.Result);
            }
        }

        // ---- unparked (Part 3) ----
        [Test]
        public void The_recorder_keeps_the_setup_of_real_decks_and_the_runner_plays_it()
        {
            using (var account = TempDecks.WithStarterDecks())
            {
                var setup = account.Setup(0, 1, 2, 0);   // (three starter decks: the first one twice)
                setup.Seats[1].Player = "Guest";
                var recorder = new ReplayRecorder(DuelMode.Tag, setup, 77);
                var log = recorder.Log;
                Assert.IsTrue(log.Tag); Assert.AreEqual(77, log.Seed); Assert.AreEqual(16000, log.LifePoints);
                Assert.AreEqual(4, log.Seats.Count);
                Assert.AreEqual("Guest", log.Seats[1].Name, "a player's name wins over the deck's");
                Assert.AreEqual(setup.Seats[0].Name, log.Seats[0].Name);
                CollectionAssert.AreEqual(setup.Seats[2].Main, log.Seats[2].Main);
                Assert.AreEqual(BuildIdentity.Current, log.Build);

                recorder.Add(new DuelCommand { Op = "Surrender", N = 0 });
                var runner = new ReplayRunner(log, CardFactory.FromCode);
                runner.Start();
                Assert.Greater(runner.Numbers.Count, 100, "the cards of four real decks");
                runner.RunToEnd();
                Assert.IsTrue(runner.Engine.IsOver);
                Assert.AreEqual(1, runner.Engine.Winner.Index, "team 1 surrendered, so team 2 won");
            }
        }

    }
}

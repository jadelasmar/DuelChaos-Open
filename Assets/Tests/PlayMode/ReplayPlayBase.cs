#if UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Linq;
using DuelChaos.Engine;
using UnityEngine;

namespace DuelChaos.View.PlayTests
{
    // What the replay tests of the real duel scene share (ReplayPlayTests: the behaviour; ReplayPlayScreenshots: the pictures): a duel of the fake account's real decks recorded by
    // seeded random play on the engine, saved in a temp folder, and played back by the duel screen.
    public abstract class ReplayPlayBase : LookPlayBase
    {
        protected string ReplayFolder;

        [NUnit.Framework.SetUp] public void UseATempFolder() { ReplayFolder = Path.Combine(Path.GetTempPath(), "duelchaos-replayplay-" + Guid.NewGuid().ToString("N")); ReplayStore.FolderOverride = ReplayFolder; }

        [NUnit.Framework.TearDown]
        public void CleanUp()
        {
            ReplayStore.FolderOverride = null;
            DuelController.PendingReplay = null;
            HudView.ReplayBar = false;
            StartScreens.Open = StartScreen.None;
            if (Directory.Exists(ReplayFolder)) Directory.Delete(ReplayFolder, true);
        }

        // Seeded random play of the account's two decks, every call recorded; stops when the duel ends or after `steps` calls.
        protected static ReplayLog RecordDuel(TempDecks account, int seed, int steps)
        {
            var recorder = new ReplayRecorder(DuelMode.Normal, account.Setup(0, 1), seed);
            var log = recorder.Log;
            var runner = new ReplayRunner(log, CardFactory.FromCode);
            var engine = runner.Engine;
            log.Tap(engine, runner.Numbers);
            runner.Start();
            var rng = new System.Random(seed);
            for (int i = 0; i < steps && !engine.IsOver; i++)
            {
                log.BeginCall();
                try { RandomAction(engine, rng); } catch (InvalidOperationException) { }
            }
            if (!engine.IsOver) { log.BeginCall(); engine.Surrender(engine.Teams[1]); }
            log.Finish(engine);
            return log;
        }

        private static void RandomAction(DuelEngine engine, System.Random rng)
        {
            var prompt = engine.PendingPrompt;
            if (prompt != null)
            {
                switch (prompt.Type)
                {
                    case PromptType.YesNo: engine.AnswerYesNo(rng.Next(2) == 0); return;
                    case PromptType.ChooseOption: engine.AnswerOption(rng.Next(Math.Max(1, prompt.Options.Count))); return;
                    case PromptType.ChoosePosition: engine.AnswerPosition(Position.FaceUpAttack); return;
                    default:
                        int available = prompt.Type == PromptType.ChooseZones ? prompt.Zones.Count : prompt.Cards.Count;
                        engine.AnswerCards(Enumerable.Range(0, available).OrderBy(_ => rng.Next()).Take(Math.Min(prompt.Min, available)).ToArray());
                        return;
                }
            }
            var seat = engine.ActiveSeat;
            var monsters = seat.Monsters.ToList();
            switch (rng.Next(8))
            {
                case 0: case 1: case 2:
                    var summonable = seat.Hand.Where(c => c.Kind == CardKind.Monster).ToList();
                    if (summonable.Count > 0) engine.NormalSummon(summonable[rng.Next(summonable.Count)], null);
                    break;
                case 3:
                    if (seat.Hand.Count > 0) engine.Set(seat.Hand[rng.Next(seat.Hand.Count)]);
                    break;
                case 4:
                    if (seat.Hand.Count > 0) engine.Activate(seat.Hand[rng.Next(seat.Hand.Count)]);
                    break;
                case 5:
                    if (engine.CurrentPhase != Phase.Battle) engine.GoToPhase(Phase.Battle);
                    else if (monsters.Count > 0)
                    {
                        var foes = engine.Opponents(seat).SelectMany(o => o.Monsters).ToList();
                        if (foes.Count > 0) engine.Attack(monsters[rng.Next(monsters.Count)], foes[rng.Next(foes.Count)]);
                        else engine.DirectAttack(monsters[rng.Next(monsters.Count)]);
                    }
                    break;
                default: engine.EndTurn(); break;
            }
        }

        protected IEnumerator BootReplay(ReplayLog log, bool compact)
        {
            DuelController.PendingReplay = log;
            DuelController.PendingSetup = ReplayStore.SetupOf(log);
            DuelController.StartMode = log.Tag ? DuelMode.Tag : DuelMode.Normal;
            DuelController.EffectsEnabled = true;   // a replay is watched with its effects
            DuelController.SkipOpeningDeal = true;
            yield return Boot(compact, -1);
        }

        protected static IEnumerator WaitForPosition(DuelController controller, int position, float seconds = 40f)
        {
            float end = Time.realtimeSinceStartup + seconds;
            while (Time.realtimeSinceStartup < end && controller.ReplayPosition < position && !controller.ReplayEnded) yield return null;
        }
    }
}
#endif

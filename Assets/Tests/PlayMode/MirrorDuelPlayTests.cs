#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using DuelChaos.Engine;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace DuelChaos.View.PlayTests
{
    // Hidden information, stop 4: the real duel screen drawn from a mirror and nothing else. A MirrorDuelSession (the server in the same process,
    // the opponent a random bot) feeds it ViewEvent text; the screen has no DuelEngine at all (LiveEngine is null). The test plays a real duel through the screen's own Send
    // (the path of a tap) and, after every action, the shadow the screen reads must hold what the server holds.
    public class MirrorDuelPlayTests : LookPlayBase
    {
        private MirrorDuelSession session;

        [TearDown] public void ClearMirror() { DuelController.MirrorFactory = null; session = null; }

        [UnityTest]
        public IEnumerator ADuelPlayedThroughTheScreenFromAMirrorKeepsTheShadowEqualToTheServer()
        {
            DuelController.MirrorFactory = (mode, setup, seed) => session = new MirrorDuelSession(mode, setup, seed);
            ScreenMetrics.CompactOverride = false;
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Duel1v1.unity", new LoadSceneParameters(LoadSceneMode.Single));
            yield return Frames(3);
            Controller = UnityEngine.Object.FindFirstObjectByType<DuelController>();
            Assert.IsNotNull(session, "the screen asked for a mirror session");
            Assert.IsNull(Controller.LiveEngine, "the screen holds no engine");
            Assert.IsInstanceOf<ShadowDuel>(Controller.Engine);
            Assert.AreSame(session.Shadow.Me, Controller.Viewer);
            yield return Frames(5);

            var rng = new System.Random(5);
            int sent = 0;
            for (int i = 0; i < 90 && !session.Server.IsOver; i++)
            {
                Act(rng, ref sent);
                yield return Frames(2);
                float end = Time.realtimeSinceStartup + 5f;
                while (Controller.EffectsBusy && Time.realtimeSinceStartup < end) yield return null;
                SameAsServer($"after action {i}");
            }
            Assert.Greater(sent, 40, "the player acted");
            Assert.Greater(session.Server.TurnNumber, 2, "the bot played turns of its own");
            Assert.IsTrue(CardViews(true) > 0, "the screen shows cards");
        }

        // The card pictures on the board and in the hand of the screen, face-up or all.
        private static int CardViews(bool any) => UnityEngine.Object.FindObjectsByType<CardView>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).Count(v => v.Card != null && (any || v.FaceUp));

        private void SameAsServer(string where)
        {
            var server = session.Server; var shadow = session.Shadow;
            Assert.AreEqual(server.TurnNumber, shadow.TurnNumber, where + ": turn");
            Assert.AreEqual(server.CurrentPhase, shadow.CurrentPhase, where + ": phase");
            Assert.AreEqual(server.IsOver, shadow.IsOver, where + ": over");
            for (int t = 0; t < 2; t++) Assert.AreEqual(server.Teams[t].LifePoints, shadow.Teams[t].LifePoints, where + ": life");
            for (int s = 0; s < server.TurnOrder.Count; s++)
            {
                var a = server.TurnOrder[s]; var b = shadow.TurnOrder[s];
                Assert.AreEqual(a.Hand.Count, b.Hand.Count, where + ": hand " + s);
                Assert.AreEqual(a.Deck.Count, b.Deck.Count, where + ": deck " + s);
                Assert.AreEqual(a.Graveyard.Count, b.Graveyard.Count, where + ": graveyard " + s);
                Assert.AreEqual(a.Banished.Count, b.Banished.Count, where + ": banished " + s);
                Assert.AreEqual(a.Monsters.Count(), b.Monsters.Count(), where + ": monsters " + s);
                Assert.AreEqual(a.SpellTrapZones.Count(c => c != null), b.SpellTrapZones.Count(c => c != null), where + ": spells " + s);
            }
            foreach (var card in shadow.Me.Hand) StringAssert.DoesNotContain("?", card.Name, where + ": my own hand is named");
            foreach (var card in shadow.TurnOrder[1].Hand) Assert.IsNull(card.Code, where + ": the opponent's hand is hidden");
        }

        // One thing a player may do now, through the screen's own Send: answer the question, or a summon, a set, an activation, an attack, a phase, the end of the turn.
        private void Act(System.Random rng, ref int sent)
        {
            var shadow = session.Shadow; var me = shadow.Me;
            var prompt = shadow.PendingPrompt;
            if (prompt != null)
            {
                if (prompt.Seat != me) return;
                sent++;
                switch (prompt.Type)
                {
                    case PromptType.YesNo: { bool yes = rng.Next(2) == 0; Controller.Send(a => a.AnswerYesNo(yes)); return; }
                    case PromptType.ChooseOption: { int pick = rng.Next(Math.Max(1, prompt.Options.Count)); Controller.Send(a => a.AnswerOption(pick)); return; }
                    case PromptType.ChoosePosition: Controller.Send(a => a.AnswerPosition(Position.FaceUpAttack)); return;
                    default:
                    {
                        int available = prompt.Type == PromptType.ChooseZones ? prompt.Zones.Count : prompt.Cards.Count;
                        var indices = Enumerable.Range(0, available).OrderBy(_ => rng.Next()).Take(Math.Min(prompt.Min, available)).ToArray();
                        Controller.Send(a => a.AnswerCards(indices));
                        return;
                    }
                }
            }
            if (shadow.ActiveSeat != me) return;
            var options = new List<Action<IDuelActions>>();
            foreach (var card in me.Hand.ToList())
            {
                var c = card;
                if (c.Kind == CardKind.Monster)
                {
                    if (shadow.CheckNormalSummon(c) == null) options.Add(a => a.NormalSummon(c));
                    if (shadow.CheckSet(c) == null) options.Add(a => a.Set(c));
                }
                else if (c.Kind == CardKind.Trap || c.Kind == CardKind.CounterTrap) { if (shadow.CheckSet(c) == null) options.Add(a => a.Set(c)); }
                else if (shadow.CheckActivate(c) == null) options.Add(a => a.Activate(c));
            }
            foreach (var monster in me.Monsters.ToList())
            {
                var m = monster;
                foreach (var foe in shadow.OpposingTeam(me.Team).Monsters.ToList())
                {
                    var f = foe;
                    if (shadow.CheckAttack(m, f) == null) options.Add(a => a.Attack(m, f));
                }
                if (shadow.CheckDirectAttack(m) == null) options.Add(a => a.DirectAttack(m));
            }
            foreach (var phase in new[] { Phase.Battle, Phase.Main2 })
            {
                var p = phase;
                if (shadow.CanGoToPhase(p, out _)) options.Add(a => a.GoToPhase(p));
            }
            if (rng.Next(5) == 0 || options.Count == 0) { sent++; Controller.Send(a => a.EndTurn()); return; }
            sent++;
            Controller.Send(options[rng.Next(options.Count)]);
        }
    }
}
#endif

using DuelChaos.Engine;
using UnityEngine;

namespace DuelChaos.View
{
    // Play again in a LAN or online game: the finished duel leaves the screen and the players are back in the room, on the same session (nobody reconnects, the
    // chairs, names and decks stay, the online room code stays). The host starts the next duel from the room like the first one.
    public partial class DuelController
    {
        // A duel of a network game (this machine sits at one chair), as opposed to hot-seat.
        private bool NetworkDuel => LocalTurnIndex >= 0 && NetSession.Current != null;

        // The duel screen goes and the menu state comes back with the room: no board, HUD, effects or prompts exist any more, no engine, nothing runs per frame.
        // What the next duel needs from the controller is put back to how a new controller has it.
        private void ReturnToRoom()
        {
            var session = NetSession.Current;
            if (session == null || Engine == null) return;
            session.RoundReset -= ReturnToRoom;
            sync?.Detach();
            sync = null;
            recorder = null;

            ClearSelection();
            SetHoveredCard(null);
#if DEVTOOLS || UNITY_EDITOR
            var debug = GetComponent<DebugPanel>();
            if (debug != null) DestroyImmediate(debug);
            var stats = GetComponent<DevStatsOverlay>();
            if (stats != null) DestroyImmediate(stats);
#endif
            banner?.FinishAll();
            fx.FinishAll();
            StopAllCoroutines();
            Ui.Clear(screen);
            backdropRect.SetParent(null, false);
            Destroy(backdropRect.gameObject);
            screen.localScale = Vector3.one;
            ResetDuelState();
            postFx?.Apply(false, Camera.main);   // (no bloom in the menu state)
            var canvas = screen.GetComponentInParent<Canvas>();
            if (canvas != null) canvas.renderMode = RenderMode.ScreenSpaceOverlay;

            EnterMenuState();
            var room = LanLobbyView.Current;
            if (room != null && room.Session == session) room.ReopenRoom();
            else new LanLobbyView(screen, Begin, session);
        }

        private void ResetDuelState()
        {
            LiveEngine = null; mirrorSession = null;
            board = null; hud = null; prompts = null; menu = null; pile = null; fx = null; spell = null; banner = null;
            boardTilt = fxTilt = null; boardBackdrop = null; backdropRect = null;
            inbox.Clear();
            openingShown.Clear();
            lastLife.Clear();
            pendingToasts.Clear();
            selected = null; choosingTarget = false; chainResolving = false;
            duelStarted = false; openingDeal = false; animating = false; quiet = false;
            standbyHold = false; pauseUntil = 0; wasWaiting = false;
            yourTurnPending = false; pendingEnd = null; drawsInFlight.Clear(); rushUntil = 0;
            shownPhase = Phase.Main1; inBattle = false; lastTurnChange = -10; lastImpact = -10;
            lastActing = null; lastStats = 0; lastLifeDelta = 0;
        }
    }
}

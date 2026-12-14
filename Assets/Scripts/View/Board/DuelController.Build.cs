using DuelChaos.Engine;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DuelChaos.View
{
    // Builds every view of the duel screen and wires their callbacks to the controller.
    public partial class DuelController
    {
        // Builds every view of the duel screen for the current screen shape (back to front). Begin calls it when a duel starts; RebuildScreen calls it again when
        // the shape changes, so nothing here may depend on the first call.
        private void BuildScreen()
        {
            PrepareScreen();
            var metrics = builtMetrics;
            // Build the screen (back to front). Clicking empty background closes menus.
            // Full-bleed layer behind the screen root: the backdrop reaches every edge of the canvas, also the strips a notch or a
            // wider window leaves outside the safe area. Only the controls (the root) stay inside it.
            var canvasRect = (RectTransform)screen.parent;
            var backdrop = backdropRect = Ui.Rect(canvasRect, "Backdrop").Fill();
            backdrop.SetSiblingIndex(0);
            boardBackdrop = new BackdropView(backdrop, metrics.Compact, metrics.InsetLeft + HudView.LeftWidth);   // the lowest object: base, glows, cracks, vignette (takes no click)
            var background = Ui.Image(backdrop, "Background", Color.clear);   // above it, the catcher of clicks on empty space
            background.rectTransform.Fill();
            Ui.OnClick(background.gameObject, ClearSelection);

            // The board is made for what is left of the safe width after the left column (the same on a phone and a desktop), and the whole safe height.
            HudView.Compact = metrics.Compact;
            HudView.CanvasWidth = metrics.SafeWidth;
            float boardLeft = HudView.LeftWidth, boardWidth = HudView.BoardWidthFor(HudView.CanvasWidth);
            // The board and its effects sit in two containers that are tilted back (Jad, 2026-10-25: a 3D look). The tilt needs a perspective camera,
            // so the canvas renders through the main camera; the HUD, the prompts and the menus stay flat.
            UseTiltCamera();
            boardTilt = Ui.Rect(screen, "BoardTilt").Fill();
            // (the tilt scales about the bottom edge, below the middle of the board, so a side panel does not push the board off to one side)
            var tiltPivot = new Vector2((boardLeft + boardWidth / 2) / metrics.SafeWidth, 0);
            boardTilt.pivot = tiltPivot;
            var boardFlat = Ui.Rect(screen, "BoardFlat").Fill();   // the top hands and the Field slots: flat, above the tilted board, under the HUD
            board = new BoardView(boardTilt, cardPrefab, boardLeft, boardWidth, metrics.SafeHeight, boardBackdrop, boardFlat);
            hud = new HudView(screen);
            fxTilt = Ui.Rect(screen, "FxTilt").Fill();
            fxTilt.pivot = tiltPivot;
            fx = new FxView(fxTilt, cardPrefab, this);
            fx.ShakeRoot = screen;   // what a shake moves
            spell = new SpellTrapFx(fx, SpotOf, seat => fx.Local(hud.LifeCentre(seat.Team)), card => board.ViewOf(card),
                                    () => Engine?.PendingPrompt, () => hoveredCard);
            banner = new BannerView(fx, Ui.Rect(screen, "Banners").Fill(), theme);   // under the prompts (created before them)
            menu = new ActionMenu(screen, WhyNot);
            pile = new PileView(screen, cardPrefab, boardLeft, boardWidth);   // before the prompts: the prompts stay above it
            pile.CardHovered = Hover;
            prompts = new PromptView(screen, cardPrefab, Send, boardLeft, boardWidth, card => board.ViewOf(card) != null ? (RectTransform)board.ViewOf(card).transform : null);
            prompts.CentreLine = () => board.CentreY;
#if DEVTOOLS || UNITY_EDITOR
            if (Debug.isDebugBuild)
            {
                gameObject.AddComponent<DebugPanel>().Build(screen, hud.DevStrip, this);
                gameObject.AddComponent<DevStatsOverlay>().Build(screen, () => postFx != null && postFx.On);
            }
#endif
            releaseLab = null;
            if (IsTestLab && Lab == null) releaseLab = new CardLab(screen, new ToolMenu(screen, hud.DevStrip, "LAB", 2), 0, this);   // a build without the DEV list

            // The menu (gear button): animation speed, show log, surrender (with a confirmation).
            showLog = GameSettings.ShowLog;
            sound = GameSettings.Sound;
            ApplyMenuSettings();
            hud.GearButton.onClick.AddListener(hud.ToggleMenu);
            hud.Settings.Changed = ApplyMenuSettings;   // speed, bloom, reduce-fx and ask-to-respond are handled by the panel itself
            hud.Settings.LogItem.onClick.AddListener(() =>
            {
                showLog = !showLog;
                GameSettings.ShowLog = showLog;
                ApplyMenuSettings();
            });
            hud.Settings.SoundItem.onClick.AddListener(() =>
            {
                sound = !sound;
                GameSettings.Sound = sound;
                ApplyMenuSettings();
            });
            hud.Settings.SurrenderItem.onClick.AddListener(() => { hud.CloseMenu(); hud.ShowSurrenderConfirm(true); });
            hud.SurrenderCancel.onClick.AddListener(() => hud.ShowSurrenderConfirm(false));
            hud.SurrenderYes.onClick.AddListener(() => { hud.ShowSurrenderConfirm(false); Send(e => e.Surrender(Viewer.Team)); });
            hud.ExpandLogButton.onClick.AddListener(() => hud.SetLogExpanded(!hud.LogExpanded));

            board.CardClicked = OnCardClicked;
            board.CardHovered = Hover;
            board.TargetTag = card => ForecastFor(card)?.Short;
            board.ZoneHovered = ZoneHover;
            board.ZoneUnhovered = () => SetHoveredCard(null);
            board.ZoneClicked = OnZoneClicked;
            board.ShowAllHands = IsReplay;
            board.FoeHandHovered = FoeHandHover;
            hud.TurnName = names.TurnName;   // the turn box names the player on turn: their name, else their deck, else "Player n"
            prompts.SeatName = SeatName;
            prompts.CardHovered = Hover;
            prompts.Notice = text => hud.Toast(text);
            prompts.NamePreview = card => hud.ShowInViewer(CardInfo(card, "DECLARE", theme.focus, null));   // Name declaration: the tapped name, before it is declared
            prompts.PicksChanged = () => dirty = true;
            prompts.SetNetworkEnd(NetworkDuel);
            if (IsReplay) WireReplayBar();
            prompts.LeaveButton.onClick.AddListener(() => NetSession.Current?.Leave(null));   // the session ends and the menu opens, as before
            prompts.EndButton.onClick.AddListener(() =>
            {
                if (NetworkDuel) { NetSession.Current.PlayAgain(); return; }   // back to the room: the same session (ReturnToRoom runs when the host has reset it)
                AudioLibrary.Play(AudioEvents.SceneChange);   // the screen changes to a new duel
                SceneManager.LoadScene(SceneManager.GetActiveScene().name);
            });
            for (int i = 0; i < hud.PhaseButtons.Length; i++)
            {
                var phase = (Phase)i;
                hud.PhaseButtons[i].onClick.AddListener(() => PhaseButton(phase));
            }
            hud.FoeLifePanel.Clicked = () =>
            {
                if (!choosingTarget) return;
                var attacker = selected;
                ClearSelection();
                Send(e => e.DirectAttack(attacker));
            };
        }
    }
}

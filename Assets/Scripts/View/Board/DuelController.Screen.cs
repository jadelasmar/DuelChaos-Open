using UnityEngine;
using UnityEngine.UI;

namespace DuelChaos.View
{
    // The screen for the current shape: rebuilding it when the window changes, the tilted board camera and bloom.
    public partial class DuelController
    {
        private RectTransform boardTilt, fxTilt;
        private ScreenMetrics builtMetrics;   // the screen shape the views were laid out for
        private readonly ShapeSettle shapeSettle = new ShapeSettle();
        private int builtTuning = LayoutTuning.Version;   // the LayoutTuning.Version the views were laid out with
        private const float TuningRest = 0.15f;           // seconds an edit of the asset must rest before the screen is built again (a slider drag changes it every frame)
        private RectTransform backdropRect;
        private BackdropView boardBackdrop;

        // The Screen root is the safe area in canvas units: as wide and as tall as the screen allows (a window wider than 16:9 has more width, a taller one
        // more height), shifted off a notch. Menus and the duel both lay out on it; the shared statics (HudView.Compact, CanvasWidth) are set here.
        private void PrepareScreen()
        {
            var metrics = ScreenMetrics.Current;
            var scaler = screen.GetComponentInParent<CanvasScaler>();
            if (scaler != null) scaler.referenceResolution = ScreenMetrics.ReferenceResolution(metrics.Compact);
            screen.sizeDelta = new Vector2(metrics.SafeWidth, metrics.SafeHeight);
            screen.anchoredPosition = new Vector2(metrics.ShiftX, metrics.ShiftY);
            builtMetrics = metrics;
            builtTuning = LayoutTuning.Version;
            HudView.Compact = metrics.Compact;
            HudView.CanvasWidth = metrics.SafeWidth;
            TouchSlop.Apply();
        }

        // The window changed shape while a duel runs (the Game view resized, a phone turned, split-screen, a new safe area). Once the shape has settled and
        // the screen is idle (no effect plays, no question fades out) the views are built again; until then the whole screen is scaled evenly to fit, so
        // nothing is stretched or cut off. (The menu state does the same in MenuScreen, by reloading the scene: its screens live in statics.)
        private void FollowScreenSize()
        {
            var now = ScreenMetrics.Current;
            if (now.SameLayoutAs(builtMetrics))
            {
                screen.localScale = Vector3.one;
                shapeSettle.Reset();
                // LayoutTuning edited while playing (Editor only: Version never changes in a build): build again once the edit has rested and the screen is idle.
                if (builtTuning != LayoutTuning.Version && Time.realtimeSinceStartup - LayoutTuning.ChangedAt > TuningRest && ScreenIdle) RebuildScreen();
                return;
            }
            float fit = Mathf.Min(now.SafeWidth / builtMetrics.SafeWidth, now.SafeHeight / builtMetrics.SafeHeight);
            screen.localScale = new Vector3(fit, fit, 1);
            if (shapeSettle.Settled(now, Time.unscaledTime) && ScreenIdle) RebuildScreen();
        }

        // No effect plays and no question fades. Queued messages may wait (a Standby pause holds them): the queue lives in the controller, not in the views.
        private bool ScreenIdle => !animating && !prompts.IsClosing;

        // Throws the views away and builds them again for the current shape. The engine, the queue and the settings stay; what the views alone knew (the
        // log, the end screen) is carried over, and the next Refresh draws the board again.
        private void RebuildScreen()
        {
            ClearSelection();
            SetHoveredCard(null);
            var oldHud = hud;
            var oldPrompts = prompts;
#if DEVTOOLS || UNITY_EDITOR
            var debug = GetComponent<DebugPanel>();
            if (debug != null) DestroyImmediate(debug);   // (Destroy would leave it on the object until the end of the frame, next to the new one)
            var stats = GetComponent<DevStatsOverlay>();
            if (stats != null) DestroyImmediate(stats);
#endif
            banner?.FinishAll();
            fx.FinishAll();   // what still plays (a number, a flash, a shake) jumps to its end and goes back to its pool before its views go
            StopAllCoroutines();   // banners and small tweens of the old views; the one thing they still owed is the end screen (below)
            Ui.Clear(screen);
            backdropRect.SetParent(null, false);
            Destroy(backdropRect.gameObject);
            screen.localScale = Vector3.one;
            BuildScreen();
            hud.CopyLogFrom(oldHud);
            prompts.RestoreFrom(oldPrompts);
            if (pendingEnd.HasValue) { prompts.ShowEnd(pendingEnd.Value.title, pendingEnd.Value.reason); pendingEnd = null; }
            hud.PlacePhaseBar(board.Width);
            if (IsTag) board.SetLayout(BoardLayout.TwoVsTwo(board.Width, board.Height));
            if (IsTestLab) Lab?.Enter();
            shapeSettle.Reset();
            dirty = true;
        }

        // Screen Space - Camera with a perspective camera: with nothing tilted it looks exactly like the overlay canvas (the canvas is fitted to the view).
        // The camera that renders the canvas is also the one the pointer maths needs (Ui.PointerCamera).
        // Post-processing (bloom) only reaches what a camera draws, so a flat phone board with bloom on is drawn by the camera too, orthographic (no
        // perspective without a tilt); without bloom it stays an overlay canvas (no camera pass).
        private void UseTiltCamera()
        {
            var canvas = screen.GetComponentInParent<Canvas>();
            var cam = Camera.main;
            Ui.PointerCamera = null;
            if (canvas == null || cam == null) return;
            if (!PostFxSettings.CanvasNeedsCamera(tiltOff, BloomActive))
            {
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                return;
            }
            cam.orthographic = tiltOff;
            cam.fieldOfView = BoardTilt.FieldOfView;
            cam.transform.position = Vector3.zero;
            cam.transform.rotation = Quaternion.identity;
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = cam;
            canvas.planeDistance = BoardTilt.PlaneDistance;
            Ui.PointerCamera = cam;
        }

        // Tests keep the flat board (the tilt moves every zone on the screen). A phone tilts like the desktop.
        private bool tiltOff => !EffectsEnabled;

        // ---------------- Bloom (PostFxSettings) ----------------
        private PostFxView postFx;
        private bool BloomActive => PostFxSettings.BloomActive(PostFxSettings.BloomSetting(HudView.Compact), ResponseSettings.ReduceFx, EffectsEnabled);

        private void ApplyBloom()
        {
            if (postFx == null) postFx = new PostFxView(transform);
            bool on = BloomActive;
            postFx.Apply(on, Camera.main);
            UseTiltCamera();   // the canvas is drawn by the camera while bloom runs (and the tilt needs it anyway)
        }

        // The inputs of the last ApplyTilt: it runs every frame but only works again when the screen shape, the layout or the tilt changed.
        private BoardLayout tiltLayout;
        private float tiltDegrees = float.NaN, tiltCanvasHeight, tiltInsetTop, tiltInsetBottom, tiltBoardWidth, tiltBoardHeight;

        private void ApplyTilt()
        {
            if (boardTilt == null || board == null) return;
            float tilt = tiltOff ? 0 : theme.board.tilt;
            var layout = board.Layout;
            if (layout == tiltLayout && tilt == tiltDegrees && builtMetrics.Height == tiltCanvasHeight && builtMetrics.InsetTop == tiltInsetTop
                && builtMetrics.InsetBottom == tiltInsetBottom && board.Width == tiltBoardWidth && board.Height == tiltBoardHeight) return;
            tiltLayout = layout; tiltDegrees = tilt; tiltCanvasHeight = builtMetrics.Height; tiltInsetTop = builtMetrics.InsetTop;
            tiltInsetBottom = builtMetrics.InsetBottom; tiltBoardWidth = board.Width; tiltBoardHeight = board.Height;
            // The tilt shrinks the far rows and leaves a gap under the Field slots: the board grows until its top clears them (Jad, 2026-10-26).
            float scale = BoardTilt.FitScale(tilt, builtMetrics.Height, builtMetrics.InsetTop, builtMetrics.InsetBottom, board.Height,
                                             layout.ContentTop, layout.FieldBottomClearance, layout.ContentWidth, board.Width);
            var rotation = Quaternion.Euler(tilt, 0, 0);
            var size = new Vector3(scale, scale, 1);
            boardTilt.localRotation = rotation;
            fxTilt.localRotation = rotation;
            boardTilt.localScale = size;
            fxTilt.localScale = size;
        }
    }
}

using PrimeTween;
using UnityEngine;
using UnityEngine.UI;

namespace DuelChaos.View
{
    // The board art of the main menu and its states. Still at rest; a change of state runs ONE short tween between two BoardPoses and then stops, so an idle menu costs
    // nothing. Three layers (the zone fills, the lines, the hand) travel at their own speeds (LayoutTuning mainMenu: the depth parallax), ease out with a slight overshoot,
    // and the zones and hand cards come in one after another. A lit entry gets one short burst of embers; a page that opens from the menu gets one zoom of the board toward
    // the viewer. All of it is skipped (the new state is simply there) with Reduce effects on (Settings) or Animation speed at Instant.
    public sealed class MenuBoard
    {
        private const int Layers = 3;   // 0 zone fills, 1 lines, 2 hand (and gear)

        private readonly MenuBoardGraphic graphic;
        private readonly MenuEmbers embers;
        private readonly Image gear;
        private readonly LayoutTuning.MainMenuGroup tuning;
        private readonly float k, total;
        private readonly float[] layerSeconds;
        private readonly BoardPose[] from = new BoardPose[Layers], shown = new BoardPose[Layers];
        private BoardPose to;
        private Tween tween, emberTween, zoomTween;
        private CanvasGroup zoomGroup;

        public BoardState State { get; private set; }
        public BoardPose Shown => shown[0];
        public MenuBoardGraphic Graphic => graphic;

        // k = the menu's scale (dp to canvas units) for the embers.
        public MenuBoard(RectTransform parent, Rect at, float lineWidth, LayoutTuning.MainMenuGroup tuning, float k, Color far, Color near, Color gearColour, Color emberColour, Sprite gearSprite)
        {
            this.tuning = tuning;
            this.k = k;
            layerSeconds = new[] { tuning.boardSeconds, tuning.linesSeconds, tuning.handSeconds };
            total = Mathf.Max(layerSeconds[0], Mathf.Max(layerSeconds[1], layerSeconds[2]));
            var rect = Ui.Rect(parent, "Board");
            rect.At(at.x, at.y, at.width, at.height);
            graphic = rect.gameObject.AddComponent<MenuBoardGraphic>();
            graphic.raycastTarget = false;
            graphic.Far = far;
            graphic.Near = near;
            graphic.LineWidth = lineWidth;
            graphic.FillSpread = tuning.staggerSeconds / Mathf.Max(0.05f, layerSeconds[0]);
            graphic.HandSpread = tuning.staggerSeconds / Mathf.Max(0.05f, layerSeconds[2]);

            // The gear sits in the top right corner of the board's room.
            float size = Mathf.Round(Mathf.Min(at.width, at.height) * 0.14f);
            gear = Ui.Image(rect, "Gear", gearColour, gearSprite);
            gear.raycastTarget = false;
            gear.preserveAspect = true;
            var rt = gear.rectTransform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(1, 1);
            rt.anchoredPosition = new Vector2(-size * 0.2f, -size * 0.2f);
            rt.sizeDelta = new Vector2(size, size);

            // The embers' own graphic over the whole menu, just above the board (the entries are drawn over it).
            var emberRect = Ui.Rect(parent, "Embers").Fill();
            embers = emberRect.gameObject.AddComponent<MenuEmbers>();
            embers.raycastTarget = false;
            embers.color = emberColour;

            to = BoardPose.For(BoardState.Rest);
            for (int i = 0; i < Layers; i++) shown[i] = to;
            Push();
        }

        private static bool Animated => !ResponseSettings.ReduceFx && CardFeel.MotionScale > 0;

        public void Show(BoardState state)
        {
            if (state == State) return;
            State = state;
            tween.Stop();
            to = BoardPose.For(state);
            if (!Animated) { for (int i = 0; i < Layers; i++) shown[i] = to; Push(); return; }
            System.Array.Copy(shown, from, Layers);
            tween = Tween.Custom(this, 0f, 1f, total * CardFeel.MotionScale, static (board, t) => board.Step(t), Ease.Linear, useUnscaledTime: true);
        }

        // One burst of embers at the right edge of an entry (`entry` in the menu's layout space: top-left origin, y down).
        public void Burst(Rect entry)
        {
            if (!Animated || tuning.emberCount <= 0 || tuning.emberSeconds <= 0 || embers == null) return;
            emberTween.Stop();
            var area = embers.rectTransform.rect;
            embers.Begin(new Vector2(area.xMin + entry.xMax, area.yMax - entry.center.y), FxMath.PieceCount(tuning.emberCount, HudView.Compact, false), tuning.emberReach * k, Mathf.Max(2, tuning.emberSize * k));
            emberTween = Tween.Custom(this, 0f, 1f, tuning.emberSeconds * CardFeel.MotionScale, static (board, p) => board.StepEmbers(p), Ease.Linear, useUnscaledTime: true);
        }

        // A page opens from the menu: the board leaves the menu that is about to go and, under the new page, grows toward the viewer and fades, then it is gone. The page is
        // never held back. False = no zoom (the caller just drops the menu).
        public bool ZoomAway(Transform home, int siblingIndex)
        {
            if (!Animated || tuning.pageZoom <= 1 || tuning.pageZoomSeconds <= 0 || graphic == null || home == null) return false;
            tween.Stop();
            emberTween.Stop();
            var rt = graphic.rectTransform;
            var size = rt.rect.size;
            rt.pivot = new Vector2(0.5f, 0.5f);   // it zooms about its middle; the move keeps it where it was
            rt.anchoredPosition += new Vector2(size.x * 0.5f, -size.y * 0.5f);
            rt.SetParent(home, true);
            rt.SetSiblingIndex(siblingIndex);
            zoomGroup = graphic.gameObject.AddComponent<CanvasGroup>();
            zoomGroup.blocksRaycasts = false;
            zoomTween = Tween.Custom(this, 0f, 1f, tuning.pageZoomSeconds * CardFeel.MotionScale, static (board, t) => board.StepZoom(t), Ease.OutCubic, useUnscaledTime: true)
                .OnComplete(this, static board => board.Retire());
            return true;
        }

        private void Step(float t)
        {
            for (int i = 0; i < Layers; i++)
            {
                float u = Mathf.Min(1, t * total / layerSeconds[i]);
                shown[i] = BoardPose.Lerp(from[i], to, BoardPose.OutBack(u, tuning.overshoot));
            }
            Push();
        }

        private void StepEmbers(float p)
        {
            if (embers == null) { emberTween.Stop(); return; }   // the menu was closed during the burst
            embers.Progress = p;
        }

        private void StepZoom(float t)
        {
            if (graphic == null) { zoomTween.Stop(); return; }
            graphic.rectTransform.localScale = Vector3.one * Mathf.Lerp(1, tuning.pageZoom, t);
            zoomGroup.alpha = 1 - t;
        }

        private void Retire()
        {
            if (graphic != null) Ui.Discard(graphic.gameObject);
        }

        private void Push()
        {
            if (graphic == null) { tween.Stop(); return; }   // the menu was closed during the tween
            graphic.Set(shown[0], shown[1], shown[2]);
            float gearAmount = shown[2].Gear;
            var colour = gear.color;
            colour.a = Mathf.Clamp01(gearAmount);
            gear.color = colour;
            gear.rectTransform.localScale = Vector3.one * Mathf.Lerp(0.6f, 1, gearAmount);
            gear.rectTransform.localEulerAngles = new Vector3(0, 0, (1 - gearAmount) * -90);
        }
    }
}

using System;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace DuelChaos.View.Tests
{
    // A real HudView in a root of the shape of a screen, and the statics it reads put back afterwards. The tests of Phase 2b part B build on it.
    public sealed class HudRig : IDisposable
    {
        private readonly UiTheme previousTheme;
        private readonly bool previousCompact;
        private readonly float previousCanvasWidth, previousMotion;
        private readonly GameObject rootObject;

        public readonly RectTransform Root;
        public readonly HudView Hud;
        public readonly ScreenMetrics Metrics;

        // A notch on the left and right, a home bar at the bottom, in screen pixels (y from the bottom).
        public static Rect NotchOf(int w, int h) => Rect.MinMaxRect(60, 40, w - 60, h - 20);

        public HudRig(int w, int h, bool notch, bool compact, float motionScale = 1)
        {
            previousTheme = Ui.Theme;
            previousCompact = HudView.Compact;
            previousCanvasWidth = HudView.CanvasWidth;
            previousMotion = CardFeel.MotionScale;
            Ui.Theme = AssetDatabase.LoadAssetAtPath<UiTheme>("Assets/Settings/UiTheme.asset");
            Assert.IsNotNull(Ui.Theme, "Assets/Settings/UiTheme.asset (made by DuelChaos > Build Duel UI)");
            CardFeel.MotionScale = motionScale;
            Metrics = ScreenMetrics.Of(w, h, notch ? NotchOf(w, h) : new Rect(0, 0, w, h), compact);
            HudView.Compact = compact;
            HudView.CanvasWidth = Metrics.SafeWidth;
            rootObject = new GameObject("HudRigRoot", typeof(RectTransform));
            Root = (RectTransform)rootObject.transform;
            Root.anchorMin = Root.anchorMax = Root.pivot = new Vector2(0.5f, 0.5f);
            Root.sizeDelta = new Vector2(Metrics.SafeWidth, Metrics.SafeHeight);
            Hud = new HudView(Root);
            Hud.PlacePhaseBar(HudView.BoardWidthFor(Metrics.SafeWidth));
        }

        public void Dispose()
        {
            // A tween still running on a destroyed object logs "target has been destroyed" in a later test (a UnityTest that yields frames fails on it).
            PrimeTween.Tween.StopAll();
            if (rootObject != null) UnityEngine.Object.DestroyImmediate(rootObject);
            Ui.Theme = previousTheme;
            HudView.Compact = previousCompact;
            HudView.CanvasWidth = previousCanvasWidth;
            CardFeel.MotionScale = previousMotion;
        }

        // The rectangle of a child in the root's own coordinates (origin in the middle, y up).
        public Rect InRoot(RectTransform child)
        {
            var corners = new Vector3[4];
            child.GetWorldCorners(corners);
            var low = Root.InverseTransformPoint(corners[0]);
            var high = Root.InverseTransformPoint(corners[2]);
            return Rect.MinMaxRect(low.x, low.y, high.x, high.y);
        }
    }
}

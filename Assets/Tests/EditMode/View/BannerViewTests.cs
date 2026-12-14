using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace DuelChaos.View.Tests
{
    // Phase 2b part B: the banners. The phase banner stands under the phase bar (on a phone the bar is two rows of buttons, and the old place, right of the
    // button that was pressed, was on top of the next button); no banner ever covers the phase bar, on any screen shape.
    public class BannerViewTests
    {
        private class Host : MonoBehaviour { }

        private static readonly (string text, BannerSize size)[] CentreBanners =
        {
            ("YOUR TURN", BannerSize.Large), ("VICTORY", BannerSize.Large), ("DEFEAT", BannerSize.Large),
            ("CHAIN 12", BannerSize.Medium), ("DIRECT ATTACK", BannerSize.Medium)
        };

        private static readonly string[] PhaseTexts = { null, null, "MAIN PHASE 1", "BATTLE PHASE", "MAIN PHASE 2", "END PHASE" };   // as DuelController

        private sealed class Rig : System.IDisposable
        {
            public readonly HudRig Hud;
            public readonly BannerView Banner;
            public readonly FxView Fx;
            private readonly GameObject host;

            public Rig(int w, int h, bool notch, bool compact)
            {
                Hud = new HudRig(w, h, notch, compact);
                host = new GameObject("BannerHost", typeof(Host));
                var prefab = AssetDatabase.LoadAssetAtPath<CardView>("Assets/Prefabs/Card.prefab");
                Assert.IsNotNull(prefab, "Assets/Prefabs/Card.prefab (made by DuelChaos > Build Duel UI)");
                Fx = new FxView(Hud.Root, prefab, host.GetComponent<Host>());
                Banner = new BannerView(Fx, Ui.Rect(Hud.Root, "Banners").Fill(), Ui.Theme);
            }

            public Rect[] Buttons => Hud.Hud.PhaseButtons.Select(b => Hud.InRoot((RectTransform)b.transform)).ToArray();

            public Rect Bar
            {
                get
                {
                    var rects = Buttons;
                    return Rect.MinMaxRect(rects.Min(r => r.xMin), rects.Min(r => r.yMin), rects.Max(r => r.xMax), rects.Max(r => r.yMax));
                }
            }

            public void Dispose()
            {
                Object.DestroyImmediate(host);
                Hud.Dispose();
            }
        }

        public static IEnumerable<TestCaseData> AllShapes()
        {
            foreach (var shape in BoardLayoutFitTests.Shapes)
                foreach (bool notch in new[] { false, true })
                    foreach (bool compact in new[] { true, false })
                        yield return new TestCaseData(shape.w, shape.h, notch, compact)
                            .SetName($"{shape.name}_{(notch ? "Notch" : "NoNotch")}_{(compact ? "Compact" : "Desktop")}");
        }

        [TestCaseSource(nameof(AllShapes))]
        [Category("BannerPhase")]
        public void ThePhaseBannerNeverCoversThePhaseBarAndStaysOnTheScreen(int w, int h, bool notch, bool compact)
        {
            using (var rig = new Rig(w, h, notch, compact))
            {
                var buttons = rig.Buttons;
                var bar = rig.Bar;
                var screen = rig.Hud.Root.rect;
                var problems = new List<string>();
                for (int phase = 0; phase < PhaseTexts.Length; phase++)
                {
                    if (PhaseTexts[phase] == null) continue;
                    var box = rig.Banner.PhaseBannerBox(PhaseTexts[phase], bar);
                    for (int b = 0; b < buttons.Length; b++)
                        if (box.Overlaps(buttons[b])) problems.Add($"'{PhaseTexts[phase]}' {box} covers button {b} {buttons[b]}");
                    if (box.xMin < screen.xMin || box.xMax > screen.xMax || box.yMin < screen.yMin || box.yMax > screen.yMax)
                        problems.Add($"'{PhaseTexts[phase]}' {box} is not inside the screen {screen}");
                }
                Assert.IsEmpty(problems, string.Join("\n", problems));
            }
        }

        [TestCaseSource(nameof(AllShapes))]
        [Category("BannerCentre")]
        public void TheBannersInTheMiddleOfTheBoardNeverCoverThePhaseBar(int w, int h, bool notch, bool compact)
        {
            using (var rig = new Rig(w, h, notch, compact))
            {
                float boardWidth = HudView.BoardWidthFor(rig.Hud.Metrics.SafeWidth);
                var layout = BoardLayout.OneVsOne(boardWidth, rig.Hud.Metrics.SafeHeight);
                var centre = new Vector2(HudView.LeftWidth + boardWidth / 2 - rig.Hud.Metrics.SafeWidth / 2, rig.Hud.Metrics.SafeHeight / 2 - layout.CentreY);
                var bar = rig.Bar;
                var screen = rig.Hud.Root.rect;
                var problems = new List<string>();
                foreach (var (text, size) in CentreBanners)
                {
                    var box = rig.Banner.BoxAt(text, size, centre);
                    if (box.Overlaps(bar)) problems.Add($"'{text}' {box} covers the phase bar {bar}");
                    if (box.xMin < screen.xMin || box.xMax > screen.xMax) problems.Add($"'{text}' {box} is wider than the screen {screen}");
                }
                Assert.IsEmpty(problems, string.Join("\n", problems));
            }
        }

        [Test]
        [Category("BannerPhase")]
        public void ABannerEndsHiddenAndItsSlotIsFreeForTheNext()
        {
            using (var rig = new Rig(1280, 720, false, true))
            {
                rig.Banner.Show("CHAIN 2", BannerSize.Medium, Vector2.zero);
                var root = rig.Hud.Root.GetComponentsInChildren<RectTransform>(true).First(r => r.name == "Banner_Medium");
                Assert.IsTrue(root.gameObject.activeSelf, "it shows");
                rig.Banner.FinishAll();
                Assert.IsFalse(root.gameObject.activeSelf, "its time is over: the slot is hidden again");
                Assert.AreEqual(0f, root.GetComponent<CanvasGroup>().alpha, 0.001f);
                rig.Banner.Show("CHAIN 3", BannerSize.Medium, Vector2.zero);
                rig.Banner.Show("CHAIN 4", BannerSize.Medium, Vector2.zero);   // replaces the one that still shows
                rig.Banner.FinishAll();
                Assert.IsFalse(root.gameObject.activeSelf, "a banner that replaced another one ends too");
            }
        }
    }
}

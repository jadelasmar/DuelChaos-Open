using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using PrimeTween;
using UnityEngine;
using UnityEngine.UI;

namespace DuelChaos.View.Tests
{
    // The tap rule (48 canvas units, never scaled down) on the screens that scale with K: the deck builder, Settings and the Play pages, on the
    // five shapes of the matrix and the two portrait phones. Every control's hit rect is at least 48 x 48 or the failure names it with its size and the shape.
    public class MinTapSizeTests
    {
        public const float MinTap = 48;

        private static readonly (string name, int w, int h)[] Shapes =
            BoardLayoutFitTests.Shapes.Concat(new[] { ("390x844", 390, 844), ("360x640", 360, 640) }).ToArray();

        private static readonly string[] ScreensUnderTest =
        {
            "DeckBuilder", "DeckBuilderDeckMenu", "DeckBuilderDelete", "StartSettings",
            "LanLobby", "LanLobbyRoom", "LanLobbyDeckList", "LanLobbyRefused", "OnlineMenu", "OnlineLobbyHost", "OnlineLobbyJoiner"
        };

        public static IEnumerable<TestCaseData> Cases()
        {
            foreach (var screen in ScreensUnderTest)
                foreach (var shape in Shapes)
                    foreach (bool compact in new[] { true, false })
                        yield return new TestCaseData(screen, shape.w, shape.h, compact).SetName($"{screen}_{shape.name}_{(compact ? "Compact" : "Desktop")}");
        }

        [TestCaseSource(nameof(Cases))]
        public void EveryButtonLikeRectIsAtLeastTheMinimumTapSize(string screen, int w, int h, bool compact)
        {
            using (var screens = new ScreenCoverageTests.Screens(w, h, false, compact))
            {
                var boxes = ScreenCoverageTests.All.First(a => a.name == screen).open(screens);
                foreach (var rect in screens.Screen.GetComponentsInChildren<RectTransform>(true)) Tween.CompleteAll(rect);
                foreach (var group in screens.Screen.GetComponentsInChildren<CanvasGroup>(true)) Tween.CompleteAll(group);
                Canvas.ForceUpdateCanvases();
                var problems = new List<string>();
                foreach (var control in boxes.Where(b => b != null).SelectMany(b => b.GetComponentsInChildren<Selectable>(false)).Distinct())
                {
                    var graphic = control.targetGraphic != null ? control.targetGraphic : control.GetComponent<Graphic>();
                    var rect = screens.Rig.InRoot(graphic != null ? graphic.rectTransform : (RectTransform)control.transform);
                    var p = graphic != null ? graphic.raycastPadding : Vector4.zero;
                    float width = rect.width - p.x - p.z, height = rect.height - p.y - p.w;
                    if (control is Slider) continue;   // (a slider's hit area is its track and handle: MenuTapTargetTests measures it)
                    if (width < MinTap - 0.01f || height < MinTap - 0.01f) problems.Add($"{control.name} is {width:0.#} x {height:0.#}");
                }
                Assert.IsEmpty(problems, $"{screen} at {w}x{h}: {problems.Count} under {MinTap}: " + string.Join(" | ", problems));
            }
        }
    }
}

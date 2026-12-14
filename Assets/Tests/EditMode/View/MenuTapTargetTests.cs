using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using PrimeTween;
using UnityEngine;
using UnityEngine.UI;

namespace DuelChaos.View.Tests
{
    // Phase 2d: on a phone every control of a menu (buttons, menu rows, fields, sliders, toggles) takes a tap in at least 64 x 64 units (about 6 mm on a
    // 6.5" phone) and stands at least 6 units from its neighbours, on every menu screen and in the in-duel gear menu. Desktop menus are not held to it
    // (a mouse is precise).
    public class MenuTapTargetTests
    {
        public const float MinTap = 64, MinGap = 6;

        private static readonly string[] MenuScreens = { "StartSettings", "LanLobby", "LanLobbyRoom", "LanLobbyDeckList", "LanLobbyRefused", "LanVersionMismatch", "OnlineMenu", "OnlineSettings", "OnlineLobbyHost", "OnlineLobbyHost1v1", "OnlineLobbyJoiner", "OnlineEnd", "EndScreen", "GearMenu" };

        public static IEnumerable<TestCaseData> Cases()
        {
            foreach (var screen in MenuScreens)
                foreach (var shape in BoardLayoutFitTests.Shapes)
                    foreach (bool notch in new[] { false, true })
                        yield return new TestCaseData(screen, shape.w, shape.h, notch)
                            .SetName($"{screen}_{shape.name}_{(notch ? "Notch" : "NoNotch")}").SetCategory("Tap_" + screen);
        }

        private static RectTransform[] Open(string screen, ScreenCoverageTests.Screens screens)
        {
            return ScreenCoverageTests.All.First(a => a.name == screen).open(screens);
        }

        // What a tap can land on: the control's graphic, grown by its raycastPadding.
        private static Rect HitRect(HudRig rig, Selectable control)
        {
            var graphic = control.targetGraphic != null ? control.targetGraphic : control.GetComponent<Graphic>();
            var rect = rig.InRoot(graphic != null ? graphic.rectTransform : (RectTransform)control.transform);
            if (control is Slider)
            {
                // A slider takes a touch on every graphic under it that takes raycasts (its track, its handle, a hit area): measure what really does.
                var parts = control.GetComponentsInChildren<Graphic>(false).Where(g => g.raycastTarget).Select(g => rig.InRoot(g.rectTransform)).ToList();
                return parts.Count == 0 ? Rect.zero
                    : Rect.MinMaxRect(parts.Min(r => r.xMin), parts.Min(r => r.yMin), parts.Max(r => r.xMax), parts.Max(r => r.yMax));
            }
            var p = graphic != null ? graphic.raycastPadding : Vector4.zero;
            return Rect.MinMaxRect(rect.xMin + p.x, rect.yMin + p.y, rect.xMax - p.z, rect.yMax - p.w);
        }

        // A control inside a scrolling list is only tappable where the list's mask shows it: the part of its rectangle inside the nearest RectMask2D.
        private static Rect Visible(HudRig rig, Selectable control, Rect rect)
        {
            var mask = control.GetComponentInParent<RectMask2D>();
            if (mask == null) return rect;
            var window = rig.InRoot(mask.rectTransform);
            return Rect.MinMaxRect(Mathf.Max(rect.xMin, window.xMin), Mathf.Max(rect.yMin, window.yMin), Mathf.Min(rect.xMax, window.xMax), Mathf.Min(rect.yMax, window.yMax));
        }

        [TestCaseSource(nameof(Cases))]
        public void OnAPhoneEveryMenuControlIsBigEnoughAndApartFromItsNeighbours(string screen, int w, int h, bool notch)
        {
            using (var screens = new ScreenCoverageTests.Screens(w, h, notch, compact: true))
            {
                var boxes = Open(screen, screens);
                foreach (var box in boxes)
                {
                    Tween.CompleteAll(box);
                    var group = box.GetComponent<CanvasGroup>();
                    if (group != null) Tween.CompleteAll(group);
                }
                var controls = boxes.SelectMany(b => b.GetComponentsInChildren<Selectable>(false)).Distinct().ToList();
                // An open dialog's scrim takes every tap the screen would: only the dialog's own controls can be tapped.
                var modal = boxes.SelectMany(b => b.GetComponentsInChildren<RectTransform>(false)).FirstOrDefault(r => r.name == "ModalLayer");
                if (modal != null)
                {
                    Assert.IsTrue(modal.Find("Scrim").GetComponent<Graphic>().raycastTarget, "the scrim takes the taps");
                    controls = controls.Where(c => c.transform.IsChildOf(modal)).ToList();
                }
                Assert.IsNotEmpty(controls, "the screen has controls");
                var problems = new List<string>();
                var hits = controls.Select(c => (c, rect: HitRect(screens.Rig, c))).ToList();
                // Settings is the PC layout on a phone too (rows 56 high): the one screen that may go under 64, never under the 48 of the tap rule.
                float minTap = screen == "StartSettings" ? 48 : MinTap;
                foreach (var (control, rect) in hits)
                    if (rect.width < minTap - 0.01f || rect.height < minTap - 0.01f)
                        problems.Add($"{control.name} is {rect.width:0} x {rect.height:0}");
                var seen = hits.Select(h => (control: h.c, rect: Visible(screens.Rig, h.c, h.rect))).Where(h => h.rect.width > 0 && h.rect.height > 0).ToList();
                for (int a = 0; a < seen.Count; a++)
                    for (int b = a + 1; b < seen.Count; b++)
                    {
                        var ra = seen[a].rect; var rb = seen[b].rect;
                        float gapX = Mathf.Max(ra.xMin - rb.xMax, rb.xMin - ra.xMax), gapY = Mathf.Max(ra.yMin - rb.yMax, rb.yMin - ra.yMax);
                        if (Mathf.Max(gapX, gapY) < MinGap - 0.01f) problems.Add($"{seen[a].control.name} and {seen[b].control.name} are {Mathf.Max(gapX, gapY):0.#} apart");
                    }
                if (problems.Count > 0) Assert.Fail($"{problems.Count} problems: " + string.Join(" | ", problems.Take(4)));
            }
        }

        // The main menu on a phone: every entry is a control of at least 48 dp (its own rule: the layout may shrink an entry from
        // 64 / 84 dp down to 48 to make room for the dev entries) and the dev entries at least 40 dp, 8 apart; the main entries 12 apart.
        [TestCaseSource(nameof(StartCases))]
        public void OnAPhoneTheMainMenuHasAControlForEveryEntry(int w, int h, bool notch)
        {
            using (var screens = new ScreenCoverageTests.Screens(w, h, notch, compact: true))
            {
                var picker = new ModePicker(screens.Screen, _ => { }, null, screens.Decks);
                var box = screens.Named("ModePicker");
                Tween.CompleteAll(box);
                var group = box.GetComponent<CanvasGroup>();
                if (group != null) Tween.CompleteAll(group);
                var rows = box.GetComponentsInChildren<Selectable>(false).Where(c => c.name.StartsWith("Row_")).ToList();
                Assert.AreEqual(picker.Rows.Count, rows.Count, "a control for each entry");
                float k = picker.Layout.K;
                foreach (var row in rows)
                {
                    var rect = HitRect(screens.Rig, row);
                    bool dev = picker.Rows.First(r => "Row_" + r.Id == row.name).Small;
                    Assert.GreaterOrEqual(rect.height, (dev ? 40 : 48) * k - 0.6f, row.name);
                    Assert.GreaterOrEqual(rect.width, 150 * k, row.name);
                }
                var main = rows.Where(r => !picker.Rows.First(x => "Row_" + x.Id == r.name).Small).Select(r => HitRect(screens.Rig, r)).OrderByDescending(r => r.yMax).ToList();
                for (int i = 1; i < main.Count; i++) Assert.GreaterOrEqual(main[i - 1].yMin - main[i].yMax, 12 * k - 0.6f, $"entries {i - 1} and {i}");
            }
        }

        public static IEnumerable<TestCaseData> StartCases()
        {
            foreach (var shape in BoardLayoutFitTests.Shapes)
                foreach (bool notch in new[] { false, true })
                    yield return new TestCaseData(shape.w, shape.h, notch).SetName($"StartRows_{shape.name}_{(notch ? "Notch" : "NoNotch")}");
        }
    }
}

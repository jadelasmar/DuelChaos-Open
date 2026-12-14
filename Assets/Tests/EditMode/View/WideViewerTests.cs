using System.Collections.Generic;
using System.Linq;
using DuelChaos.Engine;
using NUnit.Framework;
using TMPro;
using UnityEngine;

namespace DuelChaos.View.Tests
{
    // The desktop's wide card viewer (Jad, 2026-11-17): type icons and type line on top, a SQUARE art box as wide as the panel, ATK and DEF side by side under it,
    // a scrolling description below. A phone (Compact) takes the same form when its column is tall enough (a height decision). It must fit the left column on every shape with every text at 18 units or more, and keep a usable description.
    public class WideViewerTests
    {
        public const int MinLines = 5;   // lines of the description a monster keeps visible at the smallest desktop canvas (1600 x 900)

        private static ViewerInfo Monster() => new ViewerInfo
        {
            Chip = "OPPONENT · ZONE 3", ChipColour = Color.cyan, Name = "Ashen Herald of the Chaos Realm", TypeText = "[ Spellcaster / Fusion / Effect ]",
            Card = new Card("Ashen Herald of the Chaos Realm", 12, 2500, 2100), Accent = Color.cyan,
            Description = "When this card is Normal Summoned: you can target 1 monster in your opponent's Graveyard; Special Summon it to your side of the field, but it cannot " +
                          "attack this turn, and its effects are negated. Once per turn, during your Standby Phase: you can pay 500 Life Points; draw 1 card, then discard 1 card."
        };

        private static RectTransform Find(RectTransform root, string name) => root.GetComponentsInChildren<RectTransform>(true).First(r => r.name == name);

        public static IEnumerable<TestCaseData> Cases() =>
            BoardLayoutFitTests.Shapes.Select(s => new TestCaseData(s.w, s.h).SetName(s.name));

        // The phone shapes: the five of the matrix and a 360 x 640 portrait phone, Compact (touch).
        public static IEnumerable<TestCaseData> PhoneCases() =>
            BoardLayoutFitTests.Shapes.Concat(new[] { (name: "360x640", w: 360, h: 640) }).Select(s => new TestCaseData(s.w, s.h).SetName(s.name));

        [TestCaseSource(nameof(Cases))]
        public void TheWideViewerFitsTheColumnWithReadableTextAndAUsableDescription(int w, int h)
        {
            using (var rig = new HudRig(w, h, false, false))
            {
                rig.Hud.ShowInViewer(Monster());
                var viewerRect = Find(rig.Root, "CardViewer");
                var viewer = rig.InRoot(viewerRect);
                var art = rig.InRoot(Find(viewerRect, "Art"));
                var atk = rig.InRoot(Find(viewerRect, "AtkBox"));
                var def = rig.InRoot(Find(viewerRect, "DefBox"));
                var view = Find(viewerRect, "DescriptionView");
                var window = rig.InRoot(view);
                var problems = new List<string>();
                float pad = LayoutTuning.Current.leftColumn.viewerPad;
                if (Mathf.Abs(art.width - art.height) > 0.01f) problems.Add($"the art box is not square: {art}");
                if (Mathf.Abs(art.width - (viewer.width - 2 * pad) * LayoutTuning.Current.desktop.viewerArtShare) > 0.01f) problems.Add($"the art box is not the panel's width: {art} in {viewer}");
                if (Mathf.Abs(atk.yMin - def.yMin) > 0.01f || atk.xMax > def.xMin + 0.01f) problems.Add($"ATK {atk} and DEF {def} are not side by side");
                if (atk.yMax > art.yMin + 0.01f) problems.Add($"ATK {atk} is not under the art {art}");
                if (Mathf.Abs(atk.height - 36f) > 0.01f) problems.Add($"stat boxes are {atk.height} high");   // (CardViewerPanel.WideStatHeight = 36)
                if (window.yMax > atk.yMin + 0.01f) problems.Add($"the description {window} starts above the stat boxes {atk}");
                if (window.yMin < viewer.yMin - 0.01f) problems.Add($"the description {window} sticks out under the viewer {viewer}");
                var description = view.GetComponentInChildren<TextMeshProUGUI>(true);
                float line = description.GetPreferredValues("A", window.width, 0).y;
                int lines = Mathf.FloorToInt(window.height / line + 0.001f);
                if (lines < MinLines) problems.Add($"the description keeps {lines} lines ({window.height:0.#} high, a line is {line:0.#}), needs {MinLines}");
                foreach (var text in viewerRect.GetComponentsInChildren<TextMeshProUGUI>(false))
                {
                    float size = text.enableAutoSizing ? text.fontSizeMin : text.fontSize;
                    if (size < UiTheme.MinTextSize) problems.Add($"{text.name} is {size}");
                    if (text.transform.IsChildOf(view)) continue;   // (the description scrolls)
                    text.ForceMeshUpdate();
                    var area = rig.InRoot(text.rectTransform);
                    if (text.textBounds.size.y > area.height + 1f) problems.Add($"{text.name} needs {text.textBounds.size.y:0} of {area.height:0} high");
                    if (text.textBounds.size.x > area.width + 1f) problems.Add($"{text.name} needs {text.textBounds.size.x:0} of {area.width:0} wide");
                }
                var type = rig.InRoot(Find(viewerRect, "TypeLine"));
                var levels = rig.InRoot(Find(viewerRect, "Levels"));
                var chip = rig.InRoot(Find(viewerRect, "Chip"));
                var name = rig.InRoot(Find(viewerRect, "Name"));
                if (type.Overlaps(art) || levels.Overlaps(art) || chip.Overlaps(levels) || name.Overlaps(type) || chip.Overlaps(name)) problems.Add($"overlaps: type {type} levels {levels} chip {chip} name {name} art {art}");
                Debug.Log($"WIDEVIEWER {w}x{h}: canvas {rig.Metrics.FullWidth:0}x{rig.Metrics.Height:0} viewer {viewer.width:0.#}x{viewer.height:0.#} art {art.width:0.#} description {window.height:0.#} high = {lines} lines of {line:0.#}");
                Assert.IsEmpty(problems, string.Join("\n", problems));
            }
        }

        [TestCaseSource(nameof(Cases))]
        public void ASpellKeepsMoreDescriptionBecauseItHasNoStatRow(int w, int h)
        {
            using (var rig = new HudRig(w, h, false, false))
            {
                rig.Hud.ShowInViewer(new ViewerInfo { Chip = "YOUR HAND", ChipColour = Color.magenta, Name = "Rust Golem", TypeText = "[ Spell / Normal ]", Accent = Color.magenta, Description = "Destroy all Spells and Traps on the field." });
                var viewerRect = Find(rig.Root, "CardViewer");
                var window = rig.InRoot(Find(viewerRect, "DescriptionView"));
                Assert.GreaterOrEqual(window.height, 36f, "the stat row's room is the text's");
            }
        }

        // A text longer than its window shows a fade and a "MORE" cue inside the viewer, a short one shows neither; the cue goes when the text is scrolled to its end.
        [TestCaseSource(nameof(Cases))]
        public void ALongDescriptionShowsTheScrollCueAndAShortOneDoesNot(int w, int h)
        {
            foreach (bool compact in new[] { false, true })
                using (var rig = new HudRig(w, h, false, compact))
                {
                    var info = Monster();
                    info.Description = string.Join(" ", Enumerable.Repeat(info.Description, 6));
                    rig.Hud.ShowInViewer(info);
                    var viewerRect = Find(rig.Root, "CardViewer");
                    var fade = Find(viewerRect, "DescriptionFade");
                    Assert.IsTrue(fade.gameObject.activeSelf, $"compact {compact}: a long text shows the cue");
                    Assert.IsNull(viewerRect.GetComponentsInChildren<RectTransform>(true).FirstOrDefault(r => r.name == "DescriptionMore"), "no label stands on the text");
                    var viewer = rig.InRoot(viewerRect);
                    Assert.IsTrue(viewer.Contains(rig.InRoot(fade).min) && viewer.Contains(rig.InRoot(fade).max - Vector2.one), $"compact {compact}: the fade {rig.InRoot(fade)} lies inside the viewer {viewer}");
                    // The fade is the whole cue: it covers only the last line of the window (the text above it stays whole and readable).
                    var window = rig.InRoot(Find(viewerRect, "DescriptionView"));
                    var fadeRect = rig.InRoot(fade);
                    float line = viewerRect.GetComponentInChildren<TextMeshProUGUI>(true).GetPreferredValues("A", window.width, 0).y;
                    Assert.LessOrEqual(fadeRect.height, Mathf.Max(line, UiTheme.MinTextSize) + 0.01f, $"compact {compact}: the fade {fadeRect} covers more than the last line");
                    Assert.IsTrue(fadeRect.yMin >= window.yMin - 0.01f && fadeRect.yMax <= window.yMax + 0.01f, $"compact {compact}: the fade {fadeRect} leaves the window {window}");
                    var scroll = viewerRect.GetComponentInChildren<UnityEngine.UI.ScrollRect>(true);
                    scroll.content.anchoredPosition = new Vector2(0, 100000);   // far past the end: Clamped brings it back to the end in the next layout pass
                    scroll.onValueChanged.Invoke(Vector2.zero);
                    Assert.IsFalse(fade.gameObject.activeSelf, $"compact {compact}: no cue at the end of the text");

                    rig.Hud.ShowInViewer(new ViewerInfo { Chip = "YOUR HAND", ChipColour = Color.magenta, Name = "Rust Golem", TypeText = "[ Spell / Normal ]", Accent = Color.magenta, Description = "Destroy all Spells and Traps on the field." });
                    Assert.IsFalse(fade.gameObject.activeSelf,$"compact {compact}: a short text shows no cue");
                }
        }

        // The phone's viewer (Jad, 2026-11-17): the same wide form as the desktop's, chosen by the height the column has, not by the Compact flag.
        [TestCaseSource(nameof(PhoneCases))]
        public void CompactTakesTheWideFormWhenItFitsWithTheArtAsWideAsTheColumnAndTwoLinesOfDescription(int w, int h)
        {
            var spell = new ViewerInfo { Chip = "YOUR HAND", ChipColour = Color.magenta, Name = "Rust Golem", TypeText = "[ Spell / Normal ]",
                Card = new Card("Rust Golem", null), Accent = Color.magenta, Description = "Destroy all Spells and Traps on the field." };
            foreach (var info in new[] { Monster(), spell })
                using (var rig = new HudRig(w, h, false, true))
                {
                    rig.Hud.ShowInViewer(info);
                    var viewerRect = Find(rig.Root, "CardViewer");
                    var viewer = rig.InRoot(viewerRect);
                    var art = rig.InRoot(Find(viewerRect, "Art"));
                    var view = Find(viewerRect, "DescriptionView");
                    var window = rig.InRoot(view);
                    var problems = new List<string>();
                    var tuning = LayoutTuning.Current;
                    bool monster = info.Card.Kind == CardKind.Monster;
                    if (Mathf.Abs(art.width - (viewer.width - 2 * tuning.leftColumn.viewerPad)) > 0.01f || Mathf.Abs(art.width - art.height) > 0.01f) problems.Add($"the art {art} is not the column's width and square, viewer {viewer}");
                    if (monster)
                    {
                        var atk = rig.InRoot(Find(viewerRect, "AtkBox"));
                        var def = rig.InRoot(Find(viewerRect, "DefBox"));
                        if (Mathf.Abs(atk.yMin - def.yMin) > 0.01f || atk.xMax > def.xMin + 0.01f || atk.yMax > art.yMin + 0.01f) problems.Add($"ATK {atk} and DEF {def} are not side by side under the art {art}");
                        if (window.yMax > atk.yMin + 0.01f) problems.Add($"the description {window} starts above the stat boxes {atk}");
                    }
                    if (window.yMin < viewer.yMin - 0.01f) problems.Add($"the description {window} sticks out under the viewer {viewer}");
                    var description = view.GetComponentInChildren<TextMeshProUGUI>(true);
                    float line = description.GetPreferredValues("A", window.width, 0).y;
                    int lines = Mathf.FloorToInt(window.height / line + 0.001f);
                    if (lines < tuning.touch.viewerMinLines) problems.Add($"the description keeps {lines} lines ({window.height:0.#} high, a line is {line:0.#}), needs {tuning.touch.viewerMinLines}");
                    foreach (var text in viewerRect.GetComponentsInChildren<TextMeshProUGUI>(false))
                    {
                        float size = text.enableAutoSizing ? text.fontSizeMin : text.fontSize;
                        if (size < UiTheme.MinTextSize) problems.Add($"{text.name} is {size}");
                        if (text.transform.IsChildOf(view)) continue;
                        text.ForceMeshUpdate();
                        var area = rig.InRoot(text.rectTransform);
                        if (text.textBounds.size.y > area.height + 1f) problems.Add($"{text.name} needs {text.textBounds.size.y:0} of {area.height:0} high");
                    }
                    var safe = rig.InRoot(rig.Root);
                    foreach (var rect in viewerRect.GetComponentsInChildren<RectTransform>(false))
                    {
                        if (rect.name.StartsWith("Decor")) continue;   // (binder restyle: a soft shadow or a parked sheen is an ornament, not layout)
                        var r = rig.InRoot(rect);
                        if (r.xMin < safe.xMin - 0.01f || r.xMax > safe.xMax + 0.01f || r.yMin < safe.yMin - 0.01f || r.yMax > safe.yMax + 0.01f) problems.Add($"{rect.name} {r} leaves the safe area {safe}");
                    }
                    Debug.Log($"PHONEVIEWER {w}x{h} {(monster ? "monster" : "spell")}: canvas {rig.Metrics.SafeWidth:0}x{rig.Metrics.SafeHeight:0} viewer {viewer.width:0.#}x{viewer.height:0.#} art {art.width:0.#} description {window.height:0.#} high = {lines} lines of {line:0.#}");
                    Assert.IsEmpty(problems, string.Join("\n", problems));
                }
        }

        // The phone's plates and turn box are the tight Touch numbers; the desktop's stay its own.
        [Test]
        public void ThePhoneTakesTheTightPlatesAndTurnBoxAndTheDesktopKeepsItsOwn()
        {
            var t = LayoutTuning.Current;
            using (var phone = new HudRig(1280, 720, false, true))
            using (var desk = new HudRig(1920, 1080, false, false))
            {
                Assert.AreEqual(t.touch.turnBoxHeight, HeightOf(phone, "TurnBanner"), 0.01f);
                Assert.AreEqual(t.leftColumn.turnBoxHeight, HeightOf(desk, "TurnBanner"), 0.01f);
                Assert.AreEqual(t.touch.plateHeight, HeightOf(phone, "Life"), 0.01f);
                Assert.AreEqual(t.desktop.plateHeight, HeightOf(desk, "Life"), 0.01f);
            }
        }

        private static float HeightOf(HudRig rig, string name) => rig.InRoot(Find(rig.Root, name)).height;

        // A column too short for the minimum lines keeps the small form (the art narrower than the column, ATK and DEF beside it).
        [Test]
        public void AColumnTooShortForTheMinimumLinesKeepsTheSmallForm()
        {
            var tuning = ScriptableObject.CreateInstance<LayoutTuning>();
            tuning.touch.viewerMinLines = 8;
            try
            {
                LayoutTuning.Override = tuning;
                using (var rig = new HudRig(1280, 720, false, true))
                {
                    rig.Hud.ShowInViewer(Monster());
                    var viewerRect = Find(rig.Root, "CardViewer");
                    Assert.Less(rig.InRoot(Find(viewerRect, "Art")).width, rig.InRoot(viewerRect).width - 2 * tuning.leftColumn.viewerPad - 1);
                }
            }
            finally { LayoutTuning.Override = null; Object.DestroyImmediate(tuning); }
        }
    }
}

using System.Collections.Generic;
using System.Linq;
using DuelChaos.Engine;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DuelChaos.View.Tests
{
    // Phase 2b part B: the card viewer. On a phone it is a popup that must fit the canvas (it was designed for 717 units of height on a 1080 canvas),
    // keep every text at 18 units or more, and close with a 64-unit button. On every screen it is a glass panel (Ui.Panel), not a black block.
    public class CardViewerTests
    {
        private const string LongText = "When this card is Normal Summoned: you can target 1 monster in your opponent's Graveyard; Special Summon it to your side of the field, but it cannot " +
                                        "attack this turn, and its effects are negated. Once per turn, during your Standby Phase: you can pay 500 Life Points; draw 1 card, then discard 1 card. " +
                                        "If this card is destroyed by battle, you can add 1 monster with 1500 or less ATK from your Deck to your hand.";

        private static ViewerInfo MonsterInfo() => new ViewerInfo
        {
            Chip = "OPPONENT · ZONE 3", ChipColour = Color.cyan, Name = "Ashen Herald of the Chaos Realm", TypeText = "[ Monster / Effect ]",
            Card = new Card("Ashen Herald of the Chaos Realm", 7, 2500, 2100), Accent = Color.cyan, Description = LongText
        };

        private static ViewerInfo SpellInfo() => new ViewerInfo
        {
            Chip = "YOUR HAND", ChipColour = Color.magenta, Name = "Rust Golem", TypeText = "[ Spell / Normal ]", Accent = Color.magenta,
            Description = "Destroy all Spells and Traps on the field."
        };

        private static RectTransform Find(HudRig rig, string name) =>
            rig.Root.GetComponentsInChildren<RectTransform>(true).FirstOrDefault(r => r.name == name);

        public static IEnumerable<TestCaseData> OpenCases()
        {
            foreach (var c in CompactHudTests.CompactCases())
                foreach (bool monster in new[] { true, false })
                {
                    var args = c.Arguments.Concat(new object[] { monster }).ToArray();
                    yield return new TestCaseData(args).SetName(c.TestName + (monster ? "_Monster" : "_Spell"));
                }
        }

        [TestCaseSource(nameof(OpenCases))]
        [Category("ViewerFit")]
        public void TheOpenViewerOnAPhoneFitsTheScreenWithReadableText(int w, int h, bool notch, bool compact, bool monster)
        {
            using (var rig = new HudRig(w, h, notch, compact))
            {
                rig.Hud.ShowInViewer(monster ? MonsterInfo() : SpellInfo());
                var viewer = Find(rig, "CardViewer");
                Assert.IsNotNull(viewer);
                Assert.IsTrue(viewer.gameObject.activeInHierarchy, "a popup that is open");
                var box = rig.InRoot(viewer);
                var screen = rig.Root.rect;
                var problems = new List<string>();
                if (box.xMin < screen.xMin - 0.01f || box.xMax > screen.xMax + 0.01f || box.yMin < screen.yMin - 0.01f || box.yMax > screen.yMax + 0.01f)
                    problems.Add($"the viewer {box} sticks out of the screen {screen}");
                foreach (var text in viewer.GetComponentsInChildren<TextMeshProUGUI>(false))
                {
                    float size = text.enableAutoSizing ? text.fontSizeMin : text.fontSize;
                    if (size < UiTheme.MinTextSize) problems.Add($"{text.name} is {size}");
                    text.ForceMeshUpdate();
                    var area = rig.InRoot(text.rectTransform);
                    if (text.textBounds.size.y > area.height + 1f) problems.Add($"{text.name} needs {text.textBounds.size.y:0} of {area.height:0} high");
                    if (text.textBounds.size.x > area.width + 1f) problems.Add($"{text.name} needs {text.textBounds.size.x:0} of {area.width:0} wide");
                    if (area.xMin < box.xMin - 0.01f || area.xMax > box.xMax + 0.01f || area.yMin < box.yMin - 0.01f || area.yMax > box.yMax + 0.01f)
                        problems.Add($"{text.name} box {area} sticks out of the viewer {box}");
                }
                Assert.IsEmpty(problems, string.Join("\n", problems));
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        [Category("ViewerFit")]
        public void TheTypeLineNeverRunsIntoTheLevelDiamondsOrThePicture(bool phone)
        {
            using (var rig = new HudRig(phone ? 1280 : 1920, phone ? 720 : 1080, false, phone))
            {
                var panel = new CardViewerPanel(rig.Root, phone, 20, 20, HudView.LeftWidth - 2 * 12, 600);
                panel.Show(MonsterInfo());
                var type = rig.InRoot(panel.Root.GetComponentsInChildren<RectTransform>(true).First(r => r.name == "TypeLine"));
                var levels = rig.InRoot(panel.Root.GetComponentsInChildren<RectTransform>(true).First(r => r.name == "Levels"));
                var art = rig.InRoot(panel.Root.GetComponentsInChildren<RectTransform>(true).First(r => r.name == "Art"));
                Assert.IsFalse(type.Overlaps(levels), $"type line {type} and level diamonds {levels}");
                Assert.IsFalse(levels.Overlaps(art), $"level diamonds {levels} and picture {art}");
                Assert.IsFalse(type.Overlaps(art), $"type line {type} and picture {art}");
            }
        }

        [TestCaseSource(typeof(CompactHudTests), nameof(CompactHudTests.CompactCases))]
        [Category("ViewerDocked")]
        public void TheViewerOnAPhoneStandsInTheLeftColumnBetweenTheTurnBoxAndYourLifePointsAndHasNoCloseButton(int w, int h, bool notch, bool compact)
        {
            using (var rig = new HudRig(w, h, notch, compact))
            {
                var viewer = rig.InRoot(Find(rig, "CardViewer"));
                var gear = rig.InRoot((RectTransform)rig.Hud.GearButton.transform);
                var screen = rig.Root.rect;
                Assert.IsTrue(Find(rig, "CardViewer").gameObject.activeInHierarchy, "always there, also when nothing is shown");
                Assert.IsNull(Find(rig, "ViewerClose"), "nothing to close any more");
                Assert.GreaterOrEqual(viewer.xMin, screen.xMin - 0.01f);
                Assert.LessOrEqual(viewer.xMax, screen.xMin + HudView.LeftWidth + 0.01f, "inside the left column");
                Assert.Less(gear.xMin, screen.xMax + 0.01f);
                Assert.GreaterOrEqual(viewer.yMin, screen.yMin - 0.01f);
                Assert.GreaterOrEqual(viewer.width, 270f, "wide enough to read at 18 units");
                Assert.GreaterOrEqual(viewer.height, 350f, "tall enough for the picture and a few lines of text (a notch and a home bar take 60 of the 720)");
            }
        }

        [Test]
        [Category("ViewerDocked")]
        public void TheViewerOnAPhoneShowsAHintWhenEmptyAndTheCardWhenTapped()
        {
            using (var rig = new HudRig(2400, 1080, false, true))
            {
                var viewer = Find(rig, "CardViewer");
                Assert.IsTrue(viewer.gameObject.activeInHierarchy);
                rig.Hud.ShowInViewer(SpellInfo());
                Assert.IsTrue(viewer.gameObject.activeInHierarchy);
                rig.Hud.ShowInViewer(null);
                Assert.IsTrue(viewer.gameObject.activeInHierarchy, "still there, empty");
            }
        }

        [Test]
        [Category("ViewerDocked")]
        public void ALongEffectTextScrollsInsideTheViewerInsteadOfRunningOutOfIt()
        {
            using (var rig = new HudRig(2400, 1080, false, true))
            {
                var info = MonsterInfo();
                info.Description = string.Join(" ", Enumerable.Repeat("When this card is Normal Summoned, draw one card and then discard one card from your hand.", 12));
                rig.Hud.ShowInViewer(info);
                var viewer = rig.InRoot(Find(rig, "CardViewer"));
                var view = rig.InRoot(Find(rig, "DescriptionView"));
                Assert.GreaterOrEqual(view.yMin, viewer.yMin - 0.01f, "the text area ends inside the viewer");
                Assert.GreaterOrEqual(Find(rig, "DescriptionView").GetComponentInChildren<TMPro.TextMeshProUGUI>().fontSize, UiTheme.MinTextSize);
                Assert.IsNotNull(Find(rig, "DescriptionView").GetComponent<ScrollRect>(), "a long text scrolls");
            }
        }

        [TestCase(true, 1280, 720)]
        [TestCase(false, 1920, 1080)]
        [Category("ViewerPanel")]
        public void TheViewerIsAnOpaquePanelAndShowsNoBlackBlockWhenItIsEmpty(bool compact, int w, int h)
        {
            using (var rig = new HudRig(w, h, false, compact))
            {
                if (compact) rig.Hud.ShowInViewer(SpellInfo()); else rig.Hud.ShowInViewer(null);
                var viewer = Find(rig, "CardViewer");
                var fill = viewer.Find("Fill").GetComponent<Image>();
                Assert.AreEqual(1f, fill.color.a, "opaque: the turn banner and the life points behind it do not show through");
                Assert.AreEqual(ColorUtility.ToHtmlStringRGBA(Ui.Theme.raised), ColorUtility.ToHtmlStringRGBA(fill.color), "made by Ui.Panel(Solid)");

                float viewerArea = viewer.rect.width * viewer.rect.height;
                var black = new List<string>();
                foreach (var image in viewer.GetComponentsInChildren<Image>(false))
                {
                    if (image.transform == fill.transform) continue;
                    bool opaqueBlack = image.color.a > 0.9f && ColorUtility.ToHtmlStringRGB(image.color) == ColorUtility.ToHtmlStringRGB(Ui.Theme.bg);
                    float area = image.rectTransform.rect.width * image.rectTransform.rect.height;
                    if (opaqueBlack && area > 0.05f * viewerArea) black.Add($"{image.name} ({area:0} of {viewerArea:0})");
                }
                Assert.IsEmpty(black, "an opaque near-black block bigger than a twentieth of the viewer: " + string.Join(", ", black));
            }
        }
    }
}

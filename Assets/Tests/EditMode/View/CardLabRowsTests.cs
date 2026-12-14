using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace DuelChaos.View.Tests
{
    // Phase 2b part B (dev only): the PLAY EFFECT rows of the Card Lab fold away behind one button, so they do not cover the board on a phone. They start
    // folded on a phone and open on a desktop.
    public class CardLabRowsTests
    {
        private UiTheme previousTheme;
        private bool previousCompact;
        private float previousCanvasWidth;
        private GameObject rootObject;

        [SetUp]
        public void SetUp()
        {
            previousTheme = Ui.Theme;
            previousCompact = HudView.Compact;
            previousCanvasWidth = HudView.CanvasWidth;
            Ui.Theme = AssetDatabase.LoadAssetAtPath<UiTheme>("Assets/Settings/UiTheme.asset");
            Assert.IsNotNull(Ui.Theme, "Assets/Settings/UiTheme.asset (made by DuelChaos > Build Duel UI)");
            PlayerPrefs.DeleteKey("DuelChaos.LabRowsOpen");
            rootObject = new GameObject("LabRowsRoot", typeof(RectTransform));
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(rootObject);
            PlayerPrefs.DeleteKey("DuelChaos.LabRowsOpen");
            Ui.Theme = previousTheme;
            HudView.Compact = previousCompact;
            HudView.CanvasWidth = previousCanvasWidth;
        }

        private RectTransform Strip()
        {
            var strip = new GameObject("DevStrip", typeof(RectTransform)).GetComponent<RectTransform>();
            strip.SetParent(rootObject.transform, false);
            strip.anchorMin = strip.anchorMax = strip.pivot = new Vector2(0, 1);
            strip.sizeDelta = new Vector2(204, HudView.DevStripHeight);
            return strip;
        }

        private Button[] Rows => rootObject.GetComponentsInChildren<Button>(true).Where(b => b.name.StartsWith("LabPlay_")).ToArray();
        private Button Toggle => rootObject.GetComponentsInChildren<Button>(true).FirstOrDefault(b => b.name == "LabPlayToggle");

        [TestCase(true, false)]
        [TestCase(false, true)]
        [Category("LabRows")]
        public void ThePlayEffectRowsStartFoldedOnAPhoneAndOpenOnADesktop(bool compact, bool open)
        {
            HudView.Compact = compact;
            HudView.CanvasWidth = compact ? 1280 : 1920;
            var lab = new CardLab((RectTransform)rootObject.transform, new ToolMenu((RectTransform)rootObject.transform, Strip(), "LAB", 2), 0, null);
            lab.Enter();
            Assert.IsNotNull(Toggle, "a button named LabPlayToggle");
            Assert.IsTrue(Toggle.gameObject.activeInHierarchy, "the toggle stays");
            Assert.Greater(Rows.Length, 15, "the rows are there");
            Assert.IsTrue(Rows.All(r => r.gameObject.activeInHierarchy == open), open ? "open" : "folded");
        }

        [Test]
        [Category("LabRows")]
        public void TheToggleFoldsAndOpensTheRowsAndRemembersTheChoice()
        {
            HudView.Compact = true;
            HudView.CanvasWidth = 1280;
            var lab = new CardLab((RectTransform)rootObject.transform, new ToolMenu((RectTransform)rootObject.transform, Strip(), "LAB", 2), 0, null);
            lab.Enter();
            Toggle.onClick.Invoke();
            Assert.IsTrue(Rows.All(r => r.gameObject.activeInHierarchy), "opened");
            Toggle.onClick.Invoke();
            Assert.IsTrue(Rows.All(r => !r.gameObject.activeInHierarchy), "folded again");
            Toggle.onClick.Invoke();
            Object.DestroyImmediate(rootObject);
            rootObject = new GameObject("LabRowsRoot", typeof(RectTransform));
            new CardLab((RectTransform)rootObject.transform, new ToolMenu((RectTransform)rootObject.transform, Strip(), "LAB", 2), 0, null).Enter();
            Assert.IsTrue(Rows.All(r => r.gameObject.activeInHierarchy), "the next lab opens the way the last one was left");
        }

        [Test]
        [Category("LabRows")]
        public void TheFoldedLabLeavesOnlyASmallToggleOnTheScreen()
        {
            HudView.Compact = true;
            HudView.CanvasWidth = 1280;
            new CardLab((RectTransform)rootObject.transform, new ToolMenu((RectTransform)rootObject.transform, Strip(), "LAB", 2), 0, null).Enter();
            var rect = (RectTransform)Toggle.transform;
            Assert.LessOrEqual(rect.rect.width, 170f);
            Assert.LessOrEqual(rect.rect.height, 40f);
        }
    }
}

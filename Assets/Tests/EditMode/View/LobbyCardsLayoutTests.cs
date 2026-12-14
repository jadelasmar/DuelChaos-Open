using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using PrimeTween;
using TMPro;
using UnityEngine;

namespace DuelChaos.View.Tests
{
    // The multiplayer menu's HOST and JOIN cards, on every screen shape of CLAUDE.md, desktop and phone, on both tabs.
    public class LobbyCardsLayoutTests
    {
        public static IEnumerable<TestCaseData> Cases()
        {
            foreach (var shape in BoardLayoutFitTests.Shapes)
                foreach (bool compact in new[] { true, false })
                    foreach (bool online in new[] { false, true })
                        yield return new TestCaseData(shape.w, shape.h, compact, online).SetName($"{shape.name}_{(compact ? "Compact" : "Desktop")}_{(online ? "Online" : "Lan")}");
        }

        private static ScreenCoverageTests.Screens Open(int w, int h, bool compact, bool online)
        {
            var screens = new ScreenCoverageTests.Screens(w, h, false, compact);
            LanLobbyView.OnlineTabOpen = online;
            try { new LanLobbyView(screens.Screen, _ => { }); }
            finally { LanLobbyView.OnlineTabOpen = false; }
            var menu = screens.Named("LanMenu");
            Tween.CompleteAll(menu);
            var group = menu.GetComponent<CanvasGroup>();
            if (group != null) Tween.CompleteAll(group);
            return screens;
        }

        [TestCaseSource(nameof(Cases))]
        public void TheCardsLieInsideTheSafeAreaWidthAndTheHostAndJoinButtonsAreInView(int w, int h, bool compact, bool online)
        {
            using (var s = Open(w, h, compact, online))
            {
                var safe = s.Rig.Root.rect;
                var viewport = s.Rig.InRoot(s.Named("Scroll"));
                foreach (string name in new[] { "HostCard", "JoinCard" })
                {
                    var rect = s.Rig.InRoot(s.Named(name));
                    Assert.GreaterOrEqual(rect.xMin, safe.xMin - 0.5f, name);
                    Assert.LessOrEqual(rect.xMax, safe.xMax + 0.5f, name);
                }
                foreach (string name in new[] { "HostButton", "JoinButton" })
                {
                    var rect = s.Rig.InRoot(s.Named(name));
                    Assert.GreaterOrEqual(rect.yMin, viewport.yMin - 0.5f, name + " top");
                    Assert.LessOrEqual(rect.yMax, viewport.yMax + 0.5f, name + " is in view without scrolling");
                }
            }
        }

        [Test]
        public void ThePhoneInLandscapePutsTheCardsSideBySide()
        {
            using (var s = Open(1280, 720, true, false))
            {
                var host = s.Rig.InRoot(s.Named("HostCard"));
                var join = s.Rig.InRoot(s.Named("JoinCard"));
                Assert.AreEqual(host.yMax, join.yMax, 0.5f, "the same row (the tops line up; the root's y goes up)");
                Assert.Less(host.xMax, join.xMin, "host on the left, join on the right");
            }
        }

        [TestCaseSource(nameof(Cases))]
        public void ThePageTakesTheWholeWidthWithASmallSwitchAndTheCardsFitTheirContent(int w, int h, bool compact, bool online)
        {
            using (var s = Open(w, h, compact, online))
            {
                var safe = s.Rig.Root.rect;
                var sw = s.Rig.InRoot(s.Named("TabLan")); var swOnline = s.Rig.InRoot(s.Named("TabOnline"));
                Assert.AreEqual(260f, swOnline.xMax - sw.xMin, 1f, "the LAN | Online switch is about 260 wide");
                var host = s.Rig.InRoot(s.Named("HostCard")); var join = s.Rig.InRoot(s.Named("JoinCard"));
                float left = Mathf.Min(host.xMin, join.xMin), right = Mathf.Max(host.xMax, join.xMax);
                Assert.AreEqual(safe.width - 2 * MenuLayout.Current.Padding, right - left, 0.5f, "the content takes the whole width between the two margins");
                Assert.AreEqual(safe.center.x, (left + right) / 2, 1f, "centred");
                var back = s.Rig.InRoot(s.Named("BackButton")); var name = s.Rig.InRoot(s.Named("NameInput"));
                Assert.GreaterOrEqual(back.xMin, safe.xMin - 0.5f); Assert.LessOrEqual(name.xMax, safe.xMax + 0.5f);
                Assert.AreEqual(320f, name.width, 1f, "the name field is 320 wide (a wrapped row is as wide as the page)");
                if (!online)
                {
                    Assert.AreEqual(host.height, join.height, 1f, "side by side, Host and Join are as tall as each other (balanced)");
                }
                // every row is inside its card
                foreach (var (button, card) in new[] { ("HostButton", host), ("JoinButton", join) })
                {
                    var r = s.Rig.InRoot(s.Named(button));
                    Assert.GreaterOrEqual(r.yMin, card.yMin - 0.5f, button); Assert.LessOrEqual(r.yMax, card.yMax + 0.5f, button);
                }
            }
        }

        [TestCaseSource(nameof(Cases))]
        public void EveryTapTargetIs48UnitsOrMoreAndTheTextOfAPhoneIs18OrMore(int w, int h, bool compact, bool online)
        {
            using (var s = Open(w, h, compact, online))
            {
                var menu = s.Named("LanMenu");
                float scale = s.Rig.Root.lossyScale.x;
                var small = menu.GetComponentsInChildren<UnityEngine.UI.Button>(false)
                    .Select(b => (b.name, r: s.Rig.InRoot((RectTransform)b.transform)))
                    .Where(b => Mathf.Min(b.r.width, b.r.height) < 47.99f).Select(b => $"{b.name} {b.r.size}").ToList();
                Assert.IsEmpty(small, "tap targets: " + string.Join(", ", small));
                var fields = menu.GetComponentsInChildren<TMPro.TMP_InputField>(false).Select(f => (f.name, r: s.Rig.InRoot((RectTransform)f.transform))).Where(f => f.r.height < 47.99f).ToList();
                Assert.IsEmpty(fields, "fields are 48 high or more");
                if (!compact) return;
                var tiny = menu.GetComponentsInChildren<TextMeshProUGUI>(false)
                    .Where(t => !string.IsNullOrEmpty(t.text) && t.fontSize * t.transform.lossyScale.x / scale < 17.99f).Select(t => $"{t.name} {t.fontSize}").ToList();
                Assert.IsEmpty(tiny, "text of 18 or more: " + string.Join(", ", tiny));
            }
        }

        [Test]
        public void TheLanPortIsUnderACollapsedAdvancedAndOnlyOnTheLanTab()
        {
            using (var s = Open(1280, 720, true, false))
            {
                Assert.IsNull(s.Screen.GetComponentsInChildren<TMPro.TMP_InputField>(false).FirstOrDefault(f => f.name == "PortInput"), "collapsed");
                s.Screen.GetComponentsInChildren<UnityEngine.UI.Button>(false).First(b => b.name == "AdvancedButton").onClick.Invoke();
                Assert.IsNotNull(s.Screen.GetComponentsInChildren<TMPro.TMP_InputField>(false).FirstOrDefault(f => f.name == "PortInput"), "open");
                var host = s.Rig.InRoot(s.Named("HostCard"));
                s.Screen.GetComponentsInChildren<UnityEngine.UI.Button>(false).First(b => b.name == "TabOnline").onClick.Invoke();
                Assert.Less(s.Rig.InRoot(s.Named("HostCard")).height, host.height, "the online host card is shorter: no port");
            }
        }

        [Test]
        public void TheCardsHaveTheirOwnAccentAndNoLineIsDrawnBetweenThem()
        {
            using (var s = Open(1280, 720, true, false))
            {
                var theme = Ui.Theme;
                // (the binder restyle: the accent is a stripe along the top of the card, not its edge)
                Color Edge(string card) => s.Named(card).GetComponentsInChildren<UnityEngine.UI.Image>(true).First(i => i.name == "DecorAccent").color;
                Assert.AreEqual(theme.you.r, Edge("HostCard").r, 0.01f, "host = orange");
                Assert.AreEqual(theme.foe.g, Edge("JoinCard").g, 0.01f, "join = teal");
            }
        }

        [TestCaseSource(nameof(Cases))]
        public void NoTextOfTheMenuIsOversizedOnAPhone(int w, int h, bool compact, bool online)
        {
            if (!compact) Assert.Pass("a desktop keeps its sizes");
            using (var s = Open(w, h, true, online))
            {
                float rootScale = s.Rig.Root.lossyScale.x;
                var big = s.Named("LanMenu").GetComponentsInChildren<TextMeshProUGUI>(false)
                    .Where(t => !string.IsNullOrEmpty(t.text) && t.fontSize * t.transform.lossyScale.x / rootScale > MenuLayout.Current.Title + 0.01f)
                    .Select(t => $"{t.name} {t.fontSize}").ToList();
                Assert.IsEmpty(big, "the largest text of the menu is the title (30 on a phone): " + string.Join(", ", big));
            }
        }

        [Test]
        public void NoLineIsDrawnUnderTheTabs()
        {
            using (var s = Open(1280, 720, true, false))
                Assert.IsNull(s.Screen.GetComponentsInChildren<RectTransform>(true).FirstOrDefault(r => r.name.StartsWith("TabMark")));
        }
    }
}

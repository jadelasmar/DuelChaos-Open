using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace DuelChaos.View.Tests
{
    // The card action menu with the longest list a card can get (Ember Lantern on the field: Special summon, Flip summon, Attack, Direct attack and Effect): on a phone every button
    // takes a tap of at least 64 x 64 units, at least 6 units from its neighbours, and the whole menu stays inside the safe area.
    public class ActionMenuTapTargetTests
    {
        public static IEnumerable<TestCaseData> Cases()
        {
            foreach (var shape in BoardLayoutFitTests.Shapes)
                foreach (bool notch in new[] { false, true })
                    yield return new TestCaseData(shape.w, shape.h, notch).SetName($"{shape.name}_{(notch ? "Notch" : "NoNotch")}");
        }

        private static ActionMenu Open(ScreenCoverageTests.Screens s, RectTransform anchor, int count)
        {
            var labels = new[] { "Special summon", "Flip summon", "Attack", "Direct attack", "Effect" };
            var menu = new ActionMenu(s.Screen, _ => { });
            menu.Show(anchor, labels.Take(count).Select(l => new CardAction(l, null, () => { })).ToList(), true);
            return menu;
        }

        [TestCaseSource(nameof(Cases))]
        public void OnAPhoneEveryActionIsAtLeast64HighAnd6Apart_AndTheMenuLiesInsideTheSafeArea(int w, int h, bool notch)
        {
            using (var s = new ScreenCoverageTests.Screens(w, h, notch, compact: true))
            {
                var anchor = Ui.Rect(s.Screen, "MenuAnchor").At(s.Screen.rect.width / 2 - 60, s.Screen.rect.height - 40, 120, 170);   // a hand card at the bottom edge: the worst place
                Open(s, anchor, 5);
                var menu = s.Named("ActionMenu");
                var buttons = menu.GetComponentsInChildren<Selectable>(false).ToList();
                Assert.AreEqual(5, buttons.Count);
                var rects = buttons.Select(b => s.Rig.InRoot((RectTransform)b.transform)).OrderBy(r => r.yMin).ToList();
                foreach (var r in rects)
                {
                    Assert.GreaterOrEqual(r.height, 64f - 0.01f, "tap height");
                    Assert.GreaterOrEqual(r.width, 64f - 0.01f, "tap width");
                }
                for (int i = 1; i < rects.Count; i++)
                    Assert.GreaterOrEqual(rects[i].yMin - rects[i - 1].yMax, 6f - 0.01f, "gap between buttons");
                var box = s.Rig.InRoot(menu);
                var root = s.Rig.InRoot(s.Screen);
                Assert.IsTrue(box.xMin >= root.xMin - 0.01f && box.xMax <= root.xMax + 0.01f && box.yMin >= root.yMin - 0.01f && box.yMax <= root.yMax + 0.01f, $"menu {box} outside the safe area {root}");
            }
        }
    }
}

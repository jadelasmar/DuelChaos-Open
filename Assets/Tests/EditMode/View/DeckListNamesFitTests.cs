using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using TMPro;
using UnityEngine;

namespace DuelChaos.View.Tests
{
    // Playtest 2026-11-16: the names of the built-in decks must not be cut off. In the card grid a name has two lines under its card; the longest ones do not fit
    // even then, so the details panel shows every name in full when its card is picked.
    public class DeckListNamesFitTests
    {
        private static readonly (int w, int h, bool compact)[] Shapes =
            { (1280, 720, true), (2400, 1080, true), (1024, 768, true), (1920, 1080, false) };

        public static IEnumerable<TestCaseData> Cases()
        {
            foreach (var s in Shapes) yield return new TestCaseData(s.w, s.h, s.compact).SetName($"{s.w}x{s.h}_{(s.compact ? "Compact" : "Desktop")}");
        }

        [TestCaseSource(nameof(Cases))]
        public void ACellHoldsTwoLinesOfNameAndTheDetailsShowTheWholeName(int w, int h, bool compact)
        {
            using (var screens = new ScreenCoverageTests.Screens(w, h, false, compact))
            {
                var view = new DeckBuilderView(screens.Screen, _ => { }, screens.Decks.LoadAll().First(d => d.name == "My Jad").id, screens.Decks, picture: _ => null);
                Canvas.ForceUpdateCanvases();
                var scope = screens.Screen.Find("DeckBuilder") ?? screens.Screen;
                var name = scope.GetComponentsInChildren<TextMeshProUGUI>(true).First(t => t.name == "Name" && t.transform.parent.name.StartsWith("Cell"));
                float line = name.GetPreferredValues("Wg", 100000, 0).y;
                Assert.GreaterOrEqual(name.rectTransform.rect.height, 2 * line - 0.5f, "two lines of the name fit its box");
                Assert.AreEqual(TextOverflowModes.Ellipsis, name.overflowMode, "a longer name ends in an ellipsis, it never runs over the card below");
                foreach (var entry in view.Model.Entries.Where(e => !e.IsHeader))
                {
                    view.SelectCard(entry.Code);
                    Assert.AreEqual(entry.Text, view.DetailName.text, "the details name the card in full");
                }
            }
        }
    }
}

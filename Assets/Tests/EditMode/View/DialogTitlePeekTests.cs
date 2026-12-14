using System.Collections.Generic;
using System.Linq;
using DuelChaos.Engine;
using NUnit.Framework;
using PrimeTween;
using TMPro;
using UnityEngine;

namespace DuelChaos.View.Tests
{
    // Seen in the live walk of Ember Lantern (Stop 8): a long Yes / No question ("Ember Lantern is attacked: designate another monster as the target of the attack instead?") wraps to three lines and its first
    // line ran under the Peek button in the corner of the box. The text of a title that wraps must stay clear of the Peek button, in every screen shape, on a phone and on a desktop.
    public class DialogTitlePeekTests
    {
        public static IEnumerable<TestCaseData> Cases()
        {
            foreach (var shape in BoardLayoutFitTests.Shapes)
                foreach (bool compact in new[] { true, false })
                    yield return new TestCaseData(shape.w, shape.h, compact).SetName($"{shape.name}_{(compact ? "Compact" : "Desktop")}");
        }

        // The area the text of a TMP object may use: its rectangle without its margins, in the root's units.
        private static Rect TextArea(HudRig rig, TextMeshProUGUI text)
        {
            var rect = rig.InRoot(text.rectTransform);
            var m = text.margin;   // left, top, right, bottom
            return Rect.MinMaxRect(rect.xMin + m.x, rect.yMin + m.w, rect.xMax - m.z, rect.yMax - m.y);
        }

        [TestCaseSource(nameof(Cases))]
        public void ALongQuestionsTitleStaysClearOfThePeekButton(int w, int h, bool compact)
        {
            using (var s = new ScreenCoverageTests.Screens(w, h, false, compact))
            {
                var prompts = s.Prompts();
                var prompt = Prompt.YesNo(s.Engine.TurnOrder[0], "Ember Lantern is attacked: designate another monster as the target of the attack instead?");
                prompts.Show(prompt, s.Engine, false, _ => true);
                var dialog = s.Named("PromptDialog");
                Tween.CompleteAll(dialog);
                var title = dialog.GetComponentsInChildren<TextMeshProUGUI>(false).First(t => t.name == "Title");
                var peek = s.Rig.InRoot((RectTransform)dialog.GetComponentsInChildren<RectTransform>(false).First(r => r.name == "PeekButton"));
                var area = TextArea(s.Rig, title);
                Assert.IsFalse(area.Overlaps(peek), $"the title's text area {area} runs under the Peek button {peek}");
            }
        }
    }
}

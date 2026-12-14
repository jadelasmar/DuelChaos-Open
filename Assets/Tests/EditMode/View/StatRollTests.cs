using System.Linq;
using DuelChaos.Engine;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;

namespace DuelChaos.View.Tests
{
    // Phase 2b part B: the roll of a card's ATK / DEF numbers (CardView.PlayStatChange) is a PrimeTween tween, not a coroutine. It ends on the new numbers,
    // is not played at the Instant speed, and a second change replaces the first.
    public class StatRollTests
    {
        private class Host : MonoBehaviour { }

        private UiTheme previousTheme;
        private float previousMotion;
        private bool previousIdle;
        private GameObject host;
        private FxView fx;

        [SetUp]
        public void SetUp()
        {
            previousTheme = Ui.Theme;
            previousMotion = CardFeel.MotionScale;
            previousIdle = CardView.IdleMotion;
            Ui.Theme = AssetDatabase.LoadAssetAtPath<UiTheme>("Assets/Settings/UiTheme.asset");
            var prefab = AssetDatabase.LoadAssetAtPath<CardView>("Assets/Prefabs/Card.prefab");
            Assert.IsNotNull(prefab, "Assets/Prefabs/Card.prefab (made by DuelChaos > Build Duel UI)");
            host = new GameObject("StatRollHost", typeof(RectTransform), typeof(Host));
            fx = new FxView((RectTransform)host.transform, prefab, host.GetComponent<Host>());
            CardFeel.MotionScale = 1;
            CardView.IdleMotion = true;
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(host);
            Ui.Theme = previousTheme;
            CardFeel.MotionScale = previousMotion;
            CardView.IdleMotion = previousIdle;
        }

        private CardView MonsterView(out Card card)
        {
            card = new Card("Rolling Monster", 4, 1000, 1000);
            return fx.Ghost(card, true, Vector2.zero, 1f, 0f);
        }

        private static string StatLine(CardView view) =>
            string.Join("\n", view.GetComponentsInChildren<TextMeshProUGUI>(true).Select(t => t.text));

        [Test]
        [Category("StatRoll")]
        public void ARollRunsAsATweenAndEndsOnTheNewNumbers()
        {
            var view = MonsterView(out var card);
            view.PlayStatChange(card, 1000, 1000, 1500, 800);
            Assert.IsTrue(view.StatRolling, "the numbers are rolling");
            view.CompleteStatRoll();
            Assert.IsFalse(view.StatRolling);
            string text = StatLine(view);
            StringAssert.Contains("1500", text);
            StringAssert.Contains("800", text);
        }

        [Test]
        [Category("StatRoll")]
        public void ASecondChangeReplacesTheFirstAndEndsOnItsNumbers()
        {
            var view = MonsterView(out var card);
            view.PlayStatChange(card, 1000, 1000, 1500, 800);
            view.PlayStatChange(card, 1500, 800, 2000, 400);
            view.CompleteStatRoll();
            Assert.IsFalse(view.StatRolling);
            string text = StatLine(view);
            StringAssert.Contains("2000", text);
            StringAssert.Contains("400", text);
        }

        [Test]
        [Category("StatRoll")]
        public void AtTheInstantSpeedNoRollStarts()
        {
            var view = MonsterView(out var card);
            CardFeel.MotionScale = 0;
            view.PlayStatChange(card, 1000, 1000, 1500, 800);
            Assert.IsFalse(view.StatRolling);
        }

        [Test]
        [Category("StatRoll")]
        public void ASpellNeverRolls()
        {
            var view = MonsterView(out _);
            var spell = new Card("A Spell", null, CardKind.Spell);
            view.PlayStatChange(spell, 0, 0, 0, 0);
            Assert.IsFalse(view.StatRolling);
        }
    }
}

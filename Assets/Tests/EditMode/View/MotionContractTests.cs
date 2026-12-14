using System.Collections;
using DuelChaos.Engine;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace DuelChaos.View.Tests
{
    // The motion contract of the view: Instant (MotionScale 0) means the end state at once, never a division by zero and never idle motion.
    public class MotionContractTests
    {
        private class Host : MonoBehaviour { }

        // Plays a coroutine of SpellTrapFx to its end without a frame loop: every tween it waits for is jumped to its end.
        private static void Drain(FxView fx, IEnumerator coroutine)
        {
            while (coroutine.MoveNext()) fx.FinishAll();
        }

        [TestCase(0f, 0f)]
        [TestCase(0.016f, 0f)]
        public void CardFeelStepAtInstantIsAFullFiniteStep(float deltaTime, float motionScale)
        {
            float step = CardFeel.LiftStep(deltaTime, motionScale);
            Assert.IsFalse(float.IsNaN(step) || float.IsInfinity(step), $"step was {step}");
            Assert.GreaterOrEqual(step, 1f);
        }

        [TestCase(0.012f, 1f, 0.1f)]
        [TestCase(0.012f, 0.5f, 0.2f)]
        public void CardFeelStepScalesWithMotionScale(float deltaTime, float motionScale, float expected) =>
            Assert.AreEqual(expected, CardFeel.LiftStep(deltaTime, motionScale), 1e-4f);

        // A live Spell / Trap link stands still when the animation speed is Instant: no breathing, no bobbing.
        [Test]
        public void SpellTrapLinkStandsStillAtInstant()
        {
            var previousTheme = Ui.Theme;
            bool previousPause = SpellTrapFx.PauseInBackground, previousIdle = CardView.IdleMotion;
            var root = new GameObject("FxTestRoot", typeof(RectTransform), typeof(Host));
            try
            {
                Ui.Theme = AssetDatabase.LoadAssetAtPath<UiTheme>("Assets/Settings/UiTheme.asset");
                SpellTrapFx.PauseInBackground = false;
                var prefab = AssetDatabase.LoadAssetAtPath<CardView>("Assets/Prefabs/Card.prefab");
                Assert.IsNotNull(prefab, "Assets/Prefabs/Card.prefab (made by DuelChaos > Build Duel UI)");
                var fx = new FxView((RectTransform)root.transform, prefab, root.GetComponent<Host>()) { TimeScale = 0 };
                var spell = new SpellTrapFx(fx, _ => null, _ => null, _ => null, () => null, () => null);

                var ghost = Object.Instantiate(prefab, fx.Root);
                var rt = (RectTransform)ghost.transform;
                var card = new Card("Test Spell");
                Drain(fx, spell.Activate(card, ghost, new Vector2(40, 60), 1f, Color.cyan, 1, null, ActivationStyle.Spell));
                Assert.AreEqual(1, spell.Charging, "the link is alive and charging");

                CardView.IdleMotion = false;   // what DuelController sets for the Instant speed
                Vector2 position = rt.anchoredPosition;
                Vector3 scale = rt.localScale;
                spell.Tick(1f);

                Assert.AreEqual(position, rt.anchoredPosition, "the card does not bob");
                Assert.AreEqual(scale, rt.localScale, "the card does not breathe");
            }
            finally
            {
                Object.DestroyImmediate(root);
                Ui.Theme = previousTheme;
                SpellTrapFx.PauseInBackground = previousPause;
                CardView.IdleMotion = previousIdle;
            }
        }
    }
}

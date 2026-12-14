using System.Collections;
using NUnit.Framework;
using PrimeTween;
using UnityEngine;
using UnityEngine.TestTools;

namespace DuelChaos.View.PlayTests
{
    // PrimeTween (free version) works on this Unity version and does what the view code relies on: real-time tweens that ignore Time.timeScale,
    // a Sequence with Chain and Group, and Stop on a tween that is in flight.
    public class PrimeTweenTests
    {
        private GameObject root;
        private float previousTimeScale;

        [SetUp]
        public void SetUp()
        {
            previousTimeScale = Time.timeScale;
            root = new GameObject("PrimeTweenTestRoot", typeof(RectTransform));
        }

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = previousTimeScale;
            Tween.StopAll();
            Object.Destroy(root);
        }

        private RectTransform NewRect(string name)
        {
            var rt = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rt.SetParent(root.transform, false);
            return rt;
        }

        [UnityTest]
        public IEnumerator AnchoredPositionTweenRunsInUnscaledTime()
        {
            Time.timeScale = 0;
            var real = NewRect("Real");
            var scaled = NewRect("Scaled");
            var end = new Vector2(100, 0);
            Tween.UIAnchoredPosition(real, Vector2.zero, end, 0.2f, Ease.Linear, useUnscaledTime: true);
            Tween.UIAnchoredPosition(scaled, Vector2.zero, end, 0.2f, Ease.Linear);
            yield return new WaitForSecondsRealtime(0.5f);
            Assert.AreEqual(end, real.anchoredPosition, "the unscaled tween reached its end although Time.timeScale is 0");
            Assert.AreEqual(Vector2.zero, scaled.anchoredPosition, "the scaled tween stood still (control)");
        }

        [UnityTest]
        public IEnumerator SequenceGroupsRunTogetherAndChainsWaitForThem()
        {
            Time.timeScale = 0;
            var a = NewRect("A");
            bool chainedStarted = false;
            float rotationWhileGroupRuns = -1;
            var sequence = Sequence.Create(useUnscaledTime: true)
                .Group(Tween.UIAnchoredPosition(a, Vector2.zero, new Vector2(50, 0), 0.1f, Ease.Linear, useUnscaledTime: true))
                .Group(Tween.Scale(a, 1f, 2f, 0.2f, Ease.Linear, useUnscaledTime: true))
                .ChainCallback(() => chainedStarted = true)
                .Chain(Tween.Rotation(a, Vector3.zero, new Vector3(0, 0, 90), 0.1f, Ease.Linear, useUnscaledTime: true));
            yield return new WaitForSecondsRealtime(0.12f);
            rotationWhileGroupRuns = a.eulerAngles.z;
            Assert.IsFalse(chainedStarted, "the chained part waits for the longest tween of the group");
            Assert.AreEqual(0f, rotationWhileGroupRuns, 0.01f);
            yield return new WaitForSecondsRealtime(0.5f);
            Assert.IsTrue(chainedStarted);
            Assert.IsFalse(sequence.isAlive);
            Assert.AreEqual(new Vector2(50, 0), a.anchoredPosition);
            Assert.AreEqual(2f, a.localScale.x, 1e-3f);
            Assert.AreEqual(90f, a.eulerAngles.z, 0.01f);
        }

        [UnityTest]
        public IEnumerator StopFreezesATweenInFlight()
        {
            var a = NewRect("A");
            var tween = Tween.UIAnchoredPosition(a, Vector2.zero, new Vector2(1000, 0), 2f, Ease.Linear, useUnscaledTime: true);
            yield return new WaitForSecondsRealtime(0.3f);
            tween.Stop();
            Vector2 frozen = a.anchoredPosition;
            Assert.IsFalse(tween.isAlive);
            Assert.Greater(frozen.x, 0f, "it had started");
            Assert.Less(frozen.x, 1000f, "it had not finished");
            yield return new WaitForSecondsRealtime(0.3f);
            Assert.AreEqual(frozen, a.anchoredPosition, "it does not move after Stop");
        }

        [UnityTest]
        public IEnumerator StopOnASequenceStopsEveryTweenInIt()
        {
            var a = NewRect("A");
            var sequence = Sequence.Create(useUnscaledTime: true)
                .Group(Tween.UIAnchoredPosition(a, Vector2.zero, new Vector2(1000, 0), 2f, Ease.Linear, useUnscaledTime: true))
                .Group(Tween.Scale(a, 1f, 5f, 2f, Ease.Linear, useUnscaledTime: true));
            yield return new WaitForSecondsRealtime(0.3f);
            sequence.Stop();
            Vector2 position = a.anchoredPosition;
            float scale = a.localScale.x;
            Assert.IsFalse(sequence.isAlive);
            yield return new WaitForSecondsRealtime(0.3f);
            Assert.AreEqual(position, a.anchoredPosition);
            Assert.AreEqual(scale, a.localScale.x, 1e-6f);
        }

        [UnityTest]
        public IEnumerator OvershootEasingPassesTheEndThenSettlesOnIt()
        {
            float peak = 0, last = -1;
            Tween.Custom(0f, 1f, 0.2f, value => { peak = Mathf.Max(peak, value); last = value; }, Easing.Overshoot(2f), useUnscaledTime: true);
            yield return new WaitForSecondsRealtime(0.5f);
            Assert.Greater(peak, 1.02f, "it overshoots the end");
            Assert.AreEqual(1f, last, 1e-4f, "and ends on it");
        }
    }
}

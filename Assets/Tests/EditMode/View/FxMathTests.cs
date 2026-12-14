using NUnit.Framework;
using UnityEngine;

namespace DuelChaos.View.Tests
{
    // The maths of the effects: how big a moment is, how much it shakes, how many pieces fly, where a card in flight is.
    public class FxMathTests
    {
        [TestCase(1, HitTier.Light)]
        [TestCase(799, HitTier.Light)]
        [TestCase(800, HitTier.Medium)]
        [TestCase(1999, HitTier.Medium)]
        [TestCase(2000, HitTier.Heavy)]
        [TestCase(8000, HitTier.Heavy)]
        public void DamageTiers(int amount, HitTier expected) => Assert.AreEqual(expected, FxMath.TierOfDamage(amount));

        [Test]
        public void GoldIsOnlyForAHeavyLoss()
        {
            Assert.AreEqual(Palette.Rift, FxMath.LifeColour(true, HitTier.Heavy));
            Assert.AreEqual(Palette.Danger, FxMath.LifeColour(true, HitTier.Medium));
            Assert.AreEqual(Palette.Danger, FxMath.LifeColour(true, HitTier.Light));
            Assert.AreEqual(Palette.You, FxMath.LifeColour(false, HitTier.Heavy), "a gain is never rift light");
        }

        [Test]
        public void BiggerMomentsAreLouder()
        {
            Assert.Less(FxMath.TraumaOf(HitTier.Light), FxMath.TraumaOf(HitTier.Medium));
            Assert.Less(FxMath.TraumaOf(HitTier.Medium), FxMath.TraumaOf(HitTier.Heavy));
            Assert.Less(FxMath.NumberSize(HitTier.Light), FxMath.NumberSize(HitTier.Heavy));
            Assert.Less(FxMath.NumberPop(HitTier.Light), FxMath.NumberPop(HitTier.Heavy));
        }

        [Test]
        public void ShakeGrowsWithTheSquareOfTheTraumaAndIsSmallerOnAPhone()
        {
            Assert.AreEqual(0f, FxMath.ShakePixels(0, false, false));
            Assert.AreEqual(FxMath.ShakePixels(1, false, false) / 4, FxMath.ShakePixels(0.5f, false, false), 1e-4f);
            Assert.Less(FxMath.ShakePixels(1, true, false), FxMath.ShakePixels(1, false, false));
        }

        [Test]
        public void ReducedEffectsDoNotShake() => Assert.AreEqual(0f, FxMath.ShakePixels(1, false, true));

        [Test]
        public void ShakeOffsetStaysInsideItsPixels()
        {
            for (float time = 0; time < 5; time += 0.037f)
            {
                var offset = FxMath.ShakeOffset(10, time);
                Assert.LessOrEqual(Mathf.Abs(offset.x), 10.001f);
                Assert.LessOrEqual(Mathf.Abs(offset.y), 10.001f);
            }
        }

        [TestCase(10, false, false, 10)]
        [TestCase(10, true, false, 5)]
        [TestCase(10, false, true, 5)]
        [TestCase(10, true, true, 3)]
        [TestCase(1, true, true, 1)]
        [TestCase(0, true, true, 0)]
        public void PieceCountIsHalvedOnAPhoneAndWhenReduced(int count, bool compact, bool reduced, int expected) =>
            Assert.AreEqual(expected, FxMath.PieceCount(count, compact, reduced));

        [Test]
        public void ReducedFlashesStaySoft()
        {
            Assert.AreEqual(1f, FxMath.FlashAlpha(1f, false));
            Assert.AreEqual(FxMath.ReducedFlashAlpha, FxMath.FlashAlpha(1f, true));
            Assert.AreEqual(0.1f, FxMath.FlashAlpha(0.1f, true), "an already soft flash is not changed");
        }

        [Test]
        public void ArcStartsAtTheStartEndsAtTheEndAndBulgesUp()
        {
            var from = new Vector2(-100, 20);
            var to = new Vector2(300, 80);
            Assert.AreEqual(from, FxMath.ArcPoint(from, to, 30, 0));
            Assert.AreEqual(to.x, FxMath.ArcPoint(from, to, 30, 1).x, 1e-3f);
            Assert.AreEqual(to.y, FxMath.ArcPoint(from, to, 30, 1).y, 1e-3f);
            var middle = FxMath.ArcPoint(from, to, 30, 0.5f);
            Assert.AreEqual(((from + to) / 2).y + 30, middle.y, 1e-3f, "the middle of the path is `lift` pixels above the straight line");
        }

        [Test]
        public void EasingsStartAtZeroEndAtOneAndNeverBackUp()
        {
            Assert.AreEqual(0f, FxMath.EaseOut(0)); Assert.AreEqual(1f, FxMath.EaseOut(1));
            Assert.AreEqual(0f, FxMath.EaseInOut(0)); Assert.AreEqual(1f, FxMath.EaseInOut(1)); Assert.AreEqual(0.5f, FxMath.EaseInOut(0.5f), 1e-6f);
            float last = 0;
            for (float t = 0; t <= 1; t += 0.05f)
            {
                Assert.GreaterOrEqual(FxMath.EaseOut(t), last);
                last = FxMath.EaseOut(t);
            }
        }

        [Test]
        public void TurnWidthIsFullAtBothEndsAndZeroInTheMiddle()
        {
            Assert.AreEqual(1f, FxMath.TurnWidth(0), 1e-5f);
            Assert.AreEqual(0f, FxMath.TurnWidth(0.5f), 1e-5f);
            Assert.AreEqual(1f, FxMath.TurnWidth(1), 1e-5f);
            Assert.AreEqual(1f, FxMath.TurnWidth(7), 1e-5f, "clamped");
        }
    }
}

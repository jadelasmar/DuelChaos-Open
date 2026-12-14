using NUnit.Framework;
using UnityEngine;

namespace DuelChaos.View.Tests
{
    // The Animation speed setting scales every beat of the duel: the effects and the Standby pause read AnimationSpeed.Delay (a time multiplier).
    public class AnimationSpeedTests
    {
        private int saved;

        [SetUp] public void Save() => saved = AnimationSpeed.Index;
        [TearDown] public void Restore() { AnimationSpeed.Index = saved; if (saved == 0) PlayerPrefs.DeleteKey(AnimationSpeed.Key); }

        [TestCase("0.5x", 2f)]
        [TestCase("1x", 1f)]
        [TestCase("2x", 0.5f)]
        [TestCase("Instant", 0f)]
        public void EverySpeedScalesTheBeatsByItsFactor(string name, float factor)
        {
            AnimationSpeed.Index = System.Array.IndexOf(AnimationSpeed.Names, name);
            Assert.AreEqual(name, AnimationSpeed.Name);
            Assert.AreEqual(factor, AnimationSpeed.Delay, 1e-6f);
            Assert.AreEqual(name == "Instant", AnimationSpeed.IsInstant);
        }

        [Test]
        public void TheCycleGoesSlowToFastAndOldSavedSpeedsKeepTheirMeaning()
        {
            AnimationSpeed.Index = 3;
            var seen = new System.Collections.Generic.List<string> { AnimationSpeed.Name };
            for (int i = 0; i < 4; i++) { AnimationSpeed.Next(); seen.Add(AnimationSpeed.Name); }
            CollectionAssert.AreEqual(new[] { "0.5x", "1x", "2x", "Instant", "0.5x" }, seen);
            Assert.AreEqual("1x", AnimationSpeed.Names[0], "a saved 0, 1 or 2 is still 1x, 2x or Instant");
            Assert.AreEqual("2x", AnimationSpeed.Names[1]);
            Assert.AreEqual("Instant", AnimationSpeed.Names[2]);
        }

        [Test]
        public void ABattleBeatIsReadableAtNormalSpeedAndTheAttackLastsAtLeastOne()
        {
            Assert.GreaterOrEqual(SoundTiming.BattleBeat, 0.5f);
            Assert.GreaterOrEqual(SoundTiming.AttackToImpact + 0.18f, SoundTiming.BattleBeat, "the lunge, the hit and the return");
        }
    }
}

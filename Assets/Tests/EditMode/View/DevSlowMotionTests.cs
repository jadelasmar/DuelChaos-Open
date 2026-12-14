using NUnit.Framework;

namespace DuelChaos.View.Tests
{
    public class DevSlowMotionTests
    {
        [TestCase(1f, 1f)]
        [TestCase(0.5f, 2f)]
        [TestCase(0.25f, 4f)]
        [TestCase(0f, 1f)]
        [TestCase(-1f, 1f)]
        [TestCase(2f, 1f)]
        public void ASpeedBecomesATimeMultiplier(float speed, float expected) => Assert.AreEqual(expected, DevSlowMotion.FromSpeed(speed));
    }
}

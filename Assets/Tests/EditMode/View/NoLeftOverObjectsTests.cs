using NUnit.Framework;
using UnityEngine;

namespace DuelChaos.View.Tests
{
    // The guard itself: an object a test leaves in the scene is reported by name and removed again, and what a test cleans up is not reported.
    public class NoLeftOverObjectsTests
    {
        [Test]
        public void AnObjectLeftInTheSceneFailsTheTestAndIsRemoved()
        {
            NoLeftOverObjectsAttribute.Begin();
            var leak = new GameObject("DeliberateLeak");
            var failure = Assert.Throws<AssertionException>(() => NoLeftOverObjectsAttribute.Check("Some test"));
            StringAssert.Contains("DeliberateLeak", failure.Message);
            StringAssert.Contains("Some test", failure.Message);
            Assert.IsTrue(leak == null, "the leftover is destroyed, so one leak is one failure");
        }

        [Test]
        public void AnObjectTheTestRemovesItselfIsNotAnError()
        {
            NoLeftOverObjectsAttribute.Begin();
            Object.DestroyImmediate(new GameObject("Tidy"));
            Assert.DoesNotThrow(() => NoLeftOverObjectsAttribute.Check("Some test"));
        }
    }
}

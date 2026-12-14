using NUnit.Framework;
using UnityEngine;

namespace DuelChaos.View.Tests
{
    // The start screens (mode picker, 2v2 setup) and a duel wait the same time before they follow a new screen shape.
    public class ShapeSettleTests
    {
        private static ScreenMetrics Shape(int w, int h) => ScreenMetrics.Of(w, h, new Rect(0, 0, w, h), false);

        [Test]
        public void ANewShapeIsNotSettledTheFirstTimeItIsSeen()
        {
            Assert.IsFalse(new ShapeSettle().Settled(Shape(1280, 720), 10f));
        }

        [Test]
        public void TheShapeIsNotSettledBeforeTheSettleTime()
        {
            var settle = new ShapeSettle();
            settle.Settled(Shape(1280, 720), 10f);
            Assert.IsFalse(settle.Settled(Shape(1280, 720), 10f + ShapeSettle.Seconds - 0.01f));
        }

        [Test]
        public void TheShapeIsSettledOnceItStayedForTheSettleTime()
        {
            var settle = new ShapeSettle();
            settle.Settled(Shape(1280, 720), 10f);
            Assert.IsTrue(settle.Settled(Shape(1280, 720), 10f + ShapeSettle.Seconds));
        }

        [Test]
        public void ADifferentShapeRestartsTheWait()
        {
            var settle = new ShapeSettle();
            settle.Settled(Shape(1280, 720), 10f);
            settle.Settled(Shape(1024, 768), 10.2f);   // dragged on
            Assert.IsFalse(settle.Settled(Shape(1024, 768), 10.4f), "0.2 s since the last change");
            Assert.IsTrue(settle.Settled(Shape(1024, 768), 10.5f));
        }

        [Test]
        public void ResetRestartsTheWait()
        {
            var settle = new ShapeSettle();
            settle.Settled(Shape(1280, 720), 10f);
            settle.Reset();
            Assert.IsFalse(settle.Settled(Shape(1280, 720), 11f), "first sight again");
        }
    }
}

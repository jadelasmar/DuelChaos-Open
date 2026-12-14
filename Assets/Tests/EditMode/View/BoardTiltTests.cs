using NUnit.Framework;

namespace DuelChaos.View.Tests
{
    // The tilted board is scaled so its top clears the Field slots by a little and not by a strip of nothing (Jad, 2026-10-26).
    public class BoardTiltTests
    {
        private const float Tilt = 20, PanelWidth = 336;   // the default board tilt; the side panel the board lies right of

        private static readonly (float width, float height)[] Shapes =
            { (1920, 1080), (2400, 1080), (1920, 1200), (1440, 1080), (1280, 720) };

        private static BoardLayout Layout(bool tag, float boardWidth, float boardHeight) =>
            tag ? BoardLayout.TwoVsTwo(boardWidth, boardHeight) : BoardLayout.OneVsOne(boardWidth, boardHeight);

        [Test]
        public void AFlatBoardIsNotScaled()
        {
            Assert.AreEqual(1, BoardTilt.FitScale(0, 1080, 0, 0, 1080, 146, 102, 700, 1584));
        }

        [Test]
        public void TheScreenPositionOfTheBottomEdgeDoesNotMove()
        {
            Assert.AreEqual(1080, BoardTilt.ScreenTop(Tilt, 1.3f, 0, 1080, 0), 0.01f);
        }

        [Test]
        public void TheTopOfTheBoardLandsJustUnderTheFieldSlots([ValueSource(nameof(Shapes))] (float width, float height) shape, [Values(false, true)] bool tag)
        {
            float boardWidth = shape.width - PanelWidth;
            var layout = Layout(tag, boardWidth, shape.height);
            float scale = BoardTilt.FitScale(Tilt, shape.height, 0, 0, shape.height, layout.ContentTop, layout.FieldBottomClearance, layout.ContentWidth, boardWidth);
            float top = BoardTilt.ScreenTop(Tilt, scale, shape.height - layout.ContentTop, shape.height, 0);

            Assert.GreaterOrEqual(scale, 1);
            Assert.LessOrEqual(scale * layout.ContentWidth, boardWidth, "the widest row stays on the board");
            bool limited = scale >= BoardTilt.MaxScale - 0.001f || scale * layout.ContentWidth >= boardWidth - 2 * BoardTilt.SideMargin - 0.5f;
            if (!limited) Assert.AreEqual(layout.FieldBottomClearance, top, 0.5f, "the top of the board clears the Field slots by the set gap");
            else Assert.GreaterOrEqual(top, layout.FieldBottomClearance - 0.5f, "never above the Field slots' clearance");
        }
    }
}

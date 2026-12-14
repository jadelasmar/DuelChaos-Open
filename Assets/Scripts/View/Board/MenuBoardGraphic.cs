using UnityEngine;
using UnityEngine.UI;

namespace DuelChaos.View
{
    // The board art of the main menu, drawn as one mesh of outlined quads: two rows of five zones (the far row teal, the near row orange) projected by BoardPose, the fan
    // of five cards of the DECK BUILDER state and the two crossing cards of the TRADE state. Three layers can sit in different poses while a tween runs (the zone fills, the outlines, the hand: the depth parallax);
    // at rest they are one. A pose change rebuilds the mesh (about a hundred vertices, only while a tween runs); at rest nothing redraws.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class MenuBoardGraphic : MaskableGraphic
    {
        private const int FilledZones = 3, HandCards = 5;

        public Color Far = Color.cyan, Near = Color.yellow;   // the two rows
        public float LineWidth = 3;                           // canvas units, the same on every row
        public float FillSpread, HandSpread;                  // stagger: the share of a layer's progress between one zone (card) and the next; 0 = all at once
        private BoardPose pose = BoardPose.For(BoardState.Rest), linesPose = BoardPose.For(BoardState.Rest), handPose = BoardPose.For(BoardState.Rest);
        private static readonly Vector2 Extent = BoardPose.MaxExtent();
        private static readonly UIVertex[] quad = new UIVertex[4];

        public void Set(in BoardPose fills, in BoardPose lines, in BoardPose hand)
        {
            pose = fills; linesPose = lines; handPose = hand;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            var area = rectTransform.rect;
            if (area.width <= 0 || area.height <= 0) return;
            if (pose.Alpha > 0.001f || linesPose.Alpha > 0.001f) Zones(vh, area);
            if (handPose.Hand > 0.001f && handPose.Alpha > 0.001f) Hand(vh, area);
            if (handPose.Swap > 0.001f && handPose.Alpha > 0.001f) Swap(vh, area);
        }

        // The TRADE state: a card leaves the middle zone of each row and crosses the board to the other row's middle zone, the two passing on opposite sides (an arc
        // each), so at rest the far colour lies in the near row and the near colour in the far row. They lie on the board (projected like the zones) and ride the hand layer.
        private void Swap(VertexHelper vh, Rect area)
        {
            float fit = Fit(area, handPose), p = Mathf.Clamp01(handPose.Swap), arc = Mathf.Sin(p * Mathf.PI) * (BoardPose.ZoneW + BoardPose.ColumnGap);
            var centre = Centre(area, handPose);
            float rowY = (BoardPose.RowGap + BoardPose.ZoneH) / 2, halfW = BoardPose.ZoneW * 0.4f, halfH = BoardPose.ZoneH * 0.4f;
            float show = Mathf.Clamp01(handPose.Swap * 3) * handPose.Alpha;
            for (int card = 0; card < 2; card++)
            {
                float side = card == 0 ? 1 : -1;   // card 0 starts in the far row and passes on the right; card 1 starts in the near row and passes on the left
                float x = side * arc, y = side * Mathf.Lerp(rowY, -rowY, p);
                var (a, b, c, d) = Corners(handPose, centre, fit, x - halfW, x + halfW, y + halfH, y - halfH, out _);
                var colour = card == 0 ? Far : Near;
                Quad(vh, a, b, c, d, With(colour, 0.35f * show));
                Outline(vh, a, b, c, d, With(colour, show));
            }
        }

        private void Zones(VertexHelper vh, Rect area)
        {
            float fillFit = Fit(area, pose), lineFit = Fit(area, linesPose);
            var fillCentre = Centre(area, pose);
            var lineCentre = Centre(area, linesPose);
            for (int row = 0; row < 2; row++)
            {
                float top = row == 0 ? BoardPose.RowGap / 2 + BoardPose.ZoneH : -BoardPose.RowGap / 2, bottom = top - BoardPose.ZoneH;
                var colour = row == 0 ? Far : Near;
                for (int i = 0; i < BoardPose.Columns; i++)
                {
                    float x0 = -BoardPose.Width / 2 + i * (BoardPose.ZoneW + BoardPose.ColumnGap), x1 = x0 + BoardPose.ZoneW;
                    float fill = row == 1 && i < FilledZones ? Mathf.Clamp01(BoardPose.Staggered(pose.Fill, i, FilledZones, FillSpread)) : 0;
                    if (fill > 0 && pose.Alpha > 0.001f)
                    {
                        var (fa, fb, fc, fd) = Corners(pose, fillCentre, fillFit, x0, x1, top, bottom, out _);
                        Quad(vh, fa, fb, fc, fd, With(colour, 0.5f * fill * pose.Alpha));
                    }
                    if (linesPose.Alpha <= 0.001f) continue;
                    var (a, b, c, d) = Corners(linesPose, lineCentre, lineFit, x0, x1, top, bottom, out float depth);
                    float shade = linesPose.Alpha * Mathf.Lerp(0.55f, 1, Mathf.InverseLerp(0.8f, 1.2f, depth));   // the far row is fainter
                    Outline(vh, a, b, c, d, With(colour, shade));
                }
            }
        }

        private static float Fit(Rect area, in BoardPose p) => Mathf.Min(area.width * 0.96f / Extent.x, area.height * 0.92f / Extent.y) * p.Scale;

        private static Vector2 Centre(Rect area, in BoardPose p) => area.center + new Vector2(0, p.Shift * area.height * 0.17f);

        private static (Vector2, Vector2, Vector2, Vector2) Corners(in BoardPose p, Vector2 centre, float fit, float x0, float x1, float top, float bottom, out float depth)
        {
            var a = centre + BoardPose.Project(x0, top, p, out depth) * fit;
            var b = centre + BoardPose.Project(x1, top, p, out _) * fit;
            var c = centre + BoardPose.Project(x1, bottom, p, out _) * fit;
            var d = centre + BoardPose.Project(x0, bottom, p, out _) * fit;
            return (a, b, c, d);
        }

        // Five cards fanned about a point below the board: they spread and turn as Hand goes 0 to 1, one after another (left to right) while it moves.
        private void Hand(VertexHelper vh, Rect area)
        {
            float height = area.height * 0.2f, width = height * 0.72f, baseY = area.yMin + height * 0.9f;
            for (int i = 0; i < HandCards; i++)
            {
                int o = i - 2;
                float dealt = BoardPose.Staggered(handPose.Hand, i, HandCards, HandSpread);   // may pass 1 (the overshoot)
                if (dealt <= 0.001f) continue;
                var middle = new Vector2(area.center.x + o * width * 0.7f * dealt, baseY - o * o * height * 0.035f * dealt);
                float angle = -o * 8 * dealt * Mathf.Deg2Rad, cos = Mathf.Cos(angle), sin = Mathf.Sin(angle);
                Vector2 Corner(float sx, float sy) => middle + new Vector2(sx * width / 2 * cos - sy * height / 2 * sin, sx * width / 2 * sin + sy * height / 2 * cos);
                var a = Corner(-1, 1); var b = Corner(1, 1); var c = Corner(1, -1); var d = Corner(-1, -1);
                float show = Mathf.Clamp01(dealt) * handPose.Alpha;
                Quad(vh, a, b, c, d, With(Near, 0.05f * show));
                Outline(vh, a, b, c, d, With(Near, show));
            }
        }

        private static Color32 With(Color colour, float alpha) => new Color(colour.r, colour.g, colour.b, Mathf.Clamp01(alpha));

        private void Outline(VertexHelper vh, Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color32 colour)
        {
            Line(vh, a, b, colour); Line(vh, b, c, colour); Line(vh, c, d, colour); Line(vh, d, a, colour);
        }

        // A segment as a quad, lengthened by half the width at both ends so the corners close.
        private void Line(VertexHelper vh, Vector2 from, Vector2 to, Color32 colour)
        {
            var along = to - from;
            if (along.sqrMagnitude < 1e-6f) return;
            along.Normalize();
            var side = new Vector2(-along.y, along.x) * LineWidth / 2;
            var start = from - along * LineWidth / 2;
            var end = to + along * LineWidth / 2;
            Quad(vh, start + side, end + side, end - side, start - side, colour);
        }

        private static void Quad(VertexHelper vh, Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color32 colour)
        {
            var v = UIVertex.simpleVert;
            v.color = colour;
            v.position = a; quad[0] = v;
            v.position = b; quad[1] = v;
            v.position = c; quad[2] = v;
            v.position = d; quad[3] = v;
            vh.AddUIVertexQuad(quad);
        }
    }
}

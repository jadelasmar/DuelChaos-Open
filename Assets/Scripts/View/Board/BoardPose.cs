using UnityEngine;

namespace DuelChaos.View
{
    // The states of the main menu's board art (the entry that is selected or hovered picks one).
    public enum BoardState { Rest, Play, Decks, Settings, Quit }

    // One look of the board art: plain numbers, so a tween is a Lerp between two of them and a test can read them. Pitch 0 = standing up facing the viewer, 90 = lying flat
    // on the table; Yaw turns it about the vertical axis; Fill = how far the first three zones of the bottom row are filled (0..1); Hand = the fan of five cards below
    // (0..1); Gear = the gear in the corner (0..1); Shift lifts the board to make room for the hand (0..1); Alpha fades the board; Swap = how far the two cards of the
    // TRADE state have crossed the board to each other's row (0..1).
    public struct BoardPose
    {
        public float Pitch, Yaw, Scale, Fill, Hand, Gear, Shift, Alpha, Swap;

        // Zone grid in board units (one zone = 1 wide): two rows of five, the top row the far one.
        public const int Columns = 5;
        public const float ZoneW = 1, ZoneH = 1.4f, ColumnGap = 0.14f, RowGap = 0.5f, CameraDistance = 8;
        public const float Width = Columns * ZoneW + (Columns - 1) * ColumnGap, Height = 2 * ZoneH + RowGap;

        private static readonly BoardPose[] Poses =
        {
            new BoardPose { Pitch = 60, Scale = 1, Alpha = 1 },                                  // Rest
            new BoardPose { Pitch = 36, Scale = 1, Alpha = 1, Fill = 1 },                        // Play: tilts toward the viewer, the first three zones fill
            new BoardPose { Pitch = 80, Scale = 0.88f, Alpha = 1, Hand = 1, Shift = 1 },         // Decks: flat and a little smaller, a hand of five below
            new BoardPose { Pitch = 60, Yaw = 28, Scale = 0.95f, Alpha = 1, Gear = 1 },          // Settings: turned sideways, a gear in the corner
            new BoardPose { Pitch = 60, Scale = 1, Alpha = 0.3f },                               // Quit: fades
        };

        public static BoardPose For(BoardState state) => Poses[(int)state];

        public static BoardPose Lerp(in BoardPose a, in BoardPose b, float t) => new BoardPose
        {
            Pitch = Mathf.LerpUnclamped(a.Pitch, b.Pitch, t), Yaw = Mathf.LerpUnclamped(a.Yaw, b.Yaw, t), Scale = Mathf.LerpUnclamped(a.Scale, b.Scale, t),
            Fill = Mathf.LerpUnclamped(a.Fill, b.Fill, t), Hand = Mathf.LerpUnclamped(a.Hand, b.Hand, t), Gear = Mathf.LerpUnclamped(a.Gear, b.Gear, t),
            Shift = Mathf.LerpUnclamped(a.Shift, b.Shift, t), Alpha = Mathf.LerpUnclamped(a.Alpha, b.Alpha, t), Swap = Mathf.LerpUnclamped(a.Swap, b.Swap, t),
        };

        // Ease-out with a slight overshoot (strength 0 = plain ease-out cubic, 1.70158 = the classic back ease, about 10%). u is clamped to 0..1; the result may pass 1.
        public static float OutBack(float u, float overshoot)
        {
            u = Mathf.Clamp01(u) - 1;
            return 1 + (overshoot + 1) * u * u * u + overshoot * u * u;
        }

        // Progress (0..1) of item `index` of `count` that start one after another: the first starts at 0, the next ones `spread` (a share of the whole progress) later, and
        // every one is done at progress 1 (so a layer at rest is whole). What the progress overshoots past 1 is added to every item alike.
        public static float Staggered(float progress, int index, int count, float spread) =>
            Mathf.Clamp01(Mathf.Min(progress, 1) * (1 + (count - 1) * spread) - index * spread) + Mathf.Max(0, progress - 1);

        // A point of the board plane (x right, y up, origin at the centre) on the screen, in board units; depth = the perspective factor (1 at the centre, below 1 farther).
        // Not real 3D: two rotations and a divide.
        public static Vector2 Project(float x, float y, in BoardPose pose, out float depth)
        {
            float pitch = pose.Pitch * Mathf.Deg2Rad, yaw = pose.Yaw * Mathf.Deg2Rad;
            float y1 = y * Mathf.Cos(pitch), z1 = y * Mathf.Sin(pitch);
            float x2 = x * Mathf.Cos(yaw) + z1 * Mathf.Sin(yaw), z2 = -x * Mathf.Sin(yaw) + z1 * Mathf.Cos(yaw);
            depth = CameraDistance / (CameraDistance + z2);
            return new Vector2(x2 * depth, y1 * depth);
        }

        // The largest size the board takes over all states (at Scale 1), so one fit factor keeps every state inside its room.
        public static Vector2 MaxExtent()
        {
            float w = 0, h = 0;
            for (int i = 0; i < Poses.Length; i++)
            {
                float minX = float.MaxValue, maxX = float.MinValue, minY = float.MaxValue, maxY = float.MinValue;
                for (int c = 0; c < 4; c++)
                {
                    var p = Project((c & 1) == 0 ? -Width / 2 : Width / 2, (c & 2) == 0 ? -Height / 2 : Height / 2, Poses[i], out _);
                    minX = Mathf.Min(minX, p.x); maxX = Mathf.Max(maxX, p.x); minY = Mathf.Min(minY, p.y); maxY = Mathf.Max(maxY, p.y);
                }
                w = Mathf.Max(w, maxX - minX); h = Mathf.Max(h, maxY - minY);
            }
            return new Vector2(w, h);
        }
    }
}

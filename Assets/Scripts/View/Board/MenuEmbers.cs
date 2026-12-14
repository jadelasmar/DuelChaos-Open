using UnityEngine;
using UnityEngine.UI;

namespace DuelChaos.View
{
    // A one-shot burst of embers for the main menu: the pieces are fixed numbers made once, a burst only sets where it starts and how far it has run (Progress 0..1), and the
    // mesh is rebuilt only while MenuBoard's tween moves that value. At rest (Progress 0 or 1) it draws nothing and costs nothing.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class MenuEmbers : MaskableGraphic
    {
        public const int MaxCount = 24;

        // Per piece: the direction (unit), the share of the reach it flies, a size factor. Fixed seed: the same burst every time.
        private static readonly Vector2[] Direction = new Vector2[MaxCount];
        private static readonly float[] Reach = new float[MaxCount], Size = new float[MaxCount];
        private static readonly UIVertex[] quad = new UIVertex[4];

        private Vector2 origin;
        private float reach, size, progress;
        private int count;

        static MenuEmbers()
        {
            var random = new System.Random(11);
            for (int i = 0; i < MaxCount; i++)
            {
                float degrees = Mathf.Lerp(-35, 75, (float)random.NextDouble());   // mostly to the right and up: toward the board, rising like heat
                Direction[i] = new Vector2(Mathf.Cos(degrees * Mathf.Deg2Rad), Mathf.Sin(degrees * Mathf.Deg2Rad));
                Reach[i] = Mathf.Lerp(0.4f, 1, (float)random.NextDouble());
                Size[i] = Mathf.Lerp(0.6f, 1.2f, (float)random.NextDouble());
            }
        }

        // reach and size in canvas units; origin in this graphic's local space.
        public void Begin(Vector2 origin, int count, float reach, float size)
        {
            this.origin = origin;
            this.count = Mathf.Clamp(count, 0, MaxCount);
            this.reach = reach;
            this.size = size;
            Progress = 0;
        }

        public float Progress
        {
            get => progress;
            set { progress = value; SetVerticesDirty(); }
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            if (count == 0 || progress <= 0 || progress >= 1) return;
            float travel = 1 - (1 - progress) * (1 - progress);   // out-quad: a quick push, then they hang and fade
            float fade = 1 - progress * progress;
            var tint = color;
            for (int i = 0; i < count; i++)
            {
                var at = origin + Direction[i] * (reach * Reach[i] * travel) + new Vector2(0, reach * 0.25f * progress * progress);   // heat lifts them a little
                float half = size * Size[i] * (1 - 0.6f * progress) / 2;
                var v = UIVertex.simpleVert;
                v.color = new Color(tint.r, tint.g, tint.b, tint.a * fade);
                v.position = at + new Vector2(-half, half); quad[0] = v;
                v.position = at + new Vector2(half, half); quad[1] = v;
                v.position = at + new Vector2(half, -half); quad[2] = v;
                v.position = at + new Vector2(-half, -half); quad[3] = v;
                vh.AddUIVertexQuad(quad);
            }
        }
    }
}

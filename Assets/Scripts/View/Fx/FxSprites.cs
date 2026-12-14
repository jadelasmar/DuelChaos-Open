using UnityEngine;

namespace DuelChaos.View
{
    // Soft round sprites made in code (no art files needed): a glow (flash, particles) and a thin ring.
    public static class FxSprites
    {
        private static Sprite glow, ring, shadow;

        public static Sprite Glow => glow != null ? glow : glow = Make(false);
        public static Sprite Ring => ring != null ? ring : ring = Make(true);

        // A soft-edged dark box for the shadow of a lifted card: 9-sliced (use Image.Type.Sliced), so it fits any card size.
        public static Sprite Shadow => shadow != null ? shadow : shadow = MakeShadow();

        private static Sprite MakeShadow()
        {
            const int size = 64, border = 28;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float edge = Mathf.Min(Mathf.Min(x, size - 1 - x), Mathf.Min(y, size - 1 - y)) / (float)border;   // 0 at the border .. 1 inside
                    float a = Mathf.SmoothStep(0, 1, Mathf.Clamp01(edge));
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255));
                }
            texture.SetPixels32(pixels);
            texture.Apply();
            return Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100, 0, SpriteMeshType.FullRect, new Vector4(border, border, border, border));
        }

        // The card highlight: a hollow frame (a bright line just outside the card's edge, a soft glow outwards, an empty middle),
        // made to be drawn 9-sliced so the corners keep their shape on any card size.
        // FrameScale: card units per texture pixel (a field card is shown at about 0.4x, so the line is drawn 2.5x thicker to stay visible).
        // FrameOutside: how far the Image reaches outside the card on each side (the 18 px glow band, scaled).
        public const float FrameScale = 2.5f;
        public const float FrameOutside = 18 * FrameScale;
        private static Sprite frame;
        public static Sprite Frame => frame != null ? frame : frame = MakeFrame(64, 4f, 13f, 0.7f, 0);

        // The four highlight shapes, so the states are told apart without colour: a soft glowing frame
        // (selectable), a crisp line with no glow (selected), corner brackets like a sight (targeted) and a thick halo (attacker). All share the card
        // edge 18 px in from the sprite's edge, so they are placed the same way (FrameOutside, FrameScale).
        private static Sprite line, reticle, halo;

        public static Sprite HighlightSprite(HighlightShape shape)
        {
            switch (shape)
            {
                case HighlightShape.Line: return line != null ? line : line = MakeFrame(64, 6f, 0f, 0f, 0);
                case HighlightShape.Reticle: return reticle != null ? reticle : reticle = MakeFrame(96, 5f, 10f, 0.6f, 22);
                case HighlightShape.Halo: return halo != null ? halo : halo = MakeFrame(64, 7f, 16f, 0.95f, 0);
                default: return Frame;
            }
        }

        // A zone on the board: a thin rounded neon line with a soft glow outside it, 9-sliced so it fits any zone size. Nothing in the middle: the zone's
        // glass fill and the backdrop show through.
        public const float ZoneInset = 6;   // how far the line of the frame sprite lies in from its edge (texture pixels)
        private static Sprite zoneFrame;
        public static Sprite ZoneFrame => zoneFrame != null ? zoneFrame : zoneFrame = MakeZoneFrame();

        private static Sprite MakeZoneFrame()
        {
            const int size = 48, inset = 6;
            const float radius = 7f, line = 1.5f;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    // Signed distance to a rounded rectangle that starts `inset` pixels in from the texture's edge (negative = inside).
                    float cx = Mathf.Abs(x + 0.5f - size / 2f) - (size / 2f - inset - radius);
                    float cy = Mathf.Abs(y + 0.5f - size / 2f) - (size / 2f - inset - radius);
                    float d = Mathf.Sqrt(Mathf.Max(cx, 0) * Mathf.Max(cx, 0) + Mathf.Max(cy, 0) * Mathf.Max(cy, 0)) + Mathf.Min(Mathf.Max(cx, cy), 0) - radius;
                    float a;
                    if (d < -line) a = 0;                                         // clear inside
                    else if (d <= 0) a = 1;                                       // the line
                    else a = Mathf.Pow(Mathf.Clamp01(1 - d / inset), 2) * 0.5f;   // the neon glow outside
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255));
                }
            texture.SetPixels32(pixels);
            texture.Apply();
            var border = new Vector4(inset + radius, inset + radius, inset + radius, inset + radius);
            return Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100, 0, SpriteMeshType.FullRect, border);
        }

        // A highlight sprite: a bright line just outside the card's edge and a glow outwards (glowWidth 0 = none). arm > 0 keeps only the corners: an L
        // of that many pixels along each edge (the brackets of a sight); the rest of the edge is left empty and stretches empty when sliced.
        private static Sprite MakeFrame(int size, float line, float glowWidth, float glowAlpha, int arm)
        {
            const int edge = 18;   // the card's edge sits 18 px in from the texture's edge
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    // How far this pixel is outside the card's rectangle (negative = inside it).
                    float px = x + 0.5f, py = y + 0.5f;
                    float dx = Mathf.Max(edge - px, px - (size - edge));
                    float dy = Mathf.Max(edge - py, py - (size - edge));
                    float outside = dx > 0 || dy > 0 ? Mathf.Sqrt(Mathf.Max(dx, 0) * Mathf.Max(dx, 0) + Mathf.Max(dy, 0) * Mathf.Max(dy, 0)) : Mathf.Max(dx, dy);
                    float a;
                    if (outside < -1.5f) a = 0;                                     // inside the card: nothing, the art stays clean
                    else if (outside <= line) a = 1;                                // the bright line
                    else a = glowWidth <= 0 ? 0 : Mathf.Pow(Mathf.Clamp01(1 - (outside - line) / glowWidth), 2) * glowAlpha;   // the glow outwards
                    bool nearCornerX = px < edge + arm || px > size - edge - arm, nearCornerY = py < edge + arm || py > size - edge - arm;
                    if (arm > 0 && !(nearCornerX && nearCornerY)) a = 0;            // brackets: only the corners
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255));
                }
            texture.SetPixels32(pixels);
            texture.Apply();
            float corner = arm > 0 ? edge + arm : edge + 6;   // the corners (glow + line + a little inside, or a whole bracket) do not stretch
            var border = new Vector4(corner, corner, corner, corner);
            return Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100, 0, SpriteMeshType.FullRect, border);
        }

        private static Sprite Make(bool asRing)
        {
            const int size = 128;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float d = Vector2.Distance(new Vector2(x, y), new Vector2(size / 2f - 0.5f, size / 2f - 0.5f)) / (size / 2f);   // 0 centre .. 1 edge
                    float a = asRing ? Mathf.Clamp01(1 - Mathf.Abs(d - 0.85f) / 0.1f) : Mathf.Clamp01(1 - d);
                    a = asRing ? a : a * a;
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255));
                }
            texture.SetPixels32(pixels);
            texture.Apply();
            return Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100);
        }
    }
}

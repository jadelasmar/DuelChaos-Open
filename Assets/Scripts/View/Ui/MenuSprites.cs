using System;
using System.Collections.Generic;
using UnityEngine;

namespace DuelChaos.View
{
    public enum MenuIcon { Lan, Decks, Settings, Quit, Lab, Replay, Play, Pause, Step, Restart, Close }   // Replay is the menu entry; Play .. Close are the buttons of the replay bar

    // The pictures of the main menu, all made once in code (no art files, no runtime effect): the icons and a soft glow. Everything is white or alpha-only so an Image tints it with a theme token; a sprite
    // is cached by its parameters, so a screen built twice makes nothing new. "Depth" is these pixels, never a per-frame computation.
    public static class MenuSprites
    {
        private static readonly Dictionary<MenuIcon, Sprite> icons = new Dictionary<MenuIcon, Sprite>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { icons.Clear(); softs.Clear(); }

        private static Texture2D NewTexture(int width, int height, string name) =>
            new Texture2D(width, height, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave, name = name };

        // A soft glow round a rounded rectangle (a lifted card, a selected tile): 9-sliced, alpha only, made once. The sprite's border is radius + blur.
        private static readonly Dictionary<(int, int), Sprite> softs = new Dictionary<(int, int), Sprite>();

        public static Sprite Soft(int radius, int blur)
        {
            var key = (radius, blur);
            if (softs.TryGetValue(key, out var cached) && cached != null) return cached;
            int border = radius + blur, size = 2 * border + 4;
            var texture = NewTexture(size, size, $"MenuSoft{radius}_{blur}");
            var pixels = new Color32[size * size];
            float half = size / 2f - blur;   // the rectangle's half size
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = Mathf.Abs(x + 0.5f - size / 2f) - (half - radius), dy = Mathf.Abs(y + 0.5f - size / 2f) - (half - radius);
                    float outside = Mathf.Sqrt(Mathf.Max(dx, 0) * Mathf.Max(dx, 0) + Mathf.Max(dy, 0) * Mathf.Max(dy, 0)) + Mathf.Min(Mathf.Max(dx, dy), 0) - radius;
                    float alpha = outside <= 0 ? 1 : Mathf.Pow(Mathf.Clamp01(1 - outside / blur), 2.2f);
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(alpha * 255));
                }
            texture.SetPixels32(pixels);
            texture.Apply();
            return softs[key] = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100, 0, SpriteMeshType.FullRect, new Vector4(border, border, border, border));
        }

        // ---------------------------------------------------------------- icons

        private const int IconSize = 64, Samples = 2;

        public static Sprite Icon(MenuIcon icon)
        {
            if (icons.TryGetValue(icon, out var cached) && cached != null) return cached;
            Sprite made;
            if (icon == MenuIcon.Settings) made = UiSprites.Gear();
            else made = Raster(icon.ToString(), IconSize, CoverageOf(icon));
            return icons[icon] = made;
        }

        private static Func<float, float, bool> CoverageOf(MenuIcon icon)
        {
            switch (icon)
            {
                case MenuIcon.Lan: return Lan;
                case MenuIcon.Decks: return Cards;
                case MenuIcon.Quit: return Power;
                case MenuIcon.Replay: return ReplayMark;
                case MenuIcon.Play: return PlayMark;
                case MenuIcon.Pause: return PauseMark;
                case MenuIcon.Step: return StepMark;
                case MenuIcon.Restart: return RestartMark;
                case MenuIcon.Close: return CloseMark;
                default: return Flask;
            }
        }

        // Unit square, y up. Distances are in unit-square fractions.
        private static float Seg(float x, float y, float ax, float ay, float bx, float by)
        {
            float dx = bx - ax, dy = by - ay, t = Mathf.Clamp01(((x - ax) * dx + (y - ay) * dy) / (dx * dx + dy * dy));
            float cx = ax + t * dx - x, cy = ay + t * dy - y;
            return Mathf.Sqrt(cx * cx + cy * cy);
        }

        private static bool Lan(float x, float y)   // three machines joined by lines
        {
            Vector2 a = new Vector2(0.5f, 0.8f), b = new Vector2(0.2f, 0.25f), c = new Vector2(0.8f, 0.25f);
            if (Seg(x, y, a.x, a.y, b.x, b.y) < 0.035f || Seg(x, y, b.x, b.y, c.x, c.y) < 0.035f || Seg(x, y, c.x, c.y, a.x, a.y) < 0.035f) return true;
            return Disc(x, y, a, 0.12f) || Disc(x, y, b, 0.12f) || Disc(x, y, c, 0.12f);
        }

        private static bool Disc(float x, float y, Vector2 centre, float radius) => (x - centre.x) * (x - centre.x) + (y - centre.y) * (y - centre.y) <= radius * radius;

        // A stack of cards: the front one filled, two outlines peeking out above and to its right, a small gap round each card in front.
        private static bool Cards(float x, float y)
        {
            const float gap = 0.04f, line = 0.03f;
            float front = CardDistance(x, y, 0.40f, 0.36f), mid = CardDistance(x, y, 0.50f, 0.46f), back = CardDistance(x, y, 0.60f, 0.56f);
            if (front <= 0) return true;
            if (front <= gap) return false;
            if (Mathf.Abs(mid) <= line) return true;
            return mid > gap && Mathf.Abs(back) <= line;
        }

        // Signed distance to a card (a rounded rectangle) centred at cx, cy; negative inside.
        private static float CardDistance(float x, float y, float cx, float cy)
        {
            float qx = Mathf.Abs(x - cx) - 0.14f, qy = Mathf.Abs(y - cy) - 0.23f;
            float outside = Mathf.Sqrt(Mathf.Max(qx, 0) * Mathf.Max(qx, 0) + Mathf.Max(qy, 0) * Mathf.Max(qy, 0));
            return outside + Mathf.Min(Mathf.Max(qx, qy), 0) - 0.03f;
        }

        private static bool InTriangle(float x, float y, float ax, float ay, float bx, float by, float cx, float cy)
        {
            float d1 = (x - bx) * (ay - by) - (ax - bx) * (y - by), d2 = (x - cx) * (by - cy) - (bx - cx) * (y - cy), d3 = (x - ax) * (cy - ay) - (cx - ax) * (y - ay);
            bool negative = d1 < 0 || d2 < 0 || d3 < 0, positive = d1 > 0 || d2 > 0 || d3 > 0;
            return !(negative && positive);
        }

        private static bool Box(float x, float y, float x0, float y0, float x1, float y1) => x >= x0 && x <= x1 && y >= y0 && y <= y1;

        // The replay: a play triangle inside a ring that is open at the upper left and ends in an arrow, the way back in time.
        private static bool ReplayMark(float x, float y)
        {
            float dx = x - 0.5f, dy = y - 0.5f, r = Mathf.Sqrt(dx * dx + dy * dy), angle = Mathf.Atan2(dy, dx) * Mathf.Rad2Deg;
            if (Mathf.Abs(r - 0.36f) < 0.045f && !(angle > 105f && angle < 150f)) return true;
            const float tipX = 0.188f, tipY = 0.68f;
            if (Seg(x, y, tipX, tipY, tipX + 0.13f, tipY + 0.02f) < 0.04f || Seg(x, y, tipX, tipY, tipX + 0.02f, tipY - 0.13f) < 0.04f) return true;
            return InTriangle(x, y, 0.43f, 0.34f, 0.43f, 0.66f, 0.68f, 0.5f);
        }

        private static bool PlayMark(float x, float y) => InTriangle(x, y, 0.28f, 0.18f, 0.28f, 0.82f, 0.82f, 0.5f);
        private static bool PauseMark(float x, float y) => Box(x, y, 0.24f, 0.18f, 0.43f, 0.82f) || Box(x, y, 0.57f, 0.18f, 0.76f, 0.82f);
        private static bool StepMark(float x, float y) => InTriangle(x, y, 0.18f, 0.2f, 0.18f, 0.8f, 0.66f, 0.5f) || Box(x, y, 0.72f, 0.2f, 0.84f, 0.8f);
        private static bool RestartMark(float x, float y) => InTriangle(x, y, 0.82f, 0.2f, 0.82f, 0.8f, 0.34f, 0.5f) || Box(x, y, 0.16f, 0.2f, 0.28f, 0.8f);
        private static bool CloseMark(float x, float y) => Seg(x, y, 0.22f, 0.22f, 0.78f, 0.78f) < 0.065f || Seg(x, y, 0.22f, 0.78f, 0.78f, 0.22f) < 0.065f;

        private static bool Power(float x, float y)   // the power sign: a ring open at the top and a stroke through the gap
        {
            float dx = x - 0.5f, dy = y - 0.44f, r = Mathf.Sqrt(dx * dx + dy * dy);
            float angle = Mathf.Atan2(dx, dy) * Mathf.Rad2Deg;   // 0 = straight up
            if (Mathf.Abs(r - 0.32f) < 0.05f && Mathf.Abs(angle) > 38) return true;
            return Mathf.Abs(x - 0.5f) < 0.05f && y > 0.46f && y < 0.9f;
        }

        private static bool Flask(float x, float y)   // the lab: a flask
        {
            float neck = 0.09f;
            if (y > 0.55f && y < 0.88f && Mathf.Abs(x - 0.5f) < neck + 0.025f && Mathf.Abs(x - 0.5f) > neck - 0.025f) return true;
            if (y > 0.86f && y < 0.9f && Mathf.Abs(x - 0.5f) < 0.16f) return true;
            float t = Mathf.Clamp01((0.55f - y) / 0.4f), half = neck + t * 0.3f;   // the body widens towards the foot
            bool inBody = y >= 0.15f && y <= 0.55f && Mathf.Abs(x - 0.5f) <= half;
            bool inner = y >= 0.19f && y <= 0.55f && Mathf.Abs(x - 0.5f) <= half - 0.05f;
            return inBody && !inner;
        }

        private static Sprite Raster(string name, int size, Func<float, float, bool> inside)
        {
            var texture = NewTexture(size, size, "MenuIcon" + name);
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    int hit = 0;
                    for (int sy = 0; sy < Samples; sy++)
                        for (int sx = 0; sx < Samples; sx++)
                            if (inside((x + (sx + 0.5f) / Samples) / size, (y + (sy + 0.5f) / Samples) / size)) hit++;
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)(255 * hit / (Samples * Samples)));
                }
            texture.SetPixels32(pixels);
            texture.Apply();
            return Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100);
        }
    }
}

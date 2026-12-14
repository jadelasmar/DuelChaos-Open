using System.Collections.Generic;
using UnityEngine;

namespace DuelChaos.View
{
    // Rounded rectangles made in code, for 9-sliced panels (no art files, no big textures): a solid one and a ring (a hollow one with an edge of one
    // pixel). A panel is a ring in the edge colour with a solid inside it, so a see-through fill shows no edge colour under it. The corners keep their
    // round shape at any size; the sprite is 2 * (radius + 1) + 2 pixels wide and sliced at radius + 1. One sprite for each radius, made once.
    public static class UiSprites
    {
        private static readonly Dictionary<int, Sprite> solids = new Dictionary<int, Sprite>();
        private static readonly Dictionary<int, Sprite> rings = new Dictionary<int, Sprite>();

        public static Sprite Solid(float radius) => Get(solids, radius, ring: false);
        public static Sprite Ring(float radius) => Get(rings, radius, ring: true);

        private static Sprite vignette;

        // The backdrop's cracks (BackdropView): a tear across a 256 x 96 sprite, not lightning: a hairline that runs nearly straight with a few gentle
        // bends, two short branches, thinner towards its far end. The core is the rift light, the tight glow around it is your colour (shapes 0 and 2) or
        // the foe's (shape 1); baked into the pixels, so an Image shows it untinted and can fade it with its alpha. Drawn from a fixed seed, so a shape
        // looks the same every run; one sprite per shape, made once. CrackSpine gives the height of the line in each column (for the glowing tip).
        public const int CrackShapes = 3;
        private static readonly Sprite[] cracks = new Sprite[CrackShapes];
        private static readonly float[][] spines = new float[CrackShapes][];

        public static Sprite Crack(int shape)
        {
            shape = Mathf.Clamp(shape, 0, CrackShapes - 1);
            return cracks[shape] != null ? cracks[shape] : cracks[shape] = MakeCrack(shape);
        }

        public static float[] CrackSpine(int shape)
        {
            Crack(shape);
            return spines[Mathf.Clamp(shape, 0, CrackShapes - 1)];
        }

        private static Sprite MakeCrack(int shape)
        {
            const int width = 256, height = 96;
            const float glowSigma = 1.8f, glowAlpha = 0.4f, edgeFade = 16f;
            var rng = new System.Random(7919 * (shape + 1));
            float Next(float min, float max) => min + (float)rng.NextDouble() * (max - min);

            var path = new List<Vector2>();
            float x = 4, y = height / 2f + Next(-6, 6);
            path.Add(new Vector2(x, y));
            while (x < width - 6)
            {
                x = Mathf.Min(width - 6, x + Next(28, 44));
                y = Mathf.Clamp(y + Next(-7, 7), 24, height - 24);
                path.Add(new Vector2(x, y));
            }
            var segments = new List<(Vector2 a, Vector2 b, float half)>();
            for (int i = 1; i < path.Count; i++)
                segments.Add((path[i - 1], path[i], Mathf.Lerp(0.75f, 0.3f, path[i - 1].x / width)));
            foreach (int at in new[] { path.Count / 3, path.Count * 2 / 3 })
            {
                var from = path[at];
                float side = at == path.Count / 3 ? 1 : -1;
                for (int i = 0; i < 2; i++)
                {
                    var to = new Vector2(from.x + Next(8, 16), Mathf.Clamp(from.y + side * Next(3, 8), 14, height - 14));
                    segments.Add((from, to, 0.3f));
                    from = to;
                }
            }

            var spine = new float[width];
            for (int px = 0, at = 1; px < width; px++)
            {
                while (at < path.Count - 1 && path[at].x < px + 0.5f) at++;
                spine[px] = Mathf.Lerp(path[at - 1].y, path[at].y, Mathf.Clamp01(Mathf.InverseLerp(path[at - 1].x, path[at].x, px + 0.5f)));
            }
            spines[shape] = spine;

            var glow = shape == 1 ? Palette.Foe : Palette.You;
            var pixels = new Color32[width * height];
            for (int py = 0; py < height; py++)
                for (int px = 0; px < width; px++)
                {
                    var p = new Vector2(px + 0.5f, py + 0.5f);
                    float best = float.MaxValue, half = 0.5f;
                    foreach (var (a, b, w) in segments)
                    {
                        var ab = b - a;
                        float d = (p - (a + ab * Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude))).magnitude;
                        if (d < best) { best = d; half = w; }
                    }
                    float core = Mathf.Clamp01(half + 0.5f - best);
                    float halo = glowAlpha * Mathf.Exp(-best * best / (2 * glowSigma * glowSigma)) * Mathf.Clamp01(Mathf.Min(px, width - px) / edgeFade);
                    var colour = Color.Lerp(glow, Palette.Rift, core);
                    colour.a = Mathf.Max(core, halo);
                    pixels[py * width + px] = colour;
                }
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave, name = "UiCrack" + shape
            };
            texture.SetPixels32(pixels);
            texture.Apply();
            return Sprite.Create(texture, new Rect(0, 0, width, height), new Vector2(0.5f, 0.5f), 100);
        }

        // The vignette: clear in the middle, darker towards the edges. Small, and stretched over the whole screen (it is a smooth gradient).
        public static Sprite Vignette()
        {
            if (vignette != null) return vignette;
            const int size = 64;
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f) / size * 2 - 1, dy = (y + 0.5f) / size * 2 - 1;
                    float r = Mathf.Sqrt(dx * dx + dy * dy) / 1.4142136f;   // 0 in the middle, 1 in a corner
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)(255 * Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.35f, 1f, r))));
                }
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave, name = "UiVignette"
            };
            texture.SetPixels32(pixels);
            texture.Apply();
            return vignette = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100);
        }

        private static Sprite fadeDown;

        // A white strip that is clear at the top and solid at the bottom: tinted with the panel colour it fades a scrolling text out at its lower edge.
        public static Sprite FadeDown()
        {
            if (fadeDown != null) return fadeDown;
            const int height = 32;
            var pixels = new Color32[height];
            for (int y = 0; y < height; y++)   // texture row 0 is the bottom
                pixels[y] = new Color32(255, 255, 255, (byte)(255 * Mathf.SmoothStep(0, 1, 1 - (y + 0.5f) / height)));
            var texture = new Texture2D(1, height, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave, name = "UiFadeDown"
            };
            texture.SetPixels32(pixels);
            texture.Apply();
            return fadeDown = Sprite.Create(texture, new Rect(0, 0, 1, height), new Vector2(0.5f, 0.5f), 100);
        }

        // The gear of the menu button (the font has no gear glyph): a ring with a hole and eight teeth, white so a button can tint it. Made once, on a
        // 64-unit grid: a hole of radius 10, a body of 20, teeth up to 28, each tooth 22.5 degrees wide.
        private static Sprite gear;

        public static Sprite Gear()
        {
            if (gear != null) return gear;
            const int size = 64, samples = 4, teeth = 8;
            const float hole = 10, body = 20, tip = 28, halfTooth = 11.25f;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave, name = "UiGear"
            };
            var pixels = new Color32[size * size];
            float c = size / 2f, step = 360f / teeth;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    int inside = 0;   // (4 x 4 samples inside the pixel: soft edges without a filter)
                    for (int sy = 0; sy < samples; sy++)
                        for (int sx = 0; sx < samples; sx++)
                        {
                            float dx = x + (sx + 0.5f) / samples - c, dy = y + (sy + 0.5f) / samples - c;
                            float radius = Mathf.Sqrt(dx * dx + dy * dy);
                            if (radius < hole || radius > tip) continue;
                            if (radius <= body) { inside++; continue; }
                            float angle = Mathf.Atan2(dy, dx) * Mathf.Rad2Deg;
                            float fromTooth = Mathf.Abs(Mathf.Repeat(angle + step / 2, step) - step / 2);   // degrees from the nearest tooth's middle line
                            if (fromTooth <= halfTooth) inside++;
                        }
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)(255 * inside / (samples * samples)));
                }
            texture.SetPixels32(pixels);
            texture.Apply();
            return gear = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100);
        }

        private static Sprite Get(Dictionary<int, Sprite> cache, float radius, bool ring)
        {
            int key = Mathf.Max(1, Mathf.RoundToInt(radius));
            if (cache.TryGetValue(key, out var cached) && cached != null) return cache[key];
            return cache[key] = Make(key, ring);
        }

        private static Sprite Make(int radius, bool ring)
        {
            int border = radius + 1, size = 2 * border + 2;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave, name = (ring ? "UiRing" : "UiSolid") + radius
            };
            var pixels = new Color32[size * size];
            float half = size / 2f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    // The distance from this pixel's centre to the edge of the rounded rectangle (negative inside).
                    float px = Mathf.Abs(x + 0.5f - half), py = Mathf.Abs(y + 0.5f - half);
                    float qx = px - (half - radius), qy = py - (half - radius);
                    float d = Mathf.Sqrt(Mathf.Max(qx, 0) * Mathf.Max(qx, 0) + Mathf.Max(qy, 0) * Mathf.Max(qy, 0)) + Mathf.Min(Mathf.Max(qx, qy), 0) - radius;
                    float outer = Mathf.Clamp01(0.5f - d);
                    float alpha = ring ? Mathf.Max(0, outer - Mathf.Clamp01(0.5f - (d + 1))) : outer;
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(alpha * 255));
                }
            texture.SetPixels32(pixels);
            texture.Apply();
            return Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100, 0, SpriteMeshType.FullRect, new Vector4(border, border, border, border));
        }

        // ---------------------------------------------------------------- the collector's binder look
        // Baked once on the CPU like everything here; white (or alpha only) so an Image tints them with a theme token. A rounded glow is MenuSprites.Soft; a pill is
        // a rounded rectangle whose radius is half its height (the 9-slice keeps the ends round at any width).

        public static Sprite Pill(float height) => Solid(height / 2);
        public static Sprite PillRing(float height) => Ring(height / 2);

        // The soft drop-shadow of a raised surface: alpha 1 under the rounded rectangle, a gaussian-like fall-off over ShadowBlur units outside it. 9-sliced; the
        // Image that shows it is the surface's rect grown by ShadowBlur on every side and moved down by the drop. One sprite for each radius.
        public const float ShadowBlur = 14;
        private static readonly Dictionary<(int, bool), Sprite> shadows = new Dictionary<(int, bool), Sprite>();

        // hollow: nothing under the rectangle itself, only the fall-off round it. That is the one a panel carries as its own child (drawn after the panel's edge ring and
        // fill, it must not cover them); a solid one goes behind a surface as a sibling.
        public static Sprite Shadow(float radius, bool hollow = false)
        {
            int key = Mathf.Max(1, Mathf.RoundToInt(radius));
            var id = (key, hollow);
            if (shadows.TryGetValue(id, out var cached) && cached != null) return cached;
            int blur = Mathf.RoundToInt(ShadowBlur), border = key + blur, size = 2 * border + 4;
            var pixels = new Color32[size * size];
            float half = size / 2f - blur;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float qx = Mathf.Abs(x + 0.5f - size / 2f) - (half - key), qy = Mathf.Abs(y + 0.5f - size / 2f) - (half - key);
                    float d = Mathf.Sqrt(Mathf.Max(qx, 0) * Mathf.Max(qx, 0) + Mathf.Max(qy, 0) * Mathf.Max(qy, 0)) + Mathf.Min(Mathf.Max(qx, qy), 0) - key;
                    float t = d <= 0 ? 0 : Mathf.Clamp01(d / blur);
                    float alpha = d <= 0 ? (hollow ? 0 : 1) : (1 - t) * Mathf.Exp(-4f * t * t);   // (the (1 - t) factor ends it at exactly 0 on the sprite's edge)
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(alpha * 255));
                }
            var texture = NewTexture(size, size, "UiShadow" + (hollow ? "Hollow" : "") + key, pixels);
            return shadows[id] =Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100, 0, SpriteMeshType.FullRect, new Vector4(border, border, border, border));
        }

        // The foil band: a soft bright stripe, clear at both sides, across a 64 x 4 sprite. An Image turns it about 20 degrees and slides it across a card.
        private static Sprite sheen;

        public static Sprite Sheen()
        {
            if (sheen != null) return sheen;
            const int width = 64, height = 4;
            var pixels = new Color32[width * height];
            for (int x = 0; x < width; x++)
            {
                float c = Mathf.Cos(((x + 0.5f) / width * 2 - 1) * Mathf.PI / 2);   // 0 at the sides, 1 in the middle
                var pixel = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(255 * 0.6f * c * c));
                for (int y = 0; y < height; y++) pixels[y * width + x] = pixel;
            }
            return sheen = Sprite.Create(NewTexture(width, height, "UiSheen", pixels), new Rect(0, 0, width, height), new Vector2(0.5f, 0.5f), 100);
        }

        // A radial glow, solid in the middle and clear at the rim of the square: the stage light behind a card. Stretched to any size (it is a smooth gradient).
        private static Sprite stageGlow;

        public static Sprite StageGlow()
        {
            if (stageGlow != null) return stageGlow;
            const int size = 64;
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f) / size * 2 - 1, dy = (y + 0.5f) / size * 2 - 1, r = Mathf.Clamp01(Mathf.Sqrt(dx * dx + dy * dy));
                    float a = 1 - r;
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(255 * a * a));
                }
            return stageGlow = Sprite.Create(NewTexture(size, size, "UiStageGlow", pixels), new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100);
        }

        private static Texture2D NewTexture(int width, int height, string name, Color32[] pixels)
        {
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave, name = name
            };
            texture.SetPixels32(pixels);
            texture.Apply();
            return texture;
        }

        // ---------------------------------------------------------------- the rift look

        // A chamfered rectangle for 9-sliced panels and buttons: the top-left and the bottom-right corner are cut at 45 degrees (`cut` units along each side), the
        // other two have a tiny radius. Solid, or a ring with an edge of one unit (a panel is a ring in the edge colour with a solid inside it, as with the
        // rounded ones). Sliced at cut + 2, so the cut keeps its size at any width and height. One sprite for each cut and kind, made once.
        private const float ChamferRadius = 2;
        private static readonly Dictionary<(int, bool), Sprite> chamfers = new Dictionary<(int, bool), Sprite>();

        public static Sprite Chamfer(float cut, bool ring)
        {
            var key = (Mathf.Max(2, Mathf.RoundToInt(cut)), ring);
            if (chamfers.TryGetValue(key, out var cached) && cached != null) return cached;
            return chamfers[key] = MakeChamfer(key.Item1, ring);
        }

        // The hover glow of a chamfered button: the chamfer's one-unit edge and a soft halo of GlowMargin units outside it, so the glow has the same cut corners as
        // the button. 9-sliced; an Image over a button reaches GlowMargin units past it on each side. One sprite for each cut, made once.
        public const float GlowMargin = 8;
        private static readonly Dictionary<int, Sprite> chamferGlows = new Dictionary<int, Sprite>();

        public static Sprite ChamferGlow(float cut)
        {
            int key = Mathf.Max(2, Mathf.RoundToInt(cut));
            if (chamferGlows.TryGetValue(key, out var cached) && cached != null) return cached;
            return chamferGlows[key] = MakeGlow(key, ChamferRadius, "UiChamferGlow" + key);
        }

        // The same glow for a button with round corners (radius units): its edge line and the halo outside it. One sprite for each radius, made once.
        private static readonly Dictionary<int, Sprite> roundGlows = new Dictionary<int, Sprite>();

        public static Sprite RoundGlow(float radius)
        {
            int key = Mathf.Max(2, Mathf.RoundToInt(radius));
            if (roundGlows.TryGetValue(key, out var cached) && cached != null) return cached;
            return roundGlows[key] = MakeGlow(0, key, "UiRoundGlow" + key);
        }

        // cut 0 = no diagonal cut: a rounded rectangle of `corner` units.
        private static Sprite MakeGlow(int cut, float corner, string name)
        {
            int margin = Mathf.RoundToInt(GlowMargin), border = Mathf.Max(cut, Mathf.RoundToInt(corner)) + margin + 2, size = 2 * border + 2;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave, name = name
            };
            var pixels = new Color32[size * size];
            float half = size / 2f, root2 = Mathf.Sqrt(2), inner = half - margin;   // the button's own rectangle is the middle, `margin` in from every side
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float px = x + 0.5f - margin, py = y + 0.5f - margin, span = size - 2 * margin;   // (button space: its corner is the origin)
                    float qx = Mathf.Abs(px - span / 2) - (inner - corner), qy = Mathf.Abs(py - span / 2) - (inner - corner);
                    float d = Mathf.Sqrt(Mathf.Max(qx, 0) * Mathf.Max(qx, 0) + Mathf.Max(qy, 0) * Mathf.Max(qy, 0)) + Mathf.Min(Mathf.Max(qx, qy), 0) - corner;
                    if (cut > 0) d = Mathf.Max(d, Mathf.Max((cut - (px + (span - py))) / root2, (cut - ((span - px) + py)) / root2));
                    float line = Mathf.Clamp01(0.5f - Mathf.Abs(d + 0.5f) + 0.5f);   // the one-unit edge, half in and half out
                    float halo = d > 0 ? 0.55f * Mathf.Pow(Mathf.Clamp01(1 - d / margin), 2) : 0;
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(Mathf.Max(line, halo) * 255));
                }
            texture.SetPixels32(pixels);
            texture.Apply();
            return Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100, 0, SpriteMeshType.FullRect, new Vector4(border, border, border, border));
        }

        private static Sprite MakeChamfer(int cut, bool ring)
        {
            int border = cut + 2, size = 2 * border + 2;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave, name = (ring ? "UiChamferRing" : "UiChamfer") + cut
            };
            var pixels = new Color32[size * size];
            float half = size / 2f, root2 = Mathf.Sqrt(2);
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float px = x + 0.5f, py = y + 0.5f;   // (the texture's y runs up: the top-left corner has a small x and a large y)
                    float qx = Mathf.Abs(px - half) - (half - ChamferRadius), qy = Mathf.Abs(py - half) - (half - ChamferRadius);
                    float d = Mathf.Sqrt(Mathf.Max(qx, 0) * Mathf.Max(qx, 0) + Mathf.Max(qy, 0) * Mathf.Max(qy, 0)) + Mathf.Min(Mathf.Max(qx, qy), 0) - ChamferRadius;
                    d = Mathf.Max(d, Mathf.Max((cut - (px + (size - py))) / root2, (cut - ((size - px) + py)) / root2));
                    float outer = Mathf.Clamp01(0.5f - d);
                    float alpha = ring ? Mathf.Max(0, outer - Mathf.Clamp01(0.5f - (d + 1))) : outer;
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(alpha * 255));
                }
            texture.SetPixels32(pixels);
            texture.Apply();
            return Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100, 0, SpriteMeshType.FullRect, new Vector4(border, border, border, border));
        }

        // The logo's rift line: ONE jagged hairline of rift light with the orange world's glow above it and the teal world's glow below it, so the two colours meet only
        // on the line. A 64 x 12 tile that repeats without a step (the line leaves and enters at the same height); an Image tiles it to any length. Turned 90 degrees it puts orange on the left and teal on the right. Made once.
        public const int RiftLineWidth = 64, RiftLineHeight = 12;
        private static Sprite riftLineTile;

        public static Sprite RiftLineTile()
        {
            if (riftLineTile != null) return riftLineTile;
            var path = new[] { new Vector2(0, 6), new Vector2(9, 3.5f), new Vector2(19, 8.5f), new Vector2(30, 5), new Vector2(41, 8.8f), new Vector2(52, 3.8f), new Vector2(64, 6) };
            var pixels = new Color32[RiftLineWidth * RiftLineHeight];
            for (int y = 0; y < RiftLineHeight; y++)
                for (int x = 0; x < RiftLineWidth; x++)
                {
                    var p = new Vector2(x + 0.5f, y + 0.5f);
                    float best = float.MaxValue, lineY = 6;
                    for (int i = 1; i < path.Length; i++)
                    {
                        var a = path[i - 1];
                        var ab = path[i] - a;
                        float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
                        float d = (p - (a + ab * t)).magnitude;
                        if (d < best) { best = d; lineY = a.y + ab.y * t; }
                    }
                    float core = Mathf.Clamp01(0.75f + 0.5f - best);
                    float halo = 0.38f * Mathf.Exp(-best * best / (2 * 2.2f * 2.2f));
                    var colour = Color.Lerp(p.y > lineY ? Palette.You : Palette.Foe, Palette.Rift, core);
                    colour.a = Mathf.Max(core, halo);
                    pixels[y * RiftLineWidth + x] = colour;
                }
            var texture = new Texture2D(RiftLineWidth, RiftLineHeight, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave, name = "UiRiftLine"
            };
            texture.SetPixels32(pixels);
            texture.Apply();
            return riftLineTile = Sprite.Create(texture, new Rect(0, 0, RiftLineWidth, RiftLineHeight), new Vector2(0.5f, 0.5f), 100, 0, SpriteMeshType.FullRect);
        }
    }
}

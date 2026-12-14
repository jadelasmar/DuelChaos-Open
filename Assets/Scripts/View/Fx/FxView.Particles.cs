using System.Collections.Generic;
using PrimeTween;
using UnityEngine;
using UnityEngine.UI;

namespace DuelChaos.View
{
    // Particles. Small UI Images (the overlay canvas has no ParticleSystem), taken from a pool and given back when
    // the effect ends, so playing effects makes no new objects after the first few. One effect never uses more than MaxPieces. Positions follow
    // start + velocity * s + gravity * s^2 / 2 (s = seconds of the effect), so the distance is the same at every Animation speed.
    // A phone and "Reduce shake and flashes" both halve the number of pieces (FxMath.PieceCount).
    public partial class FxView
    {
        public const int MaxPieces = 20;   // StreamTo is the one exception: it uses StreamPieces
        private readonly Stack<Image> pool = new Stack<Image>();
        private readonly Stack<PieceGroup> groupPool = new Stack<PieceGroup>();

        // Pieces on the screen right now (the tests read it).
        public int ActivePieces
        {
            get
            {
                int count = 0;
                for (int i = 0; i < Particles.childCount; i++)
                    if (Particles.GetChild(i).gameObject.activeSelf) count++;
                return count;
            }
        }

        private struct Piece
        {
            public Image Image;
            public RectTransform Rect;
            public Vector2 Start, Velocity;
            public float Spin;
            public Color Colour;
        }

        private Piece TakePiece(Sprite sprite, Color colour, Vector2 size, Vector2 at, Vector2 velocity, float spin)
        {
            Image image;
            if (pool.Count > 0) { image = pool.Pop(); image.gameObject.SetActive(true); }
            else
            {
                image = Ui.Image(Particles, "Piece", Color.clear);
                image.raycastTarget = false;
                image.rectTransform.anchorMin = image.rectTransform.anchorMax = image.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            }
            image.sprite = sprite;
            image.color = colour;
            image.transform.SetAsLastSibling();
            var rt = image.rectTransform;
            rt.sizeDelta = size;
            rt.anchoredPosition = at;
            rt.localRotation = Quaternion.identity;
            return new Piece { Image = image, Rect = rt, Start = at, Velocity = velocity, Spin = spin, Colour = colour };
        }

        // The pieces of one effect, moved together by one tween: they move, spin, fall with `gravity` (px / s^2, down) and fade out from `fadeFrom` (0..1).
        private sealed class PieceGroup : FxItem
        {
            private readonly FxView owner;
            public readonly Piece[] Items = new Piece[MaxPieces];
            public int Count;
            public float Seconds, Gravity, FadeFrom;

            public PieceGroup(FxView owner) { this.owner = owner; }

            public void Apply(float t)
            {
                float s = t * Seconds;
                float fade = t <= FadeFrom ? 1 : 1 - (t - FadeFrom) / (1 - FadeFrom);
                for (int i = 0; i < Count; i++)
                {
                    var p = Items[i];
                    if (p.Image == null) continue;
                    p.Rect.anchoredPosition = p.Start + p.Velocity * s + Vector2.down * (0.5f * Gravity * s * s);
                    p.Rect.localRotation = Quaternion.Euler(0, 0, p.Spin * s);
                    p.Image.color = new Color(p.Colour.r, p.Colour.g, p.Colour.b, p.Colour.a * fade);
                }
                if (t >= 1) owner.EndGroup(this);
            }
        }

        private PieceGroup BeginGroup(float seconds, float gravity, float fadeFrom)
        {
            var group = groupPool.Count > 0 ? groupPool.Pop() : new PieceGroup(this);
            group.Count = 0;
            group.Seconds = seconds;
            group.Gravity = gravity;
            group.FadeFrom = fadeFrom;
            return group;
        }

        private void Add(PieceGroup group, Sprite sprite, Color colour, Vector2 size, Vector2 at, Vector2 velocity, float spin) =>
            group.Items[group.Count++] = TakePiece(sprite, colour, size, at, velocity, spin);

        private void Run(PieceGroup group)
        {
            live.Add(group);
            group.Handle = Tween.Custom(group, 0f, 1f, Dur(group.Seconds), static (g, t) => g.Apply(t), Ease.Linear, useUnscaledTime: true);
        }

        private void EndGroup(PieceGroup group)
        {
            for (int i = 0; i < group.Count; i++)
            {
                var image = group.Items[i].Image;
                if (image == null) continue;
                image.gameObject.SetActive(false);
                pool.Push(image);
            }
            group.Count = 0;
            live.Remove(group);
            groupPool.Push(group);
        }

        private static int Scaled(int count) => Mathf.Min(FxMath.PieceCount(count, HudView.Compact, Reduced), MaxPieces);

        // A card is destroyed: it breaks into a few fragments (flat pieces of the card's colour, a card-sized grid) that scatter, fall and fade.
        // size = the card's size on screen.
        public void Shatter(Vector2 at, Color colour, Vector2 size, int pieces = 12)
        {
            pieces = Scaled(pieces);
            var group = BeginGroup(0.7f, 1500f, 0.45f);
            int columns = 3;
            for (int i = 0; i < pieces; i++)
            {
                int column = i % columns, row = i / columns, rows = Mathf.CeilToInt(pieces / (float)columns);
                Vector2 offset = new Vector2((column - (columns - 1) / 2f) * size.x / columns, ((rows - 1) / 2f - row) * size.y / rows);
                Vector2 fragment = new Vector2(size.x / columns, size.y / rows) * Random.Range(0.3f, 0.5f);   // small fragments (a card-sized grid with gaps)
                Vector2 velocity = offset.normalized * Random.Range(40f, 120f) + Vector2.up * Random.Range(30f, 100f);
                float shade = Random.Range(0.75f, 1f);
                Add(group, null, new Color(colour.r * shade, colour.g * shade, colour.b * shade, 0.95f), fragment, at + offset, velocity, Random.Range(-260f, 260f));
            }
            Run(group);
            Sparks(at, Palette.Rift, 8);   // the fragments are the card's colour, the sparks of the break are the rift light
        }

        // ---- Activation and impact (Jad, 2026-10-21: the old circle and glow was too vague) ----

        // Single glowing dots from the same pool as the particle effects, for effects that keep their dots for a while and move them every frame
        // (SpellTrapFx). Give each dot back with ReleaseDot.
        public Image AcquireDot(Vector2 at, Color colour, float size) => TakePiece(FxSprites.Glow, colour, Vector2.one * size, at, Vector2.zero, 0).Image;

        public void ReleaseDot(Image dot)
        {
            if (dot == null) return;
            dot.gameObject.SetActive(false);
            pool.Push(dot);
        }

        // Glowing dots rise from (up) or sink through (down) a card: ATK up / ATK down.
        public void Rise(Vector2 at, Color colour, Vector2 size, bool up, int count = 14)
        {
            count = Scaled(count);
            var group = BeginGroup(0.6f, 0f, 0.3f);
            for (int i = 0; i < count; i++)
            {
                Vector2 start = at + new Vector2(Random.Range(-0.45f, 0.45f) * size.x, Random.Range(-0.4f, 0.4f) * size.y);
                float speed = Random.Range(160f, 320f) * (up ? 1 : -1);
                Add(group, FxSprites.Glow, new Color(colour.r, colour.g, colour.b, 0.9f), Vector2.one * Random.Range(8f, 16f), start, Vector2.up * speed, 0);
            }
            Run(group);
        }

        // Short sparks flying out from a point (the LP number that was hit, the spot of an impact). speed scales how far they fly.
        public void Sparks(Vector2 at, Color colour, int count = 10, float speed = 1f)
        {
            count = Scaled(count);
            var group = BeginGroup(0.45f, 300f, 0.3f);
            for (int i = 0; i < count; i++)
            {
                float angle = Random.Range(0f, Mathf.PI * 2);
                Vector2 velocity = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * Random.Range(120f, 280f) * speed;
                Add(group, FxSprites.Glow, colour, Vector2.one * Random.Range(5f, 10f), at, velocity, 0);
            }
            Run(group);
        }

        // A card is summoned: glowing dots fly out of its zone and rise a little.
        public void SummonBurst(Vector2 at, Color colour, int count = 14)
        {
            count = Scaled(count);
            var group = BeginGroup(0.55f, -120f, 0.35f);   // negative gravity: they drift up
            for (int i = 0; i < count; i++)
            {
                float angle = Mathf.PI * 2 * i / count + Random.Range(-0.2f, 0.2f);
                Vector2 velocity = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * Random.Range(100f, 200f) + Vector2.up * 30f;
                Add(group, FxSprites.Glow, new Color(colour.r, colour.g, colour.b, 0.9f), Vector2.one * Random.Range(8f, 16f), at, velocity, 0);
            }
            Run(group);
        }
    }
}

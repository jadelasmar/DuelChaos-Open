using System.Collections.Generic;
using PrimeTween;
using UnityEngine;

namespace DuelChaos.View
{
    // The pieces that travel to a pile or a zone (Phase 1b): the fragments of a destroyed card and the motes of a Tribute that are drawn into the
    // Graveyard chip, the comet of a banished card, and the pulse of the chip that takes them. Pooled like everything else in FxView.
    public partial class FxView
    {
        private readonly Stack<StreamMover> streamPool = new Stack<StreamMover>();
        private readonly Stack<CometMover> cometPool = new Stack<CometMover>();
        private readonly Stack<PulseMover> pulsePool = new Stack<PulseMover>();
        private readonly Dictionary<RectTransform, PulseMover> pulsing = new Dictionary<RectTransform, PulseMover>();

        // The fragments of a card: many small bits (flat shards and glowing dots in `colour`) start inside the card (at, size). With crash the bits first
        // burst outwards (a card that breaks), then each flies along its own arc towards target and the arcs narrow, so the bits close up into a swift
        // line that is drawn into the pile. Without crash they just leave the card and drift in (a Tribute). When they arrive the chip pulses.
        public Tween Stream(Vector2 at, Color colour, Vector2 size, Vector2 target, int count, bool crash, float seconds, RectTransform chip = null)
        {
            count = Mathf.Min(FxMath.PieceCount(count, HudView.Compact, Reduced), StreamMover.Max);
            var stream = streamPool.Count > 0 ? streamPool.Pop() : new StreamMover(this);
            live.Add(stream);
            stream.Begin(at, colour, size, target, count, crash, seconds, chip);
            return stream.Handle = Tween.Custom(stream, 0f, 1f, Dur(seconds), static (s, t) => s.Apply(t), Ease.Linear, useUnscaledTime: true);
        }

        internal void EndStream(StreamMover stream)
        {
            live.Remove(stream);
            streamPool.Push(stream);
        }

        // A bright head with a short tail of dots that shoots from one place to another along an arc (a banished card on its way out of play).
        // When it arrives the chip pulses.
        public Tween Comet(Vector2 from, Vector2 to, Color colour, float seconds, RectTransform chip = null)
        {
            var comet = cometPool.Count > 0 ? cometPool.Pop() : new CometMover(this);
            live.Add(comet);
            comet.Begin(from, to, colour, chip);
            return comet.Handle = Tween.Custom(comet, 0f, 1f, Dur(seconds), static (c, t) => c.Apply(t), Ease.InCubic, useUnscaledTime: true);
        }

        internal void EndComet(CometMover comet)
        {
            live.Remove(comet);
            cometPool.Push(comet);
        }

        // The chip swells and settles back: it took something in. A second pulse while the first one plays starts from the chip's own scale.
        public Tween Pulse(RectTransform chip, float strength = 0.16f)
        {
            Vector3 home = chip.localScale;
            if (pulsing.TryGetValue(chip, out var running))
            {
                home = running.Home;
                running.Handle.Stop();
                EndPulse(running, restore: false);
            }
            var pulse = pulsePool.Count > 0 ? pulsePool.Pop() : new PulseMover(this);
            live.Add(pulse);
            pulsing[chip] = pulse;
            pulse.Begin(chip, home, Reduced ? strength * 0.5f : strength);   // a softer swell when effects are reduced
            return pulse.Handle = Tween.Custom(pulse, 0f, 1f, Dur(0.28f), static (p, t) => p.Apply(t), Ease.Linear, useUnscaledTime: true);
        }

        internal void EndPulse(PulseMover pulse, bool restore)
        {
            if (restore) pulse.Restore();
            pulsing.Remove(pulse.Chip);
            live.Remove(pulse);
            pulsePool.Push(pulse);
        }

        // ---------------- The movers ----------------

        internal sealed class StreamMover : FxItem
        {
            public const int Max = 24;
            private readonly FxView owner;
            private readonly Piece[] items = new Piece[Max];
            private readonly Vector2[] start = new Vector2[Max], burst = new Vector2[Max];
            private readonly float[] delay = new float[Max], bow = new float[Max], dots = new float[Max], spin = new float[Max];
            private int count;
            private Vector2 target, across;
            private Color colour;
            private float crashShare, seconds;
            private RectTransform chip;
            private bool arrived;

            public StreamMover(FxView owner) { this.owner = owner; }

            public void Begin(Vector2 at, Color colour, Vector2 size, Vector2 target, int count, bool crash, float seconds, RectTransform chip)
            {
                this.count = count;
                this.target = target;
                this.colour = colour;
                this.seconds = seconds;
                this.chip = chip;
                arrived = false;
                crashShare = crash ? 0.25f : 0f;
                across = new Vector2(-(target - at).y, (target - at).x).normalized;
                for (int i = 0; i < count; i++)
                {
                    bool shard = crash && i % 2 == 0;   // flat bits of the card between the glowing dots
                    start[i] = at + new Vector2(Random.Range(-0.5f, 0.5f) * size.x, Random.Range(-0.5f, 0.5f) * size.y);
                    var glow = Color.Lerp(colour, Palette.Rift, Random.Range(0.25f, 0.55f));   // glowing: the colour brightened towards the rift light
                    dots[i] = shard ? Random.Range(14f, 26f) : Random.Range(9f, 18f);
                    var piece = owner.TakePiece(shard ? null : FxSprites.Glow, new Color(glow.r, glow.g, glow.b, 0.95f * colour.a),
                                                shard ? new Vector2(dots[i], dots[i] * 0.6f) : Vector2.one * dots[i], start[i], Vector2.zero, 0);
                    items[i] = piece;
                    burst[i] = crash ? start[i] + (start[i] - at + Random.insideUnitCircle * 20f).normalized * Random.Range(25f, 110f) : start[i];
                    delay[i] = Random.Range(0f, crash ? 0.3f : 0.4f);
                    bow[i] = crash ? Random.Range(60f, 190f) : Random.Range(20f, 70f);
                    spin[i] = shard ? Random.Range(-420f, 420f) : 0;
                }
            }

            public void Apply(float t)
            {
                const float span = 0.7f;   // each bit lives 70 % of the effect: a quarter of that it crashes out (with crash), the rest it flies
                for (int i = 0; i < count; i++)
                {
                    var p = items[i];
                    if (p.Image == null) continue;
                    float u = Mathf.Clamp01((t - delay[i]) / span);
                    Vector2 pos;
                    float fly = 0;
                    if (u <= crashShare)
                        pos = Vector2.Lerp(start[i], burst[i], 1 - Mathf.Pow(1 - u / crashShare, 2));   // quick out, then slows
                    else
                    {
                        fly = (u - crashShare) / (1 - crashShare);
                        float s = fly * fly * (1.4f - 0.4f * fly);   // starts gently, ends swift
                        Vector2 control = (burst[i] + target) / 2 + across * bow[i];
                        pos = (1 - s) * (1 - s) * burst[i] + 2 * (1 - s) * s * control + s * s * target;
                    }
                    p.Rect.anchoredPosition = pos;
                    p.Rect.localRotation = Quaternion.Euler(0, 0, spin[i] * t * seconds);
                    float size = dots[i] * (1 - 0.6f * fly);   // the bits thin out
                    p.Rect.sizeDelta = p.Image.sprite == null ? new Vector2(size, size * 0.6f) : Vector2.one * size;
                    float appear = crashShare > 0 ? 1 : Mathf.Min(1, u * 8);   // the motes of a Tribute fade in; the bits of a card are there at once
                    p.Image.color = new Color(p.Colour.r, p.Colour.g, p.Colour.b, p.Colour.a * appear * (1 - fly * fly));
                }
                if (!arrived && t >= 0.8f)
                {
                    arrived = true;   // the first bits are in: the chip reacts
                    if (chip != null) owner.Pulse(chip);
                    owner.Flash(target, new Color(colour.r, colour.g, colour.b, 0.5f), 130, 0.22f, ring: true);
                }
                if (t >= 1) End();
            }

            private void End()
            {
                for (int i = 0; i < count; i++)
                {
                    if (items[i].Image == null) continue;
                    items[i].Image.gameObject.SetActive(false);
                    owner.pool.Push(items[i].Image);
                }
                count = 0;
                owner.EndStream(this);
            }
        }

        internal sealed class CometMover : FxItem
        {
            private const int Trail = 6;
            private readonly FxView owner;
            private readonly Piece[] items = new Piece[Trail + 1];   // 0 = the head
            private Vector2 from, to;
            private Color colour;
            private RectTransform chip;
            private bool active;

            public CometMover(FxView owner) { this.owner = owner; }

            public void Begin(Vector2 from, Vector2 to, Color colour, RectTransform chip)
            {
                this.from = from;
                this.to = to;
                this.colour = colour;
                this.chip = chip;
                active = true;
                for (int i = 0; i <= Trail; i++)
                    items[i] = owner.TakePiece(FxSprites.Glow, i == 0 ? Palette.Text : colour, Vector2.one * (i == 0 ? 56f : 42f * (1 - i / (float)(Trail + 1))), from, Vector2.zero, 0);
            }

            public void Apply(float t)
            {
                if (!active) return;
                for (int i = 0; i <= Trail; i++)
                {
                    var p = items[i];
                    if (p.Image == null) continue;
                    float at = Mathf.Clamp01(t - i * 0.035f);
                    p.Rect.anchoredPosition = FxMath.ArcPoint(from, to, 70f, at);
                    float fade = (1 - i / (float)(Trail + 1)) * (t > 0.92f ? (1 - t) / 0.08f : 1f);
                    p.Image.color = i == 0 ? new Color(Palette.Text.r, Palette.Text.g, Palette.Text.b, fade) : new Color(colour.r, colour.g, colour.b, colour.a * 0.8f * fade);
                }
                if (t >= 1) End();
            }

            private void End()
            {
                active = false;
                foreach (var p in items)
                {
                    if (p.Image == null) continue;
                    p.Image.gameObject.SetActive(false);
                    owner.pool.Push(p.Image);
                }
                if (chip != null) owner.Pulse(chip);
                owner.Flash(to, new Color(colour.r, colour.g, colour.b, 0.6f), 150, 0.25f, ring: true);
                owner.EndComet(this);
            }
        }

        internal sealed class PulseMover : FxItem
        {
            private readonly FxView owner;
            public RectTransform Chip { get; private set; }
            public Vector3 Home { get; private set; }
            private float strength;

            public PulseMover(FxView owner) { this.owner = owner; }

            public void Begin(RectTransform chip, Vector3 home, float strength)
            {
                Chip = chip;
                Home = home;
                this.strength = strength;
            }

            public void Restore()
            {
                if (Chip != null) Chip.localScale = Home;
            }

            public void Apply(float t)
            {
                if (Chip == null) return;
                // up fast, back with a small overshoot
                float swell = t < 0.25f ? Mathf.Sin(t / 0.25f * Mathf.PI * 0.5f) : 1 - Mathf.Sin((t - 0.25f) / 0.75f * Mathf.PI * 0.5f);
                Chip.localScale = Home * (1 + strength * swell);
                if (t >= 1) owner.EndPulse(this, restore: true);
            }
        }
    }
}

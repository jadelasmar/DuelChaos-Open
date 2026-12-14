using System;
using System.Collections;
using System.Collections.Generic;
using DuelChaos.Engine;
using PrimeTween;
using UnityEngine;

namespace DuelChaos.View
{
    // Chains, targets and the table (Phase 1c): the beam from a card to its target, the charge of an Equip Card, the reaction of a card that was hit,
    // the cross of a negate, a card that changes sides, the riffle of a Deck. Pooled like everything else in FxView.
    public partial class FxView
    {
        // The screen root that a shake moves (set by the controller): Shake(tier) is Shake(ShakeRoot, tier).
        public RectTransform ShakeRoot;
        public void Shake(HitTier tier) { if (ShakeRoot != null) Shake(ShakeRoot, tier); }

        // Other classes of this assembly (SpellTrapFx) hand their own movers to FinishAll.
        internal void Track(FxItem item) => live.Add(item);
        internal void Untrack(FxItem item) => live.Remove(item);

        // Crosses on the screen now (the tests read it).
        public int ActiveCrosses
        {
            get
            {
                int count = 0;
                for (int i = 0; i < live.Count; i++) if (live[i] is CrossMover) count++;
                return count;
            }
        }

        // ---------------- Beam ----------------

        public const float BeamTail = 0.3f;   // the line fades on its own for this long after the head has arrived

        private readonly Stack<BeamMover> beamPool = new Stack<BeamMover>();
        private readonly Stack<ChargeMover> chargePool = new Stack<ChargeMover>();
        private readonly Stack<ReactMover> reactPool = new Stack<ReactMover>();
        private readonly Stack<CrossMover> crossPool = new Stack<CrossMover>();
        private readonly Stack<RiffleSet> rifflePool = new Stack<RiffleSet>();

        // A beam of light from one card to another (an effect hitting its target): a glowing line with a bright core
        // grows from `from` to `to` behind a bright head; then the line fades for BeamTail seconds while the caller plays the hit.
        public Tween BeamTween(Vector2 from, Vector2 to, Color colour, float seconds)
        {
            var beam = beamPool.Count > 0 ? beamPool.Pop() : new BeamMover(this);
            live.Add(beam);
            beam.Begin(from, to, colour, seconds);
            return beam.Handle = Tween.Custom(beam, 0f, 1f, Dur(seconds + BeamTail), static (b, t) => b.Apply(t), Ease.Linear, useUnscaledTime: true);
        }

        // The same as a coroutine step: it returns when the head has arrived (the tail of the beam goes on fading by itself).
        public IEnumerator Beam(Vector2 from, Vector2 to, Color colour, float seconds = 0.35f)
        {
            if ((to - from).sqrMagnitude < 1) yield break;
            BeamTween(from, to, colour, seconds);
            yield return Wait(seconds);
        }

        internal void EndBeam(BeamMover beam)
        {
            live.Remove(beam);
            beamPool.Push(beam);
        }

        // ---------------- Charge ----------------

        // Charging: glowing motes spiral in from a ring around a card, faster and faster, into its middle (an Equip Card wraps around its monster).
        // radius = the ring's size in pixels.
        public Tween Charge(Vector2 at, Color colour, float radius, float seconds = 0.4f, int count = 16)
        {
            count = Scaled(count);
            var charge = chargePool.Count > 0 ? chargePool.Pop() : new ChargeMover(this);
            live.Add(charge);
            charge.Begin(at, colour, radius, count);
            return charge.Handle = Tween.Custom(charge, 0f, 1f, Dur(seconds), static (c, t) => c.Apply(t), Ease.Linear, useUnscaledTime: true);
        }

        internal void EndCharge(ChargeMover charge)
        {
            live.Remove(charge);
            chargePool.Push(charge);
        }

        // ---------------- The reaction of a target ----------------

        // The card that was hit reacts, a different way for each kind of effect (Jad, 2026-10-21). A copy of the card plays it. The ghost ends where it began.
        //   Stopped / Negated: shakes hard from side to side.      Boosted: swells and rises.      Weakened: sinks and shrinks.
        //   Equipped: waits for the light to wrap around it (the first 40 %), then swells.      Redirected / forced position: wobbles.
        public Tween React(CardView ghost, AffectKind kind, float seconds)
        {
            var reaction = reactPool.Count > 0 ? reactPool.Pop() : new ReactMover(this);
            live.Add(reaction);
            reaction.Begin(ghost, kind);
            return reaction.Handle = Tween.Custom(reaction, 0f, 1f, Dur(seconds), static (r, t) => r.Apply(t), Ease.Linear, useUnscaledTime: true);
        }

        internal void EndReact(ReactMover reaction)
        {
            live.Remove(reaction);
            reactPool.Push(reaction);
        }

        // ---------------- The cross of a negate ----------------

        // A cross is stamped on a card (the effect is denied): its two bars slam in a little too big, settle, hold, and fade.
        public Tween Cross(Vector2 at, float size, Color colour, float seconds)
        {
            colour.a = FxMath.FlashAlpha(colour.a, Reduced);
            var cross = crossPool.Count > 0 ? crossPool.Pop() : new CrossMover(this);
            live.Add(cross);
            cross.Begin(at, size, colour);
            return cross.Handle = Tween.Custom(cross, 0f, 1f, Dur(seconds), static (c, t) => c.Apply(t), Ease.Linear, useUnscaledTime: true);
        }

        internal void EndCross(CrossMover cross)
        {
            live.Remove(cross);
            crossPool.Push(cross);
        }

        // ---------------- A card that changes sides ----------------

        // A monster crosses to the other side of the board (control change): it rises and swells, curves across, turns to face its new controller,
        // comes down on its new zone (onLand is called at that moment), and settles. The ghost stays on the zone until the board is drawn again.
        public Sequence Takeover<T>(CardView ghost, Vector2 to, float toScale, float toAngle, T owner, Action<T> onLand) where T : class
        {
            float high = toScale * 1.12f;
            return Sequence.Create(useUnscaledTime: true)
                .Chain(FlyTween(ghost, to, high, toAngle, 0.5f, Ease.InOutSine, 70f, bump: 0.12f))
                .ChainCallback(owner, onLand)
                .Chain(Tween.Scale(ghost.transform, high, toScale, Dur(0.1f), Ease.OutBack, useUnscaledTime: true));
        }

        // ---------------- The riffle of a Deck ----------------

        private sealed class RiffleSet
        {
            private readonly FxView owner;
            public readonly List<CardView> Cards = new List<CardView>(6);

            public RiffleSet(FxView owner) { this.owner = owner; }

            public void Release()
            {
                foreach (var card in Cards) owner.Release(card);
                Cards.Clear();
                owner.rifflePool.Push(this);
            }
        }

        // The shuffle animation of a Deck (every card that shuffles a Deck uses it): a small stack of card backs splits into two halves and the halves
        // slide back together, twice, like a riffle shuffle. at = the Deck's centre; angle 180 for the opponent's Deck.
        public Sequence Riffle(Vector2 at, CardBackDefinition back, float scale, float angle, float seconds)
        {
            const int cards = 6;
            var set = rifflePool.Count > 0 ? rifflePool.Pop() : new RiffleSet(this);
            set.Cards.Clear();
            for (int i = 0; i < cards; i++)
            {
                var card = Ghost(null, false, at, scale, angle);
                card.SetBack(back);
                set.Cards.Add(card);
            }
            Vector2 right = Quaternion.Euler(0, 0, angle) * Vector2.right;   // along the card's own width
            float leg = seconds / 4f;
            var riffle = Sequence.Create(useUnscaledTime: true);
            for (int round = 0; round < 2; round++)
            {
                for (int i = 0; i < cards; i++)   // the stack splits: even cards left, odd cards right
                {
                    var rt = (RectTransform)set.Cards[i].transform;
                    Vector2 stacked = at + Vector2.up * (i * 1.5f);
                    Vector2 apart = at + right * ((i % 2 == 0 ? -1 : 1) * 85f) + Vector2.up * (i * 1.5f);
                    var split = Tween.UIAnchoredPosition(rt, stacked, apart, Dur(leg), Ease.OutQuad, useUnscaledTime: true);
                    if (i == 0 && round == 0) riffle.Group(split);
                    else if (i == 0) riffle.Chain(split);
                    else riffle.Group(split);
                }
                for (int i = 0; i < cards; i++)   // and slide back together
                {
                    var rt = (RectTransform)set.Cards[i].transform;
                    Vector2 stacked = at + Vector2.up * (i * 1.5f);
                    Vector2 apart = at + right * ((i % 2 == 0 ? -1 : 1) * 85f) + Vector2.up * (i * 1.5f);
                    var join = Tween.UIAnchoredPosition(rt, apart, stacked, Dur(leg), Ease.InOutQuad, useUnscaledTime: true);
                    if (i == 0) riffle.Chain(join);
                    else riffle.Group(join);
                }
            }
            return riffle.ChainCallback(set, static s => s.Release());
        }

        // ---------------- The movers ----------------

        internal sealed class BeamMover : FxItem
        {
            private readonly FxView owner;
            private readonly Piece[] items = new Piece[3];   // 0 = the glow of the line, 1 = its bright core, 2 = the head
            private Vector2 from, to, direction;
            private float length, growth, total, angle, thickness;
            private Color colour;

            public BeamMover(FxView owner) { this.owner = owner; }

            public void Begin(Vector2 from, Vector2 to, Color colour, float seconds)
            {
                this.from = from;
                this.to = to;
                this.colour = colour;
                Vector2 delta = to - from;
                length = delta.magnitude;
                direction = length > 0 ? delta / length : Vector2.right;
                angle = Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg;
                growth = seconds;
                total = seconds + BeamTail;
                thickness = 34f;
                items[0] = owner.TakePiece(FxSprites.Glow, colour, new Vector2(1, thickness), from, Vector2.zero, 0);
                items[1] = owner.TakePiece(FxSprites.Glow, new Color(Palette.Text.r, Palette.Text.g, Palette.Text.b, 0.95f), new Vector2(1, thickness * 0.3f), from, Vector2.zero, 0);
                items[2] = owner.TakePiece(FxSprites.Glow, Palette.Text, Vector2.one * 70, from, Vector2.zero, 0);
                items[0].Rect.localRotation = items[1].Rect.localRotation = Quaternion.Euler(0, 0, angle);
            }

            public void Apply(float t)
            {
                if (items[0].Image == null) return;
                float time = t * total;
                float grown = Mathf.Clamp01(time / growth);
                float e = 1 - (1 - grown) * (1 - grown) * (1 - grown);
                float fade = time <= growth ? 1 : 1 - (time - growth) / BeamTail;
                float reach = length * e;
                for (int i = 0; i < 2; i++)   // the line grows from the source: its middle is half way along what has grown
                {
                    items[i].Rect.anchoredPosition = from + direction * (reach * 0.5f);
                    items[i].Rect.sizeDelta = new Vector2(reach, i == 0 ? thickness : thickness * 0.3f);
                }
                items[0].Image.color = new Color(colour.r, colour.g, colour.b, colour.a * fade);
                items[1].Image.color = new Color(Palette.Text.r, Palette.Text.g, Palette.Text.b, 0.95f * fade);
                items[2].Rect.anchoredPosition = Vector2.Lerp(from, to, e);
                items[2].Image.color = new Color(Palette.Text.r, Palette.Text.g, Palette.Text.b, time <= growth ? 0.95f : 0.95f * fade * fade);
                if (t >= 1) End();
            }

            private void End()
            {
                for (int i = 0; i < items.Length; i++)
                {
                    if (items[i].Image == null) continue;
                    items[i].Image.gameObject.SetActive(false);
                    owner.pool.Push(items[i].Image);
                }
                owner.EndBeam(this);
            }
        }

        internal sealed class ChargeMover : FxItem
        {
            private readonly FxView owner;
            private readonly Piece[] items = new Piece[MaxPieces];
            private readonly float[] angle = new float[MaxPieces], distance = new float[MaxPieces];
            private Vector2 at;
            private Color colour;
            private int count;

            public ChargeMover(FxView owner) { this.owner = owner; }

            public void Begin(Vector2 at, Color colour, float radius, int count)
            {
                this.at = at;
                this.colour = colour;
                this.count = count;
                for (int i = 0; i < count; i++)
                {
                    angle[i] = Mathf.PI * 2 * i / count + UnityEngine.Random.Range(-0.25f, 0.25f);
                    distance[i] = radius * UnityEngine.Random.Range(0.8f, 1.15f);
                    items[i] = owner.TakePiece(FxSprites.Glow, new Color(colour.r, colour.g, colour.b, 0), Vector2.one * UnityEngine.Random.Range(10f, 20f), at, Vector2.zero, 0);
                }
            }

            public void Apply(float t)
            {
                float pull = t * t;   // slow at first, then faster
                for (int i = 0; i < count; i++)
                {
                    if (items[i].Image == null) continue;
                    float a = angle[i] + pull * 2.4f;   // a quarter turn or so while it falls in
                    items[i].Rect.anchoredPosition = at + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * distance[i] * (1 - pull);
                    items[i].Image.color = new Color(colour.r, colour.g, colour.b, colour.a * 0.9f * Mathf.Min(1, t * 5) * (t > 0.9f ? (1 - t) * 10 : 1));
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
                owner.EndCharge(this);
            }
        }

        internal sealed class ReactMover : FxItem
        {
            private readonly FxView owner;
            private RectTransform rt;
            private Vector2 at;
            private float scale, angle;
            private AffectKind kind;

            public ReactMover(FxView owner) { this.owner = owner; }

            public void Begin(CardView ghost, AffectKind kind)
            {
                rt = (RectTransform)ghost.transform;
                at = rt.anchoredPosition;
                scale = rt.localScale.x;
                angle = rt.localEulerAngles.z;
                this.kind = kind;
            }

            public void Apply(float t)
            {
                if (rt == null) return;
                float u = kind == AffectKind.Equipped ? Mathf.Clamp01((t - 0.41f) / 0.59f) : t;   // the light arrives first, then the card swells
                float wave = Mathf.Sin(u * Mathf.PI);
                Vector2 offset = Vector2.zero;
                float turn = 0, grow = 1;
                switch (kind)
                {
                    case AffectKind.Stopped:
                    case AffectKind.Negated: offset = new Vector2(Mathf.Sin(u * 60f) * 12f * (1 - u), 0); grow = 1 - 0.05f * wave; break;
                    case AffectKind.Boosted: grow = 1 + 0.18f * wave; offset = Vector2.up * 10f * wave; break;
                    case AffectKind.Weakened: grow = 1 - 0.12f * wave; offset = Vector2.down * 10f * wave; break;
                    case AffectKind.Equipped: grow = 1 + 0.15f * wave; break;
                    default: turn = Mathf.Sin(u * Mathf.PI * 4) * 10f * (1 - u); break;
                }
                if (t >= 1) { offset = Vector2.zero; turn = 0; grow = 1; }   // exactly where it began
                rt.anchoredPosition = at + offset;
                rt.localScale = Vector3.one * scale * grow;
                rt.localRotation = Quaternion.Euler(0, 0, angle + turn);
                if (t >= 1) owner.EndReact(this);
            }
        }

        internal sealed class CrossMover : FxItem
        {
            private readonly FxView owner;
            private readonly Piece[] bars = new Piece[2];
            private float size;
            private Color colour;

            public CrossMover(FxView owner) { this.owner = owner; }

            public void Begin(Vector2 at, float size, Color colour)
            {
                this.size = size;
                this.colour = colour;
                for (int i = 0; i < 2; i++)
                {
                    bars[i] = owner.TakePiece(null, colour, new Vector2(size, size * 0.09f), at, Vector2.zero, 0);
                    bars[i].Rect.localRotation = Quaternion.Euler(0, 0, i == 0 ? 45 : -45);
                }
            }

            public void Apply(float t)
            {
                if (bars[0].Image == null) return;
                float slam = t < 0.2f ? Mathf.Lerp(1.6f, 1f, 1 - (1 - t / 0.2f) * (1 - t / 0.2f)) : 1f;   // a little too big, then it settles
                float fade = t < 0.6f ? 1 : 1 - (t - 0.6f) / 0.4f;
                for (int i = 0; i < 2; i++)
                {
                    bars[i].Rect.sizeDelta = new Vector2(size * slam, size * 0.09f * Mathf.Min(1, t * 8 + 0.2f));
                    bars[i].Image.color = new Color(colour.r, colour.g, colour.b, colour.a * fade * Mathf.Min(1, t * 10));
                }
                if (t >= 1) End();
            }

            private void End()
            {
                for (int i = 0; i < 2; i++)
                {
                    if (bars[i].Image == null) continue;
                    bars[i].Image.gameObject.SetActive(false);
                    owner.pool.Push(bars[i].Image);
                }
                owner.EndCross(this);
            }
        }

    }
}

using System;
using System.Collections;
using System.Collections.Generic;
using DuelChaos.Engine;
using PrimeTween;
using UnityEngine;
using UnityEngine.UI;

namespace DuelChaos.View
{
    // The effects layer: a transparent rectangle over the board where flying cards, flashes, floating numbers and bursts live. They are made of
    // copies ("ghosts") of cards, so the real board never has to wait for them.
    //
    // Everything here is pooled (ghosts, flashes, number labels, pieces) and moves with PrimeTween in real time, so a duel that plays effects all day
    // makes no new objects after the first few and no garbage per frame. The movements are tweens on small pooled mover objects (FxView.Movers.cs):
    // a static callback, no lambda that captures anything. Every duration is multiplied by TimeScale (the Animation speed setting).
    public partial class FxView
    {
        public readonly RectTransform Root;
        public readonly RectTransform Particles;   // the pieces of the particle effects (a layer of its own, so the effect tests that count Root's children are not confused by pieces still flying)
        private readonly CardView cardPrefab;
        private readonly MonoBehaviour host;   // runs the coroutines

        // 1 = normal; 0.5 = twice as fast (the "Animation speed" setting).
        public float TimeScale = 1;

        public FxView(RectTransform parent, CardView cardPrefab, MonoBehaviour host)
        {
            this.cardPrefab = cardPrefab;
            this.host = host;
            Root = Ui.Rect(parent, "Fx").Fill();
            Particles = Ui.Rect(parent, "Particles").Fill();
        }

        // A position in the world (e.g. RectTransform.position of a zone) as a position inside the effects layer.
        public Vector2 Local(Vector3 world) => Root.InverseTransformPoint(world);

        // Size of one "screen pixel" of the effects layer, to turn a card's world scale into a ghost scale.
        public float ScaleOf(RectTransform rect) => rect.lossyScale.x / Root.lossyScale.x;

        // Seconds at the chosen Animation speed (and the slow motion of the editor, which is part of TimeScale). Never zero: a tween of no length is not
        // worth its warning (Instant plays no effects anyway).
        public float Dur(float seconds) => Mathf.Max(0.01f, seconds * TimeScale);

        private static bool Reduced => ResponseSettings.ReduceFx;

        // ---------------- Ghosts ----------------

        private readonly Stack<CardView> ghostPool = new Stack<CardView>();
        private readonly HashSet<CardView> pooled = new HashSet<CardView>();   // what is in ghostPool now: a ghost is given back once, however often it is released
        private readonly Dictionary<CardView, GhostMover> movers = new Dictionary<CardView, GhostMover>();
        private static readonly List<Graphic> graphics = new List<Graphic>();

        // A copy of a card at a place, size and angle. Taken from the pool; give it back with Release when its effect is over.
        public CardView Ghost(Card card, bool faceUp, Vector2 at, float scale, float angle)
        {
            CardView view = null;
            while (view == null && ghostPool.Count > 0) view = ghostPool.Pop();   // (a ghost that old code destroyed is skipped)
            if (view != null) pooled.Remove(view);
            if (view == null)
            {
                view = UnityEngine.Object.Instantiate(cardPrefab, Root);
                movers[view] = new GhostMover(view);
            }
            else
            {
                view.gameObject.SetActive(true);
                view.transform.SetAsLastSibling();   // in front of the ghosts that fly already
            }
            var rt = (RectTransform)view.transform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = at;
            rt.localScale = Vector3.one * scale;
            rt.localRotation = Quaternion.Euler(0, 0, angle);
            view.Show(card, faceUp);
            view.SetState(CardState.Normal);
            view.SetAlpha(1);
            view.GetComponentsInChildren(true, graphics);
            foreach (var graphic in graphics) graphic.raycastTarget = false;   // never block clicks
            return view;
        }

        public void Release(CardView ghost)
        {
            if (ghost == null || !pooled.Add(ghost)) return;
            if (movers.TryGetValue(ghost, out var mover)) mover.Stop();
            ghost.gameObject.SetActive(false);
            ghostPool.Push(ghost);
        }

        private GhostMover MoverOf(CardView ghost)
        {
            if (!movers.TryGetValue(ghost, out var mover)) movers[ghost] = mover = new GhostMover(ghost);
            return mover;
        }

        // ---------------- Movements of ghosts ----------------

        // A ghost flies to a place, size and angle along an arc `lift` pixels high. On the way it can turn over: peek = the card whose face it shows at
        // the end (the card you draw), toBack = the back it shows at the end (a card picked up from the field). bump swells it in the middle (0.15 = 15 %),
        // fadeTo < 1 fades it out over the second half of the flight.
        public Tween FlyTween(CardView ghost, Vector2 to, float toScale, float toAngle, float seconds, Ease ease = Ease.InOutSine, float lift = 30f,
                              Card peek = null, CardBackDefinition toBack = null, float bump = 0f, float fadeTo = 1f)
        {
            var mover = MoverOf(ghost);
            mover.Aim(to, toScale, toAngle, lift, peek, toBack, bump, fadeTo);
            return mover.Handle = Tween.Custom(mover, 0f, 1f, Dur(seconds), static (m, t) => m.Apply(t), ease, useUnscaledTime: true);
        }

        // The same as a coroutine step; the ghost goes back to the pool at the end unless keep is true.
        public IEnumerator Fly(CardView ghost, Vector2 to, float toScale, float toAngle, float seconds, bool keep = false, Ease ease = Ease.InOutSine, float lift = 30f)
        {
            yield return FlyTween(ghost, to, toScale, toAngle, seconds, ease, lift).ToYieldInstruction();
            if (!keep) Release(ghost);
        }

        public const float SlamHeight = 1.22f;   // a card comes down from this much bigger than its place

        // A card comes down on its zone: it falls (growing, as if above the table), lands (onLand is called at that moment: the sound, the flash), and
        // settles with a small overshoot.
        public Sequence Slam<T>(CardView ghost, Vector2 to, float landScale, float landAngle, float fall, float settle, T owner, Action<T> onLand) where T : class
        {
            float high = landScale * SlamHeight;
            return Sequence.Create(useUnscaledTime: true)
                .Chain(FlyTween(ghost, to, high, landAngle, fall, Ease.InCubic, 18f))
                .ChainCallback(owner, onLand)
                .Chain(Tween.Scale(ghost.transform, high, landScale, Dur(settle), Ease.OutBack, useUnscaledTime: true));
        }

        public const float PullBack = 26f;   // pixels a striker draws back before it lunges

        // An attack: the card draws back and rises a little, lunges at the target (it stops short of it), holds for the hit-stop, calls onImpact
        // (the sound, the flash, the shake), and returns to where it started. The caller gives the ghost back with Release.
        public Sequence Strike<T>(CardView ghost, Vector2 target, T owner, Action<T> onImpact, float anticipation, float lunge, float hitStop, float back) where T : class
        {
            var rt = (RectTransform)ghost.transform;
            Vector2 start = rt.anchoredPosition;
            float scale = rt.localScale.x;
            Vector2 away = (target - start).sqrMagnitude > 1 ? (start - target).normalized : Vector2.down;
            Vector2 drawn = start + away * PullBack, reach = Vector2.Lerp(start, target, 0.8f);
            float drawnScale = scale * 1.06f, reachScale = scale * 1.15f;
            return Sequence.Create(useUnscaledTime: true)
                .Group(Tween.UIAnchoredPosition(rt, start, drawn, Dur(anticipation), Ease.OutQuad, useUnscaledTime: true))
                .Group(Tween.Scale(rt, scale, drawnScale, Dur(anticipation), Ease.OutQuad, useUnscaledTime: true))
                .Chain(Tween.UIAnchoredPosition(rt, drawn, reach, Dur(lunge), Ease.InQuart, useUnscaledTime: true))
                .Group(Tween.Scale(rt, drawnScale, reachScale, Dur(lunge), Ease.InQuart, useUnscaledTime: true))
                .ChainDelay(Dur(hitStop))
                .ChainCallback(owner, onImpact)
                .Chain(Tween.UIAnchoredPosition(rt, reach, start, Dur(back), Ease.OutCubic, useUnscaledTime: true))
                .Group(Tween.Scale(rt, reachScale, scale, Dur(back), Ease.OutCubic, useUnscaledTime: true));
        }

        // The card shrinks (or swells) to toScale while it fades out: the end of a destroy, a Tribute, a banish.
        public Sequence FadeOut(CardView ghost, float toScale, float seconds, Ease ease)
        {
            var rt = (RectTransform)ghost.transform;
            var group = MoverOf(ghost).Group;
            return Sequence.Create(useUnscaledTime: true)
                .Group(Tween.Scale(rt, rt.localScale.x, toScale, Dur(seconds), ease, useUnscaledTime: true))
                .Group(Tween.Alpha(group, group.alpha, 0f, Dur(seconds), ease, useUnscaledTime: true));
        }

        // A card that is destroyed: it takes the hit (swells a little, `hit` seconds; onHit is called when it lands: the sound, the flash, the shake),
        // then it swells on and fades out in `breakSeconds` while the fragments leave it (Stream).
        public Sequence Fracture<T>(CardView ghost, T owner, Action<T> onHit, float hit, float breakSeconds) where T : class
        {
            var rt = (RectTransform)ghost.transform;
            float scale = rt.localScale.x;
            return Sequence.Create(useUnscaledTime: true)
                .Chain(Tween.Scale(rt, scale, scale * 1.08f, Dur(hit), Ease.OutQuad, useUnscaledTime: true))
                .ChainCallback(owner, onHit)
                .Chain(FadeOut(ghost, scale * 1.25f, breakSeconds, Ease.OutQuad));
        }

        // ---------------- Flashes ----------------

        private readonly Stack<FlashMover> flashPool = new Stack<FlashMover>();
        private readonly List<FxItem> live = new List<FxItem>();   // everything that plays now and is not a ghost: FinishAll ends it

        // A burst of light that grows and fades (ring = a thin expanding circle instead of a glow; inward = it shrinks to a point instead: a card that
        // goes out of play). Soft when effects are reduced.
        public Tween Flash(Vector2 at, Color colour, float size, float seconds, bool ring = false, bool behind = false, bool inward = false)
        {
            colour.a = FxMath.FlashAlpha(colour.a, Reduced);
            var flash = flashPool.Count > 0 ? flashPool.Pop() : new FlashMover(this, Root);
            live.Add(flash);
            flash.Begin(ring ? FxSprites.Ring : FxSprites.Glow, at, colour, size, inward);
            if (behind) flash.Image.transform.SetAsFirstSibling();   // under the card copies: the light glows around a card, it does not hide it
            return flash.Handle = Tween.Custom(flash, 0f, 1f, Dur(seconds), static (f, t) => f.Apply(t), Ease.OutCubic, useUnscaledTime: true);
        }

        internal void EndFlash(FlashMover flash)
        {
            flash.Image.gameObject.SetActive(false);
            live.Remove(flash);
            flashPool.Push(flash);
        }

        // ---------------- Numbers ----------------

        private readonly Stack<LabelMover> labelPool = new Stack<LabelMover>();
        public const float FloatDistance = 70;

        // A number or word that rises and fades (damage, healing, "Chain 2").
        // direction: +1 floats up, -1 floats down (LP numbers float toward the centre of the screen). The number never leaves the safe area:
        // its start and its end are both moved inside it. pop = how far it swells when it appears (a big hit swells more).
        public Tween FloatText(string text, Color colour, Vector2 at, float size = 54, float direction = 1, string objectName = "FloatText", float pop = 1.15f,
                               float seconds = 1f)
        {
            var label = labelPool.Count > 0 ? labelPool.Pop() : new LabelMover(this, Root);
            live.Add(label);
            label.Text.name = objectName;
            label.Text.text = text;
            size = UiTheme.Snap(size);
            label.Text.fontSize = size;
            label.Text.color = colour;
            var rt = label.Rect;
            var parent = Root;
            if (rt.parent != parent) rt.SetParent(parent, false);
            rt.sizeDelta = new Vector2(label.Text.preferredWidth + 24, size * 1.3f);   // the box fits the number, so the clamp below is exact
            at = KeepInside(parent.rect, at, rt.sizeDelta * 0.5f * pop, direction * FloatDistance);
            label.Begin(at, colour, direction * FloatDistance, pop);
            return label.Handle = Tween.Custom(label, 0f, 1f, Dur(seconds), static (l, t) => l.Apply(t), Ease.Linear, useUnscaledTime: true);
        }

        internal void EndLabel(LabelMover label)
        {
            label.Text.gameObject.SetActive(false);
            live.Remove(label);
            labelPool.Push(label);
        }

        // The safe area of the screen in the effects layer (centred coordinates): keeps text off a notch or a rounded corner on a phone. The layer fills
        // the Screen root, which is already the safe area, so no inset is cut again.
        public Rect SafeRect() => Root.rect;

        // Moves a point so a box of half the given size stays inside the safe area at the start AND after travelling dy up or down.
        public Vector2 KeepOnScreen(Vector2 at, Vector2 half, float dy) => KeepInside(SafeRect(), at, half, dy);

        private static Vector2 KeepInside(Rect screen, Vector2 at, Vector2 half, float dy)
        {
            at.x = Mathf.Clamp(at.x, screen.xMin + half.x, screen.xMax - half.x);
            at.y = Mathf.Clamp(at.y, screen.yMin + half.y - Mathf.Min(0, dy), screen.yMax - half.y - Mathf.Max(0, dy));
            return at;
        }

        // ---------------- Shake ----------------
        // A trauma value (0..1) that every hit adds to and that fades out; the shake is its square, moved by smooth noise. It moves the screen root
        // (never a card slot, so a tap still lands). A hit while it shakes adds to it and keeps the first resting place as home.

        private float trauma;
        private RectTransform shakeRoot;
        private Vector2 shakeHome;
        private Tween shakeTween;

        public bool Shaking => shakeTween.isAlive;

        public void Shake(RectTransform screen, HitTier tier)
        {
            if (Reduced) return;
            if (shakeTween.isAlive) shakeTween.Stop();
            else
            {
                shakeRoot = screen;
                shakeHome = screen.anchoredPosition;
            }
            trauma = Mathf.Min(1f, trauma + FxMath.TraumaOf(tier));
            shakeTween = Tween.Custom(this, trauma, 0f, Dur(0.15f + 0.45f * trauma), static (f, v) => f.ApplyShake(v), Ease.Linear, useUnscaledTime: true);
        }

        private void ApplyShake(float value)
        {
            trauma = value;
            if (shakeRoot == null) return;
            shakeRoot.anchoredPosition = value <= 0 ? shakeHome : shakeHome + FxMath.ShakeOffset(FxMath.ShakePixels(value, HudView.Compact, false), Time.unscaledTime);
        }

        // ---------------- Waiting and ending ----------------

        // Like StartCoroutine on the host, but the caller keeps the handle so it can stop the movement (a banner replaced by a newer one).
        public Coroutine Begin(IEnumerator movement) => host.StartCoroutine(movement);
        public void Cancel(Coroutine movement) { if (movement != null) host.StopCoroutine(movement); }

        public IEnumerator Wait(float seconds)
        {
            if (seconds * TimeScale <= 0) yield break;
            yield return Tween.Delay(Dur(seconds), useUnscaledTime: true).ToYieldInstruction();
        }

        // Everything that plays now jumps to its end state and goes back to its pool (a screen that is built again, a duel that ends). Movements of
        // ghosts belong to the effect that started them: it ends them itself.
        public void FinishAll()
        {
            if (shakeTween.isAlive) shakeTween.Complete();
            // (ending an item takes it out of the list, and may start another: the chip that pulses when the fragments arrive)
            for (int safety = 100; live.Count > 0 && safety > 0; safety--) live[live.Count - 1].Handle.Complete();
        }
    }
}

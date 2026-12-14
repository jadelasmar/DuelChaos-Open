using System;
using System.Collections;
using System.Collections.Generic;
using DuelChaos.Engine;
using PrimeTween;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DuelChaos.View
{
    // How a card is activated. Spell: a card that is played face-up; Ambush: a Set card that snaps face-up to chain (a shake, a hard ring); Effect:
    // a monster's effect, only the ring and the icon.
    public enum ActivationStyle { Spell, Ambush, Effect }

    // The one animation of every Spell and Trap (Jad, 2026-10-21): three linked phases, no per-card code. Phase 1c moved it to PrimeTween and to the
    // Two Worlds colours (you-colour for a Spell, foe-colour for a Trap, white and you-colour for a monster's effect).
    //   1. ACTIVATE: the card lifts, a ring of light expands from it and its subtype icon flashes large, then shrinks into the card's corner.
    //      The ring is not dropped: its motes become the aura of phase 2. An Ambush (a Set card that flips to chain) is quicker, has a wider ring, a
    //      flash and a shake: it strikes. A Spell just grows.
    //   2. CHARGE: while the card waits (for its resolution, for your pick, for a response), it hovers and light spirals slowly into it. While the
    //      game waits for an input a line of light runs from the newest card to what is being chosen (the highlighted card, or the player who must
    //      decide). With a chain, each card wears its number and the cards are tied together by a faint line; the newest one glows strongest.
    //   3. RELEASE: the charge collapses into the card, a beam flies to everything the effect touches (the controller plays the effect's own
    //      animation right after each beam, at the moment of impact). A NEGATED card does not collapse: its charge flies apart, a foe-colour cross is
    //      stamped on it, it shakes, and when it leaves the field it shatters.
    // The class draws; DuelController tells it when. It never changes the game. Tick, the one thing that runs every frame, makes no garbage.
    public class SpellTrapFx
    {
        // The aura stands still while the app is in the background (a phone, another window). The tests switch this off: Unity reports the editor
        // as not focused while they run unattended.
        public static bool PauseInBackground = true;

        private const int MoteCount = 14, LineDots = 16, DotsPerChainStep = 8;
        private const float GrowFactor = 1.3f;   // the card swells while it is activated, so it can be read

        // One card that is activated. Pooled: its mote and phase arrays are made once. It is also the target of its own tweens (activate, collapse,
        // negate), which FxView.FinishAll can end.
        private sealed class Link : FxView.FxItem
        {
            public SpellTrapFx Owner;
            public Card Card;
            public CardView Ghost;
            public RectTransform GhostRt;
            public Vector2 Home;          // the card's place in its zone
            public float BaseScale;
            public Color Colour;
            public int Number;
            public readonly Image[] Motes = new Image[MoteCount];
            public readonly float[] Phase = new float[MoteCount], Angle = new float[MoteCount];
            public readonly Vector2[] From = new Vector2[MoteCount];   // where the motes were when the collapse began
            public int MoteTotal;         // how many motes this link uses (fewer on a phone)
            public float Radius;
            public float Lift;            // 0..1: how far the card hovers above its zone
            public float Power = 1;       // 0.5 for a card that is not the newest of the chain, 1 for the newest
            public bool Ready;            // phase 1 is over: the aura runs
            public bool Collapsed;        // phase 3 has begun
            public bool Settled;          // finished: only its card copy is kept until the card moves on or the board is redrawn
            public int Beams;
            public RectTransform Badge;
            public TextMeshProUGUI BadgeText;
            public bool Keep;             // a Spell / Trap: the copy stays; a monster's effect: it goes
            public Vector2 CollapseStart;

            public void ApplyActivate(float t) => Owner.ApplyActivate(this, t);
            public void ApplyCollapse(float t) => Owner.ApplyCollapse(this, t);
            public void ApplyNegate(float t) => Owner.ApplyNegate(this, t);
        }

        private readonly FxView fx;
        private readonly Func<Card, Vector2?> cardSpot;      // where a card is on screen (Fx coordinates)
        private readonly Func<Seat, Vector2?> seatSpot;      // where a player is on screen (their life points)
        private readonly Func<Card, CardView> viewOf;        // the card the board draws
        private readonly Func<Prompt> pendingPrompt;
        private readonly Func<Card> hoveredCard;
        private readonly List<Link> links = new List<Link>();
        private readonly Stack<Link> linkPool = new Stack<Link>();
        private readonly List<Link> activeScratch = new List<Link>();   // reused every frame: the cards of the chain that are still active
        private readonly List<Image> lineDots = new List<Image>();
        private readonly List<Image> chainDots = new List<Image>();
        private Vector2 lineEnd;
        private bool lineShown;
        private float time;
        private Image icon;           // the subtype icon of the activation that plays now (one at a time)
        private float iconCardW, iconCardH;
        private Vector2 iconHome;
        private static readonly Dictionary<string, Sprite> icons = new Dictionary<string, Sprite>();

        public SpellTrapFx(FxView fx, Func<Card, Vector2?> cardSpot, Func<Seat, Vector2?> seatSpot, Func<Card, CardView> viewOf,
                           Func<Prompt> pendingPrompt, Func<Card> hoveredCard)
        {
            this.fx = fx;
            this.cardSpot = cardSpot;
            this.seatSpot = seatSpot;
            this.viewOf = viewOf;
            this.pendingPrompt = pendingPrompt;
            this.hoveredCard = hoveredCard;
        }

        // ---------------- Queries for the controller ----------------

        public bool Owns(Card card) => Find(card) != null;
        public int Charging                                                              // cards that charge now (the tests read it)
        {
            get
            {
                int count = 0;
                for (int i = 0; i < links.Count; i++) if (links[i].Ready && !links[i].Collapsed && !links[i].Settled) count++;
                return count;
            }
        }
        public bool WasShattered(Card card) { var link = Find(card); return link != null && link.Ghost != null && link.Ghost.gameObject.activeSelf == false; }

        private Link Find(Card card)
        {
            for (int i = 0; i < links.Count; i++) if (links[i].Card == card) return links[i];
            return null;
        }

        // The subtype picture of a card (null = a Normal Spell or Trap, which has none).
        public static Sprite SubtypeIcon(Card card, UiTheme theme)
        {
            if (card.Kind == CardKind.QuickSpell) return theme.iconQuick;
            if (card.Kind == CardKind.CounterTrap) return theme.iconCounter;
            if (card.Kind == CardKind.Monster) return null;
            string name = card.IsFieldSpell ? "Icon_Field" : card.Effect is Equip ? "Icon_Equip" : card.Continuous ? "Icon_Continuous" : null;
            return name == null ? null : LoadIcon(name);
        }

        private static Sprite LoadIcon(string name)
        {
            if (icons.TryGetValue(name, out var cached)) return cached;
            Sprite sprite = null;
#if UNITY_EDITOR
            sprite = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/UI/Icons/" + name + ".png");
#else
            sprite = CardLibrary.Sprite("ui:" + name);
#endif
            icons[name] = sprite;
            return sprite;
        }

        // ---------------- Phase 1: activate ----------------

        private Link TakeLink()
        {
            var link = linkPool.Count > 0 ? linkPool.Pop() : new Link { Owner = this };
            link.Ready = link.Collapsed = link.Settled = false;
            link.Power = 1;
            link.Lift = 0;
            link.Beams = 0;
            return link;
        }

        private void ReturnLink(Link link)
        {
            link.Card = null;
            link.Ghost = null;
            link.GhostRt = null;
            linkPool.Push(link);
        }

        // style Effect = a monster's effect: only the ring and the icon, nothing waits afterwards.
        public IEnumerator Activate(Card card, CardView ghost, Vector2 home, float baseScale, Color colour, int number, Sprite iconSprite, ActivationStyle style)
        {
            var link = TakeLink();
            link.Card = card;
            link.Ghost = ghost;
            link.GhostRt = (RectTransform)ghost.transform;
            link.Home = home;
            link.BaseScale = baseScale;
            link.Colour = colour;
            link.Number = number;
            link.Keep = style != ActivationStyle.Effect;
            bool ambush = style == ActivationStyle.Ambush;
            link.Radius = Mathf.Max(110f, CardLayout.CardWidth * baseScale * GrowFactor * (ambush ? 1.1f : 0.8f));
            link.MoteTotal = Mathf.Min(MoteCount, FxMath.PieceCount(MoteCount, HudView.Compact, ResponseSettings.ReduceFx));
            for (int i = 0; i < link.MoteTotal; i++)
            {
                link.Phase[i] = UnityEngine.Random.value;   // where on its way in the mote starts (the aura keeps these phases)
                link.Angle[i] = Mathf.PI * 2 * i / link.MoteTotal;
                link.Motes[i] = fx.AcquireDot(home, new Color(colour.r, colour.g, colour.b, 0), UnityEngine.Random.Range(9f, 16f));
            }
            if (link.Keep) links.Add(link);

            if (ambush)   // a Set card strikes: a hard ring and a white flash, and the screen shakes
            {
                fx.Flash(home, new Color(Palette.Text.r, Palette.Text.g, Palette.Text.b, 0.7f), 340, 0.22f, behind: true);
                fx.Flash(home, colour, 520, 0.4f, ring: true, behind: true);
                fx.Shake(HitTier.Medium);
            }

            iconCardW = CardLayout.CardWidth * baseScale;
            iconCardH = CardLayout.CardHeight * baseScale;
            iconHome = home;
            if (iconSprite != null)
            {
                if (icon == null)
                {
                    icon = Ui.Image(fx.Particles, "SubtypeIcon", Palette.Text, iconSprite);
                    icon.raycastTarget = false;
                    var iconRt = icon.rectTransform;
                    iconRt.anchorMin = iconRt.anchorMax = iconRt.pivot = new Vector2(0.5f, 0.5f);
                    iconRt.sizeDelta = Vector2.one * 110;
                }
                icon.sprite = iconSprite;
                icon.gameObject.SetActive(true);
            }

            // About 0.55 s (0.42 s for an Ambush): the card grows while the ring expands and the icon flashes (0-0.3 s), holds (to 0.4 s), then settles
            // back and lifts a little. The shape is the same for both; only its length differs.
            fx.Track(link);
            link.Handle = Tween.Custom(link, 0f, 1f, fx.Dur(ambush ? 0.42f : 0.55f), static (l, t) => l.ApplyActivate(t), Ease.Linear, useUnscaledTime: true);
            yield return link.Handle.ToYieldInstruction();
        }

        private void ApplyActivate(Link link, float t)
        {
            if (link.GhostRt == null) return;
            float seconds = t * 0.55f;
            float ring = FxMath.EaseOut(Mathf.Clamp01(seconds / 0.3f));
            float grow = seconds < 0.4f ? ring : 1 - FxMath.EaseInOut(Mathf.Clamp01((seconds - 0.4f) / 0.15f));
            link.GhostRt.localScale = Vector3.one * link.BaseScale * Mathf.Lerp(1, GrowFactor, grow);
            if (link.Keep)
            {
                link.Lift = FxMath.EaseInOut(Mathf.Clamp01((seconds - 0.4f) / 0.15f));
                link.GhostRt.anchoredPosition = link.Home + Vector2.up * 14f * link.Lift;
            }
            // The motes already sit where the aura of phase 2 will have them (same formula), so the ring simply becomes the aura.
            for (int i = 0; i < link.MoteTotal; i++)
            {
                float progress = Mathf.Repeat(link.Phase[i] + time * 0.4f, 1f);
                link.Motes[i].rectTransform.anchoredPosition = link.Home + Vector2.up * 14f * link.Lift + MotePosition(link, i, progress) * ring;
                link.Motes[i].color = new Color(link.Colour.r, link.Colour.g, link.Colour.b, 0.8f * ring * MoteFade(progress));
            }
            if (icon != null && icon.gameObject.activeSelf) AnimateIcon(icon, seconds, iconHome, iconCardW, iconCardH);
            if (t < 1) return;
            link.GhostRt.localScale = Vector3.one * link.BaseScale;
            if (icon != null) icon.gameObject.SetActive(false);
            fx.Untrack(link);
            if (link.Keep) link.Ready = true;
            else
            {
                ReleaseMotes(link);   // a monster effect: the ring just goes
                ReturnLink(link);
            }
        }

        // The icon: small and big at once (0-0.18 s grows to 1.4x above the card), holds (to 0.32 s), then shrinks into the card's top-right corner.
        private static void AnimateIcon(Image icon, float seconds, Vector2 home, float cardW, float cardH)
        {
            var rt = icon.rectTransform;
            Vector2 above = home + Vector2.up * (cardH / 2 + 60f);
            Vector2 corner = home + new Vector2(cardW * 0.36f, cardH * 0.4f);
            if (seconds < 0.32f)
            {
                float grow = FxMath.EaseOut(Mathf.Clamp01(seconds / 0.18f));
                rt.anchoredPosition = above;
                rt.localScale = Vector3.one * Mathf.Lerp(0.3f, 1.4f, grow);
                icon.color = new Color(Palette.Text.r, Palette.Text.g, Palette.Text.b, Mathf.Min(1, seconds / 0.08f));
            }
            else
            {
                float u = FxMath.EaseInOut(Mathf.Clamp01((seconds - 0.32f) / 0.23f));
                rt.anchoredPosition = Vector2.Lerp(above, corner, u);
                rt.localScale = Vector3.one * Mathf.Lerp(1.4f, 0.3f, u);
                icon.color = new Color(Palette.Text.r, Palette.Text.g, Palette.Text.b, 1 - u * u);
            }
        }

        // A mote's place around the card, as an offset from its centre: it sits on a tall oval and falls slowly inward (progress 0..1 on its way in).
        private static Vector2 MotePosition(Link link, int i, float progress)
        {
            float angle = link.Angle[i] + progress * 3f;
            float radius = link.Radius * (1 - 0.85f * progress);
            return new Vector2(Mathf.Cos(angle), Mathf.Sin(angle) * 1.25f) * radius;
        }

        // A mote fades in at the start of its way in and out at the end.
        private static float MoteFade(float progress) => Mathf.Min(1f, progress / 0.15f) * Mathf.Min(1f, (1 - progress) / 0.2f);

        private void ReleaseMotes(Link link)
        {
            for (int i = 0; i < link.MoteTotal; i++)
            {
                fx.ReleaseDot(link.Motes[i]);
                link.Motes[i] = null;
            }
            link.MoteTotal = 0;
        }

        // ---------------- Phase 2: charge (every frame) ----------------

        // Called every frame by the controller. Cheap when nothing is active, and it makes no garbage. Pauses while the app is in the background.
        public void Tick(float dt)
        {
            if (links.Count == 0 && !lineShown && chainDots.Count == 0) return;
            if (PauseInBackground && !Application.isFocused) return;
            time += dt;
            Link newest = null;
            int active = 0;
            for (int i = links.Count - 1; i >= 0; i--)
            {
                if (links[i].Settled) continue;
                active++;
                if (newest == null) newest = links[i];
            }
            for (int i = 0; i < links.Count; i++)
            {
                var link = links[i];
                if (link.Ghost == null) continue;
                HideRealCard(link);
                if (link.Settled || !link.Ready || link.Collapsed) continue;
                if (!CardView.IdleMotion) continue;   // Instant (or effects off): the card stays where it is and the aura stands still
                link.Power = Mathf.MoveTowards(link.Power, link == newest ? 1f : 0.5f, dt * 2f);
                float breath = 1 + 0.02f * Mathf.Sin(time * 2.2f);
                link.GhostRt.anchoredPosition = link.Home + Vector2.up * (14f * link.Lift + Mathf.Sin(time * 1.6f) * 2f);
                link.GhostRt.localScale = Vector3.one * link.BaseScale * breath;
                for (int m = 0; m < link.MoteTotal; m++)
                {
                    float progress = Mathf.Repeat(link.Phase[m] + time * 0.4f, 1f);
                    link.Motes[m].rectTransform.anchoredPosition = link.GhostRt.anchoredPosition + MotePosition(link, m, progress);
                    link.Motes[m].color = new Color(link.Colour.r, link.Colour.g, link.Colour.b, 0.8f * link.Power * MoteFade(progress));
                }
            }
            UpdateBadges(active, newest);
            UpdateChainLinks();
            UpdateLine(dt, newest);
        }

        // The real card the board draws under a copy that stands in for it stays hidden (the board may be redrawn at any time).
        private void HideRealCard(Link link)
        {
            var view = viewOf(link.Card);
            if (view != null && view != link.Ghost) view.SetAlpha(0);
        }

        // Called after the board is redrawn: the cards drawn anew are hidden at once, not one frame late.
        public void Reconcile()
        {
            for (int i = 0; i < links.Count; i++)
                if (links[i].Ghost != null) HideRealCard(links[i]);
        }

        // With two links or more each active card wears its chain number.
        private void UpdateBadges(int active, Link newest)
        {
            bool show = active >= 2;
            for (int i = 0; i < links.Count; i++)
            {
                var link = links[i];
                bool wanted = show && !link.Settled && !link.Collapsed && link.Ghost != null;
                if (!wanted)
                {
                    if (link.Badge != null && link.Badge.gameObject.activeSelf) link.Badge.gameObject.SetActive(false);
                    continue;
                }
                if (link.Badge == null) MakeBadge(link);
                if (!link.Badge.gameObject.activeSelf)
                {
                    link.Badge.gameObject.SetActive(true);
                    link.BadgeText.text = link.Number.ToString();
                    link.BadgeText.color = link.Colour;
                }
                float cardW = CardLayout.CardWidth * link.BaseScale, cardH = CardLayout.CardHeight * link.BaseScale;
                link.Badge.anchoredPosition = link.GhostRt.anchoredPosition + new Vector2(-cardW * 0.42f, cardH * 0.44f);
                link.Badge.localScale = Vector3.one * (link == newest ? 1.12f : 0.95f);
            }
        }

        private void MakeBadge(Link link)
        {
            var disc = Ui.Image(fx.Particles, "ChainBadge", new Color(Ui.Theme.bg.r, Ui.Theme.bg.g, Ui.Theme.bg.b, 0.92f), FxSprites.Glow);
            disc.raycastTarget = false;
            link.Badge = disc.rectTransform;
            link.Badge.anchorMin = link.Badge.anchorMax = link.Badge.pivot = new Vector2(0.5f, 0.5f);
            link.Badge.sizeDelta = Vector2.one * 46;
            link.BadgeText = Ui.Text(link.Badge, "Number", "", 26, link.Colour, Ui.Theme.displayFont, TextAlignmentOptions.Center);
            link.BadgeText.rectTransform.anchorMin = Vector2.zero;
            link.BadgeText.rectTransform.anchorMax = Vector2.one;
            link.BadgeText.rectTransform.offsetMin = link.BadgeText.rectTransform.offsetMax = Vector2.zero;
            link.BadgeText.textWrappingMode = TextWrappingModes.NoWrap;
        }

        // A faint line of dots from each active card to the next one of the chain (in the order of activation).
        private void UpdateChainLinks()
        {
            activeScratch.Clear();
            for (int i = 0; i < links.Count; i++)
                if (!links[i].Settled && links[i].Ghost != null && !links[i].Collapsed) activeScratch.Add(links[i]);
            int wanted = Mathf.Max(0, activeScratch.Count - 1) * DotsPerChainStep;
            while (chainDots.Count < wanted) chainDots.Add(fx.AcquireDot(Vector2.zero, Color.clear, 8));
            while (chainDots.Count > wanted) { fx.ReleaseDot(chainDots[chainDots.Count - 1]); chainDots.RemoveAt(chainDots.Count - 1); }
            for (int i = 0; i < activeScratch.Count - 1; i++)
            {
                Vector2 a = activeScratch[i].GhostRt.anchoredPosition, b = activeScratch[i + 1].GhostRt.anchoredPosition;
                var colour = activeScratch[i + 1].Colour;
                for (int d = 0; d < DotsPerChainStep; d++)
                {
                    float f = Mathf.Repeat((d + 0.5f) / DotsPerChainStep + time * 0.15f, 1f);
                    var dot = chainDots[i * DotsPerChainStep + d];
                    dot.rectTransform.anchoredPosition = Vector2.Lerp(a, b, f);
                    dot.color = new Color(colour.r, colour.g, colour.b, 0.3f * Mathf.Sin(f * Mathf.PI));
                }
            }
        }

        // While the game waits for an input: a line of marching dots from the newest card to what is being chosen.
        //   picking cards  -> the highlighted card (the one under the pointer, else the first that can be picked)
        //   anything else  -> the player who must decide (a response window, a yes / no question)
        private void UpdateLine(float dt, Link newest)
        {
            Vector2? target = null;
            var prompt = pendingPrompt();
            if (newest != null && newest.Ready && !newest.Collapsed && newest.Ghost != null && prompt != null)
            {
                if (prompt.Type == PromptType.ChooseCards && prompt.Cards.Count > 0)
                {
                    var hovered = hoveredCard();
                    var card = hovered != null && Contains(prompt.Cards, hovered) ? hovered : prompt.Cards[0];
                    target = cardSpot(card);
                }
                else target = seatSpot(prompt.Seat);
            }
            if (target == null)
            {
                if (lineShown)
                {
                    for (int i = 0; i < lineDots.Count; i++) fx.ReleaseDot(lineDots[i]);
                    lineDots.Clear();
                    lineShown = false;
                }
                return;
            }
            Vector2 start = newest.GhostRt.anchoredPosition;
            if (!lineShown)
            {
                lineShown = true;
                lineEnd = start;   // the line grows out of the card
                for (int i = 0; i < LineDots; i++) lineDots.Add(fx.AcquireDot(start, Color.clear, UnityEngine.Random.Range(6f, 10f)));
            }
            lineEnd = Vector2.Lerp(lineEnd, target.Value, 1 - Mathf.Exp(-10f * dt));   // follows the pointer smoothly
            for (int i = 0; i < LineDots; i++)
            {
                float f = Mathf.Repeat((i + 0.5f) / LineDots - time * 0.5f, 1f);   // the dots run from the card to the target
                lineDots[i].rectTransform.anchoredPosition = Vector2.Lerp(start, lineEnd, f);
                lineDots[i].color = new Color(newest.Colour.r, newest.Colour.g, newest.Colour.b, 0.65f * Mathf.Sin(f * Mathf.PI));
            }
        }

        private static bool Contains(IReadOnlyList<Card> cards, Card card)
        {
            for (int i = 0; i < cards.Count; i++) if (cards[i] == card) return true;
            return false;
        }

        // ---------------- Phase 3: release ----------------

        // The charge collapses into the card (0.15 s). Safe to call again: it happens once.
        public IEnumerator Collapse(Card card)
        {
            var link = Find(card);
            if (link == null || link.Collapsed || link.Settled) yield break;
            link.Collapsed = true;
            if (link.Badge != null) link.Badge.gameObject.SetActive(false);
            for (int i = 0; i < link.MoteTotal; i++) link.From[i] = link.Motes[i].rectTransform.anchoredPosition;
            link.CollapseStart = link.GhostRt.anchoredPosition;
            fx.Track(link);
            link.Handle = Tween.Custom(link, 0f, 1f, fx.Dur(0.15f), static (l, t) => l.ApplyCollapse(t), Ease.Linear, useUnscaledTime: true);
            yield return link.Handle.ToYieldInstruction();
        }

        private void ApplyCollapse(Link link, float t)
        {
            if (link.GhostRt == null) return;
            float e = FxMath.EaseInOut(t);
            for (int i = 0; i < link.MoteTotal; i++)
            {
                link.Motes[i].rectTransform.anchoredPosition = Vector2.Lerp(link.From[i], link.Home, e);
                link.Motes[i].color = new Color(link.Colour.r, link.Colour.g, link.Colour.b, 0.8f * (1 - t));
            }
            link.GhostRt.anchoredPosition = Vector2.Lerp(link.CollapseStart, link.Home, e);
            link.GhostRt.localScale = Vector3.one * link.BaseScale * (1 + 0.08f * Mathf.Sin(t * Mathf.PI));
            if (t < 1) return;
            ReleaseMotes(link);
            link.GhostRt.localScale = Vector3.one * link.BaseScale;
            link.Lift = 0;
            fx.Untrack(link);
        }

        // A beam from the card to a place the effect touches. The controller plays the effect's own animation right after it returns.
        public IEnumerator BeamTo(Card card, Vector2 to)
        {
            var link = Find(card);
            if (link == null || link.Settled) yield break;
            yield return Collapse(card);
            link.Beams++;
            yield return fx.Beam(link.Home, to, link.Colour, 0.3f);
            fx.Sparks(to, link.Colour, 8);
        }

        // The effect has played; the card settles: only its copy stays, until the card moves on or the board is redrawn.
        public IEnumerator Finish(Card card)
        {
            var link = Find(card);
            if (link == null || link.Settled) yield break;
            yield return Collapse(card);
            link.Settled = true;   // (a card that touched nothing no longer sends a burst to the middle: Jad, 2026-10-22)
        }

        // Every card that is still waiting (the chain is over).
        public IEnumerator FinishAll()
        {
            activeScratch.Clear();
            for (int i = 0; i < links.Count; i++) if (!links[i].Settled) activeScratch.Add(links[i]);
            var waiting = activeScratch.ToArray();   // (once per chain, not per frame: Finish changes the list while it runs)
            foreach (var link in waiting) yield return Finish(link.Card);
        }

        // A negated link (a denial, not a hit): the charge flies apart, a foe-colour cross is stamped on the card, the card shakes from side to side, and
        // when it leaves the field it shatters into pieces (leaves = it goes to the Graveyard), so its flight there is skipped (WasShattered).
        public IEnumerator Negate(Card card, bool leaves)
        {
            var link = Find(card);
            if (link == null || link.Settled) yield break;
            link.Collapsed = true;
            if (link.Badge != null) link.Badge.gameObject.SetActive(false);
            ReleaseMotes(link);
            fx.Sparks(link.Home, Palette.Foe, 16);   // the charge flies apart
            link.Ghost.SetState(CardState.Targeted);
            fx.Flash(link.Home, new Color(Palette.Foe.r, Palette.Foe.g, Palette.Foe.b, 0.6f), 300, 0.25f, behind: true);
            fx.Cross(link.Home, CardLayout.CardHeight * link.BaseScale * 0.95f, Palette.Foe, 0.7f);
            fx.Track(link);
            link.Handle = Tween.Custom(link, 0f, 1f, fx.Dur(0.25f), static (l, t) => l.ApplyNegate(t), Ease.Linear, useUnscaledTime: true);
            yield return link.Handle.ToYieldInstruction();
            if (leaves)
            {
                fx.Shatter(link.Home, link.Colour, new Vector2(CardLayout.CardWidth, CardLayout.CardHeight) * link.BaseScale);
                link.Ghost.gameObject.SetActive(false);   // WasShattered reads this
            }
            else link.Ghost.SetState(CardState.Normal);
            link.Settled = true;
        }

        private void ApplyNegate(Link link, float t)
        {
            if (link.GhostRt == null) return;
            link.GhostRt.anchoredPosition = t >= 1 ? link.Home : link.Home + new Vector2(Mathf.Sin(t * 50f) * 10f * (1 - t), 0);
            if (t >= 1) fx.Untrack(link);
        }

        // ---------------- Cleaning up ----------------

        // The card moves on (it goes to the Graveyard...): its copy goes. Also shows the real card again.
        public void DropGhost(Card card)
        {
            var link = Find(card);
            if (link == null) return;
            Dispose(link);
            links.Remove(link);
            ReturnLink(link);
        }

        // The board is drawn again: the copies of finished cards go; cards still waiting keep theirs.
        public void DropSettled()
        {
            for (int i = links.Count - 1; i >= 0; i--)
            {
                if (!links[i].Settled) continue;
                var link = links[i];
                Dispose(link);
                links.RemoveAt(i);
                ReturnLink(link);
            }
        }

        // The duel ends or restarts.
        public void Clear()
        {
            for (int i = 0; i < links.Count; i++)
            {
                Dispose(links[i]);
                ReturnLink(links[i]);
            }
            links.Clear();
            for (int i = 0; i < lineDots.Count; i++) fx.ReleaseDot(lineDots[i]);
            lineDots.Clear();
            for (int i = 0; i < chainDots.Count; i++) fx.ReleaseDot(chainDots[i]);
            chainDots.Clear();
            lineShown = false;
        }

        private void Dispose(Link link)
        {
            if (link.Handle.isAlive) link.Handle.Stop();
            fx.Untrack(link);
            ReleaseMotes(link);
            if (link.Badge != null) link.Badge.gameObject.SetActive(false);
            fx.Release(link.Ghost);
            var real = link.Card != null ? viewOf(link.Card) : null;
            if (real != null) real.SetAlpha(1);
        }
    }
}

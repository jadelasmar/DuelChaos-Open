using PrimeTween;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DuelChaos.View
{
    public enum BannerSize { Large, Medium, Small }

    // The one animated banner of the game: a short word, rift light, with a soft glow.
    // It slides / scales in, holds, and slides out (about 0.9 s at 1x). It never takes clicks and sits UNDER the prompts (it is created
    // before them), so it can never cover an open question. Three slots are made once and reused: a new banner of the same size replaces
    // the one that is still showing. Every time is multiplied by FxView.TimeScale; the caller does not show banners at all when effects are off.
    //
    // A banner is ONE tween (0..1 over the whole time) on its slot; the slot maps the number to the phase it is in. The phase banner (Small) stands
    // under the phase bar, in the middle of it: the bar is a row of six buttons on a desktop and two rows of three on a phone, and a banner beside the
    // button that was pressed lay on top of the next button.
    public class BannerView
    {
        public const float TimeIn = 0.25f, TimeHold = 0.4f, TimeOut = 0.25f;   // seconds at 1x: 0.9 in all
        public const float TotalTime = TimeIn + TimeHold + TimeOut;
        public const float BelowBarGap = 8f;   // between the phase bar and the phase banner

        private sealed class Slot
        {
            public RectTransform Root;
            public CanvasGroup Group;
            public TextMeshProUGUI Label;
            public Image Glow;
            public Tween Handle;
            public float SlideX;      // how far it slides in from / out to (0 = it scales instead)
            public Vector2 At;        // where it rests

            private const float InEnd = TimeIn / TotalTime, OutStart = (TimeIn + TimeHold) / TotalTime;

            public void Apply(float t)
            {
                if (Root == null) return;   // (the screen was torn down under the tween)
                bool slides = SlideX > 0;
                float e = t < InEnd ? FxMath.EaseOut(t / InEnd) : t < OutStart ? 1 : 1 - FxMath.EaseIn((t - OutStart) / (1 - OutStart));
                float way = t < OutStart ? -(1 - e) : (1 - e);   // in from the left, out to the right
                Root.anchoredPosition = At + Vector2.right * (slides ? SlideX * way : 0);
                Root.localScale = Vector3.one * (slides ? 1 : t < OutStart ? Mathf.Lerp(1.4f, 1f, e) : Mathf.Lerp(0.9f, 1f, e));
                Group.alpha = e;
            }

            public void End()
            {
                if (Root == null) return;
                Group.alpha = 0;
                Root.gameObject.SetActive(false);   // kept for the next banner (pooled)
            }
        }

        private readonly FxView fx;
        private readonly RectTransform parent;
        private readonly Slot[] slots = new Slot[3];

        // parent: a full-screen layer of its own (not the effects layer: its children are counted by the effect tests).
        public BannerView(FxView fx, RectTransform parent, UiTheme theme)
        {
            this.fx = fx;
            this.parent = parent;
            Make(BannerSize.Large, theme, 110, 0);
            Make(BannerSize.Medium, theme, 64, 160);
            Make(BannerSize.Small, theme, 34, 50);
        }

        private void Make(BannerSize size, UiTheme theme, float fontSize, float slideX)
        {
            var root = Ui.Rect(parent, "Banner_" + size);
            root.anchorMin = root.anchorMax = root.pivot = new Vector2(0.5f, 0.5f);
            var group = root.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            group.interactable = false;
            group.alpha = 0;

            var glow = Ui.Image(root, "Glow", new Color(theme.critical.r, theme.critical.g, theme.critical.b, 0.3f), FxSprites.Glow);
            glow.raycastTarget = false;
            var label = Ui.Text(root, "Label", "", fontSize, theme.critical, theme.displayFont, TextAlignmentOptions.Center);
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.outlineColor = theme.bg;   // a dark edge keeps the rift light readable on any background
            label.outlineWidth = 0.18f;
            root.gameObject.SetActive(false);

            slots[(int)size] = new Slot { Root = root, Group = group, Label = label, Glow = glow, SlideX = slideX };
        }

        // The box a banner of this text and size takes when its centre is at `centre` (y up, in the banner layer).
        public Rect BoxAt(string text, BannerSize size, Vector2 centre)
        {
            var slot = slots[(int)size];
            slot.Label.text = text;
            var box = new Vector2(slot.Label.preferredWidth + 40, slot.Label.fontSize * 1.4f);
            return new Rect(centre - box / 2, box);
        }

        // Where the phase banner stands: in the middle under the phase bar (`bar`, y up in the banner layer); beside a phone's column of buttons, on its left.
        public Vector2 PhaseBannerCentre(string text, Rect bar)
        {
            var size = BoxAt(text, BannerSize.Small, Vector2.zero).size;
            if (bar.height > bar.width) return new Vector2(bar.xMin - BelowBarGap - size.x / 2, bar.yMax - size.y / 2);
            return new Vector2(bar.center.x, bar.yMin - BelowBarGap - size.y / 2);
        }

        public Rect PhaseBannerBox(string text, Rect bar) => BoxAt(text, BannerSize.Small, PhaseBannerCentre(text, bar));

        // at = the centre of the banner in the banner layer.
        public void Show(string text, BannerSize size, Vector2 at)
        {
            var slot = slots[(int)size];
            if (slot.Handle.isAlive) slot.Handle.Stop();
            var box = BoxAt(text, size, at).size;
            slot.At = at;
            slot.Root.sizeDelta = box;
            slot.Label.rectTransform.Fill();
            slot.Glow.rectTransform.anchorMin = slot.Glow.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            slot.Glow.rectTransform.sizeDelta = new Vector2(box.x * 1.5f, box.y * 2.2f);
            slot.Root.gameObject.SetActive(true);
            slot.Apply(0);
            slot.Handle = Tween.Custom(slot, 0f, 1f, fx.Dur(TotalTime), static (s, t) => s.Apply(t), Ease.Linear, useUnscaledTime: true)
                               .OnComplete(slot, static s => s.End());
        }

        // Every banner jumps to its end (a screen that is built again, a duel that ends).
        public void FinishAll()
        {
            foreach (var slot in slots)
                if (slot.Handle.isAlive) slot.Handle.Complete();
        }
    }
}

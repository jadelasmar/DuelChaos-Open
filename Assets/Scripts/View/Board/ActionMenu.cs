using System;
using System.Collections.Generic;
using UnityEngine;

namespace DuelChaos.View
{
    // One thing the player can try with a card. WhyNot is the engine's reason, or null when allowed.
    public class CardAction
    {
        public string Label;
        public string WhyNot;
        public Action Run;
        public CardAction(string label, string whyNot, Action run) { Label = label; WhyNot = whyNot; Run = run; }
    }

    // The small popup of buttons for a clicked card ("Summon", "Set", "Attack"...).
    // Directly above the selected card, centred on it and kept inside the safe area; below it when there is no room above.
    // Illegal actions stay visible but greyed; clicking one shows the why-not toast.
    public class ActionMenu
    {
        private const float Spacing = 6, Gap = 8;
        private static readonly Vector3[] corners = new Vector3[4];   // reused: no allocation per tap
        private static float Width => LayoutTuning.Current.prompts.actionMenuWidth;
        // On a phone every button takes a bigger tap; a mouse is precise.
        private static float ButtonHeight => HudView.Compact ? LayoutTuning.Current.touch.actionMenuRow : LayoutTuning.Current.prompts.actionMenuRow;

        private readonly RectTransform menu;
        private readonly Action<string> toast;
        private readonly RectTransform screen;

        public ActionMenu(RectTransform parent, Action<string> toast)
        {
            this.toast = toast;
            screen = parent;
            menu = Ui.Box(parent, "ActionMenu", Ui.Theme.panel, Ui.Theme.raised, PanelKind.Glass, 0, 1.35f).rectTransform;
            menu.anchorMin = menu.anchorMax = Vector2.zero;
            menu.gameObject.SetActive(false);
        }

        public bool IsOpen => menu.gameObject.activeSelf;

        // `onCard` is kept for the old callers and ignored: the menu always stands above the card (below it when there is no room), centred on it.
        public void Show(RectTransform card, List<CardAction> actions, bool onCard = false)
        {
            // Fill children are the box background; keep it, clear old buttons.
            for (int i = menu.childCount - 1; i >= 1; i--)
            {
                var child = menu.GetChild(i);
                child.SetParent(null, false);
                Ui.Discard(child.gameObject);
            }

            for (int i = 0; i < actions.Count; i++)
            {
                var action = actions[i];
                var button = Ui.Button(menu, "Action_" + action.Label, action.Label,
                    action.WhyNot == null ? ButtonStyle.Secondary : ButtonStyle.Disabled,
                    () => { if (action.WhyNot != null) toast(action.WhyNot); else action.Run(); }, 20);
                ((RectTransform)button.transform).At(8, 8 + i * (ButtonHeight + Spacing), Width - 16, ButtonHeight);
            }
            menu.sizeDelta = new Vector2(Width, 16 + actions.Count * (ButtonHeight + Spacing) - Spacing);

            // World corners give the card's real edges, also for rotated (defense) cards; worked out in the screen's own units.
            card.GetWorldCorners(corners);
            float left = float.MaxValue, right = float.MinValue, bottom = float.MaxValue, top = float.MinValue;
            for (int i = 0; i < 4; i++)
            {
                var local = (Vector2)screen.InverseTransformPoint(corners[i]);
                left = Mathf.Min(left, local.x); right = Mathf.Max(right, local.x);
                bottom = Mathf.Min(bottom, local.y); top = Mathf.Max(top, local.y);
            }
            float centreX = (left + right) / 2, height = menu.rect.height;
            bool above = screen.rect.yMax - top >= height + Gap;
            menu.pivot = new Vector2(0.5f, above ? 0 : 1);
            var held = new Vector2(centreX, above ? top + Gap : bottom - Gap);
            // The screen root is the safe area: never let the menu leave it (a card at the edge, a small canvas).
            menu.position = screen.TransformPoint(SafeLayout.KeepInside(screen.rect, held, menu.rect.size, menu.pivot));
            menu.gameObject.SetActive(true);
            menu.SetAsLastSibling();
        }

        public void Hide() => menu.gameObject.SetActive(false);
    }
}

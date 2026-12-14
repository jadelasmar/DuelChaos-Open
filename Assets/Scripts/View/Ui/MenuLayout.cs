using UnityEngine;
using UnityEngine.UI;

namespace DuelChaos.View
{
    // The sizes of a menu screen. ONE set for every platform, laid out on the 1280 x 720 reference (Jad, 2026-11-16): every control is
    // at least 64 units on each side (about 6 mm on a 6.5" phone, 1.5 px per unit on a 1080p monitor) and the smallest text is 18.
    public readonly struct MenuLayout
    {
        public static MenuLayout Current => default;

        // All numbers come from LayoutTuning.menus. Read at build time only (a menu is built once), never per frame.
        public float Title => LayoutTuning.Current.menus.titleSize;
        public float Body => LayoutTuning.Current.menus.bodySize;
        public float Note => LayoutTuning.Current.menus.noteSize;                        // descriptions under a button
        public float ButtonLabel => LayoutTuning.Current.menus.buttonLabelSize;
        public float ButtonWidth => LayoutTuning.Current.menus.buttonWidth;
        public float ButtonHeight => LayoutTuning.Current.menus.buttonHeight;
        public float Gap => LayoutTuning.Current.menus.gap;                              // between a block and the next one in a column
        public float ColumnGap => LayoutTuning.Current.menus.columnGap;                  // between two columns of buttons
        public float Padding => LayoutTuning.Current.menus.padding;                      // inside the glass panel that holds the column

        public float Heading => LayoutTuning.Current.menus.headingSize;                  // a title inside a screen (TEAM 1, a player's label)
        public float Section => LayoutTuning.Current.menus.sectionSize;                  // a heading of a card (HOST, JOIN)
        public float Field => LayoutTuning.Current.menus.fieldSize;                      // the text of an input field

        public float LineHeight(float size) => Mathf.Ceil(size * LayoutTuning.Current.menus.lineHeight);

        // The root of a menu screen: it fills the parent (the safe area), takes every click, and its background covers the whole window (a notch, a
        // wider screen) behind it. It comes in with the one fade and slide of every screen.
        public static RectTransform Screen(RectTransform parent, string name, Color? colour = null)
        {
            var root = Ui.Rect(parent, name).Fill();
            var fill = colour ?? Ui.Theme.bg;
            root.gameObject.AddComponent<Image>().color = fill;
            Ui.Backdrop(root, fill);
            ScreenTransition.In(root);
            return root;
        }

        // A glass panel of the given size in the middle of the root, with the column's content box inside it (padding on every side).
        // framed: false leaves out the glass panel's fill and border (a screen that is a whole page, like Settings), the content box stays the same.
        public RectTransform Column(RectTransform root, float width, float height, string name = "Panel", bool framed = true)
        {
            var panel = framed ? Ui.Panel(root, name, PanelKind.Glass).rectTransform : Ui.Rect(root, name);
            panel.anchorMin = panel.anchorMax = panel.pivot = new Vector2(0.5f, 0.5f);
            panel.anchoredPosition = Vector2.zero;
            panel.sizeDelta = new Vector2(width + 2 * Padding, height + 2 * Padding);
            // A column that outgrows its screen shrinks uniformly about its centre; one with room grows up to lobby.pageScaleMax. The height keeps the band of the Back
            // button (top left on most pages) free on both sides, so the panel never lies under it.
            var room = root.rect;
            if (room.width > 0 && room.height > 0)
            {
                float band = 2 * (Padding + LayoutTuning.Current.play.barHeight);
                float shrink = PageScale.Fit(room.width, room.height, panel.sizeDelta.x, panel.sizeDelta.y, 1, 0);
                float grow = PageScale.Fit(room.width, room.height - band, panel.sizeDelta.x, panel.sizeDelta.y, LayoutTuning.Current.lobby.pageScaleMax);
                panel.localScale = Vector3.one * (shrink < 1 ? shrink : grow);
            }
            return Ui.Rect(panel, "Content").At(Padding, Padding, width, height);
        }
    }
}

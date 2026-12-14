using UnityEngine;
using UnityEngine.UI;

namespace DuelChaos.View
{
    // The three heights of the collector's binder look: e0 a well (a recess), e1 a panel (a fill, a 1 px light rim along its top and a soft shadow
    // under it) and e2 a popover (the same, lifted higher: a longer, darker shadow). Everything is a static picture made once (UiSprites): no blur at run time.
    // Every ornament is named "Decor...", has no raycast target and is built on Compact and desktop alike, so a layout test can skip them by name.
    public static class Elevation
    {
        public const float PanelRadius = 10, PanelDrop = 4;


        // e1: a soft shadow, the fill and the rim; returns the fill. Placed by its top-left corner like Ui.At.
        public static Image E1(Transform parent, string name, Rect at, Color fill, float radius = PanelRadius) => Raise(parent, name, at, fill, radius, PanelDrop, 1);

        private static Image Raise(Transform parent, string name, Rect at, Color fill, float radius, float drop, float strength)
        {
            Shadow(parent, "DecorShadow" + name, at, radius, drop, strength);
            var image = Ui.Image(parent, name, fill, UiSprites.Solid(radius));
            image.type = Image.Type.Sliced;
            image.rectTransform.At(at.x, at.y, at.width, at.height);
            Rim(image.rectTransform, radius);
            return image;
        }

        // The soft shadow of a surface at `at` (top-left, in the parent's units): the sprite's rect is the surface grown by the blur and moved down by `drop`.
        public static Image Shadow(Transform parent, string name, Rect at, float radius, float drop, float strength = 1)
        {
            float blur = UiSprites.ShadowBlur;
            var shadow = Ui.Image(parent, name, Ui.WithAlpha(Ui.Theme.shadow, Mathf.Clamp01(Ui.Theme.shadow.a * strength)), UiSprites.Shadow(radius));
            shadow.type = Image.Type.Sliced; shadow.raycastTarget = false;
            shadow.rectTransform.At(at.x - blur, at.y - blur + drop, at.width + 2 * blur, at.height + 2 * blur);
            return shadow;
        }

        // The ornaments of a panel made by Ui.Box / Ui.Card: `fill` is the Image inside its 1 px edge ring. The shadow is a hollow one that is the fill's own child
        // (nothing under the panel, so it covers neither the ring nor a see-through fill) and reaches ShadowBlur + 1 units past the fill; lift 1 = e1, 1.35 = e2,
        // 0 = none (a button). Both children come after the fill's own graphic and add no sibling of the panel, so no existing sibling index moves.
        public static void Decorate(Image fill, float radius, float lift = 1)
        {
            if (lift > 0) Lift(fill, radius, lift);
            Rim(fill.rectTransform, radius);
        }

        // Only the soft shadow of Decorate (a button that floats, such as the close button of a window).
        public static void Lift(Image fill, float radius, float lift)
        {
            var shadow = Ui.Image(fill.transform, "DecorShadow", Ui.WithAlpha(Ui.Theme.shadow, Mathf.Clamp01(Ui.Theme.shadow.a * lift)), UiSprites.Shadow(radius, hollow: true));
            shadow.type = Image.Type.Sliced; shadow.raycastTarget = false;
            shadow.rectTransform.Fill(-(UiSprites.ShadowBlur + 1));
        }

        // The 1 px light line along the inside of a surface's top edge, kept off the rounded corners.
        public static Image Rim(RectTransform surface, float radius)
        {
            var rim = Ui.Image(surface, "DecorRim", Ui.Theme.rim);
            rim.raycastTarget = false;
            var rt = rim.rectTransform;
            rt.anchorMin = new Vector2(0, 1); rt.anchorMax = Vector2.one; rt.pivot = new Vector2(0.5f, 1);
            rt.offsetMin = new Vector2(radius * 0.6f, -1); rt.offsetMax = new Vector2(-radius * 0.6f, 0);
            return rim;
        }
    }
}

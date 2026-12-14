using System;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace DuelChaos.View
{
    // Flat: a menu row, no outline; Neutral: a quiet raised button with a rim, no orange (menus, lists, drop-downs); Ghost: no box until the pointer is over it or it is
    // pressed (icon and label buttons of a bar); GhostOff: a Ghost that cannot be used now; Danger is a ghost in the danger colour.
    // ChipOn: a filter chip that is switched on: your colour at 18 % with your edge and label.
    public enum ButtonStyle { Primary, Secondary, Danger, Disabled, Flat, Neutral, Ghost, GhostOff, ChipOn }

    // The three panels of the interface: Glass = a see-through panel with a thin you-colour edge; Solid = an opaque panel with a
    // line for an edge; Chip = a small rounded label.
    public enum PanelKind { Glass, Solid, Chip }

    // Small helpers to build uGUI objects from code, so the board layout lives in readable C#
    // instead of hundreds of hand-placed objects in the scene.
    public static class Ui
    {
        public static Camera PointerCamera;   // the camera that renders the canvas (null for an overlay canvas); RectTransformUtility needs it once the board is tilted

        public static UiTheme Theme;   // set once by DuelController

        public const float MinTap = 48;   // the least a tap target is high (CLAUDE.md)

        public static Color WithAlpha(Color colour, float alpha) => new Color(colour.r, colour.g, colour.b, alpha);

        // The event system's own arrow-key and Tab navigation is off: the screen handles its keys, and nothing (a greyed-out button) can be reached otherwise.
        public static void DisableNavigation(Transform parent)
        {
            foreach (var selectable in parent.GetComponentsInChildren<Selectable>(true))
                selectable.navigation = new Navigation { mode = Navigation.Mode.None };
        }

        public static RectTransform Rect(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        // Position by top-left corner, in pixels of the parent.
        public static RectTransform At(this RectTransform rt, float x, float y, float w, float h)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0, 1);
            rt.pivot = new Vector2(0, 1);
            rt.anchoredPosition = new Vector2(x, -y);
            rt.sizeDelta = new Vector2(w, h);
            return rt;
        }

        // Stretch over the whole parent, with an optional inset.
        public static RectTransform Fill(this RectTransform rt, float inset = 0)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(inset, inset);
            rt.offsetMax = new Vector2(-inset, -inset);
            return rt;
        }

        public static Image Image(Transform parent, string name, Color colour, Sprite sprite = null)
        {
            var image = Rect(parent, name).gameObject.AddComponent<Image>();
            image.color = colour;
            image.sprite = sprite;
            return image;
        }

        // A full-screen cover for a menu: the Screen root is only as wide as the safe area, but a phone is wider (20:9) and the duel board
        // behind the menu would show at the sides. This makes the menu's own background so big that it covers any window shape, and it takes the clicks.
        public static void Backdrop(RectTransform parent, Color colour)
        {
            var image = Image(parent, "Backdrop", colour);
            var rect = image.rectTransform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = new Vector2(8000, 4000);
            rect.SetAsFirstSibling();
        }

        // A panel: a ring of one pixel in the border colour and, inside it, a fill (9-sliced sprites from UiSprites, so the corners keep their shape at any size).
        // The fill may be see-through: the ring is hollow, so no edge colour shows under it. A glass or solid panel and every button is chamfered (the top-left and
        // the bottom-right corner cut at 45 degrees); a chip is a small rounded label. cut: 0 = the default of the kind.
        public static Image Box(Transform parent, string name, Color fill, Color border, PanelKind kind = PanelKind.Glass, float radius = 0, float lift = 1, bool chamfer = false)
        {
            bool chip = kind == PanelKind.Chip;
            if (radius <= 0) radius = chip ? UiTheme.RadiusChip : UiTheme.RadiusPanel;
            float cut = UiTheme.ChamferPanel;   // (a banner keeps the cut corners: the one place besides the logo)
            var outer = Image(parent, name, border, chamfer ? UiSprites.Chamfer(cut, true) : UiSprites.Ring(radius));
            outer.type = UnityEngine.UI.Image.Type.Sliced;
            var inner = Image(outer.transform, "Fill", fill, chamfer ? UiSprites.Chamfer(cut - 1, false) : UiSprites.Solid(radius - 1));
            inner.type = UnityEngine.UI.Image.Type.Sliced;
            inner.rectTransform.Fill(1);
            inner.raycastTarget = false;
            if (!chip && lift >= 0) Elevation.Decorate(inner, radius, chamfer ? 0 : lift);   // (a chip is flat: a pill needs no shadow; lift -1 = a well, no rim either)
            return outer;
        }

        // Makes a Box (a button or a chip) a full pill as high as its rect, which must be placed already: round ends, a rim that stops before the curves.
        public static void AsPill(Image outer)
        {
            float height = outer.rectTransform.rect.height;
            if (height <= 2) return;
            outer.sprite = UiSprites.PillRing(height);
            outer.transform.Find("Fill").GetComponent<Image>().sprite = UiSprites.Pill(height - 2);
            var rim = outer.transform.Find("Fill/DecorRim");
            if (rim != null) { var rt = (RectTransform)rim; rt.offsetMin = new Vector2(height * 0.5f, rt.offsetMin.y); rt.offsetMax = new Vector2(-height * 0.5f, rt.offsetMax.y); }
        }

        // The parts of a card, so a view can recolour it (a selected row) without searching.
        public sealed class CardParts
        {
            public RectTransform Root;
            public Image Face, Fill;   // Face = the edge ring (the click target), Fill = the surface inside it
        }

        // A card: a rounded panel with its depth drawn once (a solid lower plate a few units below it), a soft shadow and a light rim along the inside of its top
        // edge. Static pictures only: no animation. The caller places Root; the depth plate hangs `depth` units below it. `radius` was a chamfer cut (main menu
        // entries pass StartScreenLayout.Cut): a corner can be at most 14 units round.
        public static CardParts Card(Transform parent, string name, string faceName = "Face", float radius = UiTheme.RadiusPanel, float depth = 4)
        {
            radius = Mathf.Clamp(radius, 4, 14);
            var root = Rect(parent, name);
            var plate = Image(root, "Depth", Theme.edge, UiSprites.Solid(radius));
            plate.type = UnityEngine.UI.Image.Type.Sliced;
            plate.raycastTarget = false;
            plate.rectTransform.Fill();
            plate.rectTransform.offsetMin = new Vector2(0, -depth);
            plate.rectTransform.offsetMax = new Vector2(0, -depth);
            var face = Image(root, faceName, Theme.line, UiSprites.Ring(radius));
            face.type = UnityEngine.UI.Image.Type.Sliced;
            face.rectTransform.Fill();
            var fill = Image(face.transform, "Fill", Theme.panel, UiSprites.Solid(radius - 1));
            fill.type = UnityEngine.UI.Image.Type.Sliced;
            fill.raycastTarget = false;
            fill.rectTransform.Fill(1);
            Elevation.Decorate(fill, radius);
            return new CardParts { Root = root, Face = face, Fill = fill };
        }

        // A panel in the colours of its kind: glass (a little see-through, lighter on a phone) with a thin you-colour edge, a solid raised panel, or a chip.
        // lift: 1 = a panel (e1), 1.35 = a popover (e2, a deeper shadow), 0 = flat.
        public static Image Panel(Transform parent, string name, PanelKind kind, float lift = 1)
        {
            switch (kind)
            {
                case PanelKind.Glass: return Box(parent, name, Theme.GlassFill(HudView.Compact), new Color(Theme.focus.r, Theme.focus.g, Theme.focus.b, 0.55f), kind, 0, lift);
                default: return Box(parent, name, Theme.raised, Theme.line, kind, 0, lift);
            }
        }

        // A label that shrinks to fit its box: both ends of its range are sizes of the type scale (and never under the minimum).
        public static void AutoSize(TextMeshProUGUI text, float min, float max)
        {
            text.enableAutoSizing = true;
            text.fontSizeMin = UiTheme.Snap(min);
            text.fontSizeMax = Mathf.Max(text.fontSizeMin, UiTheme.Snap(max));
        }

        public static TextMeshProUGUI Text(Transform parent, string name, string text, float size, Color colour,
                                           TMP_FontAsset font = null, TextAlignmentOptions align = TextAlignmentOptions.Left)
        {
            var tmp = Rect(parent, name).gameObject.AddComponent<TextMeshProUGUI>();
            tmp.font = font ? font : Theme.labelFont;
            tmp.text = text;
            tmp.fontSize = parent.GetComponentInParent<CardView>(true) != null ? size : UiTheme.Snap(size);   // the text of a card is part of its picture
            if (Theme.IsBigShoulders(tmp.font) && tmp.fontSize < UiTheme.MinBigShouldersSize) tmp.font = Theme.bodyBold;   // condensed strokes close up when small
            tmp.color = colour;
            tmp.alignment = align;
            tmp.raycastTarget = false;
            tmp.textWrappingMode = TextWrappingModes.Normal;
            tmp.overflowMode = TextOverflowModes.Overflow;   // Ellipsis hides the whole line when the box is a bit too short
            return tmp;
        }

        public static Button Button(Transform parent, string name, string label, ButtonStyle style, UnityAction onClick,
                                    float fontSize = 22)
        {
            var box = Box(parent, name, Theme.panel, Theme.focus, PanelKind.Glass, UiTheme.RadiusButton, 0);   // (a button has its rim from ButtonFx, no shadow)
            var button = box.gameObject.AddComponent<Button>();
            button.transition = Selectable.Transition.None;   // the look is set by ButtonFx (hover, press, disabled), not by uGUI tints
            // Menu sound: a click plays the confirm sound (or the button's own ClickSound). Hovering is always silent.
            // Only for items that can be clicked: a greyed-out button stays silent.
            var info = box.gameObject.AddComponent<ButtonInfo>();
            var sounds = box.gameObject.AddComponent<Clickable>();
            sounds.Clicked = () => { if (info.Clickable && info.ClickSound != null) AudioLibrary.Play(info.ClickSound); };
            var text = Text(box.transform, "Label", label, fontSize, Theme.focus, Theme.headingFont, TextAlignmentOptions.Center);
            text.rectTransform.Fill(4);
            box.gameObject.AddComponent<ButtonFx>().Init(box, box.transform.Find("Fill").GetComponent<Image>(), text, style);
            if (onClick != null) button.onClick.AddListener(onClick);
            Restyle(button, style);
            return button;
        }

        // The look of a style (ButtonSkin): Primary = a you-colour block, Secondary = a you-colour outline, Danger = a foe-colour outline, Flat = a menu row,
        // Disabled = raised + dim text. A "disabled" button still clicks, so it can show why-not.
        // Removes a screen's object: Destroy in a running game, DestroyImmediate where Destroy is refused (an EditMode test).
        public static void Discard(GameObject go)
        {
            if (Application.isPlaying) UnityEngine.Object.Destroy(go);
            else UnityEngine.Object.DestroyImmediate(go);
        }

        public static void Restyle(Button button, ButtonStyle style)
        {
            if (button.TryGetComponent<ButtonInfo>(out var info)) info.Style = style;
            button.GetComponent<ButtonFx>().SetStyle(style);
        }

        // A volume slider drawn from plain images: a dark track, a coloured fill and a round handle. 0..1, calls onChange while dragged.
        public static Slider VolumeSlider(Transform parent, string name, float x, float y, float w, float h, float value, UnityAction<float> onChange)
        {
            var root = Rect(parent, name).At(x, y, w, h);
            // The whole box takes a touch or a drag, not only the thin track, and it is at least 48 units high (the thumb is 28 to look at, 48 to hit).
            var hit = Image(root, "Hit", Color.clear);
            hit.rectTransform.Fill();
            float grow = Mathf.Max(0, (MinTap - h) / 2);
            hit.rectTransform.offsetMin = new Vector2(0, -grow); hit.rectTransform.offsetMax = new Vector2(0, grow);
            const float track = 6, thumb = 28;
            var back = Image(root, "Track", Theme.raised, UiSprites.Pill(track));
            back.type = UnityEngine.UI.Image.Type.Sliced;
            back.raycastTarget = false;
            back.rectTransform.anchorMin = new Vector2(0, 0.5f);
            back.rectTransform.anchorMax = new Vector2(1, 0.5f);
            back.rectTransform.sizeDelta = new Vector2(0, track);
            var fillArea = Rect(root, "FillArea");
            fillArea.anchorMin = new Vector2(0, 0.5f);
            fillArea.anchorMax = new Vector2(1, 0.5f);
            fillArea.sizeDelta = new Vector2(-thumb, track);
            var fill = Image(fillArea, "Fill", Theme.focus, UiSprites.Pill(track));
            fill.type = UnityEngine.UI.Image.Type.Sliced;
            fill.rectTransform.anchorMin = Vector2.zero;   // the slider changes the width of the fill; the height fills the track
            fill.rectTransform.anchorMax = Vector2.one;
            fill.rectTransform.offsetMin = fill.rectTransform.offsetMax = Vector2.zero;
            var handleArea = Rect(root, "HandleArea").Fill();
            float inset = Mathf.Max(0, (h - thumb) / 2);   // the slider stretches its handle to the area's height: keep it as high as the thumb in a taller box
            handleArea.offsetMin = new Vector2(thumb / 2, inset);
            handleArea.offsetMax = new Vector2(-thumb / 2, -inset);
            var handle = Image(handleArea, "Handle", Theme.text, UiSprites.Pill(thumb));
            handle.type = UnityEngine.UI.Image.Type.Sliced;
            handle.rectTransform.anchorMin = new Vector2(0, 0.5f);   // the slider moves it along x
            handle.rectTransform.anchorMax = new Vector2(0, 0.5f);
            handle.rectTransform.sizeDelta = new Vector2(thumb, thumb);
            var slider = root.gameObject.AddComponent<ScrollableSlider>();   // scrolls a scroll view above it with a vertical drag
            slider.fillRect = fill.rectTransform;
            slider.handleRect = handle.rectTransform;
            slider.targetGraphic = handle;
            slider.direction = Slider.Direction.LeftToRight;
            slider.minValue = 0;
            slider.maxValue = 1;
            slider.SetValueWithoutNotify(value);
            slider.onValueChanged.AddListener(onChange);
            return slider;
        }

        // A dashed rectangle outline (w x h, 2 px thick) made of small Images, for "not allowed" buttons.
        // corner: how far from each corner the dashes stay (the round end of a pill has none on its curve).
        public static RectTransform DashedBorder(Transform parent, float w, float h, Color colour, float corner = 6)
        {
            var holder = Rect(parent, "Dashes").Fill();
            const float dash = 7, gap = 5, thick = 2;
            for (float x = corner; x + dash <= w - corner; x += dash + gap)
            {
                Image(holder, "Dash", colour).rectTransform.At(x, 0, dash, thick).GetComponent<Image>().raycastTarget = false;
                Image(holder, "Dash", colour).rectTransform.At(x, h - thick, dash, thick).GetComponent<Image>().raycastTarget = false;
            }
            for (float y = corner; y + dash <= h - corner; y += dash + gap)
            {
                Image(holder, "Dash", colour).rectTransform.At(0, y, thick, dash).GetComponent<Image>().raycastTarget = false;
                Image(holder, "Dash", colour).rectTransform.At(w - thick, y, thick, dash).GetComponent<Image>().raycastTarget = false;
            }
            return holder;
        }

        // A one-line text field (the Card Lab search, the name search of a name declaration, the lobby). Place or size it like any other box. It reads as an input: a dark
        // well with a 1 px line edge and a placeholder; while it has the focus (a tap, a click) the edge is the focus colour.
        public static TMP_InputField Input(Transform parent, string name, string placeholderText, float fontSize = 17)
        {
            var box = Box(parent, name, Theme.well, Theme.line, PanelKind.Solid, UiTheme.RadiusButton, -1);   // e0: a well, sunk in; the focus ring is the edge in your colour
            var field = box.gameObject.AddComponent<TMP_InputField>();
            // A field that has the focus must say so at once (Jad, 2026-11-25): the edge turns the focus colour, a soft halo of the same colour grows 3 units around it
            // (behind the field: it lights the edge, never the text), and the caret is as wide as a stroke and in the focus colour. Nothing animates: the caret blink is
            // TMP's own and runs only while the field has the focus.
            var halo = Image(box.transform, "DecorFocusHalo", new Color(Theme.focus.r, Theme.focus.g, Theme.focus.b, 0.4f), UiSprites.Solid(UiTheme.RadiusButton + 3));
            halo.type = UnityEngine.UI.Image.Type.Sliced;
            halo.raycastTarget = false;
            halo.rectTransform.Fill(-3);
            halo.transform.SetAsFirstSibling();
            halo.enabled = false;
            field.onSelect.AddListener(_ => { box.color = Theme.focus; halo.enabled = true; });
            field.onDeselect.AddListener(_ => { box.color = Theme.line; halo.enabled = false; });
            field.customCaretColor = true;
            field.caretColor = Theme.focus;
            field.caretWidth = 3;
            field.selectionColor = new Color(Theme.focus.r, Theme.focus.g, Theme.focus.b, 0.4f);
            var viewport = Rect(box.transform, "Viewport").Fill(12);
            viewport.gameObject.AddComponent<RectMask2D>();
            var text = Text(viewport, "Text", "", fontSize, Theme.text, Theme.bodyFont, TextAlignmentOptions.Left);
            text.rectTransform.Fill();
            text.textWrappingMode = TextWrappingModes.NoWrap;
            var placeholder = Text(viewport, "Placeholder", placeholderText, fontSize, Theme.muted, Theme.bodyFont, TextAlignmentOptions.Left);
            placeholder.rectTransform.Fill();
            placeholder.textWrappingMode = TextWrappingModes.NoWrap;
            field.textViewport = viewport;
            field.textComponent = text;
            field.placeholder = placeholder;
            field.lineType = TMP_InputField.LineType.SingleLine;
            if (Application.isMobilePlatform)   // the keyboard must never cover what is typed: KeyboardEcho shows it above the keyboard
            {
                field.shouldHideMobileInput = true;
                field.onSelect.AddListener(_ => KeyboardEcho.Show(field));
                field.onDeselect.AddListener(_ => KeyboardEcho.Hide(field));
                field.onEndEdit.AddListener(_ => KeyboardEcho.Hide(field));
            }
            return field;
        }

        public static void SetLabel(Button button, string label) =>
            button.GetComponentInChildren<TextMeshProUGUI>().text = label;

        // A button whose face is a picture (close, minus): the label is hidden and the white sprite lies in the middle, in the button's text colour, over
        // 70 % of its smaller side (the sprites carry their own margin). One look for every such button, whatever its size.
        public static Image SetIcon(Button button, Sprite sprite)
        {
            var label = button.GetComponentInChildren<TextMeshProUGUI>();
            label.gameObject.SetActive(false);
            var icon = Image(button.transform, "Icon", label.color, sprite);
            icon.raycastTarget = false;
            icon.preserveAspect = true;
            var rect = icon.rectTransform;
            rect.anchorMin = new Vector2(0.15f, 0.15f);
            rect.anchorMax = new Vector2(0.85f, 0.85f);
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            return icon;
        }

        // The one close button of every window and notice: a raised button with the X sprite and a popover's (e2) deep shadow. The caller places it.
        public static Button CloseButton(Transform parent, string name, UnityAction onClick)
        {
            var button = Button(parent, name, "", ButtonStyle.Neutral, onClick);
            Elevation.Lift(button.transform.Find("Fill").GetComponent<Image>(), UiTheme.RadiusButton, 1.35f);
            SetIcon(button, Theme.iconClose);
            return button.AsCancel();
        }

        public static void Clear(Transform parent)
        {
            // Destroy happens at the end of the frame, so detach first: layouts and Find() stop seeing the old children now.
            for (int i = parent.childCount - 1; i >= 0; i--)
            {
                var child = parent.GetChild(i);
                child.SetParent(null, false);
                Discard(child.gameObject);
            }
        }

        // Stack children top to bottom.
        public static VerticalLayoutGroup Column(RectTransform rt, float spacing)
        {
            var layout = rt.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.spacing = spacing;
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            return layout;
        }

        // Give a child of a layout group a fixed height.
        public static T Height<T>(this T component, float height) where T : Component
        {
            // TryGetComponent, not "??": Unity's fake-null objects break the ?? operator.
            if (!component.TryGetComponent<LayoutElement>(out var element))
                element = component.gameObject.AddComponent<LayoutElement>();
            element.preferredHeight = element.minHeight = height;
            return component;
        }

        // A button that backs out of something (Cancel, No, Pass, Close): it plays the cancel sound instead of the confirm sound.
        // ATK / DEF colour: blue above the card's printed number, red below it, the normal text colour when equal.
        public static Color StatColour(int now, int printed) => now > printed ? Theme.statUp : now < printed ? Theme.statDown : Theme.text;

        // The same as rich text, for one number inside a longer text ("1500 / 1200": ATK and DEF are coloured separately).
        public static string StatRich(int now, int printed) => $"<color=#{ColorUtility.ToHtmlStringRGB(StatColour(now, printed))}>{now}</color>";

        public static Button AsCancel(this Button button, string sound = AudioEvents.Cancel)
        {
            button.GetComponent<ButtonInfo>().ClickSound = sound;
            return button;
        }

        public static string Format(int number) => number.ToString("N0", System.Globalization.CultureInfo.InvariantCulture);

        public static void OnClick(GameObject go, Action action)
        {
            if (!go.TryGetComponent<Clickable>(out var clicker))
                clicker = go.AddComponent<Clickable>();
            clicker.Clicked = action;
        }
    }
}

using DuelChaos.Engine;
using PrimeTween;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DuelChaos.View
{
    // How a card is highlighted on the board (Docs/mockups/card-states.png).
    // Attack/defense/face-down are not states here: face-down is Show(..., faceUp: false)
    // and defense is a 90 degree rotation done by the slot that holds the card.
    public enum CardState
    {
        Normal, Selectable, Targeted, Dimmed, Selected,
        SelectableYou, SelectableFoe,   // a card you can pick, in the colour of its side
        DimmedSoft,
        Attacker,                       // your monster that is choosing what to attack (violet halo, lifted)
        AttackWin, AttackDraw, AttackLose, AttackUnknown,  // a monster it can attack, coloured by what the battle would do (BattleForecast)
        EquipLinked                     // the partner of the hovered card: its Equip Card, or the monster it is equipped to
    }

    // How a highlight looks: a colour, a shape (FxSprites.HighlightSprite) and a motion, so the states are told
    // apart without colour; Lift raises the card (canvas pixels).
    public enum HighlightShape { Glow, Line, Reticle, Halo }
    public enum HighlightMotion { Breathe, Steady, PulseIn, Charge }
    public struct HighlightLook { public Color Colour; public HighlightShape Shape; public HighlightMotion Motion; public float Lift; }

    // The one card prefab. Its parts are placed from ui-layout.json every time a card is shown,
    // so a monster and a spell use the same prefab with a different frame, palette and rects.
    // Layer order (bottom to top): Glow, Art, Frame (style E + J: see-through top bar, bottom bar), texts and icons, Picture (old scan), Back.
    public class CardView : MonoBehaviour
    {
        [SerializeField] private RectTransform content;
        [SerializeField] private Image glow, frame, art, brackets, gemIcon, statIcon, back, core, effectBar, effectRing, picture;
        [SerializeField] private RectTransform levelRow;
        [SerializeField] private TextMeshProUGUI nameText, typeLine, body, serial, statText;
        [SerializeField] private CanvasGroup group;

        // Idle effects on card backs (core pulse, sweep, ripple...). Off for the "Instant" animation speed (reduced motion).
        public static bool IdleMotion = true;

        private CardBackDefinition backDefinition;

        private CardFeel feel;
        public CardFeel Feel => feel != null ? feel : feel = gameObject.AddComponent<CardFeel>().Init((RectTransform)transform, content, this);   // made on the first hover
        public float StateLift { get; private set; }   // how far the highlight state raises the content (a selected hand card, your attacker)

        public Card Card { get; private set; }
        public bool HideSubtypeIcon;   // a phone's hand card: the spell / trap icon is too small to read there, the type line names it
        public bool FaceUp { get; private set; }   // showing the face (false = the back)

        private UiTheme Theme => Ui.Theme;

        // Creates the child objects. Called once by the editor builder to make the prefab.
        public void Build()
        {
            var root = (RectTransform)transform;
            root.sizeDelta = new Vector2(CardLayout.CardWidth, CardLayout.CardHeight);
            group = gameObject.AddComponent<CanvasGroup>();

            glow = Ui.Image(root, "Glow", Color.clear);
            glow.rectTransform.Fill(-12);
            glow.raycastTarget = false;

            content = Ui.Rect(root, "Content").Fill();
            frame = Ui.Image(content, "Frame", Color.white);
            frame.rectTransform.Fill();
            art = Ui.Image(content, "Art", Color.white);
            art.raycastTarget = false;
            brackets = Ui.Image(content, "Brackets", Color.white);
            brackets.raycastTarget = false;

            levelRow = Ui.Rect(content, "Level");
            var row = levelRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            row.childAlignment = TextAnchor.MiddleCenter;
            row.spacing = 4;
            row.childControlWidth = row.childControlHeight = false;
            row.childForceExpandWidth = row.childForceExpandHeight = false;

            nameText = Ui.Text(content, "Name", "", 20, Theme.text, Theme.bodyBold, TextAlignmentOptions.Left);
            nameText.textWrappingMode = TextWrappingModes.NoWrap;
            gemIcon = Ui.Image(content, "GemIcon", Color.white);
            gemIcon.raycastTarget = false;
            typeLine = Ui.Text(content, "TypeLine", "", 14, Color.white, Theme.bodyBold);
            body = Ui.Text(content, "Body", "", 16, Theme.muted, Theme.bodyFont, TextAlignmentOptions.TopLeft);
            body.enableAutoSizing = true;
            body.fontSizeMin = 12;
            body.fontSizeMax = 16;
            serial = Ui.Text(content, "Serial", "", 12, Theme.muted, Theme.bodyFont);
            statIcon = Ui.Image(content, "StatIcon", Color.white);
            statIcon.raycastTarget = false;
            statText = Ui.Text(content, "Stat", "", 16, Theme.text, Theme.bodyBold, TextAlignmentOptions.Right);

            // The picture of a real card (200 x 290, frame and text included): covers the generated frame, under the back.
            picture = Ui.Image(content, "Picture", Color.white);
            picture.rectTransform.Fill();
            picture.raycastTarget = false;
            picture.gameObject.SetActive(false);

            back = Ui.Image(content, "Back", Color.white, Theme.defaultBack != null ? Theme.defaultBack.noCore : Theme.cardBack);
            back.rectTransform.Fill();
            // The gem on its own layer (it pulses), and a clipped area for the back's own effect (a band, a ring, a beam).
            core = Ui.Image(back.transform, "Core", Color.white, Theme.defaultBack != null ? Theme.defaultBack.core : null);
            core.raycastTarget = false;
            Centre(core.rectTransform, 96, 96);
            var clip = Ui.Rect(back.transform, "Effect").Fill();
            clip.gameObject.AddComponent<RectMask2D>();
            effectBar = Ui.Image(clip, "Bar", Color.clear, FxSprites.Glow);
            effectBar.raycastTarget = false;
            Centre(effectBar.rectTransform, 70, 560);
            effectRing = Ui.Image(clip, "Ring", Color.clear, FxSprites.Ring);
            effectRing.raycastTarget = false;
            Centre(effectRing.rectTransform, 300, 300);
        }

        private static void Centre(RectTransform rt, float width, float height)
        {
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = new Vector2(width, height);
        }

        // Which back this card shows (its deck's back).
        public void SetBack(CardBackDefinition definition)
        {
            backDefinition = definition;
            if (definition == null) return;
            back.sprite = definition.noCore;
            core.sprite = definition.core;
            effectBar.sprite = FxSprites.Glow;
        }

        // ---------------- Effect indicators ----------------
        // Made the first time they are needed, so the card prefab does not have to be rebuilt for them.

        private Image workingGlow;       // the soft pulse behind a Spell / Trap whose lasting effect is running
        private Image badgeDisc, badgeRing;
        private TextMeshProUGUI badgeText;
        private bool isWorking;

        // countdown: the number for the round badge (null = none). working: pulse.
        public void SetEffectBadges(string countdown, bool working)
        {
            bool show = FaceUp;   // a face-down card shows no effect
            isWorking = working && show;
            if (isWorking && workingGlow == null) MakeWorkingGlow();
            // A lasting effect that runs is a steady pale glow: nothing pulses while the card idles (Jad, 2026-11-22: no idle animation).
            if (workingGlow != null) workingGlow.color = isWorking ? Ui.WithAlpha(Theme.working, 0.45f) : Color.clear;

            bool hasBadge = show && countdown != null;
            if (hasBadge && badgeDisc == null) MakeBadge();
            if (badgeDisc != null)
            {
                badgeDisc.gameObject.SetActive(hasBadge);
                if (hasBadge) badgeText.text = countdown;
            }
        }

        // ---------------- A change of ATK / DEF (Jad, 2026-10-19) ----------------
        // The numbers of the bottom bar roll from the old value to the new one (blue above the printed number, red below it, as always) and the card
        // swells a little, so you see WHICH monster changed. Not played when the motion is off (the "Instant" speed, the tests).
        private string statBar = "|";
        private Tween statRoll;
        private Card rollCard;
        private int rollFromAttack, rollFromDefense, rollToAttack, rollToDefense;

        public bool StatRolling => statRoll.isAlive;
        public void CompleteStatRoll() { if (statRoll.isAlive) statRoll.Complete(); }

        public void PlayStatChange(Card card, int fromAttack, int fromDefense, int toAttack, int toDefense, float seconds = 0.6f)
        {
            if (card == null || card.Kind != CardKind.Monster || !FaceUp || !IdleMotion || CardFeel.MotionScale <= 0) return;
            if (statRoll.isAlive) statRoll.Stop();   // a newer change takes over from the numbers it was given
            rollCard = card;
            rollFromAttack = fromAttack; rollFromDefense = fromDefense; rollToAttack = toAttack; rollToDefense = toDefense;
            statRoll = Tween.Custom(this, 0f, 1f, seconds * CardFeel.MotionScale, static (view, t) => view.ApplyStatRoll(t), Ease.Linear, useUnscaledTime: true)
                            .OnComplete(this, static view => view.EndStatRoll());
        }

        private void ApplyStatRoll(float t)
        {
            float eased = FxMath.EaseOut(t);
            ShowStats(Mathf.RoundToInt(Mathf.Lerp(rollFromAttack, rollToAttack, eased)), Mathf.RoundToInt(Mathf.Lerp(rollFromDefense, rollToDefense, eased)));
            content.localScale = Vector3.one * (1 + 0.12f * Mathf.Sin(t * Mathf.PI));
        }

        private void EndStatRoll()
        {
            ShowStats(rollToAttack, rollToDefense);
            content.localScale = Vector3.one;
        }

        private void ShowStats(int attack, int defense) =>
            statText.text = $"{Ui.StatRich(attack, rollCard.PrintedAttack)}  {statBar}  {Ui.StatRich(defense, rollCard.PrintedDefense)}";

        // A tint over the whole card for a state that is not a highlight: grey = its effect is negated, red = destroyed and waiting to leave the field.
        // Color.clear = none. Made the first time it is needed.
        private Image statusTint;

        public void SetStatusTint(Color tint)
        {
            if (tint.a <= 0 && statusTint == null) return;
            if (statusTint == null)
            {
                statusTint = Ui.Image(content, "StatusTint", Color.clear);
                statusTint.rectTransform.Fill();
                statusTint.raycastTarget = false;
            }
            statusTint.transform.SetAsLastSibling();
            statusTint.color = tint;
        }

        private void MakeWorkingGlow()
        {
            workingGlow = Ui.Image(transform, "Working", Color.clear, FxSprites.Glow);
            workingGlow.rectTransform.Fill(-30);
            workingGlow.raycastTarget = false;
            workingGlow.transform.SetSiblingIndex(glow.transform.GetSiblingIndex() + 1);   // behind the card, above the selection glow
        }

        // A dark disc with an accent ring and a bold number, in the top-right corner (a card in a zone is shown at about half size,
        // so it is big on purpose).
        private void MakeBadge()
        {
            const float size = 104;
            badgeDisc = Ui.Image(content, "CountdownBadge", Theme.bg, FxSprites.Glow);
            badgeDisc.raycastTarget = false;
            var rt = badgeDisc.rectTransform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(1, 1);
            rt.anchoredPosition = new Vector2(10, 10);   // sticks out of the corner a little
            rt.sizeDelta = new Vector2(size, size);
            var solid = Ui.Image(badgeDisc.transform, "Solid", Theme.bg, FxSprites.Glow);   // a second layer: the soft sprite alone is too see-through
            solid.raycastTarget = false;
            solid.rectTransform.Fill();
            badgeRing = Ui.Image(badgeDisc.transform, "Ring", Theme.working, FxSprites.Ring);
            badgeRing.raycastTarget = false;
            badgeRing.rectTransform.Fill();
            badgeText = Ui.Text(badgeDisc.transform, "Number", "", 64, Theme.text, Theme.displayFont, TextAlignmentOptions.Center);
            badgeText.rectTransform.Fill();
            badgeText.textWrappingMode = TextWrappingModes.NoWrap;
        }

        // The highlight is a hollow frame around the card (border only: the art is never tinted), drawn 9-sliced.
        // The prefab was built with a plain rectangle, so the frame is put in place here, once per card view.
        private Color glowColour;
        private HighlightMotion glowMotion;
        private bool frameReady;

        private void UseFrameHighlight()
        {
            if (frameReady) return;
            frameReady = true;
            glow.type = Image.Type.Sliced;
            glow.fillCenter = true;
            glow.pixelsPerUnitMultiplier = 1f / FxSprites.FrameScale;
            glow.rectTransform.Fill(-FxSprites.FrameOutside);
        }

        // ---------------- Shadow and rim ----------------
        // Every card rests on a soft shadow and has a thin light along its edge. Made the first time the card is shown (the prefab stays as it is).
        private const float RestShadowAlpha = 0.45f, RestShadowGrow = 10f, RestShadowDrop = 8f, RimAlpha = 0.45f, RimRadius = 12f, RimWidth = 2f;
        private Image restShadow, rim;

        private void ShowDecor(bool faceUp)
        {
            if (restShadow == null)
            {
                restShadow = Ui.Image(transform, "RestShadow", Theme.Scrim(RestShadowAlpha), FxSprites.Shadow);
                restShadow.type = Image.Type.Sliced;
                restShadow.raycastTarget = false;
                restShadow.rectTransform.Fill(-RestShadowGrow);
                restShadow.rectTransform.anchoredPosition = Vector2.down * RestShadowDrop;
                restShadow.transform.SetAsFirstSibling();   // under the highlight and the card
                rim = Ui.Image(content, "Rim", Color.white, UiSprites.Ring(RimRadius));
                rim.type = Image.Type.Sliced;
                rim.pixelsPerUnitMultiplier = 1f / RimWidth;   // the ring is one texture pixel wide: drawn RimWidth units wide
                rim.raycastTarget = false;
                rim.rectTransform.Fill();
            }
            var edge = EdgeColour(Card, faceUp, Theme);
            rim.color = new Color(edge.r, edge.g, edge.b, RimAlpha);
            rim.transform.SetAsLastSibling();   // over the face and the back
        }

        // No Update: a card does nothing while it idles (Jad, 2026-11-22, decision 6). The back's gem pulse and light effects, the breathing highlight and the
        // pulse of a working effect are gone; the back shows its core at rest and a highlight is a steady glow. (HighlightBeat stays as a pure function of the clock.)

        // Show a card face-up, or its back. card may be null for a plain back (deck pile, opponent's hand: the caller sets the back).
        // A real card's back is always the back of the team that owns it (set cards, face-down monsters, a hidden hand).
        public void Show(Card card, bool faceUp)
        {
            if (card != null && card.Seat != null && Theme.cardBacks != null && Theme.cardBacks.Length > 0)
                SetBack(Theme.BackFor(card.Seat.Team.Index));
            else if (backDefinition == null && Theme.defaultBack != null)
                SetBack(Theme.defaultBack);
            Card = card;
            bool front = faceUp && card != null;
            FaceUp = front;
            back.gameObject.SetActive(!front);
            ShowDecor(front);
            var cardData = card == null || card.Code == null ? null : CardDatabase.Find(card.Code);
            // A card with sharp art is drawn in our own frame (below); the others still show their old scan over it.
            bool sharp = cardData != null && CardDatabase.GetSharpArt(cardData) != null;
            var sprite = front && cardData != null && !sharp ? CardDatabase.GetSprite(cardData) : null;
            picture.sprite = sprite;
            picture.gameObject.SetActive(sprite != null);
            if (!front) return;

            var type = CardLayout.FrameOf(card);
            var rects = Theme.Layout.Get(type);
            bool monster = card.Kind == CardKind.Monster;

            // Card style E + J: the art fills the card; a see-through top bar holds the level (number + orb),
            // the type (name + icon) and the attribute icon; a solid bottom bar holds ATK | DEF (or "NORMAL SPELL").
            // No name and no rules text on the card itself: the card viewer shows them.
            MakeFaceParts();
            frame.sprite = Theme.frames[(int)type];
            CardLayout.Place(art.rectTransform, rects.art);
            // The sharp art, cut to the shape of the art window; without it a faint tint of the palette (hidden under the scan anyway).
            var artSprite = sharp ? CardDatabase.GetSharpArt(cardData, rects.art.w / rects.art.h) : null;
            art.sprite = artSprite;
            art.color = artSprite != null ? Color.white : new Color(rects.C3.r, rects.C3.g, rects.C3.b, 0.2f);
            foreach (var unused in new Component[] { brackets, levelRow, nameText, gemIcon, statIcon, body, serial })
                unused.gameObject.SetActive(false);

            // Top bar, left: the level number and the orb (monsters).
            levelNumber.gameObject.SetActive(monster);
            levelOrb.gameObject.SetActive(monster);
            if (monster)
            {
                CardLayout.Place(levelNumber.rectTransform, rects.level);
                levelNumber.text = card.Level.ToString();
                CardLayout.Place(levelOrb.rectTransform, rects.levelOrb);
            }

            // Top bar, right: the attribute icon, and for a monster its type icon with the type name before it.
            // A spell / trap writes "SPELL" / "TRAP" on the left instead.
            // The icons are at least MinIconUnits on screen whatever size the face is drawn at (a small face on the board, a big one in a list), and never taller than
            // MaxIconCardUnits of the 300 x 436 card: they grow to the left, so they take room from the type name, which keeps what is left.
            float faceScale = Mathf.Max(0.05f, transform.localScale.x);
            float icon = Mathf.Clamp(MinIconUnits / faceScale, rects.gem.w, MaxIconCardUnits);
            var gem = new CardLayout.Px { x = rects.gem.x + rects.gem.w - icon, y = rects.gem.y + rects.gem.h / 2 - icon / 2, w = icon, h = icon };
            var typeBox = new CardLayout.Px { x = gem.x - 4 - icon, y = rects.typeIcon.y + rects.typeIcon.h / 2 - icon / 2, w = icon, h = icon };
            ShowIcon(attributeIcon, gem, monster ? CardText.AttributeIcon(card) : HideSubtypeIcon ? null : CardText.SubtypeIcon(card));
            ShowIcon(typeIcon, typeBox, monster ? CardText.TypeIcon(card) : null);
            var typeRect = rects.typeLine;
            float textRight = Mathf.Min(typeRect.x + typeRect.w, (monster ? typeBox.x : gem.x) - 4);
            typeRect = new CardLayout.Px { x = typeRect.x, y = typeRect.y, w = Mathf.Max(20, textRight - typeRect.x), h = typeRect.h };
            if (!monster) typeRect = new CardLayout.Px { x = rects.level.x + 4, y = typeRect.y, w = Mathf.Max(20, textRight - rects.level.x - 4), h = typeRect.h };
            CardLayout.Place(typeLine.rectTransform, typeRect);
            typeLine.gameObject.SetActive(true);
            typeLine.text = CardText.FaceType(card);
            typeLine.color = monster ? Theme.text : rects.C1;
            typeLine.alignment = monster ? TextAlignmentOptions.Right : TextAlignmentOptions.Left;
            typeLine.enableAutoSizing = true;
            typeLine.fontSizeMin = 11;
            typeLine.fontSizeMax = monster ? 19 : 22;

            // Bottom bar: "3000 | 2500" (blue / red when changed from the printed number), or "NORMAL SPELL".
            var plate = rects.statPlate;
            CardLayout.Place(statText.rectTransform, new CardLayout.Px { x = plate.x + 8, y = plate.y, w = plate.w - 16, h = plate.h });
            statText.alignment = TextAlignmentOptions.Center;
            statText.enableAutoSizing = true;
            statText.fontSizeMin = 14;
            statText.fontSizeMax = monster ? 42 : 32;
            statText.color = monster ? Theme.text : rects.C1;
            string bar = "<color=#" + ColorUtility.ToHtmlStringRGB(rects.C1) + ">|</color>";
            statBar = bar;
            statText.text = monster ? $"{Ui.StatRich(card.Attack, card.PrintedAttack)}  {bar}  {Ui.StatRich(card.Defense, card.PrintedDefense)}" : CardText.PlateText(card);
        }

        // ---------------- Card face parts of style E + J ----------------
        // Made the first time a face is shown (like the effect indicators), so the prefab does not have to be rebuilt for them.

        private TextMeshProUGUI levelNumber;
        private Image levelOrb, typeIcon, attributeIcon;
        public const float MinIconUnits = 18, MaxIconCardUnits = 64;   // the attribute and type icons: at least this big on screen, at most this big on the card
        public Image AttributeIconImage => attributeIcon;
        public Image TypeIconImage => typeIcon;

        private void MakeFaceParts()
        {
            if (levelNumber != null) return;
            // The art goes under the frame now: the frame's see-through top bar lies over it.
            art.transform.SetSiblingIndex(frame.transform.GetSiblingIndex());
            int below = picture.transform.GetSiblingIndex();   // the new parts go under the old scan and the back, which cover them
            levelNumber = Ui.Text(content, "LevelNumber", "", 30, Theme.text, Theme.bodyBold, TextAlignmentOptions.Right);
            levelNumber.textWrappingMode = TextWrappingModes.NoWrap;
            levelOrb = Ui.Image(content, "LevelOrb", Color.white, CardDatabase.GetIcon("LevelOrb"));
            typeIcon = Ui.Image(content, "TypeIcon", Color.white);
            attributeIcon = Ui.Image(content, "AttributeIcon", Color.white);
            foreach (var part in new Graphic[] { levelNumber, levelOrb, typeIcon, attributeIcon })
            {
                part.raycastTarget = false;
                part.transform.SetSiblingIndex(below++);
            }
        }

        // An icon from Assets/Cards/Icons, hidden when there is none.
        private static void ShowIcon(Image image, CardLayout.Px rect, string iconName)
        {
            var sprite = CardDatabase.GetIcon(iconName);
            image.gameObject.SetActive(sprite != null);
            if (sprite == null) return;
            image.sprite = sprite;
            image.preserveAspect = true;
            CardLayout.Place(image.rectTransform, rect);
        }

        // Fades the whole card (an effect hides the real card while its ghost moves).
        public void SetAlpha(float alpha) => group.alpha = alpha;

        // Every highlight. The four a player must tell apart differ in colour, shape AND motion:
        //   selectable = you-colour soft glow that breathes; selected = white crisp line, steady, lifted; targeted = foe-colour brackets that close in on the
        //   card; attacker = violet thick halo that flickers like a charge, lifted. Rift light is never a highlight: it is the critical moment.
        public static HighlightLook LookOf(CardState state, UiTheme theme)
        {
            HighlightLook Look(Color colour, float alpha, HighlightShape shape, HighlightMotion motion, float lift = 0) =>
                new HighlightLook { Colour = Ui.WithAlpha(colour, alpha), Shape = shape, Motion = motion, Lift = lift };
            switch (state)
            {
                case CardState.Selectable: return Look(theme.focus, 0.85f, HighlightShape.Glow, HighlightMotion.Breathe);
                case CardState.SelectableYou: return Look(theme.you, 0.9f, HighlightShape.Glow, HighlightMotion.Breathe);
                case CardState.SelectableFoe: return Look(theme.foe, 0.9f, HighlightShape.Glow, HighlightMotion.Breathe);
                case CardState.Selected: return Look(theme.text, 0.95f, HighlightShape.Line, HighlightMotion.Steady, 10);
                case CardState.Targeted: return Look(theme.foe, 0.95f, HighlightShape.Reticle, HighlightMotion.PulseIn);
                case CardState.Attacker: return Look(theme.attacker, 1f, HighlightShape.Halo, HighlightMotion.Charge, 10);
                // The monsters an attacker can hit: targets, coloured by what the battle would do (BattleForecast).
                case CardState.AttackWin: return Look(theme.battleWin, 1f, HighlightShape.Reticle, HighlightMotion.PulseIn);
                case CardState.AttackDraw: return Look(theme.battleDraw, 1f, HighlightShape.Reticle, HighlightMotion.PulseIn);
                case CardState.AttackLose: return Look(theme.battleLose, 1f, HighlightShape.Reticle, HighlightMotion.PulseIn);
                case CardState.AttackUnknown: return Look(theme.battleUnknown, 0.9f, HighlightShape.Reticle, HighlightMotion.PulseIn);
                case CardState.EquipLinked: return Look(theme.working, 0.9f, HighlightShape.Line, HighlightMotion.Steady);
                default: return Look(Color.clear, 0, HighlightShape.Glow, HighlightMotion.Steady);
            }
        }

        // The colour of a highlight; clear = none. Also used for the tags beside the card.
        public static Color HighlightColour(CardState state, UiTheme theme) => LookOf(state, theme).Colour;

        // How bright and how big a highlight is at a moment of the global clock (no allocations, nothing to restart). At the Instant speed every
        // highlight stands still.
        public static (float alpha, float scale) HighlightBeat(HighlightMotion motion, float time, bool idleMotion)
        {
            if (!idleMotion) return (1, 1);
            switch (motion)
            {
                case HighlightMotion.Breathe: return (0.7f + 0.3f * (0.5f + 0.5f * Mathf.Sin(time * 3.2f)), 1);
                case HighlightMotion.PulseIn:   // the brackets start a little wide and close in on the card, over and over
                    float close = Mathf.Repeat(time * 1.4f, 1f);
                    return (1, 1 + 0.06f * (1 - close * close));
                case HighlightMotion.Charge: return (0.6f + 0.4f * (0.5f + 0.5f * Mathf.Sin(time * 11f)), 1);
                default: return (1, 1);
            }
        }

        // The light on a card's edge: a face-up card's own frame colour (the cards bring their colours), a back the you-colour glass edge.
        public static Color EdgeColour(Card card, bool faceUp, UiTheme theme) =>
            faceUp && card != null ? theme.Layout.Get(CardLayout.FrameOf(card)).C1 : theme.focus;

        public void SetState(CardState state)
        {
            UseFrameHighlight();
            var look = LookOf(state, Theme);
            glowColour = look.Colour;
            glowMotion = look.Motion;
            glow.sprite = FxSprites.HighlightSprite(look.Shape);
            glow.color = glowColour;
            glow.rectTransform.localScale = Vector3.one;
            // Dimmed = greyed frame + faded, like the "can't use now" mockup.
            // DimmedSoft: the cards that can NOT be picked while the player chooses on the board (slightly dimmed).
            group.alpha = state == CardState.Dimmed ? 0.5f : state == CardState.DimmedSoft ? 0.72f : 1f;
            frame.color = state == CardState.Dimmed ? Color.Lerp(Color.white, Theme.bg, 0.65f) : state == CardState.DimmedSoft ? Color.Lerp(Color.white, Theme.bg, 0.38f) : Color.white;
            // A selected hand card (and your attacker) lifts ~10 screen pixels, whatever the card's scale.
            float lift = look.Lift / Mathf.Max(0.01f, transform.localScale.y);
            StateLift = lift;
            content.anchoredPosition = new Vector2(0, lift + (feel != null ? feel.RiseNow : 0));   // a redraw must not cancel the hover rise
            glow.rectTransform.anchoredPosition = new Vector2(0, lift);
        }
    }
}

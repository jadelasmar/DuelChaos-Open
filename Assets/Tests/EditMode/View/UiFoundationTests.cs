using System.IO;
using System.Linq;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DuelChaos.View.Tests
{
    // Phase 2a: the foundation of the Two Worlds interface: the colour tokens, one type scale, rounded 9-sliced panels, the states of a button, and no
    // colour of the interface outside UiTheme.
    public class UiFoundationTests
    {
        private UiTheme previousTheme;
        private bool previousCompact;
        private float previousMotion;
        private GameObject root;
        private UiTheme ownTheme;   // the defaults of the code: destroyed after each test (the asset is never destroyed)

        [SetUp]
        public void SetUp()
        {
            previousTheme = Ui.Theme;
            previousCompact = HudView.Compact;
            previousMotion = CardFeel.MotionScale;
            Ui.Theme = ownTheme = ScriptableObject.CreateInstance<UiTheme>();   // the defaults in code: what Build Duel UI writes into the asset
            var asset = AssetDatabase.LoadAssetAtPath<UiTheme>("Assets/Settings/UiTheme.asset");
            Assert.IsNotNull(asset, "Assets/Settings/UiTheme.asset (made by DuelChaos > Build Duel UI)");
            Ui.Theme.bodyFont = asset.bodyFont;
            Ui.Theme.labelFont = asset.labelFont;
            Ui.Theme.bodyBold = asset.bodyBold;
            Ui.Theme.displayFont = asset.displayFont;
            HudView.Compact = false;
            CardFeel.MotionScale = 0;   // a button changes state at once
            root = new GameObject("UiTestRoot", typeof(RectTransform));
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(ownTheme);
            Ui.Theme = previousTheme;
            HudView.Compact = previousCompact;
            CardFeel.MotionScale = previousMotion;
            Object.DestroyImmediate(root);
        }

        private static void AreColour(string hex, Color actual, string what) =>
            Assert.AreEqual(ColorUtility.ToHtmlStringRGB(UiTheme.Hex(hex)), ColorUtility.ToHtmlStringRGB(actual), what);

        // ---- colour tokens ----

        [Test]
        public void TheTokensAreTheTwoWorldsPalette()
        {
            var t = Ui.Theme;
            AreColour("#07080D", t.bg, "bg");
            AreColour("#0B0D14", t.well, "well");
            AreColour("#121520", t.panel, "panel");
            AreColour("#1A1E2B", t.raised, "raised");
            AreColour("#232838", t.hover, "hover");
            AreColour("#2A3042", t.line, "line");
            AreColour("#EFEAF5", t.text, "text");
            AreColour("#9A97B2", t.muted, "muted");
            AreColour("#FF7A2F", t.focus, "focus is your world");
            AreColour("#FF7A2F", t.you, "your world");
            AreColour("#2FD6C4", t.foe, "the foe's world");
            AreColour("#FF4D6A", t.danger, "danger is its own colour");
            Assert.AreNotEqual(ColorUtility.ToHtmlStringRGB(t.foe), ColorUtility.ToHtmlStringRGB(t.danger), "danger is not a team colour");
            Assert.AreNotEqual(ColorUtility.ToHtmlStringRGB(t.you), ColorUtility.ToHtmlStringRGB(t.danger));
            AreColour("#FFF0C4", t.critical, "critical is the rift light");
            AreColour("#FFF0C4", t.attacker, "the attacker halo is the rift light");
        }

        [Test]
        public void TheRiftLightIsOnlyTheCriticalColour()
        {
            var t = Ui.Theme;
            foreach (var colour in new[] { t.focus, t.you, t.foe, t.danger, t.attack, t.battleWin, t.battleLose, t.affectStop, t.affectUp, t.statUp, t.statDown })
                Assert.AreNotEqual(ColorUtility.ToHtmlStringRGB(t.critical), ColorUtility.ToHtmlStringRGB(colour));
        }

        // WCAG: text 4.5:1 on the two surfaces it sits on; the edges and accents a player must see 3:1 on the background.
        // `line` is left out on purpose: it is the hairline between things, not a boundary the player has to find.
        private static float Luminance(Color c)
        {
            float Lin(float v) => v <= 0.03928f ? v / 12.92f : Mathf.Pow((v + 0.055f) / 1.055f, 2.4f);
            return 0.2126f * Lin(c.r) + 0.7152f * Lin(c.g) + 0.0722f * Lin(c.b);
        }

        private static float Contrast(Color a, Color b)
        {
            float x = Luminance(a), y = Luminance(b);
            return (Mathf.Max(x, y) + 0.05f) / (Mathf.Min(x, y) + 0.05f);
        }

        [Test]
        public void EveryTextTokenHasAtLeast4Point5OnBgAndOnPanel()
        {
            var t = Ui.Theme;
            var fails = new System.Collections.Generic.List<string>();
            foreach (var (name, colour) in new[] { ("text", t.text), ("muted", t.muted), ("you", t.you), ("foe", t.foe), ("critical", t.critical), ("danger", t.danger) })
                foreach (var (surface, ground) in new[] { ("bg", t.bg), ("panel", t.panel) })
                    if (Contrast(colour, ground) < 4.5f) fails.Add($"{name} on {surface} {Contrast(colour, ground):0.00}");
            Assert.IsEmpty(fails, string.Join(", ", fails));
        }

        [Test]
        public void EveryEdgeAndAccentTokenHasAtLeast3OnBg()
        {
            var t = Ui.Theme;
            var fails = new System.Collections.Generic.List<string>();
            foreach (var (name, colour) in new[]
            {
                ("focus", t.focus), ("you", t.you), ("foe", t.foe), ("danger", t.danger), ("critical", t.critical), ("working", t.working), ("attack", t.attack),
                ("attacker", t.attacker), ("battleWin", t.battleWin), ("battleDraw", t.battleDraw), ("battleLose", t.battleLose), ("battleUnknown", t.battleUnknown),
                ("affectStop", t.affectStop), ("affectUp", t.affectUp), ("affectDown", t.affectDown), ("affectMove", t.affectMove), ("statUp", t.statUp),
                ("statDown", t.statDown), ("monsterColour", t.monsterColour), ("spellTrapColour", t.spellTrapColour), ("fieldColour", t.fieldColour), ("muted", t.muted),
            })
                if (Contrast(colour, t.bg) < 3f) fails.Add($"{name} {Contrast(colour, t.bg):0.00}");
            Assert.IsEmpty(fails, string.Join(", ", fails));
        }

        [Test]
        public void ARoundedTokenIsNotUsedForBothTheEdgeAndTheFillOfThePanel()
        {
            Assert.AreNotEqual(ColorUtility.ToHtmlStringRGB(Ui.Theme.panel), ColorUtility.ToHtmlStringRGB(Ui.Theme.line));
            Assert.Less(Ui.Theme.GlassFill(false).a, 1f, "glass is a little see-through on a desktop");
            Assert.Greater(Ui.Theme.GlassFill(true).a, Ui.Theme.GlassFill(false).a, "and lighter still (more solid) on a phone");
        }

        [Test]
        public void AChipIsRounderThanAPanel()
        {
            Assert.Greater(UiTheme.RadiusChip, UiTheme.RadiusPanel);
        }

        // ---- the type scale ----

        [TestCase(8f, false, 18f)]
        [TestCase(12f, false, 18f)]
        [TestCase(18f, false, 18f)]
        [TestCase(17f, false, 18f)]
        [TestCase(20f, false, 18f)]
        [TestCase(22f, false, 22f)]
        [TestCase(24f, false, 22f)]
        [TestCase(26f, false, 30f)]
        [TestCase(34f, false, 30f)]
        [TestCase(46f, false, 44f)]
        [TestCase(54f, false, 64f)]
        [TestCase(80f, false, 96f)]
        [TestCase(8f, true, 18f)]
        [TestCase(16f, true, 18f)]
        [TestCase(22f, true, 22f)]
        public void ASizeSnapsToTheScale(float size, bool compact, float expected) => Assert.AreEqual(expected, UiTheme.Snap(size));

        [Test]
        public void EverySnappedSizeIsOnTheScaleAndNeverUnderTheMinimum()
        {
            for (float size = 1; size <= 120; size += 0.5f)
                foreach (bool compact in new[] { false, true })
                {
                    float snapped = UiTheme.Snap(size);
                    Assert.Contains(snapped, UiTheme.TypeSteps, $"{size} -> {snapped}");
                    Assert.GreaterOrEqual(snapped, compact ? UiTheme.MinTextSize : UiTheme.MinTextSize);
                }
        }

        [Test]
        public void TheScaleIsSmall()
        {
            Assert.LessOrEqual(UiTheme.TypeSteps.Length, 7);
            Assert.AreEqual(UiTheme.TypeSteps.OrderBy(s => s).ToArray(), UiTheme.TypeSteps);
        }

        [Test]
        public void TextOfTheInterfaceSnapsButTextOnACardKeepsItsSize()
        {
            var label = Ui.Text(root.transform, "Label", "x", 13, Color.white);
            Assert.AreEqual(18f, label.fontSize, "a 13 px label is an 18 px label: 18 is the least");
            HudView.Compact = true;
            var compactLabel = Ui.Text(root.transform, "Label2", "x", 13, Color.white);
            Assert.AreEqual(18f, compactLabel.fontSize, "and 18 px on a phone");

            var prefab = AssetDatabase.LoadAssetAtPath<CardView>("Assets/Prefabs/Card.prefab");
            var card = Object.Instantiate(prefab, root.transform);
            var onCard = Ui.Text(card.transform, "OnCard", "x", 13, Color.white);
            Assert.AreEqual(13f, onCard.fontSize, "the printed text of a card is part of its picture and scales with the card");
        }

        [Test]
        public void AnAutoSizedLabelStaysInsideTheScaleToo()
        {
            var label = Ui.Text(root.transform, "Auto", "x", 22, Color.white);
            Ui.AutoSize(label, 11, 26);
            Assert.IsTrue(label.enableAutoSizing);
            Assert.AreEqual(18f, label.fontSizeMin);
            Assert.AreEqual(30f, label.fontSizeMax);
        }

        // ---- rounded panels ----

        private static Color32 Pixel(Sprite sprite, int x, int y) => sprite.texture.GetPixel(x, y);

        [Test]
        public void ASolidPanelSpriteIsRoundedAndSlicesAtItsCorners()
        {
            var sprite = UiSprites.Solid(6);
            Assert.AreEqual(new Vector4(7, 7, 7, 7), sprite.border);
            Assert.AreEqual(16, sprite.texture.width);
            Assert.Greater(Pixel(sprite, 8, 8).a, 250, "solid in the middle");
            Assert.Less(Pixel(sprite, 0, 0).a, 30, "the corner is cut away");
            Assert.Greater(Pixel(sprite, 8, 0).a, 250, "the middle of an edge is solid");
        }

        [Test]
        public void ARingSpriteIsAOnePixelEdgeWithAnEmptyMiddle()
        {
            var sprite = UiSprites.Ring(6);
            Assert.AreEqual(new Vector4(7, 7, 7, 7), sprite.border);
            Assert.Less(Pixel(sprite, 8, 8).a, 10, "empty in the middle");
            Assert.Greater(Pixel(sprite, 8, 0).a, 200, "the edge is drawn");
            Assert.Less(Pixel(sprite, 8, 1).a, 20, "and it is one pixel wide");
            Assert.Less(Pixel(sprite, 0, 0).a, 30, "the corner is cut away");
        }

        [Test]
        public void ASpriteIsMadeOnceForEachRadius()
        {
            Assert.AreSame(UiSprites.Solid(6), UiSprites.Solid(6));
            Assert.AreNotSame(UiSprites.Solid(6), UiSprites.Solid(12));
            Assert.AreNotSame(UiSprites.Solid(6), UiSprites.Ring(6));
        }

        [Test]
        public void ABoxIsARoundedRingWithARoundedFillInsideIt()
        {
            var box = Ui.Box(root.transform, "Box", new Color(0, 0, 0, 0.5f), Color.cyan);
            Assert.AreEqual(Image.Type.Sliced, box.type);
            Assert.IsNotNull(box.sprite, "the edge is a rounded ring");
            Assert.AreEqual(0, box.sprite.texture.GetPixel(box.sprite.texture.width / 2, box.sprite.texture.height / 2).a, 0.05f, "a ring, so a see-through fill shows no edge colour under it");
            var fill = box.transform.Find("Fill").GetComponent<Image>();
            Assert.AreEqual(Image.Type.Sliced, fill.type);
            Assert.IsNotNull(fill.sprite);
            Assert.AreEqual(new Vector2(1, 1), fill.rectTransform.offsetMin, "the edge is 1 px");
            Assert.AreEqual(new Vector2(-1, -1), fill.rectTransform.offsetMax);
            Assert.IsFalse(fill.raycastTarget);
        }

        [Test]
        public void AChipIsRoundedMoreThanAPanel()
        {
            var chip = Ui.Box(root.transform, "Chip", Color.black, Color.white, PanelKind.Chip);
            var panel = Ui.Box(root.transform, "Panel", Color.black, Color.white, PanelKind.Glass);
            Assert.Greater(chip.sprite.border.x, panel.sprite.border.x);
        }

        // ---- button states ----

        [Test]
        public void EveryStyleHasALookForEveryState()
        {
            foreach (ButtonStyle style in System.Enum.GetValues(typeof(ButtonStyle)))
                foreach (ButtonState state in System.Enum.GetValues(typeof(ButtonState)))
                {
                    var look = ButtonSkin.Resolve(style, state, Ui.Theme, false);
                    Assert.Greater(look.Label.a, 0, $"{style} {state} has a label colour");
                    Assert.Greater(look.Scale, 0, $"{style} {state} has a scale");
                }
        }

        [Test]
        public void AnOutlinedButtonFillsAndGlowsOnHoverAndSquashesWhenPressed()
        {
            var normal = ButtonSkin.Resolve(ButtonStyle.Secondary, ButtonState.Normal, Ui.Theme, false);
            var hover = ButtonSkin.Resolve(ButtonStyle.Secondary, ButtonState.Hover, Ui.Theme, false);
            var pressed = ButtonSkin.Resolve(ButtonStyle.Secondary, ButtonState.Pressed, Ui.Theme, false);
            Assert.Greater(hover.Fill.a, normal.Fill.a, "it fills on hover");
            Assert.Greater(hover.Glow, normal.Glow, "and glows");
            Assert.AreEqual(0f, normal.Glow);
            Assert.AreEqual(1f, normal.Scale);
            Assert.AreEqual(ButtonSkin.PressScale, pressed.Scale, "a small squash when pressed");
            Assert.Less(ButtonSkin.PressScale, 1f);
            Assert.Greater(ButtonSkin.PressScale, 0.9f);
            Assert.Greater(pressed.Fill.a, hover.Fill.a, "the fill is stronger still under the finger");
        }

        [Test]
        public void ADisabledButtonIsDimAndDoesNotGlow()
        {
            var disabled = ButtonSkin.Resolve(ButtonStyle.Primary, ButtonState.Disabled, Ui.Theme, false);
            Assert.AreEqual(ColorUtility.ToHtmlStringRGB(Ui.Theme.muted), ColorUtility.ToHtmlStringRGB(disabled.Label));
            Assert.AreEqual(0f, disabled.Glow);
            Assert.AreEqual(1f, disabled.Scale);
        }

        [Test]
        public void ThePrimaryButtonIsYourColourAndTheDangerButtonIsADangerGhost()
        {
            AreColour("#FF7A2F", ButtonSkin.Resolve(ButtonStyle.Primary, ButtonState.Normal, Ui.Theme, false).Fill, "primary fill");
            var rest = ButtonSkin.Resolve(ButtonStyle.Danger, ButtonState.Normal, Ui.Theme, false);
            AreColour("#FF4D6A", rest.Label, "danger label");
            Assert.AreEqual(0f, rest.Fill.a, "no box at rest");
            Assert.AreEqual(0f, rest.Edge.a, "no edge at rest");
            AreColour("#FF4D6A", ButtonSkin.Resolve(ButtonStyle.Danger, ButtonState.Hover, Ui.Theme, false).Edge, "danger edge under the pointer");
        }

        [Test]
        public void AGhostHasNoBoxUntilTheHoverAndGhostOffIsDim()
        {
            var rest = ButtonSkin.Resolve(ButtonStyle.Ghost, ButtonState.Normal, Ui.Theme, false);
            Assert.AreEqual(0f, rest.Fill.a);
            Assert.Greater(ButtonSkin.Resolve(ButtonStyle.Ghost, ButtonState.Hover, Ui.Theme, false).Fill.a, 0.5f);
            var off = ButtonSkin.Resolve(ButtonStyle.GhostOff, ButtonState.Normal, Ui.Theme, false);
            Assert.AreEqual(0f, off.Fill.a);
            AreColour("#9A97B2", off.Label, "dim label");
        }

        [Test]
        public void OnAPhoneThereIsNoHoverGlow()
        {
            Assert.AreEqual(0f, ButtonSkin.Resolve(ButtonStyle.Secondary, ButtonState.Hover, Ui.Theme, true).Glow, "a finger does not hover; no glow layer to pay for");
        }

        [Test]
        public void AButtonShowsTheLookOfItsState()
        {
            var button = Ui.Button(root.transform, "Button", "Go", ButtonStyle.Secondary, null);
            var fx = button.GetComponent<ButtonFx>();
            Assert.IsNotNull(fx, "a button wears ButtonFx");
            var fill = button.transform.Find("Fill").GetComponent<Image>();
            var normal = fill.color;
            ExecuteEvents.Execute(button.gameObject, new PointerEventData(EventSystem.current), ExecuteEvents.pointerEnterHandler);
            Assert.AreEqual(ButtonState.Hover, fx.State);
            var hover = ButtonSkin.Resolve(ButtonStyle.Secondary, ButtonState.Hover, Ui.Theme, false);
            Assert.AreEqual(ColorUtility.ToHtmlStringRGBA(hover.Fill), ColorUtility.ToHtmlStringRGBA(fill.color));
            Assert.AreNotEqual(ColorUtility.ToHtmlStringRGBA(normal), ColorUtility.ToHtmlStringRGBA(fill.color));
            fx.SetState(ButtonState.Pressed);
            Assert.AreEqual(ButtonSkin.PressScale, button.transform.localScale.x, 1e-4f);
            fx.SetState(ButtonState.Normal);
            Assert.AreEqual(1f, button.transform.localScale.x, 1e-4f);
        }

        [Test]
        public void RestylingToDisabledShowsTheDisabledLookAndStillClicks()
        {
            var clicked = 0;
            var button = Ui.Button(root.transform, "Button", "Go", ButtonStyle.Primary, () => clicked++);
            Ui.Restyle(button, ButtonStyle.Disabled);
            Assert.AreEqual(ButtonState.Disabled, button.GetComponent<ButtonFx>().State);
            button.onClick.Invoke();
            Assert.AreEqual(1, clicked, "a greyed-out button still clicks, so it can say why not");
        }

        // ---- no colour of the interface outside UiTheme ----

        // A hex string, a named colour other than white / black / clear, or a numeric Color / Color32 whose red, green and blue differ (a grey is a shade, not a hue).
        // Colours made from a token with another alpha (new Color(c.r, c.g, c.b, a)) are not literals and pass. The elemental tints of a Field Spell are the one exception.
        private static readonly System.Text.RegularExpressions.Regex HardCodedColour = new System.Text.RegularExpressions.Regex(
            @"Hex\(\s*""#|""#[0-9A-Fa-f]{6}|Color\.(red|green|blue|yellow|you-colour|foe-colour|gray|grey)|new Color(32)?\(\s*(?<r>[0-9.]+f?)\s*,\s*(?<g>[0-9.]+f?)\s*,\s*(?<b>[0-9.]+f?)\s*[,)]");

        internal static bool IsHardCoded(string line)
        {
            var m = HardCodedColour.Match(line);
            if (!m.Success) return false;
            if (line.Contains("// field:")) return false;
            return !m.Groups["r"].Success || m.Groups["r"].Value != m.Groups["g"].Value || m.Groups["g"].Value != m.Groups["b"].Value;
        }

        [Test]
        public void NoViewHardCodesAColourOfTheInterface()
        {
            string folder = Path.Combine(Application.dataPath, "Scripts/View");
            var offenders = new System.Collections.Generic.List<string>();
            foreach (var file in Directory.GetFiles(folder, "*.cs", SearchOption.AllDirectories))
            {
                string name = Path.GetFileName(file);
                if (file.Replace('\\', '/').Contains("/Editor/") || name == "UiTheme.cs" || name == "Palette.cs") continue;
                var lines = File.ReadAllLines(file);
                for (int i = 0; i < lines.Length; i++)
                {
                    string line = lines[i];
                    if (line.TrimStart().StartsWith("//")) continue;
                    if (IsHardCoded(line)) offenders.Add($"{name}:{i + 1}");
                }
            }
            Assert.IsEmpty(offenders, "colours that belong in UiTheme: " + string.Join(", ", offenders));
        }

        // Danger is for what went wrong or hurts: only these files may read it (errors, toast, surrender dialog and destructive buttons, LP-loss text, declared-name tag).
        [Test]
        public void OnlyTheDangerPlacesReadTheDangerToken()
        {
            var allowed = new System.Collections.Generic.HashSet<string>
            {
                "UiTheme.cs", "Palette.cs", "FxMath.cs", "HudView.cs", "DuelController.cs", "CardView.cs", "ModePicker.cs", "LanLobbyView.cs", "ButtonSkin.cs",
                "LanLobbyView.Online.cs", "LanLobbyView.Menu.cs", "OnlineEndScreen.cs",   // the online failure line, the lost-connection indicator, the "game ended" heading
                "DeckBuilderView.cs", "DeckBuilderView.Deck.cs", "DeckBuilderView.Details.cs", "DeckPickList.cs", "DuelController.Log.cs",   // (collection: the refusal line of the join panel, a deck with missing cards)
                  // the reason a card was refused, a deck that is not legal or could not be saved, the Delete button
                  // (2026-11-22: a trade that failed, an offer of unequal value, a download that failed)
                "ReplaysView.cs",   // (a replay that cannot be played and why; an update that failed)
            };
            var offenders = new System.Collections.Generic.List<string>();
            foreach (var file in Directory.GetFiles(Path.Combine(Application.dataPath, "Scripts/View"), "*.cs", SearchOption.AllDirectories))
            {
                string name = Path.GetFileName(file);
                if (allowed.Contains(name)) continue;
                var lines = File.ReadAllLines(file);
                for (int i = 0; i < lines.Length; i++)
                    if (!lines[i].TrimStart().StartsWith("//") && (lines[i].Contains(".danger") || lines[i].Contains("Palette.Danger"))) offenders.Add($"{name}:{i + 1}");
            }
            Assert.IsEmpty(offenders, "danger belongs to errors and LP loss only: " + string.Join(", ", offenders));
        }

        [Test]
        public void LpLossIsDangerExceptAHeavyLossWhichIsTheRiftLight()
        {
            Assert.AreEqual(Palette.Danger, FxMath.LifeColour(true, HitTier.Medium));
            Assert.AreEqual(Palette.Danger, FxMath.LifeColour(true, HitTier.Light));
            Assert.AreEqual(Palette.Rift, FxMath.LifeColour(true, HitTier.Heavy));
        }

        // ---- text on a phone ----

        [Test]
        public void NoTextOfTheHudOnAPhoneIsBelowTheMinimum()
        {
            Ui.Theme = AssetDatabase.LoadAssetAtPath<UiTheme>("Assets/Settings/UiTheme.asset");
            var metrics = ScreenMetrics.Of(2400, 1080, new Rect(0, 0, 2400, 1080), true);
            HudView.Compact = true;
            HudView.CanvasWidth = metrics.SafeWidth;
            var rect = (RectTransform)root.transform;
            rect.sizeDelta = new Vector2(metrics.SafeWidth, metrics.SafeHeight);
            new HudView(rect).PlacePhaseBar(HudView.BoardWidthFor(metrics.SafeWidth));
            var small = rect.GetComponentsInChildren<TextMeshProUGUI>(true)
                .Where(t => t.GetComponentInParent<CardView>(true) == null)
                .Where(t => (t.enableAutoSizing ? t.fontSizeMin : t.fontSize) < UiTheme.MinTextSize)
                .Select(t => $"{t.name} {(t.enableAutoSizing ? t.fontSizeMin : t.fontSize)}")
                .ToList();
            Assert.IsEmpty(small, "text under the minimum on a phone: " + string.Join(", ", small));
        }
    
        [Test]
        public void TheNeutralButtonIsRaisedGreyWithALineAndTextColourAndNeverOrange()
        {
            var theme = Ui.Theme;
            foreach (ButtonState state in new[] { ButtonState.Normal, ButtonState.Hover, ButtonState.Pressed })
            {
                var look = ButtonSkin.Resolve(ButtonStyle.Neutral, state, theme, false);
                AreColour("#" + ColorUtility.ToHtmlStringRGB(theme.text), look.Label, "label " + state);
                Assert.AreEqual(0f, look.Glow, "no glow, so no orange halo: " + state);
                Assert.AreNotEqual(ColorUtility.ToHtmlStringRGB(theme.focus), ColorUtility.ToHtmlStringRGB(look.Edge), "edge " + state);
                Assert.AreNotEqual(ColorUtility.ToHtmlStringRGB(theme.focus), ColorUtility.ToHtmlStringRGB(look.Fill), "fill " + state);
            }
            var normal = ButtonSkin.Resolve(ButtonStyle.Neutral, ButtonState.Normal, theme, false);
            AreColour("#1A1E2B", normal.Fill, "raised fill");
            AreColour("#2A3042", normal.Edge, "1 px line");
            var hover = ButtonSkin.Resolve(ButtonStyle.Neutral, ButtonState.Hover, theme, false);
            Assert.AreNotEqual(ColorUtility.ToHtmlStringRGB(normal.Fill), ColorUtility.ToHtmlStringRGB(hover.Fill), "hover is visible");
        }
    }
}

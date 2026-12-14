using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace DuelChaos.View.Tests
{
    // The board's backdrop (dark base, an ember glow low-left and a teal glow high-right, a crack field right of the side panel, a vignette) and the zones in
    // the Two Worlds style (thin neon edge, glass fill; the player on turn outlined in you-colour when it is your team, foe-colour when it is the foe).
    public class BackdropTests
    {
        private UiTheme previousTheme;
        private float previousMotion;
        private GameObject rootObject;

        [SetUp]
        public void SetUp()
        {
            previousTheme = Ui.Theme;
            previousMotion = CardFeel.MotionScale;
            Ui.Theme = AssetDatabase.LoadAssetAtPath<UiTheme>("Assets/Settings/UiTheme.asset");
            Assert.IsNotNull(Ui.Theme, "Assets/Settings/UiTheme.asset (made by DuelChaos > Build Duel UI)");
            rootObject = new GameObject("BackdropTestCanvas", typeof(RectTransform));
            ((RectTransform)rootObject.transform).sizeDelta = new Vector2(1920, 1080);
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(rootObject);
            Ui.Theme = previousTheme;
            CardFeel.MotionScale = previousMotion;
        }

        private RectTransform Canvas => (RectTransform)rootObject.transform;

        // ---- the backdrop object ----

        private const float Band = 316;   // the side panel on a desktop (HudView.LeftWidth); the cracks start right of it

        private BackdropView Make(bool compact = false) => new BackdropView(Canvas, compact, compact ? 0 : Band);

        private static Image[] CracksOf(BackdropView backdrop) => backdrop.Root.GetComponentsInChildren<Image>(true).Where(i => i.name.StartsWith("Crack")).ToArray();

        [Test]
        [Category("BackdropObject")]
        public void TheBackdropIsOneObjectBelowEverythingAndTakesNoClick()
        {
            Ui.Rect(Canvas, "SomethingMadeBefore");
            var backdrop = Make();
            Ui.Rect(Canvas, "SomethingMadeAfter");
            Assert.AreEqual(0, backdrop.Root.GetSiblingIndex(), "the lowest sibling");
            Assert.AreEqual(1, Canvas.Cast<Transform>().Count(t => t.name == "Backdrop"), "one backdrop object");
            var graphics = backdrop.Root.GetComponentsInChildren<Graphic>(true);
            Assert.GreaterOrEqual(graphics.Length, 6, "base, two glows, cracks and vignette");
            Assert.IsEmpty(graphics.Where(g => g.raycastTarget).Select(g => g.name), "no part of it takes a click");
        }

        [Test]
        [Category("BackdropObject")]
        public void TheBaseIsDarkTheGlowsAreEmberLowLeftAndTealHighRightAndThereIsNoHexGrid()
        {
            var images = Make().Root.GetComponentsInChildren<Image>(true);
            Assert.AreEqual(Rgb(Palette.Bg), Rgb(images.First(i => i.name == "Base").color));
            var ember = images.First(i => i.name == "EmberGlow");
            var teal = images.First(i => i.name == "TealGlow");
            Assert.AreEqual(Rgb(Ui.Theme.you), Rgb(ember.color));
            Assert.AreEqual(Rgb(Ui.Theme.foe), Rgb(teal.color));
            Assert.Less(ember.rectTransform.anchorMin.x, 0.5f);
            Assert.Less(ember.rectTransform.anchorMin.y, 0.5f, "low-left");
            Assert.Greater(teal.rectTransform.anchorMin.x, 0.5f);
            Assert.Greater(teal.rectTransform.anchorMin.y, 0.5f, "high-right");
            Assert.IsNotNull(ember.sprite);
            Assert.IsNotNull(teal.sprite);
            Assert.AreSame(UiSprites.Vignette(), images.First(i => i.name == "Vignette").sprite);
            Assert.IsFalse(images.Any(i => i.name == "Grid" || i.type == Image.Type.Tiled), "the hex grid is gone");
        }

        [Test]
        [Category("BackdropObject")]
        public void TheSpritesAreMadeOnceNotPerBackdrop()
        {
            var cracks = Enumerable.Range(0, UiSprites.CrackShapes).Select(UiSprites.Crack).ToArray();
            var vignette = UiSprites.Vignette();
            int textures = Resources.FindObjectsOfTypeAll<Texture2D>().Length;
            var first = Make();
            var second = Make();
            first.SetAmbient(true);
            second.SetAmbient(true);
            first.SetAmbient(false);
            second.SetAmbient(false);
            for (int i = 0; i < cracks.Length; i++) Assert.AreSame(cracks[i], UiSprites.Crack(i));
            Assert.AreSame(vignette, UiSprites.Vignette());
            Assert.AreEqual(textures, Resources.FindObjectsOfTypeAll<Texture2D>().Length, "no texture made by a backdrop or by the ambient");
        }

        [Test]
        [Category("BackdropObject")]
        public void AFrameOfACrackMakesNoGarbage()
        {
            var backdrop = Make();
            backdrop.DrawCrack(0, 0.3f);
            long made = AllocationMeter.Measure(() => { for (int i = 0; i < AllocationMeter.Loops; i++) backdrop.DrawCrack(i % backdrop.CrackCount, i / (float)AllocationMeter.Loops); });
            Assert.AreEqual(0, made, "bytes made by 1000 frames of a crack");
        }

        [TestCase(true)]
        [TestCase(false)]
        [Category("BackdropObject")]
        public void AFrameOfTheBoardAndItsBackdropAtRestMakesNoGarbage(bool moving)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<CardView>("Assets/Prefabs/Card.prefab");
            Assert.IsNotNull(prefab, "Assets/Prefabs/Card.prefab (made by DuelChaos > Build Duel UI)");
            var backdrop = Make();
            var board = new BoardView(Canvas, prefab, 336, 1584, 1080, backdrop);
            board.Tick(0.016f, moving);
            long made = AllocationMeter.Measure(() => { for (int i = 0; i < AllocationMeter.Loops; i++) board.Tick(0.016f, moving); });
            Assert.AreEqual(0, made, "bytes made by 1000 frames");
        }

        // ---- the crack field ----

        // 1920x1080, 2400x1080, 1920x1200, 1024x768, 1280x720, and a notched phone-wide canvas with 141 units of inset on the left.
        public static readonly (int w, int h, float inset)[] Shapes =
        {
            (1920, 1080, 0), (2400, 1080, 0), (1920, 1200, 0), (1024, 768, 0), (1280, 720, 0), (2532, 1170, 141)
        };

        [TestCaseSource(nameof(Shapes))]
        [Category("BackdropCracks")]
        public void ThreeToFiveCracksLieInsideTheCanvasRightOfTheLifePlatesColumn((int w, int h, float inset) shape)
        {
            ((RectTransform)rootObject.transform).sizeDelta = new Vector2(shape.w, shape.h);
            float left = shape.inset + Band;   // the side panel, opaque, holds the LP plates
            var backdrop = new BackdropView(Canvas, false, left);
            Assert.That(backdrop.CrackCount, Is.InRange(3, 5));
            var corners = new Vector3[4];
            foreach (var crack in CracksOf(backdrop))
            {
                crack.rectTransform.GetWorldCorners(corners);
                var lo = (Vector2)backdrop.Root.InverseTransformPoint(corners[0]) - backdrop.Root.rect.min;
                var hi = (Vector2)backdrop.Root.InverseTransformPoint(corners[2]) - backdrop.Root.rect.min;
                string where = $"{crack.name} {lo}-{hi} on {shape.w}x{shape.h}";
                Assert.GreaterOrEqual(lo.x, left - 0.5f, where + " is clear of the LP plates' column");
                Assert.GreaterOrEqual(lo.y, -0.5f, where);
                Assert.LessOrEqual(hi.x, shape.w + 0.5f, where);
                Assert.LessOrEqual(hi.y, shape.h + 0.5f, where);
                Assert.IsFalse(crack.raycastTarget, crack.name + " takes no click");
            }
        }

        [Test]
        [Category("BackdropCracks")]
        public void ACrackPeaksAtAnAlphaOfAboutOneThirdAndNeverAbove()
        {
            var backdrop = Make();
            var crack = CracksOf(backdrop)[0];
            float peak = 0;
            for (int i = 0; i <= 100; i++)
            {
                backdrop.DrawCrack(0, i / 100f);
                peak = Mathf.Max(peak, crack.color.a);
            }
            Assert.AreEqual(0.35f, peak, 1e-3f);
        }

        [Test]
        [Category("BackdropCracks")]
        public void ACrackHasTheRiftLightAsItsCoreAndGlowsInYourColourOrTheFoes()
        {
            for (int i = 0; i < UiSprites.CrackShapes; i++)
            {
                var pixels = UiSprites.Crack(i).texture.GetPixels32();
                Color32 core = pixels.OrderByDescending(p => p.a).ThenByDescending(p => p.r + p.g + p.b).First();
                Assert.AreEqual(Rgb(Palette.Rift), Rgb(core), "core of crack " + i);
                Color32 halo = pixels.Where(p => p.a > 20 && p.a < 120).OrderByDescending(p => p.a).First();
                if (i == 1) Assert.Greater(halo.b, halo.r, "crack 1 glows in the foe colour (teal)");
                else Assert.Greater(halo.r, halo.b, "crack " + i + " glows in your colour (ember)");
            }
        }

        [Test]
        [Category("BackdropCracks")]
        public void ACrackDrawsInThenFadesAndShowsNothingAtBothEnds()
        {
            var backdrop = Make();
            var crack = CracksOf(backdrop)[0];
            backdrop.DrawCrack(0, 0);
            Assert.AreEqual(0, crack.color.a, 1e-4f);
            backdrop.DrawCrack(0, 0.3f);
            float partly = crack.fillAmount;
            backdrop.DrawCrack(0, 0.55f);
            Assert.Greater(crack.fillAmount, partly, "drawing in");
            Assert.AreEqual(1f, crack.fillAmount, 1e-4f);
            float full = crack.color.a;
            backdrop.DrawCrack(0, 0.8f);
            Assert.Less(crack.color.a, full, "fading");
            backdrop.DrawCrack(0, 1);
            Assert.AreEqual(0, crack.color.a, 1e-4f);
        }

        // ---- a tear, not lightning (Jad, 2026-10-29) ----

        private static Color32[] PixelsOf(int shape) => UiSprites.Crack(shape).texture.GetPixels32();

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [Category("BackdropCracks")]
        public void ACrackIsAHairlineWithATightGlow(int shape)
        {
            var pixels = PixelsOf(shape);
            int core = pixels.Count(p => p.a >= 128), footprint = pixels.Count(p => p.a > 20);
            Assert.LessOrEqual(core, 330, "pixels of the core: a hairline");
            Assert.LessOrEqual(footprint, 2300, "pixels with any glow: a tight one");
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [Category("BackdropCracks")]
        public void ACrackRunsStraightWithFewWobbles(int shape)
        {
            var spine = UiSprites.CrackSpine(shape);
            Assert.IsNotNull(spine, "the line of the crack, one height per column");
            float travel = 0;
            int turns = 0;
            for (int x = 1; x < spine.Length; x++)
            {
                float step = spine[x] - spine[x - 1];
                travel += Mathf.Abs(step);
                if (x > 1 && step != 0 && (spine[x - 1] - spine[x - 2]) * step < 0) turns++;
            }
            Assert.LessOrEqual(travel, 50f, "total up-and-down travel in texels");
            Assert.LessOrEqual(turns, 6, "changes of direction");
        }

        [TestCase(0, 0.2f)]
        [TestCase(0, 0.4f)]
        [TestCase(1, 0.3f)]
        [TestCase(2, 0.35f)]
        [Category("BackdropCracks")]
        public void TheLeadingEdgeOfADrawInIsAGlowingTipOnTheLineNotAHardCut(int index, float t)
        {
            var backdrop = Make();
            backdrop.DrawCrack(index, t);
            var crack = CracksOf(backdrop)[index];
            var tip = crack.transform.Cast<Transform>().Select(c => c.GetComponent<Image>()).FirstOrDefault(i => i != null && i.name.StartsWith("Tip"));
            Assert.IsNotNull(tip, "a tip on the crack");
            Assert.IsFalse(tip.raycastTarget);
            Assert.Greater(tip.color.a, 0.05f, "lit while it draws");
            Assert.AreEqual(Rgb(Palette.Rift), Rgb(tip.color), "rift light");
            bool fromLeft = crack.fillOrigin == (int)Image.OriginHorizontal.Left;
            var anchor = tip.rectTransform.anchorMin;
            Assert.AreEqual(fromLeft ? crack.fillAmount : 1 - crack.fillAmount, anchor.x, 0.01f, "at the edge of the fill");
            var spine = UiSprites.CrackSpine(index);
            int column = Mathf.Clamp(Mathf.RoundToInt(anchor.x * (spine.Length - 1)), 0, spine.Length - 1);
            Assert.AreEqual(spine[column] / UiSprites.Crack(index).rect.height, anchor.y, 0.03f, "on the line");
        }

        [Test]
        [Category("BackdropCracks")]
        public void TheTipIsOutBeforeTheDrawStartsAndAfterItEnds()
        {
            var backdrop = Make();
            foreach (float t in new[] { 0f, 0.55f, 0.8f, 1f })
            {
                backdrop.DrawCrack(0, t);
                var tip = CracksOf(backdrop)[0].transform.Cast<Transform>().Select(c => c.GetComponent<Image>()).First(i => i != null && i.name.StartsWith("Tip"));
                Assert.AreEqual(0, tip.color.a, 1e-3f, "t = " + t);
            }
        }

// ---- the slow ambient motion ----

        [TestCase(false, false, 1f, true)]
        [TestCase(false, false, 0.5f, true)]
        [TestCase(true, false, 1f, false)]    // a phone: static
        [TestCase(false, true, 1f, false)]    // Reduce shake and flashes
        [TestCase(false, false, 0f, false)]   // Instant
        [Category("BackdropAmbient")]
        public void TheAmbientMotionRunsOnlyOnADesktopWithEffectsOnAndNotAtInstant(bool compact, bool reduceFx, float motionScale, bool runs)
        {
            Assert.AreEqual(runs, BackdropView.AmbientAllowed(compact, reduceFx, motionScale));
        }

        [Test]
        [Category("BackdropAmbient")]
        public void TheAmbientIsOneTweenPerCrackNeverStackedAndSwitchingOffHidesTheCracks()
        {
            var backdrop = Make();
            var cracks = CracksOf(backdrop);
            Assert.IsEmpty(cracks.Where(c => c.gameObject.activeSelf), "hidden until the ambient starts");
            backdrop.SetAmbient(true);
            Assert.IsTrue(backdrop.AmbientRunning);
            backdrop.SetAmbient(true);   // asked twice: still one tween per crack
            Assert.AreEqual(backdrop.CrackCount, backdrop.AmbientTweens);
            Assert.IsTrue(cracks.All(c => c.gameObject.activeSelf));
            backdrop.SetAmbient(false);
            Assert.IsFalse(backdrop.AmbientRunning);
            Assert.AreEqual(0, backdrop.AmbientTweens);
            Assert.IsEmpty(cracks.Where(c => c.gameObject.activeSelf), "static: the glows and the vignette only");
        }

        [Test]
        [Category("BackdropAmbient")]
        public void APhoneBackdropHasNoCracksAndNeverStartsTheAmbient()
        {
            var backdrop = Make(compact: true);
            Assert.AreEqual(0, backdrop.CrackCount);
            backdrop.SetAmbient(true);
            Assert.IsFalse(backdrop.AmbientRunning, "static on a phone");
            Assert.IsEmpty(CracksOf(backdrop));
        }

        // ---- the zones ----

        private static string Rgb(Color c) => ColorUtility.ToHtmlStringRGB(c);

        [Test]
        [Category("BackdropZones")]
        public void ThePlayerOnTurnIsOutlinedInCyanForYourTeamAndMagentaForTheFoeNeverGold()
        {
            Assert.AreEqual(Rgb(Ui.Theme.you), Rgb(BoardView.ActiveBorderColour(true)));
            Assert.AreEqual(Rgb(Ui.Theme.foe), Rgb(BoardView.ActiveBorderColour(false)));
            Assert.AreNotEqual(Rgb(Ui.Theme.critical), Rgb(BoardView.ActiveBorderColour(true)), "rift light is for the critical moment only");
            Assert.AreNotEqual(Rgb(Ui.Theme.critical), Rgb(BoardView.ActiveBorderColour(false)));
        }

        [Test]
        [Category("BackdropZones")]
        public void AZoneHasAThinEdgeInItsTeamsColourThatLightsUpWhenItMatters()
        {
            var restYours = BoardView.ZoneEdgeColour(true, false, false, false, 0);
            var restFoe = BoardView.ZoneEdgeColour(false, false, false, false, 0);
            var hover = BoardView.ZoneEdgeColour(true, true, false, false, 0);
            Assert.AreEqual(Rgb(Ui.Theme.you), Rgb(restYours));
            Assert.AreEqual(Rgb(Ui.Theme.foe), Rgb(restFoe));
            Assert.Less(restYours.a, 0.5f, "faint at rest");
            Assert.Greater(hover.a, 0.9f, "bright under the pointer");
            Assert.Greater(BoardView.ZoneEdgeColour(true, false, false, true, 0).a, restYours.a, "brighter while it holds a card");
        }

        [TestCase(ZoneKind.Monster)]
        [TestCase(ZoneKind.SpellTrap)]
        [TestCase(ZoneKind.Deck)]
        [Category("BackdropZones")]
        public void AZoneIsFilledWithGlass(ZoneKind kind)
        {
            var fill = BoardView.ZoneFillColour(kind);
            Assert.AreEqual(Rgb(Ui.Theme.panel), Rgb(fill), "the glass colour");
            Assert.Greater(fill.a, 0.1f, "visible");
            Assert.Less(fill.a, 0.9f, "see-through");
        }

        [Test]
        [Category("BackdropZones")]
        public void TheZoneOutlineSpriteIsRounded()
        {
            var texture = FxSprites.ZoneFrame.texture;
            Assert.Less(texture.GetPixel((int)FxSprites.ZoneInset, (int)FxSprites.ZoneInset).a, 0.5f, "the corner of the line is cut round, not square");
        }

        // The ambient cracks loop for ever on a PrimeTween Custom tween whose payload is not a Unity object, so PrimeTween cannot see that the images are gone:
        // a scene that is reloaded (a new screen shape, the end of a duel) left a tween that wrote to destroyed images every frame (MissingReferenceException).
        [Test]
        [Category("BackdropCracks")]
        public void TheAmbientTweensStopWhenTheBackdropIsDestroyed()
        {
            var previousTheme = Ui.Theme;
            var host = new GameObject("BackdropHost", typeof(RectTransform));
            try
            {
                Ui.Theme = AssetDatabase.LoadAssetAtPath<UiTheme>("Assets/Settings/UiTheme.asset");
                var parent = (RectTransform)host.transform;
                parent.sizeDelta = new Vector2(1920, 1080);
                var backdrop = new BackdropView(parent, false, 400);
                backdrop.SetAmbient(true);
                Assert.IsTrue(backdrop.AmbientRunning, "the cracks run");
                UnityEngine.Object.DestroyImmediate(backdrop.Root.gameObject);
                Assert.IsFalse(backdrop.AmbientRunning, "its tweens end with its objects");
                Assert.AreEqual(0, backdrop.AmbientTweens);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(host);
                Ui.Theme = previousTheme;
            }
        }
    }
}

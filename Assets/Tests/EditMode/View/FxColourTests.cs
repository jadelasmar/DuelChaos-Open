using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using DuelChaos.Engine;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace DuelChaos.View.Tests
{
    // The colours of the effects: your actions in your colour, the foe's in the foe colour, a critical moment in the
    // rift light, what hurts in danger, the rest in text. Every one comes from Palette; no effect code names a colour of its own.
    public class FxColourTests
    {
        private class Host : MonoBehaviour { }

        private static string Rgb(Color c) => ColorUtility.ToHtmlStringRGB(c);

        // ---- no literal colour in the effects ----

        // FxSprites bakes white masks that an Image tints, Palette is the one place that names colours. Color.clear is "no colour", not a colour.
        private static readonly Regex Literal = new Regex(
            @"Color\.(white|black|red|green|blue|cyan|magenta|yellow|gray|grey)\b|new Color\(\s*[0-9]|new Color32\(|Color32\.|Hex\(|""#[0-9A-Fa-f]{3,8}""|ColorUtility\.TryParse");

        private static string[] EffectSources() =>
            Directory.GetFiles("Assets/Scripts/View/Fx", "*.cs")
                .Concat(Directory.GetFiles("Assets/Scripts/View/Board", "DuelController*.cs"))
                .Where(f => !f.EndsWith("FxSprites.cs") && !f.EndsWith("Palette.cs"))
                .ToArray();

        [Test]
        [Category("FxColour")]
        public void NoEffectCodeHardCodesAColour()
        {
            var hits = (from file in EffectSources()
                        from line in File.ReadAllLines(file).Select((text, i) => (text, number: i + 1))
                        where Literal.IsMatch(line.text.Split(new[] { "//" }, 2, System.StringSplitOptions.None)[0])
                        select $"{Path.GetFileName(file)}:{line.number}: {line.text.Trim()}").ToList();
            Assert.IsEmpty(hits, "colour literals in effect code (use Palette):\n" + string.Join("\n", hits));
        }

        [Test]
        [Category("FxColour")]
        public void TheGuardCatchesWhatItIsMeantToCatch()
        {
            foreach (var bad in new[] { "x = Color.white;", "x = new Color(1, 1, 1, 0.8f);", "x = new Color32(255, 0, 0, 255);", "x = UiTheme.Hex(\"#FFFFFF\");" })
                Assert.IsTrue(Literal.IsMatch(bad), bad);
            foreach (var good in new[] { "x = new Color(colour.r, colour.g, colour.b, 0.8f);", "x = Palette.Text;", "x = Color.clear;", "x = Color.Lerp(a, b, 0.5f);" })
                Assert.IsFalse(Literal.IsMatch(good), good);
        }

        // ---- who owns the colour ----

        [Test]
        [Category("FxColour")]
        public void YourActionsAreYourColourAndTheFoesAreTheFoeColour()
        {
            Assert.AreEqual(Rgb(Palette.You), Rgb(FxMath.SideColour(true)));
            Assert.AreEqual(Rgb(Palette.Foe), Rgb(FxMath.SideColour(false)));
        }

        [TestCase(AffectKind.Stopped)]
        [TestCase(AffectKind.Negated)]
        [TestCase(AffectKind.Weakened)]
        [Category("FxColour")]
        public void WhatIsRefusedOrHurtIsDangerWhoeverOwnsTheCard(AffectKind kind)
        {
            Assert.AreEqual(Rgb(Palette.Danger), Rgb(FxMath.AffectColour(kind, Palette.You)));
            Assert.AreEqual(Rgb(Palette.Danger), Rgb(FxMath.AffectColour(kind, Palette.Foe)));
        }

        [TestCase(AffectKind.Boosted)]
        [TestCase(AffectKind.Equipped)]
        [Category("FxColour")]
        public void WhatHelpsACardIsTheColourOfItsOwner(AffectKind kind)
        {
            Assert.AreEqual(Rgb(Palette.You), Rgb(FxMath.AffectColour(kind, Palette.You)));
            Assert.AreEqual(Rgb(Palette.Foe), Rgb(FxMath.AffectColour(kind, Palette.Foe)));
        }

        [TestCase(AffectKind.Redirected)]
        [TestCase(AffectKind.PositionForced)]
        [Category("FxColour")]
        public void AMoveThatHelpsNoOneIsNeutral(AffectKind kind) =>
            Assert.AreEqual(Rgb(Palette.Text), Rgb(FxMath.AffectColour(kind, Palette.You)));

        // ---- the destroy moment ----

        [Test]
        [Category("FxColour")]
        public void AShatterThrowsRiftLightSparksAmongItsFragments()
        {
            var root = new GameObject("FxColourRoot", typeof(RectTransform), typeof(Host));
            var previousTheme = Ui.Theme;
            try
            {
                Ui.Theme = AssetDatabase.LoadAssetAtPath<UiTheme>("Assets/Settings/UiTheme.asset");
                var prefab = AssetDatabase.LoadAssetAtPath<CardView>("Assets/Prefabs/Card.prefab");
                Assert.IsNotNull(Ui.Theme, "Assets/Settings/UiTheme.asset (made by DuelChaos > Build Duel UI)");
                var fx = new FxView((RectTransform)root.transform, prefab, root.GetComponent<Host>());
                fx.Shatter(Vector2.zero, Palette.You, new Vector2(300, 436));
                var live = root.GetComponentsInChildren<Image>().Where(i => i.gameObject.activeSelf).ToList();
                Assert.IsNotEmpty(live.Where(i => Rgb(i.color) == Rgb(Palette.Rift)), "rift-light sparks");
                Assert.IsNotEmpty(live.Where(i => i.sprite == null && Rgb(i.color) != Rgb(Palette.Rift)), "flat fragments in the card's colour");
                fx.FinishAll();
            }
            finally
            {
                Object.DestroyImmediate(root);
                Ui.Theme = previousTheme;
            }
        }
    }
}

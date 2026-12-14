using System.IO;
using System.Linq;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;

namespace DuelChaos.View.Tests
{
    // The interface fonts are Barlow and Big Shoulders. Nothing may still point at the deleted Rajdhani assets: a missing font makes TMP fall back to its
    // default font without a warning, so the theme and the generated Card prefab are checked for real references.
    public class FontReferenceTests
    {
        // GUIDs of the Rajdhani .ttf and "SDF" assets deleted in commit cdbb8e8.
        private static readonly string[] DeletedRajdhaniGuids =
        {
            "4ad43f6fe4b96654fae6cc69ddf04628", "826b47a7adb93f640b208b336a6f2a61", "6102844e7403106409da2682dbbf9474",
            "e1a6cc5d4fc3526409aff2f171a19ff8", "2ce5df02ffff8cd44828441d2c9906f8", "5956fa02c26385e4fa34d9d31e3a2947",
        };

        private static readonly string[] BakedFonts =
        {
            "Barlow-Regular SDF", "Barlow-Medium SDF", "Barlow-SemiBold SDF", "Barlow-Bold SDF", "BigShoulders-ExtraBold SDF", "BigShoulders-Bold SDF",
        };

        [Test]
        public void NoAssetReferencesADeletedRajdhaniFont()
        {
            var hits = Directory.EnumerateFiles("Assets", "*.*", SearchOption.AllDirectories)
                .Where(f => f.EndsWith(".asset") || f.EndsWith(".prefab") || f.EndsWith(".unity") || f.EndsWith(".mat") || f.EndsWith(".controller"))
                .Where(f => { string text = File.ReadAllText(f); return DeletedRajdhaniGuids.Any(text.Contains); })
                .ToArray();
            Assert.IsEmpty(hits, "still point at a deleted Rajdhani font:\n" + string.Join("\n", hits));
        }

        [Test]
        public void NoRajdhaniFileIsLeftInTheFontsFolder() =>
            Assert.IsEmpty(Directory.GetFiles("Assets/Fonts", "Rajdhani*"));

        [Test]
        public void EveryThemeFontIsABakedStaticBarlowOrBigShouldersAsset()
        {
            var theme = AssetDatabase.LoadAssetAtPath<UiTheme>("Assets/Settings/UiTheme.asset");
            var fonts = typeof(UiTheme).GetFields().Where(f => f.FieldType == typeof(TMP_FontAsset)).ToArray();
            Assert.GreaterOrEqual(fonts.Length, 4, "the theme has at least display, heading, body and label");
            foreach (var field in fonts)
            {
                var font = (TMP_FontAsset)field.GetValue(theme);
                Assert.IsNotNull(font, field.Name + " is missing");
                CollectionAssert.Contains(BakedFonts, font.name, field.Name);
                Assert.AreEqual(AtlasPopulationMode.Static, font.atlasPopulationMode, field.Name);
                Assert.IsTrue(font.HasCharacters(Editor.DuelUiBuilder.FontCharacters), field.Name + " lacks glyphs");
            }
            var used = fonts.Select(f => ((TMP_FontAsset)f.GetValue(theme))?.name).ToArray();
            // (the binder restyle, 2026-11-22: headings are Barlow Bold; Big Shoulders ExtraBold stays for numerals and the wordmark)
            foreach (string needed in new[] { "BigShoulders-ExtraBold SDF", "Barlow-Bold SDF", "Barlow-Medium SDF", "Barlow-SemiBold SDF" })
                CollectionAssert.Contains(used, needed);
        }

        [Test]
        public void EveryTextOfTheCardPrefabHasABakedFont()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Card.prefab");
            Assert.IsNotNull(prefab);
            foreach (var text in prefab.GetComponentsInChildren<TMP_Text>(true))
            {
                Assert.IsNotNull(text.font, text.name + " has no font");
                CollectionAssert.Contains(BakedFonts, text.font.name, text.name);
            }
        }

        // Big Shoulders is condensed: below UiTheme.MinBigShouldersSize its strokes close up. headingFont is for buttons, section headings and
        // the 22-unit phase abbreviations only; everything smaller is Barlow.
        // DeckListView: the deck name and the dialog titles are section headings.
        private static readonly string[] HeadingFontFiles =
            { "Ui.cs", "UiTheme.cs", "DuelUiBuilder.cs", "HudView.cs", "PromptView.cs", "DeckPickList.cs", "LanLobbyView.cs", "DeckDialog.cs", "ModePicker.cs", "DeckBuilderView.cs", "DeckBuilderView.Pool.cs", "DeckBuilderView.Details.cs",
              // (the binder restyle, 2026-11-22: headingFont is Barlow Bold, so the buttons and headings of these screens use it too; Ui.Text still swaps a
              // Big Shoulders theme below the minimum)
              "PileView.cs", "SettingsScreen.cs", "ReplaysView.cs", 
              "LanLobbyView.Menu.cs", "OnlineEndScreen.cs", "OnlineSettingsPanel.cs" };   // (ModePicker: the title of a main-menu entry, 22 and up)

        [Test]
        public void HeadingFontIsOnlyUsedWhereTheRuleAllows()
        {
            var users = Directory.EnumerateFiles("Assets/Scripts", "*.cs", SearchOption.AllDirectories)
                .Where(f => File.ReadAllText(f).Contains("headingFont")).Select(Path.GetFileName).ToArray();
            CollectionAssert.IsSubsetOf(users, HeadingFontFiles);
        }

        [Test]
        public void UiTextBelowTheMinimumNeverUsesBigShoulders()
        {
            var previous = Ui.Theme;
            var root = new GameObject("FontRuleRoot", typeof(RectTransform));
            try
            {
                Ui.Theme = AssetDatabase.LoadAssetAtPath<UiTheme>("Assets/Settings/UiTheme.asset");
                foreach (var font in new[] { Ui.Theme.displayFont, Ui.Theme.headingFont })
                {
                    Assert.AreEqual(Ui.Theme.bodyBold, Ui.Text(root.transform, "Small", "x", 16, Color.white, font).font, "16 units");
                    Assert.AreEqual(font, Ui.Text(root.transform, "Big", "x", 22, Color.white, font).font, "22 units");
                }
            }
            finally { Ui.Theme = previous; Object.DestroyImmediate(root); }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void NoBigShouldersTextOnTheHudIsBelowTheMinimum(bool compact)
        {
            using var rig = new HudRig(1920, 1080, false, compact);
            foreach (var text in rig.Root.GetComponentsInChildren<TMP_Text>(true))
                if (Ui.Theme.IsBigShoulders(text.font))
                    Assert.GreaterOrEqual(text.fontSize, UiTheme.MinBigShouldersSize, text.name);
        }

        [Test]
        public void NoBigShouldersTextOnTheCardPrefabIsBelowTheMinimum()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Card.prefab");
            foreach (var text in prefab.GetComponentsInChildren<TMP_Text>(true))
                if (text.font.name.StartsWith("BigShoulders"))
                    Assert.GreaterOrEqual(text.fontSize, UiTheme.MinBigShouldersSize, text.name);
        }
    }
}

using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.UI;

namespace DuelChaos.View.Editor
{
    // Menu: DuelChaos > Build Duel UI.
    // Creates (or re-creates) the TMP font assets, the UiTheme asset, the Card prefab and the Duel1v1 scene,
    // so the whole setup is repeatable and lives in code you can read.
    public static class DuelUiBuilder
    {
        private const string ArtPath = "Assets/Art/UI/";
        private const string FontPath = "Assets/Fonts/";
        private const string ThemePath = "Assets/Settings/UiTheme.asset";
        private const string PrefabPath = "Assets/Prefabs/Card.prefab";
        public const string ScenePath = "Assets/Scenes/Duel1v1.unity";

        [MenuItem("DuelChaos/Build Duel UI")]
        public static void BuildAll()
        {
            AssetDatabase.Refresh();   // pick up art files that were just pulled or added
            AudioLibraryBuilder.Build();   // the sound list (Assets/Resources/AudioLibraryData.asset)
            BuildCardPrefab(BuildTheme());
            BuildScene();
            // Keep the duel running when the window loses focus (needed for network play; also lets tools drive Play mode).
            PlayerSettings.runInBackground = true;
            Debug.Log("DuelChaos: fonts, UiTheme, Card prefab and Duel1v1 scene built.");
        }

        // The colours are saved in the theme asset, so changing a default in UiTheme.cs alone would not reach the game.
        // Every build copies all Color fields from a fresh UiTheme (= the values written in UiTheme.cs) into the asset.
        private static void ApplyPalette(UiTheme theme)
        {
            var defaults = ScriptableObject.CreateInstance<UiTheme>();
            foreach (var field in typeof(UiTheme).GetFields())
                if (field.FieldType == typeof(Color))
                    field.SetValue(theme, field.GetValue(defaults));
            UnityEngine.Object.DestroyImmediate(defaults);
        }

        // Bakes the six TMP font assets and puts them in the theme; the rest of the theme is left alone (Build Duel UI does this too).
        [MenuItem("DuelChaos/Build Fonts")]
        public static void BuildFonts()
        {
            var theme = AssetDatabase.LoadAssetAtPath<UiTheme>(ThemePath);
            if (theme == null) { theme = ScriptableObject.CreateInstance<UiTheme>(); AssetDatabase.CreateAsset(theme, ThemePath); }
            AssignFonts(theme);
            EditorUtility.SetDirty(theme);
            AssetDatabase.SaveAssets();
        }

        private static void AssignFonts(UiTheme theme)
        {
            theme.displayFont = FontAsset("BigShoulders-ExtraBold");
            theme.headingFont = FontAsset("Barlow-Bold");
            theme.bodyFont = FontAsset("Barlow-Medium");
            theme.labelFont = FontAsset("Barlow-SemiBold");
            theme.bodyRegular = FontAsset("Barlow-Regular");
            theme.bodyBold = FontAsset("Barlow-Bold");
        }

        private static UiTheme BuildTheme()
        {
            var theme = AssetDatabase.LoadAssetAtPath<UiTheme>(ThemePath);
            if (theme == null)
            {
                theme = ScriptableObject.CreateInstance<UiTheme>();
                AssetDatabase.CreateAsset(theme, ThemePath);
            }

            AssignFonts(theme);

            theme.layoutJson = AssetDatabase.LoadAssetAtPath<TextAsset>(ArtPath + "ui-layout.json");
            var types = System.Enum.GetNames(typeof(CardFrame));
            theme.frames = types.Select(t => Sprite("CardFrames/Frame_" + t)).ToArray();
            theme.brackets = types.Select(t => Sprite("CardFrames/ArtBrackets_" + t)).ToArray();
            var levelPip = Sprite("CardFrames/LevelPip");
            theme.levelPips = types.Select(_ => levelPip).ToArray();
            theme.iconQuick = Sprite("Icons/Icon_Quick");
            theme.iconCounter = Sprite("Icons/Icon_Counter");
            theme.iconPlus = Sprite("Icons/Icon_Plus");
            theme.iconSearch = Sprite("Icons/Icon_Search");
            theme.iconClose = Sprite("Icons/Icon_Close");
            theme.iconMinus = Sprite("Icons/Icon_Minus");
            theme.iconCheck = Sprite("Icons/Icon_Check");
            theme.iconChevron = Sprite("Icons/Icon_Chevron");
            theme.iconDot = Sprite("Icons/Icon_Dot");
            theme.iconUndo = Sprite("Icons/Icon_Undo", optional: true);   // (optional: a missing icon leaves a plain label)
            theme.iconCopy = Sprite("Icons/Icon_Copy", optional: true);
            theme.iconPaste = Sprite("Icons/Icon_Paste", optional: true);
            theme.iconTrash = Sprite("Icons/Icon_Trash", optional: true);
            theme.iconSort = Sprite("Icons/Icon_Sort", optional: true);
            theme.iconFilter = Sprite("Icons/Icon_Filter", optional: true);
            theme.iconBack = Sprite("Icons/Icon_Back", optional: true);
            theme.cardBack = Sprite("CardBacks/Back_SteelRings");
            theme.cardBacks = BuildCardBacks();
            theme.defaultBack = theme.cardBacks[0];
            theme.slotSelectable = Sprite("Board/Slot_Selectable");
            theme.zoneMonster = Sprite("Board/Zone_Monster");
            theme.zoneSpellTrap = Sprite("Board/Zone_SpellTrap");
            theme.zoneField = Sprite("Board/Zone_Field");
            theme.zoneGrave = Sprite("Board/Zone_Grave");
            theme.zoneDeck = Sprite("Board/Zone_Deck");
            theme.zoneFusion = Sprite("Board/Zone_Fusion");
            theme.zoneBanished = Sprite("Board/Zone_Banished");

            ApplyPalette(theme);
            theme.board = new BoardStyle();   // the Two Worlds board (2c): the old values of the asset do not carry over
            EditorUtility.SetDirty(theme);
            AssetDatabase.SaveAssets();
            return theme;
        }

        // The seven card backs and their idle effects: data only, one asset each.
        private static CardBackDefinition[] BuildCardBacks()
        {
            const string folder = "Assets/Settings/CardBacks";
            if (!AssetDatabase.IsValidFolder(folder))
                AssetDatabase.CreateFolder("Assets/Settings", "CardBacks");

            var mode = CardBackDefinition.EffectMode.Sweep;
            var rows = new (string name, CardBackDefinition.EffectMode mode, Vector2 dir, float seconds, string tint)[]
            {
                ("SteelRings",     mode,                                   Vector2.right, 4.5f, "#FFFFFF"),   // white shine, left to right
                ("EmberSun",       mode,                                   Vector2.up,    3.6f, "#FFB066"),   // warm band rises
                ("FrostLattice",   mode,                                   Vector2.down,  5.0f, "#A8E8FF"),   // cold band falls
                ("VoidEye",        CardBackDefinition.EffectMode.Ripple,   Vector2.zero,  3.0f, "#C58BFF"),   // ring ripples out
                ("VerdantChevron", mode,                                   Vector2.left,  4.0f, "#86E69A"),   // green shine, right to left
                ("RoyalCrest",     CardBackDefinition.EffectMode.Spin,     Vector2.zero,  7.0f, "#FFD76A"),   // gold beam turns around
                ("CrimsonPulse",   CardBackDefinition.EffectMode.Pulse,    Vector2.zero,  2.2f, "#FF6B6B"),   // heartbeat
            };
            var result = new CardBackDefinition[rows.Length];
            for (int i = 0; i < rows.Length; i++)
            {
                string path = $"{folder}/{rows[i].name}.asset";
                var back = AssetDatabase.LoadAssetAtPath<CardBackDefinition>(path);
                if (back == null)
                {
                    back = ScriptableObject.CreateInstance<CardBackDefinition>();
                    AssetDatabase.CreateAsset(back, path);
                }
                back.full = Sprite("CardBacks/Back_" + rows[i].name);
                back.noCore = Sprite("CardBacks/Back_" + rows[i].name + "_NoCore");
                back.core = Sprite("CardBacks/Back_" + rows[i].name + "_Core");
                back.mode = rows[i].mode;
                back.direction = rows[i].dir;
                back.seconds = rows[i].seconds;
                back.tint = UiTheme.Hex(rows[i].tint);
                EditorUtility.SetDirty(back);
                result[i] = back;
            }
            return result;
        }

        // Every character the game may show: printable ASCII plus a few typographic extras.
        // Add to this string (then run Build Duel UI) if card text ever needs more, e.g. accented letters.
        public const string FontCharacters =
            " !\"#$%&'()*+,-./0123456789:;<=>?@ABCDEFGHIJKLMNOPQRSTUVWXYZ[\\]^_`abcdefghijklmnopqrstuvwxyz{|}~" +
            "·×–—‘’“”•…";   // · × – — ‘ ’ “ ” • …

        // A static TMP font asset: all of FontCharacters is drawn into the atlas here, once, and saved.
        // (The first version was "dynamic": glyphs were added while playing, the saved atlas and glyph list
        // could get out of step, letters went missing, and the .asset files changed in git after every run.)
        private static TMP_FontAsset FontAsset(string fileName)
        {
            string path = FontPath + fileName + " SDF.asset";
            var existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);
            if (existing != null && existing.atlasPopulationMode == AtlasPopulationMode.Static
                && existing.HasCharacters(FontCharacters))
                return existing;
            if (existing != null) AssetDatabase.DeleteAsset(path);   // old dynamic asset, or FontCharacters grew

            var font = AssetDatabase.LoadAssetAtPath<Font>(FontPath + fileName + ".ttf");
            // 64 pt glyphs with 6 px padding: about 100 characters fit in one 1024x1024 atlas.
            var asset = TMP_FontAsset.CreateFontAsset(font, 64, 6, GlyphRenderMode.SDFAA, 1024, 1024,
                                                      AtlasPopulationMode.Dynamic, enableMultiAtlasSupport: false);
            asset.name = fileName + " SDF";
            if (!asset.TryAddCharacters(FontCharacters, out string missing))
                Debug.LogWarning($"DuelChaos: {fileName} has no glyph for: {missing}");
            asset.atlasPopulationMode = AtlasPopulationMode.Static;   // frozen from here on

            AssetDatabase.CreateAsset(asset, path);
            // The atlas texture and material must be saved inside the font asset, or they are lost on reload.
            asset.atlasTextures[0].name = fileName + " Atlas";
            asset.material.name = fileName + " Material";
            AssetDatabase.AddObjectToAsset(asset.atlasTextures[0], asset);
            AssetDatabase.AddObjectToAsset(asset.material, asset);
            EditorUtility.SetDirty(asset);
            AssetDatabase.SaveAssets();
            return asset;
        }

        private static Sprite Sprite(string name, bool optional = false)
        {
            // A PNG that was just added is imported as a plain texture (or auto-sliced into a "Multiple" sprite that is
            // trimmed to the visible pixels, which would stretch it): make it one whole Sprite.
            var importer = AssetImporter.GetAtPath(ArtPath + name + ".png") as TextureImporter;
            if (importer != null)
            {
                var settings = new TextureImporterSettings();
                importer.ReadTextureSettings(settings);
                bool board = name.StartsWith("Board/");   // the zone tiles must be exact; the card art keeps its own import
                if (importer.textureType != TextureImporterType.Sprite
                    || (board && (importer.spriteImportMode != SpriteImportMode.Single || settings.spriteMeshType != SpriteMeshType.FullRect)))
                {
                    importer.textureType = TextureImporterType.Sprite;
                    importer.spriteImportMode = SpriteImportMode.Single;
                    importer.mipmapEnabled = false;
                    importer.textureCompression = TextureImporterCompression.CompressedHQ;
                    importer.ReadTextureSettings(settings);
                    settings.spriteMeshType = SpriteMeshType.FullRect;   // the whole picture, not trimmed to its visible pixels
                    importer.SetTextureSettings(settings);
                    importer.SaveAndReimport();
                }
            }
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(ArtPath + name + ".png");
            if (sprite == null && !optional)
                Debug.LogError("DuelChaos: missing sprite " + name);
            return sprite;
        }

        private static void BuildCardPrefab(UiTheme theme)
        {
            Ui.Theme = theme;   // CardView.Build reads fonts and the back sprite from the theme
            var go = new GameObject("Card", typeof(RectTransform));
            go.AddComponent<CardView>().Build();
            if (!AssetDatabase.IsValidFolder("Assets/Prefabs"))
                AssetDatabase.CreateFolder("Assets", "Prefabs");
            PrefabUtility.SaveAsPrefabAsset(go, PrefabPath);
            Object.DestroyImmediate(go);
        }

        private static void BuildScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            // Load assets AFTER NewScene: opening a scene unloads unused assets, which would null earlier references.
            var theme = AssetDatabase.LoadAssetAtPath<UiTheme>(ThemePath);
            var cardPrefab = AssetDatabase.LoadAssetAtPath<CardView>(PrefabPath);

            var camera = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener)).GetComponent<Camera>();   // without an AudioListener nothing is heard
            camera.tag = "MainCamera";
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = theme.bg;
            camera.orthographic = true;

            new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));

            // Canvas: the desktop reference (ScreenMetrics; DuelController gives a touch device its own at run time); "Expand" keeps the whole layout visible on any window shape.
            var canvasGo = new GameObject("Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasGo.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = ScreenMetrics.ReferenceResolution(false);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

            var screen = new GameObject("Screen", typeof(RectTransform)).GetComponent<RectTransform>();
            screen.SetParent(canvasGo.transform, false);
            screen.anchorMin = screen.anchorMax = screen.pivot = new Vector2(0.5f, 0.5f);
            screen.sizeDelta = ScreenMetrics.ReferenceResolution(false);

            var duel = new GameObject("Duel").AddComponent<DuelController>();
            var so = new SerializedObject(duel);
            so.FindProperty("theme").objectReferenceValue = theme;
            so.FindProperty("cardPrefab").objectReferenceValue = cardPrefab;
            so.FindProperty("screen").objectReferenceValue = screen;
            so.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.SaveScene(scene, ScenePath);

            // Put Duel1v1 first in the build list (PlayMode tests load it by name).
            var scenes = EditorBuildSettings.scenes.Where(s => s.path != ScenePath).ToList();
            scenes.Insert(0, new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }
    }
}

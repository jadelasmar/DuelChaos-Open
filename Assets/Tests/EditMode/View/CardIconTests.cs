using System.Linq;
using DuelChaos.Engine;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace DuelChaos.View.Tests
{
    // Stop 5b: the attribute and type icons. Drawn at least 22 units on the card viewer (the type line is 32 units high), at least 28 on the deck builder details, at least 18 units on a card face (where the face
    // is big enough for that: the icon is never taller than 64 of the card's 436 units), and every icon is a 256 px picture (drawn smaller, with mip maps).
    public class CardIconTests
    {
        private UiTheme previousTheme;

        [SetUp]
        public void SetUp()
        {
            previousTheme = Ui.Theme;
            Ui.Theme = AssetDatabase.LoadAssetAtPath<UiTheme>("Assets/Settings/UiTheme.asset");
        }

        [TearDown]
        public void TearDown() => Ui.Theme = previousTheme;

        private static Card Monster()
        {
            foreach (string code in CardFactory.StarterDecks()[0].main)
            {
                var card = CardFactory.FromCode(code);
                if (card.Kind == CardKind.Monster && CardText.AttributeIcon(card) != null && CardText.TypeIcon(card) != null) return card;
            }
            Assert.Fail("a monster with an attribute and a type");
            return null;
        }

        // ---- the sources

        [Test]
        public void EveryAttributeAndTypeIconIsA256PixelPicture()
        {
            var files = System.IO.Directory.GetFiles("Assets/Cards/Icons/Attributes", "*.png").Concat(System.IO.Directory.GetFiles("Assets/Cards/Icons/Types", "*.png")).ToList();
            int types = DeckCatalog.Pool.Where(d => d.stats != null && !string.IsNullOrEmpty(d.stats.monster_type)).Select(d => d.stats.monster_type).Distinct().Count();
            Assert.AreEqual(8 + types, files.Count, "eight attributes (six, SPELL and TRAP) and one picture per monster type of the cards");
            foreach (var file in files)
            {
                var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(file.Replace('\\', '/'));
                Assert.IsNotNull(texture, file);
                Assert.AreEqual(256, texture.width, file);
                Assert.AreEqual(256, texture.height, file);
            }
        }

        [Test]
        public void EveryIconTheGameAsksForExists()
        {
            foreach (string attribute in new[] { "LIGHT", "DARK", "EARTH", "WATER", "FIRE", "WIND", "SPELL", "TRAP" })
                Assert.IsNotNull(CardDatabase.GetIcon("Attributes/" + attribute), attribute);
            foreach (var data in DeckCatalog.Pool.Where(d => d.stats != null && !string.IsNullOrEmpty(d.stats.monster_type)).Select(d => d.stats.monster_type).Distinct())
                Assert.IsNotNull(CardDatabase.GetIcon("Types/" + data.Replace(' ', '_')), data);
        }

        // ---- a card face

        [TestCase(0.5f)]    // a card in your hand
        [TestCase(0.48f)]   // a zone of the desktop board
        [TestCase(0.35f)]
        [TestCase(0.6f)]    // the graveyard list
        public void OnACardFaceTheIconsAreAtLeast18UnitsOnScreen(float scale)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<CardView>("Assets/Prefabs/Card.prefab");
            var host = new GameObject("Host", typeof(RectTransform));
            try
            {
                var view = Object.Instantiate(prefab, host.transform);
                view.transform.localScale = Vector3.one * scale;
                view.Show(Monster(), true);
                foreach (var icon in new[] { view.AttributeIconImage, view.TypeIconImage })
                {
                    Assert.IsTrue(icon.gameObject.activeSelf);
                    float onScreen = icon.rectTransform.rect.width * scale;
                    Assert.GreaterOrEqual(onScreen, Mathf.Min(CardView.MinIconUnits, CardView.MaxIconCardUnits * scale) - 0.01f, icon.name);
                    Assert.LessOrEqual(icon.rectTransform.rect.width, CardView.MaxIconCardUnits + 0.01f, "never bigger than the cap");
                }
            }
            finally { Object.DestroyImmediate(host); }
        }

        [Test]
        public void ASmallFaceKeepsItsIconsInsideTheCardAndTheTypeNameKeepsClearOfThem()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<CardView>("Assets/Prefabs/Card.prefab");
            var host = new GameObject("Host", typeof(RectTransform));
            try
            {
                var view = Object.Instantiate(prefab, host.transform);
                view.transform.localScale = Vector3.one * 0.24f;   // a zone of a phone board
                view.Show(Monster(), true);
                var card = new Rect(-0.05f, -0.05f, CardLayout.CardWidth + 0.1f, CardLayout.CardHeight + 0.1f);
                var attribute = Local(view, view.AttributeIconImage);
                var type = Local(view, view.TypeIconImage);
                Assert.IsTrue(card.Contains(attribute.min) && card.Contains(attribute.max), $"attribute {attribute}");
                Assert.IsTrue(card.Contains(type.min) && card.Contains(type.max), $"type {type}");
                Assert.IsFalse(attribute.Overlaps(type), "the two icons do not overlap");
                var line = Local(view, view.GetComponentsInChildren<TMPro.TextMeshProUGUI>(true).First(t => t.name == "TypeLine").rectTransform);
                Assert.LessOrEqual(line.xMax, type.xMin + 0.01f, "the type name ends before the type icon");
            }
            finally { Object.DestroyImmediate(host); }
        }

        // ---- the subtype icon of a spell / trap face

        [Test]
        public void EverySubtypeIconExistsAndASpellFaceShowsOneInTheGemCircle()
        {
            foreach (string name in new[] { "Normal", "Quick", "Counter", "Equip", "Field", "Continuous", "Ritual" })
                Assert.IsNotNull(CardDatabase.GetIcon("Subtypes/" + name), name);
            var prefab = AssetDatabase.LoadAssetAtPath<CardView>("Assets/Prefabs/Card.prefab");
            var host = new GameObject("Host", typeof(RectTransform));
            try
            {
                var view = Object.Instantiate(prefab, host.transform);
                view.transform.localScale = Vector3.one * 0.5f;
                foreach (var card in DeckCatalog.Pool.Select(d => CardFactory.FromCode(d.image_code)).Where(c => c != null && c.Kind != CardKind.Monster).Take(300))
                {
                    string expected = CardText.SubtypeIcon(card);
                    Assert.IsNotNull(expected, card.Code);
                    view.Show(card, true);
                    Assert.IsTrue(view.AttributeIconImage.gameObject.activeSelf, card.Code);
                    Assert.AreSame(CardDatabase.GetIcon(expected), view.AttributeIconImage.sprite, card.Code);
                }
                Assert.IsNull(CardText.SubtypeIcon(Monster()), "a monster keeps its attribute");
            }
            finally { Object.DestroyImmediate(host); }
        }

        // A rect in the card's own 300 x 436 units, from the top-left.
        private static Rect Local(CardView view, Graphic graphic) => Local(view, graphic.rectTransform);

        private static Rect Local(CardView view, RectTransform rt)
        {
            var content = (RectTransform)view.transform;
            var corners = new Vector3[4];
            rt.GetWorldCorners(corners);
            var min = content.InverseTransformPoint(corners[0]);
            var max = content.InverseTransformPoint(corners[2]);
            float w = CardLayout.CardWidth, h = CardLayout.CardHeight;
            return Rect.MinMaxRect(min.x + w / 2, h / 2 - max.y, max.x + w / 2, h / 2 - min.y);
        }

        // ---- the card viewer

        [TestCase(false)]
        [TestCase(true)]
        public void InTheCardViewerTheIconsAreAtLeast22Units(bool phone)   // (c6ecbdf8: the viewer's icons are 70% of its 32-unit type line, 22.4)
        {
            using (var rig = new HudRig(phone ? 1280 : 1920, phone ? 720 : 1080, false, phone))
            {
                var panel = new CardViewerPanel(rig.Root, phone, 20, 20, HudView.LeftWidth - 2 * 12, 600);
                panel.Show(DuelController.CardInfo(Monster(), "CARD", Color.white, null));
                foreach (string name in new[] { "SubtypeIcon", "TypeIcon" })
                {
                    var icon = panel.Root.GetComponentsInChildren<RectTransform>(false).First(r => r.name == name);
                    var rect = rig.InRoot(icon);
                    Assert.GreaterOrEqual(rect.width, 22f - 0.01f, name);
                    Assert.GreaterOrEqual(rect.height, 22f - 0.01f, name);
                }
                var type = rig.InRoot(panel.Root.GetComponentsInChildren<RectTransform>(true).First(r => r.name == "TypeLine"));
                var levels = rig.InRoot(panel.Root.GetComponentsInChildren<RectTransform>(true).First(r => r.name == "Levels"));
                var art = rig.InRoot(panel.Root.GetComponentsInChildren<RectTransform>(true).First(r => r.name == "Art"));
                foreach (string name in new[] { "SubtypeIcon", "TypeIcon" })
                {
                    var icon = rig.InRoot(panel.Root.GetComponentsInChildren<RectTransform>(false).First(r => r.name == name));
                    Assert.IsFalse(icon.Overlaps(levels), name + " and the level diamonds");
                    Assert.IsFalse(icon.Overlaps(art), name + " and the picture");
                    Assert.IsFalse(icon.Overlaps(type), name + " and the type name");
                }
            }
        }

        // ---- the deck builder details

        [Test]
        public void InTheDeckBuilderDetailsTheIconsAreAtLeast28UnitsAndTheNameKeepsClearOfThem()
        {
            using (var screens = new ScreenCoverageTests.Screens(1920, 1080, false, false))
            {
                var view = new DeckBuilderView(screens.Screen, _ => { }, screens.Decks.LoadAll().First(d => d.name == "My Jad").id, screens.Decks, picture: card => null);
                // (deck first, 2026-11-22: SelectIndex walks the deck grid, so the cards are picked by code)
                var monster = view.Model.Pool.Results.FirstOrDefault(c => c.IsMonster && c.Data.stats != null && !string.IsNullOrEmpty(c.Data.stats.attribute) && !string.IsNullOrEmpty(c.Data.stats.monster_type));
                Assert.IsNotNull(monster);
                view.SelectCard(monster.Code);
                foreach (var icon in new[] { view.DetailAttributeIcon, view.DetailTypeIcon })
                {
                    Assert.IsTrue(icon.gameObject.activeSelf, icon.name);
                    var rect = screens.Rig.InRoot(icon.rectTransform);
                    Assert.GreaterOrEqual(rect.width, DeckBuilderView.IconSize * view.Layout.K - 0.01f, icon.name);
                    Assert.IsNotNull(icon.sprite);
                }
                var name = screens.Rig.InRoot(view.DetailName.rectTransform);
                Assert.LessOrEqual(name.xMax, screens.Rig.InRoot(view.DetailTypeIcon.rectTransform).xMin + 0.01f, "the name ends before the icons");

                view.SelectCard(view.Model.Pool.Results.First(c => !c.IsMonster).Code);
                Assert.IsTrue(view.DetailAttributeIcon.gameObject.activeSelf, "a spell or trap shows its SPELL / TRAP icon");
                Assert.IsFalse(view.DetailTypeIcon.gameObject.activeSelf, "and has no monster type");
            }
        }
    }
}

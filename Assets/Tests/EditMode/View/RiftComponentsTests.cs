using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace DuelChaos.View.Tests
{
    // The shared rift look: the chamfered sprite, the card, and the logo's rift line. Static pictures made once.
    public class RiftComponentsTests
    {
        private static Color32 At(Sprite sprite, int x, int y)
        {
            var texture = sprite.texture;
            return texture.GetPixels32()[y * texture.width + x];
        }

        [Test]
        public void TheChamferCutsTheTopLeftAndTheBottomRightCornerAndKeepsTheOtherTwo()
        {
            var sprite = UiSprites.Chamfer(UiTheme.ChamferPanel, false);
            int last = sprite.texture.width - 1;   // (the texture's y runs up: the top is y = last)
            Assert.Less(At(sprite, 0, last).a, 10, "top-left is cut");
            Assert.Less(At(sprite, last, 0).a, 10, "bottom-right is cut");
            Assert.Greater(At(sprite, last - 3, last - 3).a, 240, "top-right is kept");
            Assert.Greater(At(sprite, 3, 3).a, 240, "bottom-left is kept");
            Assert.Greater(At(sprite, 0, last / 2).a, 240, "the edges are straight");
            Assert.Greater(At(sprite, last / 2, last / 2).a, 240, "solid in the middle");
        }

        [Test]
        public void TheChamferRingIsHollowAndKeepsItsEdge()
        {
            var ring = UiSprites.Chamfer(UiTheme.ChamferPanel, true);
            int last = ring.texture.width - 1;
            Assert.Less(At(ring, last / 2, last / 2).a, 10, "hollow");
            Assert.Greater(At(ring, 0, last / 2).a, 200, "left edge");
            Assert.Greater(At(ring, last / 2, last).a, 200, "top edge");
            Assert.Less(At(ring, 0, last).a, 10, "the cut corner has no edge pixel at its tip");
        }

        [Test]
        public void ASpriteIsMadeOnceForACutAndAKind()
        {
            Assert.AreSame(UiSprites.Chamfer(10, true), UiSprites.Chamfer(10, true));
            Assert.AreNotSame(UiSprites.Chamfer(10, true), UiSprites.Chamfer(10, false));
            Assert.AreNotSame(UiSprites.Chamfer(10, true), UiSprites.Chamfer(16, true));
            Assert.AreSame(UiSprites.RiftLineTile(), UiSprites.RiftLineTile());
        }

        [Test]
        public void TheRiftLineTileHasOrangeAboveTheLineTealBelowItAndRepeatsWithoutAStep()
        {
            var tile = UiSprites.RiftLineTile();
            Assert.AreEqual(TextureWrapMode.Repeat, tile.texture.wrapMode);
            Assert.AreEqual(UiSprites.RiftLineWidth, tile.texture.width);
            Assert.AreEqual(UiSprites.RiftLineHeight, tile.texture.height);
            var above = At(tile, 32, 9);
            var below = At(tile, 32, 2);
            Assert.Greater(above.r, above.b, "orange glow above");
            Assert.Greater(below.b, below.r, "teal glow below");
            int StrongestRow(int x) => Enumerable.Range(0, UiSprites.RiftLineHeight).OrderByDescending(y => At(tile, x, y).a).First();
            Assert.LessOrEqual(Mathf.Abs(StrongestRow(0) - StrongestRow(UiSprites.RiftLineWidth - 1)), 1, "the line leaves and enters at the same height");
        }

        [Test]
        public void APanelAndAButtonAreRoundedAChipIsRounderAndOnlyABannerIsChamfered()
        {
            using (var s = new ScreenCoverageTests.Screens(1280, 720, false, false))
            {
                Assert.AreSame(UiSprites.Ring(UiTheme.RadiusPanel), Ui.Box(s.Screen, "Panel", Color.black, Color.white).sprite);
                Assert.AreSame(UiSprites.Ring(UiTheme.RadiusButton), Ui.Button(s.Screen, "Button", "OK", ButtonStyle.Primary, null).GetComponent<Image>().sprite);
                Assert.AreSame(UiSprites.Ring(UiTheme.RadiusChip), Ui.Box(s.Screen, "Chip", Color.black, Color.white, PanelKind.Chip).sprite);
                Assert.AreSame(UiSprites.Chamfer(UiTheme.ChamferPanel, true), Ui.Box(s.Screen, "Banner", Color.black, Color.white, PanelKind.Glass, 0, 0, chamfer: true).sprite);
            }
        }

        [Test]
        public void ACardHasItsDepthPlateBelowItAndItsFaceIsTheClickTarget()
        {
            using (var s = new ScreenCoverageTests.Screens(1280, 720, false, false))
            {
                var card = Ui.Card(s.Screen, "Card", "Row_x", depth: 4);
                Assert.AreEqual("Row_x", card.Face.name);
                Assert.IsTrue(card.Face.raycastTarget);
                Assert.IsFalse(card.Fill.raycastTarget);
                var depth = card.Root.Find("Depth").GetComponent<RectTransform>();
                Assert.AreEqual(-4, depth.offsetMin.y, "the plate hangs 4 units below the face");
                Assert.AreEqual(-4, depth.offsetMax.y);
                Assert.IsNotNull(card.Root.Find("Row_x/Fill/DecorRim"), "the light line on the inside of the top edge");
                Assert.IsNotNull(card.Root.Find("Row_x/Fill/DecorShadow"), "the soft shadow");
            }
        }
    }
}

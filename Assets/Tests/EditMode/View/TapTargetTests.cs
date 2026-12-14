using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace DuelChaos.View.Tests
{
    // Phase 2b part B: the gear button. On a phone it looks 40 units wide but takes a tap in a 64-unit square (about 6 mm on a 6.5" phone), a square that
    // covers no other control. The icon is a real gear drawn in code, not three bars.
    public class TapTargetTests
    {
        public const float MinTapTarget = 64f;

        // What a click can land on: the rectangle of a graphic that takes raycasts, grown by its raycastPadding (a negative padding grows it).
        private static Rect HitRect(HudRig rig, Graphic graphic)
        {
            var rect = rig.InRoot(graphic.rectTransform);
            var p = graphic.raycastPadding;   // left, bottom, right, top
            return Rect.MinMaxRect(rect.xMin + p.x, rect.yMin + p.y, rect.xMax - p.z, rect.yMax - p.w);
        }

        [TestCaseSource(typeof(CompactHudTests), nameof(CompactHudTests.CompactCases))]
        [Category("TapGear")]
        public void TheGearButtonOnAPhoneTakesATapInA64UnitSquareInsideTheScreen(int w, int h, bool notch, bool compact)
        {
            using (var rig = new HudRig(w, h, notch, compact))
            {
                var hit = HitRect(rig, rig.Hud.GearButton.targetGraphic);
                Assert.GreaterOrEqual(hit.width, MinTapTarget - 0.01f, "hit width");
                Assert.GreaterOrEqual(hit.height, MinTapTarget - 0.01f, "hit height");
                var screen = rig.Root.rect;
                Assert.GreaterOrEqual(hit.xMin, screen.xMin - 0.01f, "inside the safe area, left");
                Assert.GreaterOrEqual(hit.yMin, screen.yMin - 0.01f, "inside the safe area, bottom");
                Assert.LessOrEqual(hit.xMax, screen.xMax + 0.01f, "inside the safe area, right");
                Assert.LessOrEqual(hit.yMax, screen.yMax + 0.01f, "inside the safe area, top");
            }
        }

        [TestCaseSource(typeof(CompactHudTests), nameof(CompactHudTests.CompactCases))]
        [Category("TapGear")]
        public void TheGearHitSquareCoversNoOtherControlOnAPhone(int w, int h, bool notch, bool compact)
        {
            using (var rig = new HudRig(w, h, notch, compact))
            {
                var gear = rig.Hud.GearButton;
                var hit = HitRect(rig, gear.targetGraphic);
                var problems = new List<string>();
                foreach (var graphic in rig.Root.GetComponentsInChildren<Graphic>(false))
                {
                    if (!graphic.raycastTarget || graphic.transform.IsChildOf(gear.transform)) continue;
                    var other = HitRect(rig, graphic);
                    if (other.Overlaps(hit)) problems.Add($"{graphic.name} {other} lies under the gear's hit square {hit}");
                }
                Assert.IsEmpty(problems, string.Join("\n", problems));
            }
        }

        [Test]
        [Category("TapGear")]
        public void TheGearButtonKeepsItsFortyUnitLookOnAPhone()
        {
            using (var rig = new HudRig(1280, 720, false, true))
            {
                var look = rig.InRoot((RectTransform)rig.Hud.GearButton.transform);
                Assert.AreEqual(40f, look.width, 0.01f);
                Assert.AreEqual(40f, look.height, 0.01f);
            }
        }

        [Test]
        [Category("TapGear")]
        public void TheDesktopGearHasNoPaddingAndKeepsItsSize()
        {
            using (var rig = new HudRig(1920, 1080, false, false))
            {
                var gear = rig.Hud.GearButton;
                Assert.AreEqual(Vector4.zero, gear.targetGraphic.raycastPadding, "a mouse needs no bigger target");
                Assert.AreEqual(40f, rig.InRoot((RectTransform)gear.transform).width, 0.01f);
            }
        }

        // ---- the gear glyph ----

        [Test]
        [Category("TapGlyph")]
        public void TheGearSpriteIsAToothedRingWithAHole()
        {
            var sprite = UiSprites.Gear();
            Assert.IsNotNull(sprite, "UiSprites.Gear");
            var texture = sprite.texture;
            Assert.IsTrue(texture.isReadable);
            int size = texture.width, c = size / 2;
            float unit = size / 64f;   // the shape is drawn on a 64 grid: a hole of 10, a body of 20, teeth to 28
            Color At(float dx, float dy) => texture.GetPixel(Mathf.RoundToInt(c + dx * unit), Mathf.RoundToInt(c + dy * unit));
            Assert.Less(At(0, 0).a, 0.1f, "the hole");
            Assert.Greater(At(15, 0).a, 0.9f, "the body");
            Assert.Greater(At(24, 0).a, 0.9f, "a tooth (0 degrees)");
            float s = Mathf.Sin(22.5f * Mathf.Deg2Rad), k = Mathf.Cos(22.5f * Mathf.Deg2Rad);
            Assert.Less(At(24 * k, 24 * s).a, 0.1f, "the gap between two teeth (22.5 degrees)");
            Assert.Greater(At(24 * Mathf.Cos(45 * Mathf.Deg2Rad), 24 * Mathf.Sin(45 * Mathf.Deg2Rad)).a, 0.9f, "the next tooth (45 degrees)");
            Assert.Less(texture.GetPixel(0, 0).a, 0.1f, "the corner");
        }

        [TestCase(true)]
        [TestCase(false)]
        [Category("TapGlyph")]
        public void TheGearButtonShowsTheGearSpriteNotThreeBars(bool compact)
        {
            using (var rig = new HudRig(compact ? 1280 : 1920, compact ? 720 : 1080, false, compact))
            {
                var images = rig.Hud.GearButton.GetComponentsInChildren<Image>(true);
                Assert.IsFalse(images.Any(i => i.name == "Bar"), "the three bars of the old menu icon are gone");
                var gear = images.FirstOrDefault(i => i.name == "Gear");
                Assert.IsNotNull(gear, "a child named Gear");
                Assert.AreSame(UiSprites.Gear(), gear.sprite);
                Assert.IsFalse(gear.raycastTarget, "the button takes the click, not the picture");
            }
        }
    }
}

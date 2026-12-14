using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using DuelChaos.Engine;
using NUnit.Framework;

namespace DuelChaos.View.Tests
{
    // The fingerprint of the in-game card set: two machines with a different cards.json would build different duels, so the host refuses them at join.
    public class CatalogFingerprintTests
    {
        private static CardData Card(string code, string name, string text = "t", int atk = 1000, EffectSpec[] effects = null) => new CardData
        {
            image_code = code, name = name, description = text, image = "Assets/x/" + code + ".jpg", thumbnail = "Assets/x/t" + code,
            stats = new CardStats { category = "Monster", card_type = "Warrior / Effect", attribute = "EARTH", level = 4, atk = atk, def = 1200, monster_kind = "Effect", monster_type = "Warrior" },
            effects = effects,
        };

        private static List<CardData> Set() => new List<CardData> { Card("AAA001", "Alpha"), Card("BBB002", "Beta"), Card("CCC003", "Gamma") };

        [Test]
        public void TheSameCardsInAnyOrderGiveTheSameFingerprint()
        {
            var forward = Set();
            var backward = Set();
            backward.Reverse();
            Assert.AreEqual(CatalogFingerprint.Of(forward), CatalogFingerprint.Of(backward));
        }

        [Test]
        public void LineEndingsInTheTextDoNotChangeIt()
        {
            var unix = Set(); unix[0].description = "one\ntwo";
            var windows = Set(); windows[0].description = "one\r\ntwo";
            var oldMac = Set(); oldMac[0].description = "one\rtwo";
            Assert.AreEqual(CatalogFingerprint.Of(unix), CatalogFingerprint.Of(windows));
            Assert.AreEqual(CatalogFingerprint.Of(unix), CatalogFingerprint.Of(oldMac));
        }

        [Test]
        public void PicturesDoNotChangeItBecauseTheyDoNotChangeAnyDuel()
        {
            var other = Set();
            other[1].image = "Assets/elsewhere/b.png"; other[1].thumbnail = "x";
            Assert.AreEqual(CatalogFingerprint.Of(Set()), CatalogFingerprint.Of(other));
        }

        [Test]
        public void ChangingWhatADuelUsesChangesIt()
        {
            string baseline = CatalogFingerprint.Of(Set());
            var renamed = Set(); renamed[1].name = "Beta2";
            var stronger = Set(); stronger[2].stats.atk = 1001;
            var retexted = Set(); retexted[0].description = "t.";
            var recoded = Set(); recoded[0].image_code = "AAA009";
            var withEffect = Set(); withEffect[0].effects = new[] { new EffectSpec { block = "ChangeLife", amount = 500 } };
            var effectChanged = Set(); effectChanged[0].effects = new[] { new EffectSpec { block = "ChangeLife", amount = 501 } };
            var extra = Set(); extra.Add(Card("DDD004", "Delta"));
            var fewer = Set(); fewer.RemoveAt(2);
            var all = new[] { renamed, stronger, retexted, recoded, withEffect, extra, fewer }.Select(CatalogFingerprint.Of).ToList();
            CollectionAssert.DoesNotContain(all, baseline);
            Assert.AreEqual(all.Count, all.Distinct().Count(), "each change gives its own fingerprint");
            Assert.AreNotEqual(CatalogFingerprint.Of(withEffect), CatalogFingerprint.Of(effectChanged));
        }

        // The expected value was computed by a separate script from the documented canonical text (not by this code), so it also proves that nothing
        // here depends on the machine: the same under any culture, with no effects (their text comes from JsonUtility).
        [TestCase("en-US")]
        [TestCase("tr-TR")]
        [TestCase("de-DE")]
        [TestCase("ar-SA")]
        public void TheFingerprintOfAFixedCatalogueIsAKnownValueUnderAnyCulture(string culture)
        {
            var saved = CultureInfo.CurrentCulture;
            try
            {
                CultureInfo.CurrentCulture = new CultureInfo(culture);
                var cards = new List<CardData>
                {
                    new CardData { image_code = "BBB002", name = "Beta", description = "Line1\r\nLine2", stats = new CardStats { category = "Spell", card_type = "Spell (Normal)" } },
                    new CardData { image_code = "AAA001", name = "Alpha", description = "Text one", stats = new CardStats { category = "Monster", card_type = "Warrior / Effect", attribute = "EARTH", level = 4, atk = 1800, def = 1200, monster_kind = "Effect", monster_type = "Warrior" } },
                };
                Assert.AreEqual("14bcfdc630b9ad7a", CatalogFingerprint.Of(cards));
            }
            finally { CultureInfo.CurrentCulture = saved; }
        }

        [Test]
        public void TheFingerprintOfTheGamesOwnCatalogueIsStableAndTheOneOfTheInGameCards()
        {
            string first = CatalogFingerprint.Current;
            Assert.AreEqual(16, first.Length);
            Assert.IsTrue(first.All(Uri_IsHex), first);
            Assert.AreEqual(first, CatalogFingerprint.Current);
            Assert.AreEqual(first, CatalogFingerprint.Of(DeckCatalog.Pool));
            Assert.AreEqual(first, CatalogFingerprint.Of(DeckCatalog.Pool.Reverse()), "not dependent on the order of cards.json");
        }

        private static bool Uri_IsHex(char c) => (c >= '0' && c <= '9') || (c >= 'a' && c <= 'f');
    }
}

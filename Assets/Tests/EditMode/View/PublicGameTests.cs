using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace DuelChaos.View.Tests
{
    // The public copy plays with no server, no account and no sound: the starter decks ship and are copied in when missing, every sound event is silent,
    // the Card Lab is in every build, and a 2v2 table may seat the same deck twice.
    public class PublicGameTests
    {
        [Test]
        public void NoSoundShips_SoEveryAudioEventIsSilent()
        {
            Assert.IsNull(Resources.Load<AudioLibraryData>("AudioLibraryData"), "no audio library: AudioLibrary.Play finds no clip for any event");
            Assert.IsEmpty(AssetDatabase.FindAssets("t:AudioClip", new[] { "Assets" }), "no audio clip in the project");
        }

        [Test]
        public void ThreeStarterDecksShip_EachLegal()
        {
            var decks = BuiltInDecks.All();
            CollectionAssert.AreEqual(new[] { "Ground", "Sky", "Tide" }, decks.Select(d => d.name).ToArray());
            foreach (var deck in decks)
                Assert.IsEmpty(DeckCatalog.Problems(deck), deck.name);
        }

        [Test]
        public void EveryLaunchCopiesAMissingStarterDeck_AndKeepsThePlayersOwnDecks()
        {
            string folder = Path.Combine(Path.GetTempPath(), "duelchaos-starters-" + System.Guid.NewGuid().ToString("N"));
            try
            {
                BuiltInDecks.InstallMissing(folder);
                var store = new DeckStore(folder);
                CollectionAssert.AreEquivalent(new[] { "Ground", "Sky", "Tide" }, store.LoadAll().Select(d => d.name).ToArray(), "no folder yet");

                foreach (string file in Directory.GetFiles(folder)) File.Delete(file);   // the player deleted every deck
                BuiltInDecks.InstallMissing(folder);
                Assert.AreEqual(3, store.FileCount, "a deleted starter deck comes back");
            }
            finally
            {
                if (Directory.Exists(folder)) Directory.Delete(folder, true);
            }
        }

        [Test]
        public void AnExistingFolderWithAnotherDeck_StillGetsTheStarterDecks_AndKeepsItsDeck()
        {
            string folder = Path.Combine(Path.GetTempPath(), "duelchaos-starters-" + System.Guid.NewGuid().ToString("N"));
            try
            {
                var store = new DeckStore(folder);
                Assert.AreEqual("", store.Save(new SavedDeck { id = "mine", name = "My deck", main = new System.Collections.Generic.List<string> { "N01" } }));
                var sky = BuiltInDecks.All().First(d => d.name == "Sky");
                Assert.AreEqual("", store.Save(new SavedDeck { id = sky.id, name = "Sky, changed", main = new System.Collections.Generic.List<string> { "N02" } }));

                BuiltInDecks.InstallMissing(folder);

                var names = store.LoadAll().Select(d => d.name).ToArray();
                CollectionAssert.AreEquivalent(new[] { "My deck", "Ground", "Sky, changed", "Tide" }, names, "a starter deck the player changed is not overwritten");
            }
            finally
            {
                if (Directory.Exists(folder)) Directory.Delete(folder, true);
            }
        }

        [Test]
        public void ATwoVsTwoTable_MaySeatTheSameDeckTwice()
        {
            var setup = SmokeDecks.Setup(4);
            Assert.IsEmpty(setup.Problems());
            CollectionAssert.AreEqual(SmokeDecks.Main(0), SmokeDecks.Main(3), "seats 1 and 4 play the same starter deck");
        }

        [Test]
        public void TheCardLabIsInEveryBuild()
        {
            var release = StartRows.For(false, false).Select(r => r.Id).ToList();
            CollectionAssert.Contains(release, StartRows.Lab);
            CollectionAssert.Contains(release, StartRows.TagLab);
        }
    }
}

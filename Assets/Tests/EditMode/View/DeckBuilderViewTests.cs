using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using PrimeTween;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DuelChaos.View.Tests
{
    // The deck builder screen (deck first, 2026-11-22): the top bar and the two panels, the one grid (each group of the deck with a minus on each card, then its
    // vault of spare owned copies with a plus on each), the filter bar, the details, the drop-downs and dialogs, the keyboard, every screen shape, and no garbage
    // while idle or scrolling. What the builder DECIDES is in DeckBuilderModelTests; the layout numbers are in DeckBuilderCompactLayoutTests.
    public class DeckBuilderViewTests
    {
        private static Sprite fake;
        private static Sprite Fake => fake != null ? fake : fake = Sprite.Create(new Texture2D(4, 4), new Rect(0, 0, 4, 4), Vector2.one / 2);
        private static Sprite NoPicture(PoolCard card) => null;
        private static Sprite SomePicture(PoolCard card) => Fake;

        private sealed class Session : IDisposable
        {
            public readonly ScreenCoverageTests.Screens Screens;
            public readonly DeckBuilderView View;
            public readonly DeckStore Store;
            public readonly List<DuelMode> Chosen = new List<DuelMode>();
            public string Clipboard = "";

            public Session(string deckName = "My Jad", int w = 1920, int h = 1080, bool notch = false, Func<PoolCard, Sprite> picture = null, bool compact = false)
            {
                Screens = new ScreenCoverageTests.Screens(w, h, notch, compact);
                ResponseSettings.ResetForTests();
                StartScreens.DeckNotices.Clear();
                Store = Screens.Decks;
                string id = Store.LoadAll().First(d => d.name == (deckName ?? "My Jad")).id;
                View = new DeckBuilderView(Screens.Screen, Chosen.Add, id, Store, picture: picture ?? NoPicture);
                View.ReadClipboard = () => Clipboard;
                View.WriteClipboard = text => Clipboard = text;
                Settle();
            }

            public RectTransform Root => Screens.Screen;
            public void Settle()
            {
                foreach (var group in Root.GetComponentsInChildren<CanvasGroup>(true)) Tween.CompleteAll(group);
                foreach (var rect in Root.GetComponentsInChildren<RectTransform>(true)) Tween.CompleteAll(rect);
            }

            public Transform Scope => Root.Find("DeckBuilder") ?? Root;
            public bool Has(string name) => Scope.GetComponentsInChildren<RectTransform>(false).Any(r => r.name == name);
            public RectTransform Rect(string name) => Scope.GetComponentsInChildren<RectTransform>(true).First(r => r.name == name);
            public TextMeshProUGUI Text(string name) => Scope.GetComponentsInChildren<TextMeshProUGUI>(true).First(t => t.name == name);
            public TextMeshProUGUI ActiveText(string name) => Scope.GetComponentsInChildren<TextMeshProUGUI>(false).FirstOrDefault(t => t.name == name);
            public Button Button(string name) => Scope.GetComponentsInChildren<Button>(true).First(b => b.name == name);
            public string Label(string name) => Button(name).GetComponentInChildren<TextMeshProUGUI>().text;
            public ButtonInfo Info(string name) => Button(name).GetComponent<ButtonInfo>();
            public void Click(string name) { Button(name).onClick.Invoke(); Settle(); }
            public void Type(string text) { Scope.GetComponentInChildren<TMP_InputField>(true).text = text; Settle(); }
            public void Dispose() { Screens.Dispose(); }
        }

        private static string FirstCode(Func<PoolCard, bool> pick) => DeckCatalog.Pool.Select(d => new PoolCard(d)).First(pick).Code;

        // The entry indexes of the cards (not the group headers) of the grid, and of its vault cards only.
        private static int[] DeckCards(Session s) => Enumerable.Range(0, s.View.Model.Entries.Count).Where(i => !s.View.Model.Entries[i].IsHeader).ToArray();
        private static int[] VaultCards(Session s) => Enumerable.Range(0, s.View.Model.Entries.Count).Where(i => !s.View.Model.Entries[i].IsHeader && s.View.Model.Entries[i].IsVault).ToArray();

        private static TextMeshProUGUI InCell(RectTransform cell, string name) => cell.GetComponentsInChildren<TextMeshProUGUI>(true).First(t => t.name == name);
        private static void TapCell(RectTransform cell) => cell.GetComponentsInChildren<Button>(true).First(b => b.name == "Tap").onClick.Invoke();

        // ---- structure ----

        [Test]
        public void TheScreenHasTheTopBarTheDeckPanelAndTheDetailsAndNoSecondScreenForAdding()
        {
            using (var s = new Session())
            {
                foreach (var name in new[] { "MenuButton", "DeckDropdown", "MainChip", "UndoButton", "CopyButton", "PasteButton", "DeleteButton", "Saved",
                                              "DeckPanel", "DetailsPanel", "SearchField", "AddButton", "RemoveButton", "ClearButton", "SortDropdown" })
                    Assert.IsTrue(s.Has(name), name);
                Assert.IsFalse(s.Scope.GetComponentsInChildren<RectTransform>(true).Any(r => r.name == "PoolPanel" || r.name == "AddCardsButton"), "the vault replaces the drawer");
                Assert.AreEqual(s.View.Layout.DeckPanel.width, s.Rect("DeckPanel").rect.width, 0.5f);
                Assert.AreEqual(s.View.Layout.DetailsPanel.width, s.Rect("DetailsPanel").rect.width, 0.5f);
                Assert.AreEqual("Back", s.Label("MenuButton"));
                foreach (var label in new[] { "Undo", "Copy", "Paste", "Delete" })
                    Assert.IsTrue(s.Scope.GetComponentsInChildren<Button>(true).Any(b => b.GetComponentInChildren<TextMeshProUGUI>().text == label), label);
                Assert.AreEqual("Search cards", s.Scope.GetComponentInChildren<TMP_InputField>(true).placeholder.GetComponent<TMP_Text>().text);
            }
        }

        [Test]
        public void TheFilterBarHasTheFiveChipsTheDropDownsAndTheCounts()
        {
            using (var s = new Session())
            {
                CollectionAssert.AreEqual(new[] { "All", "Monsters", "Spells", "Traps", "Fusion" }, new[] { "Chip_All", "Chip_Monsters", "Chip_Spells", "Chip_Traps", "Chip_Fusion" }.Select(s.Label));
                Assert.AreEqual("Level", s.Label("LevelDropdown"));
                Assert.AreEqual("Attribute", s.Label("AttributeDropdown"));
                Assert.AreEqual("Type", s.Label("TypeDropdown"));
                Assert.AreEqual("ATK", s.Label("AttackDropdown"));
                StringAssert.StartsWith("Sort", s.Label("SortDropdown"));
                Assert.AreEqual("My Jad", s.Label("DeckDropdown"));
                int main = s.View.Model.Edit.MainCount;
                Assert.AreEqual($"{main}/60", s.Rect("MainChip").GetComponentInChildren<TextMeshProUGUI>().text);
                Assert.AreEqual($"Showing {s.View.Model.DeckCards} of {s.View.Model.DeckCards}", s.Text("Showing").text, "it counts the deck's cards");
            }
        }

        // ---- the deck grid ----

        [Test]
        public void TheDeckGridShowsTheGroupsTheCardsAndOnlyTheCellsInView()
        {
            using (var s = new Session())
            {
                var entries = s.View.Model.Entries;
                Assert.IsTrue(entries[0].IsHeader);
                var grid = s.View.DeckGrid;
                Assert.Greater(grid.LiveCells, 0);
                foreach (int i in DeckCards(s).Take(3)) Assert.IsNotNull(grid.CellOf(i), "card " + i);
                Assert.IsNull(grid.CellOf(0), "a header is not a card cell");
                int headers = s.Scope.GetComponentsInChildren<RectTransform>(false).Count(r => r.name.StartsWith("Header") && r.gameObject.activeInHierarchy);
                Assert.GreaterOrEqual(headers, 1, "the Monsters header");
            }
        }

        [Test]
        public void ACardOfTheDeckShowsItsNameTheCountBadgeAndAMinus()
        {
            using (var s = new Session("Half deck"))
            {
                var grid = s.View.DeckGrid;
                int first = DeckCards(s)[0];
                var entry = s.View.Model.Entries[first];
                var cell = grid.CellOf(first);
                Assert.AreEqual(entry.Text, InCell(cell, "Name").text);
                Assert.AreEqual($"x{entry.Count}", grid.BadgeOf(first));
                Assert.IsNotNull(grid.ActionOf(first), "the minus");
                int copies = s.View.Model.Edit.Copies(entry.Text);
                grid.ActionOf(first).onClick.Invoke();
                Assert.AreEqual(copies - 1, s.View.Model.Edit.Copies(entry.Text), "the minus takes one copy out");
            }
        }

        [Test]
        public void ACardWithoutAPictureGetsAFramedFaceAndACardWithOneGetsItsThumbnail()
        {
            using (var plain = new Session(picture: NoPicture))
            {
                int first = DeckCards(plain)[0];
                Assert.IsFalse(plain.View.DeckGrid.ShowsPicture(first));
                var face = plain.View.DeckGrid.CellOf(first).GetComponentsInChildren<Image>(true).First(i => i.name == "Face");
                Assert.AreEqual(Ui.Theme.Layout.Get(plain.View.Model.Entries[first].Frame).C2, face.color, "the colour of the frame");
            }
            using (var pictured = new Session(picture: SomePicture))
            {
                int first = DeckCards(pictured)[0];
                Assert.IsTrue(pictured.View.DeckGrid.ShowsPicture(first));
                Assert.AreSame(Fake, pictured.View.DeckGrid.CellOf(first).GetComponentsInChildren<Image>(true).First(i => i.name == "Thumb").sprite);
            }
        }

        // ---- the vaults ----

        [Test]
        public void EachGroupOfTheDeckIsFollowedByItsVaultOfSpareOwnedCopies()
        {
            using (var s = new Session("Half deck"))
            {
                var entries = s.View.Model.Entries;
                var headers = entries.Where(e => e.IsHeader).Select(e => e.Text.Substring(0, e.Text.LastIndexOf("  ", StringComparison.Ordinal))).ToList();
                var order = new[] { "Monsters", "Monster vault", "Spells", "Spell vault", "Traps", "Trap vault", "Extra deck", "Extra vault" };
                CollectionAssert.AreEqual(order.Where(headers.Contains), headers, "each group, then its vault");
                Assert.IsTrue(headers.Contains("Monster vault"));
                for (int i = 0; i < entries.Count; i++)
                {
                    if (entries[i].IsHeader) { Assert.IsTrue(i + 1 < entries.Count && !entries[i + 1].IsHeader, entries[i].Text + ": an empty group or vault has no header"); continue; }
                    if (!entries[i].IsVault) continue;
                    Assert.AreEqual(3 - s.View.Model.Edit.CopiesOfCode(entries[i].Code), entries[i].Count, entries[i].Text + ": the copies not in the deck");
                }
                Assert.IsFalse(entries.Any(e => e.IsVault && !e.IsHeader && e.Count == 0), "a card with no spare copy is not in the vault");
            }
        }

        [Test]
        public void ThePlusOfAVaultCardMovesOneCopyUpAndTheMinusOfADeckCardMovesItBackDown()
        {
            using (var s = new Session("Half deck"))
            {
                var model = s.View.Model;
                int at = VaultCards(s).First(i => model.Edit.CopiesOfCode(model.Entries[i].Code) == 0 && !DeckCatalog.IsExtra(model.Entries[i].Code));
                string code = model.Entries[at].Code;
                int main = model.Edit.MainCount;
                s.View.DeckGrid.EnsureVisible(at);
                s.View.DeckGrid.ActionOf(at).onClick.Invoke();
                Assert.AreEqual(main + 1, model.Edit.MainCount, "the plus adds a copy");
                Assert.AreEqual(1, model.Edit.CopiesOfCode(code));
                int inDeck = model.Entries.ToList().FindIndex(e => !e.IsHeader && !e.IsVault && e.Code == code);
                Assert.GreaterOrEqual(inDeck, 0, "the card is in its deck group now");
                Assert.AreEqual(2, model.Entries.First(e => e.IsVault && e.Code == code).Count, "and its vault keeps the other two");
                s.View.DeckGrid.EnsureVisible(inDeck);
                s.View.DeckGrid.ActionOf(inDeck).onClick.Invoke();
                Assert.AreEqual(main, model.Edit.MainCount, "the minus takes it out");
                Assert.AreEqual(3, model.Entries.First(e => e.IsVault && e.Code == code).Count, "back in the vault");
            }
        }

        [Test]
        public void TheFiltersApplyToTheVaultsToo()
        {
            using (var s = new Session())
            {
                s.Click("Chip_Traps");
                Assert.IsTrue(s.View.Model.Entries.Where(e => !e.IsHeader).All(e => e.Frame == CardFrame.Trap));
                Assert.IsTrue(s.View.Model.Entries.Any(e => e.IsVault && !e.IsHeader));
            }
        }

        [Test]
        public void OnlyTheVisibleCellsExistWhateverTheVaultSizeAndScrollingReusesThem()
        {
            using (var s = new Session())
            {
                var grid = s.View.DeckGrid;
                grid.SetScroll(0);
                Assert.Less(grid.LiveCells, 100);
                Assert.Greater(grid.LiveCells, 0);
                Assert.IsNull(grid.CellOf(s.View.Model.Entries.Count - 1));
                var before = s.Scope.GetComponentsInChildren<RectTransform>(true).Count(r => r.name.StartsWith("Cell"));
                float pitch = s.View.Layout.CellHeight + s.View.Layout.CellGap;
                grid.SetScroll(pitch * 40);
                Assert.AreEqual(before, s.Scope.GetComponentsInChildren<RectTransform>(true).Count(r => r.name.StartsWith("Cell")), "no cell is made or lost");
                int shown = Enumerable.Range(0, s.View.Model.Entries.Count).First(i => grid.CellOf(i) != null);
                Assert.AreEqual(s.View.Model.Entries[shown].Text, InCell(grid.CellOf(shown), "Name").text);
                grid.SetScroll(1e7f);
                Assert.IsNotNull(grid.CellOf(s.View.Model.Entries.Count - 1), "the end of the last vault is reachable");
            }
        }

        [Test]
        public void ACardWithoutAPictureInTheVaultKeepsTheFrameColour()
        {
            using (var s = new Session(picture: NoPicture))
            {
                int at = VaultCards(s)[0];
                s.View.DeckGrid.EnsureVisible(at);
                Assert.IsFalse(s.View.DeckGrid.ShowsPicture(at));
                var face = s.View.DeckGrid.CellOf(at).GetComponentsInChildren<Image>(true).First(i => i.name == "Face");
                Assert.AreEqual(Ui.Theme.Layout.Get(s.View.Model.Entries[at].Frame).C2, face.color);
            }
        }

        // ---- the details ----

        [Test]
        public void TheFirstCardOfTheDeckIsSelectedAndTheDetailsShowItsNameKindLevelAttributeAndWholeText()
        {
            using (var s = new Session())
            {
                var card = s.View.Model.Selected;
                Assert.AreEqual(card.Code, s.View.Model.Entries[DeckCards(s)[0]].Code);
                Assert.AreEqual(card.Name, s.View.DetailName.text);
                var chips = s.Scope.GetComponentsInChildren<TextMeshProUGUI>(false).Where(t => t.transform.parent.name.StartsWith("DetailChip")).Select(t => t.text).ToList();
                CollectionAssert.Contains(chips, "Lv " + card.Level);
                CollectionAssert.Contains(chips, card.Data.stats.attribute.ToUpperInvariant());
                StringAssert.Contains(card.Effect, s.Text("CardText").text);
                StringAssert.Contains("ATK " + card.Attack, s.Text("CardText").text);
            }
        }

        [Test]
        public void ATapOnACellSelectsItAndTheDetailsFollow()
        {
            using (var s = new Session())
            {
                var cards = DeckCards(s);
                TapCell(s.View.DeckGrid.CellOf(cards[2]));
                Assert.AreEqual(s.View.Model.Entries[cards[2]].Code, s.View.Model.SelectedCode);
                Assert.AreEqual(cards[2], s.View.SelectedIndex);
                Assert.AreEqual(s.View.Model.Entries[cards[2]].Text, s.View.DetailName.text);
                Assert.IsTrue(s.View.DeckGrid.IsSelectedCell(cards[2]));
                Assert.IsFalse(s.View.DeckGrid.IsSelectedCell(cards[0]));
            }
        }

        [Test]
        public void ASpellShowsItsTypeAsTheKindChipAndNoLevel()
        {
            using (var s = new Session())
            {
                s.View.SetChip(PoolChip.Spells);
                s.View.SelectIndex(0);
                var chips = s.Scope.GetComponentsInChildren<TextMeshProUGUI>(false).Where(t => t.transform.parent.name.StartsWith("DetailChip")).Select(t => t.text).ToList();
                Assert.AreEqual(1, chips.Count);
                StringAssert.StartsWith("Spell", chips[0]);
            }
        }

        [Test]
        public void AddAndRemoveChangeTheDeckTheCopiesLineAndTheCell()
        {
            using (var s = new Session("Half deck"))
            {
                string code = FirstCode(c => c.IsMonster && c.Frame != CardFrame.Fusion && s.View.Model.Edit.Copies(c.Name) == 0);
                s.View.SelectCard(code);
                s.Click("AddButton");
                Assert.AreEqual(11, s.View.Model.Edit.MainCount);
                Assert.AreEqual("In your deck: 1 of 3 copies", s.View.DetailCopies.text);
                Assert.AreEqual("11/60", s.Rect("MainChip").GetComponentInChildren<TextMeshProUGUI>().text);
                s.Click("RemoveButton");
                Assert.AreEqual(10, s.View.Model.Edit.MainCount);
                Assert.AreEqual("In your deck: 0 of 3 copies", s.View.DetailCopies.text);
                Assert.AreEqual(ButtonStyle.Disabled, s.Info("RemoveButton").Style, "nothing to remove");
            }
        }

        [Test]
        public void AtThreeCopiesAddIsDisabledAndAClickChangesNothing()
        {
            using (var s = new Session("Half deck"))
            {
                s.View.SelectCard(FirstCode(c => c.IsMonster && c.Frame != CardFrame.Fusion && s.View.Model.Edit.Copies(c.Name) == 0));
                for (int i = 0; i < 3; i++) s.Click("AddButton");
                Assert.AreEqual(ButtonStyle.Disabled, s.Info("AddButton").Style);
                Assert.AreEqual("In your deck: 3 of 3 copies", s.View.DetailCopies.text);
                Assert.AreEqual(DeckEditModel.CopiesReason, s.View.AddSelected());
                Assert.AreEqual(13, s.View.Model.Edit.MainCount);
            }
        }

        // ---- the deck panel ----

        [Test]
        public void ATapOnACardOfTheDeckAfterAScrollSelectsThatCard()
        {
            using (var s = new Session())
            {
                int index = DeckCards(s).Last();
                s.View.DeckGrid.EnsureVisible(index);
                var cell = s.View.DeckGrid.CellOf(index);
                Assert.IsNotNull(cell);
                TapCell(cell);
                Assert.AreEqual(s.View.Model.Entries[index].Code, s.View.Model.SelectedCode);
                Assert.AreEqual(DeckCatalog.NameOf(s.View.Model.SelectedCode), s.View.DetailName.text);
            }
        }

        [Test]
        public void AFortyLetterDeckNameIsShownOnTheButtonWithoutRunningOver()
        {
            using (var s = new Session())
            {
                string name = new string('W', DeckStore.MaxNameLength);
                s.View.Model.RenameDeck(name);
                s.View.BeginRename();
                s.View.Press(PoolKey.Back);
                Assert.AreEqual(DeckModal.None, s.View.Modal);
                var text = s.Button("DeckDropdown").GetComponentInChildren<TextMeshProUGUI>();
                Assert.AreEqual(TextOverflowModes.Ellipsis, text.overflowMode, "a name too wide ends in an ellipsis");
            }
        }

        // ---- the verdict and the saved state ----

        [Test]
        public void OnAPhoneTheVerdictAndTheExtraCountStandInTheDeckPanelBecauseTheTopBarHasNoRoomForTheChips()
        {
            using (var s = new Session("My Jad", 1280, 720, compact: true))
            {
                Assert.IsFalse(s.Rect("LegalChip").gameObject.activeSelf, "no chip in the phone's top bar");
                Assert.IsFalse(s.Rect("ExtraChip").gameObject.activeSelf, "no chip in the phone's top bar");
                StringAssert.StartsWith("Legal", s.Text("Reason").text);
                StringAssert.Contains($"/ {DuelChaos.Engine.DeckValidator.MaxExtra}", s.Text("ExtraLine").text);
            }
        }

        [Test]
        public void TheLegalChipSaysLegalForAGoodDeckAndNotLegalWithTheReasonInThePanelForADraft()
        {
            using (var s = new Session())
            {
                Assert.AreEqual("Legal", s.Text("Reason").text, "the verdict stands in the deck panel");
            }
            using (var s = new Session("Half deck"))
            {
                StringAssert.Contains("minimum is 40", s.Text("Reason").text);
                Assert.AreEqual(Ui.Theme.danger, s.Text("Reason").color);
            }
        }

        [Test]
        public void TheVerdictFollowsEveryChange()
        {
            using (var s = new Session())
            {
                s.View.SelectCard(s.View.Model.Entries.First(e => !e.IsHeader).Code);
                int main = s.View.Model.Edit.MainCount;
                for (int i = 0; i < main - 39; i++)
                {
                    var entry = s.View.Model.Entries.First(e => !e.IsHeader);
                    s.View.RemoveCode(entry.Code);
                }
                Assert.AreEqual("Not legal", s.Rect("LegalChip").GetComponentInChildren<TextMeshProUGUI>(true).text);
                s.Click("UndoButton");
                Assert.AreEqual("Legal", s.Rect("LegalChip").GetComponentInChildren<TextMeshProUGUI>(true).text);
            }
        }

        [Test]
        public void AFusionMonsterMakesTheExtraChipCountAndTheExtraGroupAppear()
        {
            using (var s = new Session())
            {
                s.View.SelectCard(FirstCode(c => c.Frame == CardFrame.Fusion));
                s.Click("AddButton");
                Assert.AreEqual("Extra 1 / 15", s.Rect("ExtraChip").GetComponentInChildren<TextMeshProUGUI>(true).text);
                Assert.IsTrue(s.View.Model.Entries.Any(e => e.IsHeader && e.Text.StartsWith("Extra deck")));
                StringAssert.Contains("1 / 15", s.Text("ExtraLine").text);
            }
        }

        [Test]
        public void UndoIsDisabledUntilThereIsAChangeAndTakesTheLastOneBack()
        {
            using (var s = new Session("Half deck"))
            {
                Assert.AreEqual(ButtonStyle.GhostOff, s.Info("UndoButton").Style);
                s.View.SelectCard(FirstCode(c => c.IsMonster && c.Frame != CardFrame.Fusion && s.View.Model.Edit.Copies(c.Name) == 0));
                s.Click("AddButton");
                Assert.AreEqual(ButtonStyle.Ghost, s.Info("UndoButton").Style);
                s.Click("UndoButton");
                Assert.AreEqual(10, s.View.Model.Edit.MainCount);
                Assert.AreEqual(ButtonStyle.GhostOff, s.Info("UndoButton").Style);
            }
        }

        [Test]
        public void SavedIsShownAfterEveryChange()
        {
            using (var s = new Session("Half deck"))
            {
                Assert.AreEqual("Saved", s.View.SavedText);
                s.View.SelectCard(FirstCode(c => c.IsMonster && c.Frame != CardFrame.Fusion && s.View.Model.Edit.Copies(c.Name) == 0));
                s.Click("AddButton");
                Assert.AreEqual("Saved", s.View.SavedText);
                Assert.AreEqual(Ui.Theme.muted, s.Text("Saved").color);
            }
        }

        // ---- copy, paste, delete ----

        [Test]
        public void CopyCodePutsTheDeckTextOnTheClipboardAndSaysCopied()
        {
            using (var s = new Session())
            {
                s.Click("CopyButton");
                Assert.AreEqual(s.View.Model.Export(), s.Clipboard);
                Assert.IsNotEmpty(s.Clipboard);
                Assert.AreEqual("Copied", s.View.SavedText);
                s.View.SelectIndex(1);
                s.Click("UndoButton");
            }
        }

        [Test]
        public void PasteCodeMakesANewDeckAndOpensItAndBadTextShowsAMessage()
        {
            using (var s = new Session())
            {
                s.Clipboard = s.View.Model.Export();
                int decks = s.View.Model.Decks.Decks.Count, cards = s.View.Model.Edit.MainCount;
                s.Click("PasteButton");
                Assert.AreEqual(decks + 1, s.View.Model.Decks.Decks.Count);
                Assert.AreEqual(cards, s.View.Model.Edit.MainCount);
                StringAssert.StartsWith("Imported deck", s.Label("DeckDropdown"));
                Assert.AreEqual("Imported", s.View.SavedText);
                s.Clipboard = "this is not a deck";
                s.Click("PasteButton");
                Assert.AreEqual(DeckModal.Message, s.View.Modal);
                Assert.AreEqual(decks + 1, s.View.Model.Decks.Decks.Count, "nothing was added");
                s.View.Press(PoolKey.Confirm);
                Assert.AreEqual(DeckModal.None, s.View.Modal);
            }
        }

        [Test]
        public void DeleteAsksFirstCancelKeepsTheDeckAndConfirmRemovesIt()
        {
            using (var s = new Session("Half deck"))
            {
                int decks = s.View.Model.Decks.Decks.Count;
                s.Click("DeleteButton");
                Assert.AreEqual(DeckModal.DeleteConfirm, s.View.Modal);
                s.View.Press(PoolKey.Confirm);
                Assert.AreEqual(DeckModal.DeleteConfirm, s.View.Modal, "Enter never confirms a delete");
                s.Root.GetComponentsInChildren<Button>(true).First(b => b.name == "ModalCancel").onClick.Invoke();
                Assert.AreEqual(decks, s.View.Model.Decks.Decks.Count);
                s.Click("DeleteButton");
                s.Root.GetComponentsInChildren<Button>(true).First(b => b.name == "ModalPrimary").onClick.Invoke();
                Assert.AreEqual(decks - 1, s.View.Model.Decks.Decks.Count);
                Assert.AreNotEqual("Half deck", s.Label("DeckDropdown"));
            }
        }

        // ---- the deck drop-down ----

        [Test]
        public void TheDeckDropDownListsTheDecksThenTheActionsAndAChoiceSwitchesDeck()
        {
            using (var s = new Session())
            {
                s.View.OpenDeckMenu();
                Assert.IsTrue(s.View.DropdownOpen);
                var options = s.Root.GetComponentsInChildren<TextMeshProUGUI>(false).Where(t => t.transform.parent.name.StartsWith("Option")).Select(t => t.text).ToList();
                Assert.AreEqual(s.View.Model.Decks.Decks.Count + 3, options.Count);
                CollectionAssert.AreEqual(new[] { "+ New deck", "Duplicate this deck", "Rename this deck" }, options.Skip(options.Count - 3).ToArray());
                CollectionAssert.Contains(options, "My Jad");
                CollectionAssert.Contains(options.Select(o => o.Split(' ')[0]).ToList(), "Half");
                int half = s.View.Model.Decks.Decks.ToList().FindIndex(d => d.name == "Half deck");
                s.Root.GetComponentsInChildren<Button>(true).First(b => b.name == "Option" + half).onClick.Invoke();
                Assert.IsFalse(s.View.DropdownOpen);
                Assert.AreEqual("Half deck", s.Label("DeckDropdown"));
                Assert.AreEqual(10, s.View.Model.Edit.MainCount);
            }
        }

        [Test]
        public void TheDropDownActionsMakeANewDeckADuplicateAndRename()
        {
            using (var s = new Session())
            {
                int decks = s.View.Model.Decks.Decks.Count;
                s.View.OpenDeckMenu();
                s.Root.GetComponentsInChildren<Button>(true).First(b => b.name == "Option" + decks).onClick.Invoke();
                StringAssert.StartsWith("New deck", s.Label("DeckDropdown"));
                Assert.AreEqual(decks + 1, s.View.Model.Decks.Decks.Count);
                s.View.OpenDeckMenu();
                s.Root.GetComponentsInChildren<Button>(true).First(b => b.name == "Option" + (decks + 2)).onClick.Invoke();
                Assert.AreEqual(decks + 2, s.View.Model.Decks.Decks.Count + 0 * decks, "a duplicate of the new deck");
                s.View.OpenDeckMenu();
                s.Root.GetComponentsInChildren<Button>(true).First(b => b.name == "Option" + (decks + 3 + 1)).onClick.Invoke();
                Assert.AreEqual(DeckModal.Rename, s.View.Modal);
                Assert.AreEqual(s.View.Model.Deck.name, s.Root.GetComponentsInChildren<TMP_InputField>(true).First(f => f.name == "RenameField").text);
            }
        }

        [Test]
        public void RenameSavesTheNewNameAndAnEmptyNameKeepsTheDialogOpenWithTheReason()
        {
            using (var s = new Session())
            {
                s.View.BeginRename();
                var field = s.Root.GetComponentsInChildren<TMP_InputField>(true).First(f => f.name == "RenameField");
                field.text = "";
                s.View.Press(PoolKey.Confirm);
                Assert.AreEqual(DeckModal.Rename, s.View.Modal);
                Assert.IsNotEmpty(s.View.ModalText);
                field.text = "Fresh name";
                s.View.Press(PoolKey.Confirm);
                Assert.AreEqual(DeckModal.None, s.View.Modal);
                Assert.AreEqual("Fresh name", s.Label("DeckDropdown"));
            }
        }

        // ---- the filter bar ----

        [Test]
        public void TheSearchFieldHoldsAtMost40Letters()
        {
            using (var s = new Session())
                Assert.AreEqual(40, s.Scope.GetComponentInChildren<TMP_InputField>(true).characterLimit);
        }

        [Test]
        public void AChipNarrowsTheGridAndTheActiveChipIsOrange()
        {
            using (var s = new Session())
            {
                s.Click("Chip_Traps");
                Assert.IsTrue(s.View.Model.Pool.Results.All(c => c.Frame == CardFrame.Trap));
                Assert.AreEqual(ButtonStyle.ChipOn, s.Info("Chip_Traps").Style);
                Assert.AreEqual(ButtonStyle.Neutral, s.Info("Chip_All").Style);
                s.Click("Chip_All");
                Assert.AreEqual(DeckCatalog.Pool.Count, s.View.Model.Pool.Results.Count);
            }
        }

        private static Button OptionButton(Session s, int n) => s.Root.GetComponentsInChildren<Button>(true).First(b => b.name == "Option" + n);
        private static Button LevelButton(Session s, int level) => s.Root.GetComponentsInChildren<Button>(true).First(b => b.name == "Level" + level);

        [Test]
        public void TheLevelPickerTakesSeveralLevelsAndStaysOpenAndTheButtonCountsThem()
        {
            using (var s = new Session())
            {
                s.Click("LevelDropdown");
                LevelButton(s, 4).onClick.Invoke();
                Assert.IsTrue(s.Has("LevelPickerPanel"), "it stays open after a pick");
                Assert.AreEqual("Level 4", s.Label("LevelDropdown"));
                LevelButton(s, 7).onClick.Invoke();
                Assert.AreEqual(2, s.View.LevelsOn);
                Assert.AreEqual("Levels (2)", s.Label("LevelDropdown"));
                Assert.IsTrue(s.View.Model.Pool.Results.All(c => c.Level == 4 || c.Level == 7), "4 OR 7");
                Assert.IsTrue(s.View.Model.Pool.Results.Any(c => c.Level == 4) && s.View.Model.Pool.Results.Any(c => c.Level == 7));
                Assert.AreEqual(ButtonStyle.Primary, LevelButton(s, 4).GetComponent<ButtonInfo>().Style);
                LevelButton(s, 4).onClick.Invoke();
                Assert.AreEqual("Level 7", s.Label("LevelDropdown"));
                s.Root.GetComponentsInChildren<Clickable>(true).First(c => c.name == "Catcher").Clicked?.Invoke();
                Assert.IsFalse(s.Has("LevelPickerPanel"), "a tap outside closes it");
            }
        }

        [Test]
        public void TheLevelPickerHasOneButtonPerLevelOfThePool()
        {
            using (var s = new Session())
            {
                s.Click("LevelDropdown");
                int levels = s.View.Model.Pool.Options(PoolFilter.Level).Count;
                Assert.AreEqual(levels, s.Root.GetComponentsInChildren<Button>(false).Count(b => b.name.StartsWith("Level") && b.name.Length <= 7 && char.IsDigit(b.name[5])));
                s.View.Press(PoolKey.Back);
                Assert.IsFalse(s.Has("LevelPickerPanel"), "Escape closes it first");
                Assert.IsTrue(s.Has("DeckBuilder"));
            }
        }

        [Test]
        public void TheAttributeTypeAttackAndSortDropDownsOpenAListAndAChoiceApplies()
        {
            using (var s = new Session())
            {
                s.Click("AttributeDropdown");
                Assert.IsTrue(s.View.DropdownOpen);
                OptionButton(s, 1).onClick.Invoke();
                Assert.IsFalse(s.View.DropdownOpen);
                Assert.IsTrue(s.View.Model.Pool.Results.All(c => c.Value(PoolFilter.Attribute) == s.View.Model.Pool.Only(PoolFilter.Attribute)));
                Assert.AreEqual(s.View.Model.Pool.Only(PoolFilter.Attribute), s.Label("AttributeDropdown"));
                s.Click("AttributeDropdown"); OptionButton(s, 0).onClick.Invoke();
                Assert.AreEqual("Attribute", s.Label("AttributeDropdown"));

                s.Click("TypeDropdown"); OptionButton(s, 1).onClick.Invoke();
                Assert.IsNotNull(s.View.Model.Pool.Only(PoolFilter.MonsterType));
                Assert.AreEqual(s.View.Model.Pool.Only(PoolFilter.MonsterType), s.Label("TypeDropdown"));

                s.Click("AttackDropdown");
                Assert.AreEqual("ATK 3000+", OptionButton(s, 4).GetComponentInChildren<TextMeshProUGUI>().text);
                OptionButton(s, 4).onClick.Invoke();
                Assert.AreEqual("3000+", s.View.Model.Pool.Only(PoolFilter.Attack));
                Assert.AreEqual("3000+", s.Label("AttackDropdown"));

                s.Click("SortDropdown");
                OptionButton(s, 2).onClick.Invoke();
                Assert.AreEqual(PoolSort.Attack, s.View.Model.Pool.Sort);
                Assert.AreEqual("Sort: ATK", s.Label("SortDropdown"));
            }
        }

        [Test]
        public void ClearTurnsTheSearchAndEveryFilterOffAndIsDisabledWhenThereIsNothingToClear()
        {
            using (var s = new Session())
            {
                Assert.AreEqual(ButtonStyle.GhostOff, s.Info("ClearButton").Style);
                s.Type("dragon");
                s.View.SetChip(PoolChip.Monsters);
                s.View.ToggleLevel("4");
                s.Click("AttributeDropdown"); OptionButton(s, 1).onClick.Invoke();
                Assert.Greater(s.View.Model.Pool.ActiveFilters, 2);
                Assert.AreEqual(ButtonStyle.Ghost, s.Info("ClearButton").Style);
                s.Click("ClearButton");
                Assert.AreEqual(0, s.View.Model.Pool.ActiveFilters);
                Assert.AreEqual("", s.View.Model.Pool.Search);
                Assert.AreEqual("Level", s.Label("LevelDropdown"));
                Assert.AreEqual(ButtonStyle.ChipOn, s.Info("Chip_All").Style);
                Assert.AreEqual(ButtonStyle.GhostOff, s.Info("ClearButton").Style);
            }
        }

        [Test]
        public void NoButtonHasTheOldSolidLowerEdge()   // (the binder restyle, 2026-11-22: rounded buttons, Ghost for Undo / Copy / Paste; no lower edge anywhere)
        {
            using (var s = new Session())
            {
                Assert.IsFalse(s.Scope.GetComponentsInChildren<RectTransform>(true).Any(r => r.name.EndsWith("Edge")));
                StringAssert.StartsWith("Ghost", s.Info("UndoButton").Style.ToString(), "Ghost (GhostOff while there is nothing to undo)");
            }
        }

        // ---- the notice about deck files ----

        private static string NoticeFolder() => System.IO.Path.Combine(System.IO.Path.GetTempPath(), "duelchaos-notice-" + Guid.NewGuid().ToString("N"));

        [Test]
        public void AnUnreadableDeckFileShowsAOneLineNoticeThatDismissesForGood()
        {
            string folder = NoticeFolder();
            StartScreens.DeckNotices.Clear();
            try
            {
                var store = new DeckStore(folder);
                var fine = new SavedDeck { id = DeckStore.NewId(), name = "Fine", main = new List<string>(CardFactory.PlayableStarterDecks()[0].main) };
                store.Save(fine);
                System.IO.File.WriteAllText(System.IO.Path.Combine(folder, "abc123.json"), "{ not json");   // moved aside as abc123.json.bad when the builder reads the folder
                using (var screens = new ScreenCoverageTests.Screens(1920, 1080, false, false))
                {
                    var view = new DeckBuilderView(screens.Screen, _ => { }, fine.id, store, picture: NoPicture);
                    var notice = screens.Screen.GetComponentsInChildren<TextMeshProUGUI>(false).First(t => t.name == "NoticeText");
                    StringAssert.Contains("abc123.json", notice.text);
                    StringAssert.Contains("abc123.json.bad", notice.text, "it names the file it moved aside");
                    Assert.AreEqual(TextWrappingModes.NoWrap, notice.textWrappingMode, "one line");
                    float panelTop = view.Layout.DeckPanel.y;
                    Assert.Greater(panelTop, view.Layout.Notice.yMax, "the panels start under the notice");
                    Assert.IsTrue(screens.Screen.GetComponentsInChildren<Button>(false).Any(b => b.name == "NoticeClose"));

                    view.DismissNotice();
                    Assert.IsFalse(screens.Screen.GetComponentsInChildren<TextMeshProUGUI>(false).Any(t => t.name == "NoticeText"), "gone");
                    Assert.AreEqual(0, StartScreens.DeckNotices.Count);
                    var again = new DeckBuilderView(screens.Screen, _ => { }, fine.id, store, picture: NoPicture);
                    Assert.IsNull(again.NoticeText, "a later visit has nothing to say");
                    Assert.Less(again.Layout.DeckPanel.y, panelTop, "the panels took the room back");
                }
            }
            finally
            {
                StartScreens.DeckNotices.Clear();
                if (System.IO.Directory.Exists(folder)) System.IO.Directory.Delete(folder, true);
            }
        }

        [Test]
        public void ANoticeSurvivesTheScreenBeingBuiltAgainAndSeveralBecomeOneLineWithACount()
        {
            using (var s = new Session())
            {
                Assert.IsNull(s.View.NoticeText, "no problem, no line");
                Assert.IsFalse(s.Has("Notice"));
                StartScreens.DeckNotices.Add("a.json is empty. It was kept as a.json.bad.");
                StartScreens.DeckNotices.Add("b.json is empty. It was kept as b.json.bad.");
                try
                {
                    var rebuilt = new DeckBuilderView(s.Screens.Screen, _ => { }, s.View.Model.Deck.id, s.Store, picture: NoPicture);
                    StringAssert.Contains("a.json", rebuilt.NoticeText);
                    StringAssert.Contains("1 more", rebuilt.NoticeText);
                    var layout = DeckBuilderLayout.Make(1920, 1080, true);
                    Assert.Greater(layout.DeckPanel.y, layout.Notice.yMax);
                    Assert.Less(layout.Notice.xMax, layout.NoticeClose.x, "the close button does not cover the text");
                }
                finally { StartScreens.DeckNotices.Clear(); }
            }
        }

        // ---- the keys ----

        [Test]
        public void TheArrowKeysWalkFromTheDeckIntoItsVaultEvenWhenACardStandsInBoth()
        {
            using (var s = new Session("Half deck"))
            {
                var entries = s.View.Model.Entries;
                s.View.Press(PoolKey.Home);
                Assert.AreEqual(DeckCards(s)[0], s.View.SelectedIndex);
                // (most cards of the deck also have spare copies in the vault: walking right must reach the vault, not jump back to the deck entry of the code)
                int vaultStart = VaultCards(s)[0];
                for (int i = 0; i < vaultStart + 2; i++) s.View.Press(PoolKey.Right);
                Assert.IsTrue(entries[s.View.SelectedIndex].IsVault, "the keys walk on into the vault");
                s.View.Press(PoolKey.End);
                Assert.AreEqual(entries.Count - 1, s.View.SelectedIndex);
                Assert.IsNotNull(s.View.DeckGrid.CellOf(s.View.SelectedIndex), "the selected card is scrolled into view");
                s.View.Press(PoolKey.Down);
                Assert.AreEqual(entries.Count - 1, s.View.SelectedIndex, "stops at the end");
            }
        }

        [Test]
        public void TheArrowKeysMoveAcrossTheDeckGridAndSkipTheGroupHeaders()
        {
            using (var s = new Session())
            {
                var cards = DeckCards(s);
                s.View.Press(PoolKey.Home);
                Assert.AreEqual(cards[0], s.View.SelectedIndex);
                s.View.Press(PoolKey.End);
                Assert.AreEqual(cards[cards.Length - 1], s.View.SelectedIndex);
                Assert.IsNotNull(s.View.DeckGrid.CellOf(s.View.SelectedIndex), "scrolled into view");
                s.View.Press(PoolKey.Home);
                for (int i = 0; i < cards.Length + 3; i++) s.View.Press(PoolKey.Right);
                Assert.AreEqual(cards[cards.Length - 1], s.View.SelectedIndex, "stops at the last card");
                Assert.IsFalse(s.View.Model.Entries[s.View.SelectedIndex].IsHeader);
                s.View.Press(PoolKey.Home);
                for (int i = 0; i < 40; i++) s.View.Press(PoolKey.Down);
                Assert.IsFalse(s.View.Model.Entries[s.View.SelectedIndex].IsHeader, "a header is never selected");
            }
        }

        [Test]
        public void EnterAndPlusAddAndMinusAndDeleteRemoveAndCtrlZUndoes()
        {
            using (var s = new Session("Half deck"))
            {
                s.View.SelectCard(FirstCode(c => c.IsMonster && c.Frame != CardFrame.Fusion && s.View.Model.Edit.Copies(c.Name) == 0));
                s.View.Press(PoolKey.Confirm);
                s.View.Press(PoolKey.Plus);
                Assert.AreEqual(12, s.View.Model.Edit.MainCount);
                s.View.Press(PoolKey.Minus);
                s.View.Press(PoolKey.Delete);
                Assert.AreEqual(10, s.View.Model.Edit.MainCount);
                s.View.Press(PoolKey.Undo);
                Assert.AreEqual(11, s.View.Model.Edit.MainCount);
            }
        }

        [Test]
        public void EscapeClosesTheDropDownThenADialogBeforeItLeavesTheScreen()
        {
            using (var s = new Session())
            {
                s.View.OpenDeckMenu();
                s.View.Press(PoolKey.Back);
                Assert.IsFalse(s.View.DropdownOpen);
                Assert.IsTrue(s.Has("DeckBuilder"));
                s.View.AskDelete();
                s.View.Press(PoolKey.Back);
                Assert.AreEqual(DeckModal.None, s.View.Modal);
                Assert.IsTrue(s.Has("DeckBuilder"));
                s.View.Press(PoolKey.Back);
                Assert.IsFalse(s.Has("DeckBuilder"), "it left");
                Assert.IsTrue(s.Root.GetComponentsInChildren<RectTransform>(false).Any(r => r.name == "ModePicker"));
            }
        }

        [Test]
        public void WhileAModalIsOpenNothingBehindItMoves()
        {
            using (var s = new Session("Half deck"))
            {
                s.View.AskDelete();
                int before = s.View.SelectedIndex;
                s.View.Press(PoolKey.Down);
                s.View.Press(PoolKey.Plus);
                Assert.AreEqual(before, s.View.SelectedIndex);
                Assert.AreEqual(10, s.View.Model.Edit.MainCount);
            }
        }

        [Test]
        public void SlashFocusesTheSearchAndTheListKeysWaitWhileTypingEscapeLeavesTheField()
        {
            using (var s = new Session())
            {
                s.View.Press(PoolKey.FocusSearch);
                Assert.AreEqual(PoolFocus.Search, s.View.Focus);
                int at = s.View.SelectedIndex;
                s.View.Press(PoolKey.Plus);
                Assert.AreEqual(at, s.View.SelectedIndex);
                s.View.Press(PoolKey.Back);
                Assert.AreEqual(PoolFocus.List, s.View.Focus);
                Assert.IsTrue(s.Has("DeckBuilder"), "Escape in the field does not leave the screen");
            }
        }

        [Test]
        public void TheNewKeysAreMappedAndStayWithTheFieldWhileTyping()
        {
            Assert.AreEqual(PoolKey.Left, PoolKeysReader.Map(left: true));
            Assert.AreEqual(PoolKey.Right, PoolKeysReader.Map(right: true));
            Assert.AreEqual(PoolKey.Undo, PoolKeysReader.Map(z: true, control: true));
            Assert.IsNull(PoolKeysReader.Map(z: true), "a plain Z is a letter");
            Assert.IsNull(PoolKeysReader.Map(left: true, typing: true), "the arrows belong to the field while typing");
            Assert.IsNull(PoolKeysReader.Map(z: true, control: true, typing: true), "Ctrl+Z undoes the text of the field, not the deck");
            Assert.AreEqual(PoolKey.Back, PoolKeysReader.Map(escape: true, typing: true));
            Assert.AreEqual(PoolKey.Confirm, PoolKeysReader.Map(enter: true, typing: true));
        }

        [Test]
        public void TheEventSystemNeverSelectsAnythingWhateverKeysArePressed()
        {
            using (var s = new Session())
                foreach (var selectable in s.Scope.GetComponentsInChildren<Selectable>(true))
                    Assert.AreEqual(Navigation.Mode.None, selectable.navigation.mode, selectable.name);
        }

        // ---- the way in and out ----

        [Test]
        public void MenuGoesBackToTheMainMenuOnTheDeckBuilderEntry()
        {
            using (var s = new Session())
            {
                StartScreens.SelectRow(StartRows.Decks);
                s.Click("MenuButton");
                Assert.IsFalse(s.Has("DeckBuilder"));
                Assert.AreEqual(StartScreen.ModePicker, StartScreens.Open);
                var face = s.Root.GetComponentsInChildren<Image>(false).First(i => i.name == "Row_" + StartRows.Decks);   // the selected entry has the orange edge
                Assert.AreEqual(Ui.Theme.focus, face.color);
            }
        }

        [Test]
        public void AReloadForANewShapeReopensTheSameDeck()
        {
            using (var s = new Session("Half deck"))
            {
                StartScreens.RememberForReload();
                Assert.AreEqual(StartScreen.DeckBuilder, StartScreens.TakeResume());
            }
            // (sign-in only, 2026-11-22: the screens open behind the collection gate, so a signed-in player with mirrored decks; the builder reads the mirror)
            using (var account = TempDecks.WithStarterDecks())
            using (var s = new ScreenCoverageTests.Screens(1920, 1080, false, false))
            {
                var deck = account.Decks[1];
                StartScreens.PoolDeckId = deck.id;
                StartScreens.Show(StartScreen.DeckBuilder, s.Screen, _ => { });
                Assert.IsTrue(s.Screen.GetComponentsInChildren<RectTransform>(true).Any(r => r.name == "DeckBuilder"));
                Assert.IsFalse(s.Screen.GetComponentsInChildren<RectTransform>(true).Any(r => r.name == "ModePicker"));
                Assert.AreEqual(deck.name, s.Screen.GetComponentsInChildren<Button>(true).First(b => b.name == "DeckDropdown").GetComponentInChildren<TextMeshProUGUI>().text, "the same deck");
            }
        }

        // ---- every screen shape ----

        public static IEnumerable<TestCaseData> Shapes()
        {
            foreach (var shape in BoardLayoutFitTests.Shapes)
                foreach (bool notch in new[] { false, true })
                    yield return new TestCaseData(shape.w, shape.h, notch).SetName($"{shape.name}_{(notch ? "Notch" : "NoNotch")}");
        }

        [TestCaseSource(nameof(Shapes))]
        public void EveryPartOfTheScreenLiesInsideTheSafeArea(int w, int h, bool notch)
        {
            using (var s = new Session(w: w, h: h, notch: notch, picture: SomePicture))
                {
                    var safe = s.Screens.Rig.Root.rect;
                    var outside = s.Scope.GetComponentsInChildren<RectTransform>(false)
                        .Where(r => r.name != "Backdrop" && !r.name.StartsWith("Decor") && (r.GetComponentInParent<RectMask2D>() == null || r.GetComponent<RectMask2D>() != null))   // (the menu backdrop is full-bleed on purpose; a Decor shadow is an ornament that may spill (binder restyle); what a scroll mask cuts is not "outside")
                        .Select(r => (r.name, rect: s.Screens.Rig.InRoot(r)))
                        .Where(p => p.rect.width > 0 && (p.rect.xMin < safe.xMin - 0.5f || p.rect.xMax > safe.xMax + 0.5f || p.rect.yMin < safe.yMin - 0.5f || p.rect.yMax > safe.yMax + 0.5f))
                        .Select(p => $"{p.name} {p.rect} outside {safe}").ToList();
                    Assert.IsEmpty(outside, string.Join("\n", outside.Take(5)));
                }
        }

        [TestCaseSource(nameof(Shapes))]
        public void ThePanelsStandSideBySideWithoutOverlapAndTheTopBarDoesNotOverlapThem(int w, int h, bool notch)
        {
            using (var s = new Session(w: w, h: h, notch: notch))
            {
                var l = s.View.Layout;
                Assert.LessOrEqual(l.DeckPanel.xMax, l.DetailsPanel.xMin);
                Assert.LessOrEqual(l.TopBar.yMax, l.DeckPanel.yMin);
                var bar = new[] { l.MenuButton, l.Title, l.DeckDropdown, l.MainChip, l.ExtraChip, l.LegalChip, l.Undo, l.Copy, l.Paste, l.Delete, l.Saved };
                for (int a = 0; a < bar.Length; a++)
                    for (int b = a + 1; b < bar.Length; b++) Assert.IsFalse(bar[a].Overlaps(bar[b]), $"top bar pieces {a} and {b} overlap");
                Assert.GreaterOrEqual(l.Delete.xMin, l.LegalChip.xMax, "the right side does not run into the left");
            }
        }

        [TestCaseSource(nameof(Shapes))]
        public void NoLabelOfTheTopBarTheHeaderTheFilterBarOrTheButtonsWrapsOrRunsOutOfItsBox(int w, int h, bool notch)
        {
            using (var s = new Session(w: w, h: h, notch: notch))
            {
                var problems = new List<string>();
                foreach (var text in s.Scope.GetComponentsInChildren<TextMeshProUGUI>(false))
                {
                    if (string.IsNullOrEmpty(text.text) || text.name == "CardText" || text.name == "Empty" || text.transform.IsChildOf(s.Rect("DeckGrid")) || text.name == "Reason" || text.name == "Name") continue;
                    if (text.enableAutoSizing) continue;
                    float needed = text.GetPreferredValues(text.text, 10000, 0).x, box = text.rectTransform.rect.width;
                    if (needed > box + 0.5f) problems.Add($"{text.name} '{text.text}' needs {needed:0} in a box of {box:0}");
                }
                Assert.IsEmpty(problems, string.Join(" | ", problems.Take(4)));
            }
        }

        [Test]
        public void TheWrapTestGoesRedWhenAButtonIsCutNarrow()
        {
            using (var s = new Session())
            {
                var label = s.Button("CopyButton").GetComponentInChildren<TextMeshProUGUI>();
                var rect = (RectTransform)s.Button("CopyButton").transform;
                rect.sizeDelta = new Vector2(20, rect.sizeDelta.y);
                Canvas.ForceUpdateCanvases();
                Assert.Greater(label.GetPreferredValues(label.text, 10000, 0).x, label.rectTransform.rect.width, "the check this suite does would see it");
            }
        }

        // ---- garbage ----

        private static Action IdleOf(Session s)
        {
            var keys = s.Scope.GetComponentInChildren<PoolKeysReader>(true) ?? s.Root.GetComponentInChildren<PoolKeysReader>(true);
            Assert.IsNotNull(keys, "the screen reads the keyboard");
            return (Action)Delegate.CreateDelegate(typeof(Action), keys, typeof(PoolKeysReader).GetMethod("Update", BindingFlags.NonPublic | BindingFlags.Instance));
        }

        [Test]
        public void AnIdleFrameOfTheScreenMakesNoGarbage()
        {
            using (var s = new Session())
            {
                var idle = IdleOf(s);
                for (int i = 0; i < 20; i++) idle();
                long made = AllocationMeter.Measure(() => { for (int i = 0; i < AllocationMeter.Loops; i++) idle(); });
                Assert.AreEqual(0, made, "bytes made by 1000 idle frames");
            }
        }

        [Test]
        public void ScrollingTheVaultsMakesNoGarbage()
        {
            using (var s = new Session(picture: SomePicture))
            {
                var grid = s.View.DeckGrid;
                float pitch = s.View.Layout.CellHeight + s.View.Layout.CellGap;
                int rows = (s.View.Model.Entries.Count + s.View.Layout.GridColumns - 1) / s.View.Layout.GridColumns;
                for (int pass = 0; pass < 2; pass++)
                    for (float y = 0; y < rows * pitch; y += pitch / 3) grid.SetScroll(y);   // warm up: every sprite is seen once
                int span = Mathf.Max(1, rows - 3);
                long made = AllocationMeter.Measure(() => { for (int i = 0; i < AllocationMeter.Loops; i++) grid.SetScroll((i % span) * pitch); });
                Assert.AreEqual(0, made, "bytes made by 1000 scroll steps");
            }
        }

        [Test]
        public void ScrollingTheVaultsWithTheRealCardLibraryPicturesMakesNoGarbage()
        {
            using (var screens = new ScreenCoverageTests.Screens(1920, 1080, false, false))
            {
                StartScreens.DeckNotices.Clear();
                var view = new DeckBuilderView(screens.Screen, _ => { }, screens.Decks.LoadAll().First(d => d.name == "My Jad").id, screens.Decks);   // the 200 x 290 pictures of the library
                var grid = view.DeckGrid;
                float pitch = view.Layout.CellHeight + view.Layout.CellGap;
                int rows = (view.Model.Entries.Count + view.Layout.GridColumns - 1) / view.Layout.GridColumns;
                for (int pass = 0; pass < 2; pass++)
                    for (float y = 0; y < rows * pitch; y += pitch / 3) grid.SetScroll(y);
                Assert.IsTrue(grid.ShowsPicture(0) || grid.LiveCells > 0);
                int span = Mathf.Max(1, rows - 3);
                long made = AllocationMeter.Measure(() => { for (int i = 0; i < AllocationMeter.Loops; i++) grid.SetScroll((i % span) * pitch); });
                Assert.AreEqual(0, made, "bytes made by 1000 scroll steps with real pictures");
            }
        }

        [Test]
        public void TheGarbageTestCanFailWhenACellIsBuiltWithAStringEveryTime()
        {
            using (var s = new Session())
            {
                var name = InCell(s.View.DeckGrid.CellOf(s.View.DeckGrid.FirstCard), "Name");
                long made = AllocationMeter.Measure(() => { for (int i = 0; i < AllocationMeter.Loops; i++) { s.View.DeckGrid.SetScroll(0); name.text = "Card " + i; } });
                Assert.Greater(made, 10000);
            }
        }

        // ---- unparked (Part 3) ----
        [Test]
        public void AMinusOnACardTakesOneCopyOutAndTheLastCopyTakesTheCardAway()
        {
            using (var s = new Session("Half deck"))
            {
                var m = s.View.Model;
                var entry = m.Entries[DeckCards(s)[0]];
                for (int i = 0; i < entry.Count; i++) s.View.RemoveCode(entry.Code);
                Assert.IsFalse(m.Entries.Any(e => !e.IsHeader && !e.IsVault && e.Code == entry.Code));
                Assert.IsTrue(m.Entries.Any(e => e.IsVault && e.Code == entry.Code), "the card waits in its vault");
                Assert.AreEqual(10 - entry.Count, m.Edit.MainCount);
            }
        }
        [Test]
        public void ScrollingTheDeckGridAndMovingTheSelectionWithTheKeysMakeNoGarbage()
        {
            using (var s = new Session(picture: SomePicture))
            {
                s.View.Model.SwitchDeck(s.View.Model.Decks.Decks.First(d => d.name == "My Jad").id);
                var grid = s.View.DeckGrid;
                // Warm-up: the measured steps once, jump back to the top included. The first pass makes about 18 KB once (buffers that grow to their
                // size at the first jump back); every later pass makes 0 bytes, so the cost is not per step (measured 2026-12-10 with the sample cards).
                for (int i = 0; i < AllocationMeter.Loops; i++) grid.SetScroll((i % 40) * 40);
                long made = AllocationMeter.Measure(() =>
                {
                    for (int i = 0; i < AllocationMeter.Loops; i++) grid.SetScroll((i % 40) * 40);
                });
                Assert.AreEqual(0, made, "bytes made by 1000 scroll steps of the deck grid");
                s.View.Press(PoolKey.Home);
                // (the same 40 steps once first: TMP grows its buffers once, at the longest card text it meets — 175 KB for a 444-character text — and that is
                // no per-press cost; measured, a press makes about 0.6 KB)
                for (int i = 0; i < 40; i++) s.View.Press(PoolKey.Right);
                s.View.Press(PoolKey.Home);
                made = AllocationMeter.Measure(() => { for (int i = 0; i < 40; i++) s.View.Press(PoolKey.Right); });
                Assert.Less(made, 200000, "a key press redraws the details once (a string or two), never the whole grid");
            }
        }
        [Test]
        public void TheDeckPanelShowsTheBigCountTheSplitTheExtraLineAndTheGroupsInOrder()
        {
            using (var s = new Session())
            {
                var m = s.View.Model;
                Assert.AreEqual(m.Edit.MainCount.ToString(), s.Text("CountBig").text);
                Assert.AreEqual("of 60 cards", s.Text("CountOf").text);
                Assert.AreEqual($"Monsters {m.Monsters} · Spells {m.Spells} · Traps {m.Traps}", s.Text("Breakdown").text);
                Assert.AreEqual("Extra deck 0 / 15", s.Text("ExtraLine").text);
                Assert.IsTrue(m.Entries[0].IsHeader);
                StringAssert.StartsWith("Monsters", m.Entries[0].Text);
                var headers = m.Entries.Where(e => e.IsHeader && !e.IsVault).Select(e => e.Text.Split(' ')[0]).ToList();
                CollectionAssert.AreEqual(new[] { "Monsters", "Spells", "Traps" }.Where(h => headers.Contains(h)).ToArray(), headers.Where(h => h != "Extra").ToArray());
            }
        }
        [Test]
        public void TheFiltersApplyToTheDeckGridToo()
        {
            using (var s = new Session())
            {
                int cards = s.View.Model.Entries.Count(e => !e.IsHeader);
                s.Click("Chip_Spells");
                Assert.IsTrue(s.View.Model.Entries.Where(e => !e.IsHeader).All(e => e.Frame == CardFrame.Spell), "the vault follows the filter too");
                var shown = s.View.Model.Entries.Where(e => !e.IsHeader && !e.IsVault).ToList();
                Assert.Less(shown.Count, s.View.Model.DeckCards);
                Assert.AreEqual(new[] { "Spells" }, s.View.Model.Entries.Where(e => e.IsHeader && !e.IsVault).Select(e => e.Text.Split(' ')[0]).ToArray(), "only the Spells group is left");
                Assert.AreEqual($"Showing {shown.Count} of {s.View.Model.DeckCards}", s.Text("Showing").text);
                Assert.AreEqual(s.View.Model.Edit.MainCount, int.Parse(s.Text("CountBig").text), "the deck's own numbers do not follow the filters");
                s.Type("zzzzzzzzzz");
                Assert.AreEqual(0, s.View.Model.Entries.Count);
                Assert.IsTrue(s.ActiveText("Empty").gameObject.activeSelf);
                StringAssert.Contains("No card of the deck", s.ActiveText("Empty").text);
                s.Click("ClearButton");
                Assert.AreEqual(cards, s.View.Model.Entries.Count(e => !e.IsHeader));
                Assert.AreEqual("", s.Scope.GetComponentInChildren<TMP_InputField>(true).text, "Clear empties the search too");
            }
        }
        [Test]
        public void TheGridsAndTheDetailsUseTheBigPicture()
        {
            using (var screens = new ScreenCoverageTests.Screens(1920, 1080, false, false))
            {
                StartScreens.DeckNotices.Clear();
                var view = new DeckBuilderView(screens.Screen, _ => { }, screens.Decks.LoadAll().First(d => d.name == "My Jad").id, screens.Decks);   // no picture override: the real library
                int first = view.DeckGrid.FirstCard;
                var data = DeckCatalog.DataOf(view.Model.Entries[first].Code);
                var art = CardDatabase.GetSharpArt(data);   // what the board and the viewer show in the art window
                var cell = view.DeckGrid.CellOf(first).GetComponentsInChildren<Image>(true).First(i => i.name == "Thumb");
                Assert.IsTrue(cell.enabled);
                Assert.AreSame(art.texture, cell.sprite.texture, "a card with no picture shows its placeholder in the grid, as on the board");
                Assert.AreEqual(200f / 290f, cell.sprite.rect.width / cell.sprite.rect.height, 0.01f, "cut to the card's shape, not stretched");
                var details = screens.Screen.GetComponentsInChildren<Image>(true).First(i => i.name == "Thumb" && i.transform.parent.name == "CardFace");
                Assert.AreSame(art.texture, details.sprite.texture, "and so do the details");
            }
        }
        [Test]
        public void ThePictureAnswerIsTheCardLibraryOfThePlayerBuild()
        {
            // No sample card has a picture of its own, so the answer is each card's placeholder: the same one the player build finds in the CardLibrary.
            Assert.AreEqual(DeckCatalog.Pool.Count, DeckCatalog.Pool.Count(CardPictures.Has));
            foreach (var data in DeckCatalog.Pool)
            {
                var library = CardLibrary.Sprite("placeholder:" + CardDatabase.Placeholder(data));
                Assert.IsNotNull(library, data.name + ": run DuelChaos > Build Card Library");
                Assert.AreSame(library.texture, CardPictures.Full(data).texture, data.name);
                Assert.AreSame(library.texture, CardPictures.Thumb(data).texture, data.name);
            }
        }
        [Test]
        public void ThePlusOfAVaultCardThatCannotBeAddedShowsTheReason()
        {
            using (var s = new Session("Half deck"))
            {
                // Fill the main deck to its maximum: a vault card then still shows its spare copies, but its plus says why it cannot be added.
                foreach (var card in DeckCatalog.Pool.Where(d => !DeckCatalog.IsExtra(d.image_code)))
                    for (int i = 0; i < 3 && s.View.Model.Edit.MainCount < DuelChaos.Engine.DeckValidator.MaxMain; i++)
                    {
                        s.View.SelectCard(card.image_code);
                        s.View.Press(PoolKey.Plus);
                    }
                Assert.AreEqual(DuelChaos.Engine.DeckValidator.MaxMain, s.View.Model.Edit.MainCount);
                int at = s.View.Model.Entries.ToList().FindIndex(e => e.IsVault && !e.IsHeader && !DeckCatalog.IsExtra(e.Code));
                string code = s.View.Model.Entries[at].Code;
                int copies = s.View.Model.Edit.Copies(DeckCatalog.NameOf(code));
                s.View.DeckGrid.EnsureVisible(at);
                s.View.DeckGrid.ActionOf(at).onClick.Invoke();
                Assert.AreEqual(copies, s.View.Model.Edit.Copies(DeckCatalog.NameOf(code)), "nothing was added");
                Assert.AreEqual(DeckModal.Message, s.View.Modal);
                StringAssert.Contains(DeckEditModel.MainFullReason, s.View.ModalText);
            }
        }
        [Test]
        public void TypingInTheSearchFieldNarrowsTheGridByNameAndEffectTextAndGoesBackToTheTop()
        {
            using (var s = new Session())
            {
                s.View.DeckGrid.SetScroll(1e6f);
                s.Type("graveyard");
                Assert.AreEqual(0, s.View.DeckGrid.Scroll, 0.01f);
                int found = s.View.Model.Pool.Results.Count;
                Assert.Less(found, DeckCatalog.Pool.Count);
                StringAssert.Contains("of", s.Text("Showing").text);
                Assert.IsTrue(s.View.Model.Pool.Results.Any(c => c.Name.IndexOf("graveyard", StringComparison.OrdinalIgnoreCase) < 0), "found by the effect text");
                s.Type("zzzzzzzzzz");
                Assert.AreEqual(0, s.View.Model.Pool.Results.Count);
                Assert.IsTrue(s.ActiveText("Empty").gameObject.activeSelf);
                Assert.AreEqual(0, s.View.DeckGrid.LiveCells);
                s.Type("");
                Assert.IsNull(s.ActiveText("Empty"), "the empty line is hidden again");
                Assert.AreEqual(DeckCatalog.Pool.Count, s.View.Model.Pool.Results.Count);
            }
        }

    }
}

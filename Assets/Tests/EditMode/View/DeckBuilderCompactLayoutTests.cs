using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace DuelChaos.View.Tests
{
    // The deck-first builder (Jad, 2026-11-22): pure numbers over the canvas shapes. Everything lies inside the screen, the bars and the panels do not overlap, the pool
    // drawer is exactly the deck grid's rect, every tap target is 48 units or more, the card preview fits right of the deck, the grids hold whole cards and the
    // PC's top bar holds Undo, Copy, Paste and Delete (no bottom strip).
    public class DeckBuilderCompactLayoutTests
    {
        private static readonly (string name, float w, float h)[] Canvases =
            { ("16:9", 1280, 720), ("20:9", 1600, 720), ("19.5:9 notch", 1480, 720), ("4:3", 1280, 960), ("16:10", 1280, 800), ("narrow", 1180, 720), ("desktop", 1600, 900) };

        public static IEnumerable<TestCaseData> Cases()
        {
            foreach (var c in Canvases)
                foreach (bool notice in new[] { false, true })
                    yield return new TestCaseData(c.w, c.h, notice).SetName($"{c.name}_{(notice ? "Notice" : "NoNotice")}");
        }

        private static Rect In(Rect parent, Rect child) => new Rect(parent.x + child.x, parent.y + child.y, child.width, child.height);

        [TestCaseSource(nameof(Cases))]
        public void EverythingLiesInsideTheScreen(float width, float height, bool notice)
        {
            var l = DeckBuilderLayout.Make(width, height, notice);
            var screen = new Rect(0, 0, width + 0.01f, height + 0.01f);
            foreach (var (name, r) in Named(l, notice)) Assert.IsTrue(screen.Contains(r.min) && screen.Contains(r.max), $"{name} {r} is outside {width}x{height}");
        }

        [TestCaseSource(nameof(Cases))]
        public void TheBarsAndThePanelsDoNotOverlap(float width, float height, bool notice)
        {
            var l = DeckBuilderLayout.Make(width, height, notice);
            var parts = new List<(string, Rect)> { ("top bar", l.TopBar), ("deck", l.DeckPanel), ("details", l.DetailsPanel) };
            if (notice) parts.Add(("notice", l.Notice));
            for (int i = 0; i < parts.Count; i++)
                for (int j = i + 1; j < parts.Count; j++)
                    Assert.IsFalse(parts[i].Item2.Overlaps(parts[j].Item2), $"{parts[i].Item1} {parts[i].Item2} overlaps {parts[j].Item1} {parts[j].Item2}");
        }

        [TestCaseSource(nameof(Cases))]
        public void TheHeaderAndTheFilterBarStayInsideTheDeckPanelAndDoNotOverlap(float width, float height, bool notice)
        {
            var l = DeckBuilderLayout.Make(width, height, notice);
            var panel = new Rect(0, 0, l.DeckPanel.width, l.DeckPanel.height);
            var parts = new List<(string, Rect)>
            {
                ("count", l.BigCount), ("breakdown", l.Breakdown), ("extra line", l.ExtraLine), ("reason", l.ReasonLine), ("search", l.Search),
                ("showing", l.Showing), ("sort", l.SortDrop), ("clear", l.Clear), ("level", l.LevelDrop), ("attribute", l.AttributeDrop), ("type", l.TypeDrop), ("ATK", l.AttackDrop),
                ("grid", l.GridViewport),
            };
            for (int i = 0; i < l.Chips.Length; i++) parts.Add(("chip " + i, l.Chips[i]));
            foreach (var (name, r) in parts) Assert.IsTrue(panel.Contains(r.min) && panel.Contains(r.max - Vector2.one * 0.01f), $"{name} {r} is outside the deck panel {panel}");
            for (int i = 0; i < parts.Count; i++)
                for (int j = i + 1; j < parts.Count; j++)
                    Assert.IsFalse(parts[i].Item2.Overlaps(parts[j].Item2), $"{parts[i].Item1} {parts[i].Item2} overlaps {parts[j].Item1} {parts[j].Item2}");
        }

        [TestCaseSource(nameof(Cases))]
        public void EveryTapTargetIs48UnitsOrMore(float width, float height, bool notice)
        {
            var l = DeckBuilderLayout.Make(width, height, notice);
            var taps = new List<(string, Rect)>
            {
                ("Back", l.MenuButton), ("deck selector", l.DeckDropdown), ("Undo", l.Undo), ("Copy", l.Copy), ("Paste", l.Paste), ("Delete", l.Delete), ("search", In(l.DeckPanel, l.Search)),
                ("Sort", In(l.DeckPanel, l.SortDrop)), ("Clear", In(l.DeckPanel, l.Clear)), ("Level", In(l.DeckPanel, l.LevelDrop)),
                ("Attribute", In(l.DeckPanel, l.AttributeDrop)), ("Type", In(l.DeckPanel, l.TypeDrop)), ("ATK", In(l.DeckPanel, l.AttackDrop)),
                ("Add", In(l.DetailsPanel, l.AddButton)), ("Remove", In(l.DetailsPanel, l.RemoveButton)),
            };
            for (int i = 0; i < 5; i++) taps.Add(("chip " + i, In(l.DeckPanel, l.Chips[i])));
            foreach (var (name, r) in taps) Assert.GreaterOrEqual(Mathf.Min(r.width, r.height), 48f * l.K - 0.01f, $"{name} {r}");
            Assert.GreaterOrEqual(l.ActionSize, 48f * l.K - 0.01f, "the minus / plus on a card");
            Assert.GreaterOrEqual(l.LevelCell, 48f * l.K - 0.01f, "a level of the Level picker");
            Assert.GreaterOrEqual(l.ListRow, 48f, "a line of the lists");
            if (notice) Assert.GreaterOrEqual(l.NoticeClose.width, 48f * l.K);
        }

        [TestCaseSource(nameof(Cases))]
        public void TheGridsHoldWholeCardsAndTheTextIs18OrMore(float width, float height, bool notice)
        {
            var l = DeckBuilderLayout.Make(width, height, notice);
            Assert.GreaterOrEqual(l.GridColumns, 2);
            Assert.LessOrEqual(l.GridColumns, LayoutTuning.Current.deckBuilder.maxColumns);
            Assert.GreaterOrEqual(l.MinText, 18f);
            Assert.GreaterOrEqual(l.ListFont, 18f);
            Assert.LessOrEqual(l.GridX * 2 + l.GridColumns * l.CellWidth + (l.GridColumns - 1) * l.CellGap, l.GridViewport.width + 0.01f, "the columns fit the grid");
            Assert.GreaterOrEqual(l.GridViewport.height, l.CellHeight - 0.01f, "a whole row of cards shows even with a notice and three rows of filters");
            if (!notice && width >= DeckBuilderLayout.DesignW * l.K - 0.01f && l.K <= 1.01f)
                Assert.GreaterOrEqual(l.GridViewport.height, l.CellHeight * 1.5f - 0.01f, "at least a row and a half of the deck's cards shows when the filters take two rows");
            Assert.GreaterOrEqual(l.CellWidth, 100f * l.K - 0.01f, "a card cell is 100 units or more");
            Assert.LessOrEqual(l.CellWidth, DeckBuilderLayout.MaxCell * l.K + 0.01f);
            Assert.AreEqual(96f / 140f, l.CardWidth / l.CardHeight, 0.001f, "the card keeps the PC's proportions");
            Assert.LessOrEqual(l.CardWidth, l.CellWidth);
            Assert.GreaterOrEqual(l.CardWidth, l.ActionSize, "the minus fits on the card");
        }

        [TestCaseSource(nameof(Cases))]
        public void TheCardPreviewIsThePcsAndFitsRightOfTheDeck(float width, float height, bool notice)
        {
            var l = DeckBuilderLayout.Make(width, height, notice);
            var panel = new Rect(0, 0, l.DetailsPanel.width, l.DetailsPanel.height);
            var parts = new[] { ("card", l.DetailCard), ("name", l.DetailName), ("chips", l.DetailChips), ("text", l.DetailText), ("copies", l.DetailCopies), ("Add", l.AddButton), ("Remove", l.RemoveButton) };
            foreach (var (name, r) in parts)
                Assert.IsTrue(panel.Contains(r.min) && panel.Contains(r.max - Vector2.one * 0.01f), $"{name} {r} is outside the preview {panel}");
            for (int i = 0; i < parts.Length; i++)
                for (int j = i + 1; j < parts.Length; j++)
                    Assert.IsFalse(parts[i].Item2.Overlaps(parts[j].Item2), $"{parts[i].Item1} overlaps {parts[j].Item1}");
            Assert.Greater(l.DetailText.height, 100f * l.K, "room to read the card text");
            Assert.Greater(l.DetailsPanel.x, l.DeckPanel.xMax, "right of the deck");
            Assert.GreaterOrEqual(l.DetailsPanel.width, 300f * l.K, "wide enough for the text at 18 units");
            Assert.Greater(l.DeckPanel.width, l.DetailsPanel.width, "the deck is the main area");
        }

        [TestCaseSource(nameof(Cases))]
        public void TheTopBarIsThePcsAndItsPiecesDoNotOverlapOrTouchTheScreenEdge(float width, float height, bool notice)
        {
            var l = DeckBuilderLayout.Make(width, height, notice);
            var pieces = new[] { ("Back", l.MenuButton), ("deck selector", l.DeckDropdown), ("counter", l.MainChip), ("Undo", l.Undo), ("Copy", l.Copy), ("Paste", l.Paste), ("Delete", l.Delete), ("Saved", l.Saved) };
            foreach (var (name, r) in pieces)
            {
                Assert.IsTrue(l.TopBar.Contains(r.min) && l.TopBar.Contains(r.max - Vector2.one * 0.01f), $"{name} {r} is outside the top bar {l.TopBar}");
                Assert.AreEqual(l.TopBar.y, r.y, 0.01f, name + " is on the bar's line");
            }
            for (int i = 0; i < pieces.Length; i++)
                for (int j = i + 1; j < pieces.Length; j++)
                    Assert.IsFalse(pieces[i].Item2.Overlaps(pieces[j].Item2), $"{pieces[i].Item1} overlaps {pieces[j].Item1}");
            Assert.Less(l.TopBar.yMax + 1f, l.DeckPanel.y, "the bottom strip is gone: the panels reach the bottom margin");
            Assert.AreEqual(height - 12f * l.K, l.DeckPanel.yMax, 0.01f);
        }

        private static IEnumerable<(string, Rect)> Named(DeckBuilderLayout l, bool notice)
        {
            yield return ("top bar", l.TopBar); yield return ("deck", l.DeckPanel); yield return ("preview", l.DetailsPanel);
            yield return ("undo", l.Undo); yield return ("copy", l.Copy); yield return ("paste", l.Paste); yield return ("delete", l.Delete); yield return ("back", l.MenuButton);
            yield return ("deck selector", l.DeckDropdown); yield return ("counter", l.MainChip); yield return ("saved", l.Saved);
            if (notice) { yield return ("notice", l.Notice); yield return ("notice close", l.NoticeClose); }
        }
    }
}

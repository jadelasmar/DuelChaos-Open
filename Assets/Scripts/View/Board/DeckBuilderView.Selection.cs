using System.Collections.Generic;
using UnityEngine;

namespace DuelChaos.View
{
    // The selection of the grid (a tap or the keys), the hold-to-inspect of a card, the pictures of the cells and the refresh of the collection.
    public sealed partial class DeckBuilderView
    {
        private readonly Dictionary<PoolCard, Sprite> pictures = new Dictionary<PoolCard, Sprite>(1024);   // (sized once: a scroll never grows it)

        // A card may stand twice in the grid (some copies in the deck, the rest in its vault): the keys remember which entry they picked, a tap or an edit falls
        // back to the first entry of the code.
        private int selectedAt = -1;

        public int SelectedIndex
        {
            get
            {
                var entries = model.Entries;
                return selectedAt >= 0 && selectedAt < entries.Count && entries[selectedAt].Code == model.SelectedCode ? selectedAt : deckGrid.IndexOf(model.SelectedCode);
            }
        }

        // The big picture of a card (a grid cell, the details).
        public Sprite PictureOf(PoolCard card) => card == null ? null : pictures.TryGetValue(card, out var s) ? s : pictures[card] = picture(card);

        // The grid shows the list (an edit keeps its place, a filter sends it to the top).
        private void RefreshGrid(bool toTop)
        {
            deckGrid.Empty = !model.Pool.AnyActive ? "This deck is empty and no card can be added."
                                                   : "No card of the deck or the card pool matches. Clear the search or a filter.";
            deckGrid.SetSelected(model.SelectedCode);
            deckGrid.Show(model.Entries, toTop);
        }

        // ---- the selection ----

        // A card picked by a tap or the keys: shown in the details, and the grid scrolls to it when it is in it.
        public void SelectCard(string code)
        {
            selectedAt = -1;
            model.Select(code);
            deckGrid.SetSelected(code);
            int at = deckGrid.IndexOf(code);
            if (at >= 0) deckGrid.EnsureVisible(at);
            RefreshDetails();
        }

        // The card at this index of the grid (a header is skipped to the card after it).
        public void SelectIndex(int index)
        {
            var entries = model.Entries;
            while (index >= 0 && index < entries.Count && entries[index].IsHeader) index++;
            if (index < 0 || index >= entries.Count) return;
            SelectCard(entries[index].Code);
            selectedAt = index;
            deckGrid.EnsureVisible(index);
        }

        private void MoveSelection(PoolKey key)
        {
            int to = deckGrid.Step(SelectedIndex, key);
            if (to >= 0) SelectIndex(to);
        }

        // ---- hold to inspect ----

        // A finger held on a card shows it in the details for as long as it is down. The selection is not changed for good, and the tap a lift would make is
        // ignored (Clickable.ClickFollowsHold).
        private string peekReturn;
        private bool peeking;

        public bool Peeking => peeking;

        private void PeekCard(string code)
        {
            if (code == null || dialog.Kind != DeckModal.None || dropdown.IsOpen || levelPicker.IsOpen) return;
            if (!peeking) peekReturn = model.SelectedCode;
            peeking = true;
            model.Select(code);
            RefreshDetails();
        }

        private void EndPeek()
        {
            if (!peeking) return;
            peeking = false;
            model.Select(peekReturn);
            RefreshDetails();
        }

    }
}

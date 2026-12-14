using DuelChaos.Engine;
using TMPro;
using UnityEngine;

namespace DuelChaos.View
{
    // The deck panel, the main area: the big card count, the split into monsters / spells / traps, the extra deck, why the deck is not legal, and under the filter
    // bar one grid: each group of the deck (an "xN" badge and a minus on each card) followed by its vault (the spare copies the player owns, a plus on each).
    public sealed partial class DeckBuilderView
    {
        private RectTransform deckPanel;
        private CardGridView deckGrid;
        private TextMeshProUGUI countBig, countOf, breakdown, extraLine, reasonLine;

        public CardGridView DeckGrid => deckGrid;

        private void BuildDeck()
        {
            deckPanel = Panel("DeckPanel", layout.DeckPanel);
            var big = layout.BigCount;
            countBig = Label(deckPanel, "CountBig", "", 60 * k, theme.text, theme.displayFont, TextAlignmentOptions.BottomLeft, new Rect(big.x, big.y, big.width, 64 * k));
            countBig.overflowMode = TextOverflowModes.Overflow;   // (a line taller than its box is not cut)
            countOf = Label(deckPanel, "CountOf", "", 15 * k, theme.muted, theme.bodyFont, TextAlignmentOptions.TopLeft, new Rect(big.x, big.y + 64 * k, big.width, 22 * k));
            breakdown = Label(deckPanel, "Breakdown", "", 14 * k, theme.text, theme.bodyFont, TextAlignmentOptions.MidlineLeft, layout.Breakdown);
            extraLine = Label(deckPanel, "ExtraLine", "", 14 * k, theme.text, theme.bodyFont, TextAlignmentOptions.MidlineLeft, layout.ExtraLine);
            reasonLine = Label(deckPanel, "Reason", "", 13 * k, theme.danger, theme.bodyFont, TextAlignmentOptions.MidlineLeft, layout.ReasonLine);

            deckGrid = new CardGridView(this, deckPanel, "DeckGrid", layout.GridViewport, StatusOf);
            deckGrid.Tapped = index => TapEntry(model.Entries, index);
            deckGrid.ActionTapped = ActOnEntry;
            deckGrid.Held = PeekCard;
            deckGrid.HoldEnd = EndPeek;
        }

        private static string StatusOf(DeckEntry entry) => "";

        // The deck changed: the numbers and the verdict.
        private void RefreshDeck()
        {
            int main = model.Edit.MainCount, extra = model.Edit.ExtraCount;
            countBig.text = main.ToString();
            countOf.text = $"of {DeckValidator.MaxMain} cards";
            breakdown.text = $"Monsters {model.Monsters} · Spells {model.Spells} · Traps {model.Traps}";
            extraLine.text = $"Extra deck {extra} / {DeckValidator.MaxExtra}";
            // The top bar has no room for the Legal chip: the verdict stands here instead.
            reasonLine.text = model.Legal ? "Legal" : model.Reason;
            reasonLine.color = model.Legal ? theme.muted : theme.danger;
        }

        // A tap on a card of a grid: it is shown in the details (and keeps the keyboard on the list).
        private void TapEntry(System.Collections.Generic.IReadOnlyList<DeckEntry> list, int index)
        {
            if (index < 0 || index >= list.Count || list[index].IsHeader || dialog.Kind != DeckModal.None || dropdown.IsOpen || levelPicker.IsOpen) return;
            SetFocus(PoolFocus.List);
            SelectCard(list[index].Code);
        }

        // The minus of a deck card (one copy down to its vault) or the plus of a vault card (one copy up into the deck), or the reason it cannot happen.
        private void ActOnEntry(int index)
        {
            var entries = model.Entries;
            if (index < 0 || index >= entries.Count || entries[index].IsHeader || dialog.Kind != DeckModal.None || dropdown.IsOpen || levelPicker.IsOpen) return;
            var entry = entries[index];
            string reason;
            if (entry.IsVault)
            {
                model.Select(entry.Code);
                reason = model.Add(entry.Code);
                statusNote = "";
                RefreshAll();
            }
            else reason = RemoveCode(entry.Code);
            if (reason.Length > 0) Message(reason);
        }

        // One copy of this card out of the deck (the minus of a card).
        public string RemoveCode(string code)
        {
            string reason = model.Remove(code);
            statusNote = "";
            RefreshAll();
            return reason;
        }
    }
}

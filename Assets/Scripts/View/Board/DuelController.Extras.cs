using System.Collections;
using DuelChaos.Engine;
using UnityEngine;

namespace DuelChaos.View
{
    // Effects of stat changes and Deck search / shuffle.
    public partial class DuelController
    {
        // A monster's ATK / DEF changed by one step: the numbers on its card roll from the old value to the new one and the card swells (Jad, 2026-10-20: a
        // monster that gains +300 for each of 3 cards shows +300, +600, +900, one step after each card, not the total at once).
        private const float StatRollSeconds = 0.45f;

        private IEnumerator EffectStatsChanged(StatsChangedMessage change)
        {
            if (StartStatsChange(change)) yield return fx.Wait(StatRollSeconds);
        }

        // Starts the roll of one card's numbers (false: nothing to show); the caller waits. Several cards' rolls start together (DuelController.Parallel.cs).
        private bool StartStatsChange(StatsChangedMessage change)
        {
            var view = board.ViewOf(change.Card);
            if (view == null || !change.Card.IsFaceUp) return false;
            LogEffect($"stats:{change.Card.Name}:{change.ToAttack}/{change.ToDefense}");
            view.PlayStatChange(change.Card, change.FromAttack, change.FromDefense, change.ToAttack, change.ToDefense, 0.4f);
            board.NoteShownStats(change.Card, change.ToAttack, change.ToDefense);
            return true;
        }

        // An effect looked through a Deck (small, 0.5 s; 0.8 s with nothing found): a ring of light closes in on the Deck and the Deck pulses. With
        // nothing found, "No copies found" rises in foe-colour next to it.
        private IEnumerator EffectDeckSearched(DeckSearchedMessage search)
        {
            var seat = search.Seat;
            LogEffect($"search:{(seat.Team == Viewer.Team ? "you" : "opponent")}:{search.Found}");
            Vector2 deckAt = fx.Local(board.ZoneCentre(seat, ZoneKind.Deck, 0));
            fx.Flash(deckAt, Ui.WithAlpha(Side(seat), 0.6f), 240, 0.3f, ring: true, inward: true);
            fx.Pulse(board.ZoneRect(seat, ZoneKind.Deck, 0), 0.1f);
            if (search.Found > 0) { yield return fx.Wait(0.3f); yield break; }
            // The text starts a little towards the middle of the board: above a bottom Deck, below a top one.
            Vector2 at = deckAt + new Vector2(0, board.IsBottom(seat) ? 120 : -120);
            fx.FloatText("No copies found", Palette.Muted, at, 30, at.y > 0 ? -1 : 1, "NoCopies");
            yield return fx.Wait(0.8f);
        }

        // Any Deck that is shuffled during the duel (a search, a card put back into the Deck, the Noblemen...) (small, 0.8 s): the riffle animation and
        // the shuffle sound; a you-colour ring and a pulse of the Deck when the cards are together again.
        private IEnumerator EffectDeckShuffled(DeckShuffledMessage shuffled)
        {
            var seat = shuffled.Seat;
            LogEffect($"shuffle:{(seat.Team == Viewer.Team ? "you" : "opponent")}");
            AudioLibrary.Play(AudioEvents.CardShuffle);
            Vector2 deckAt = fx.Local(board.ZoneCentre(seat, ZoneKind.Deck, 0));
            yield return fx.Riffle(deckAt, theme.BackFor(seat.Team.Index), board.ZoneCardScale(seat), board.AngleOf(seat), 0.8f).ToYieldInstruction();
            fx.Flash(deckAt, Ui.WithAlpha(Side(seat), 0.5f), 170, 0.22f, ring: true);
            fx.Pulse(board.ZoneRect(seat, ZoneKind.Deck, 0), 0.08f);
        }
    }
}

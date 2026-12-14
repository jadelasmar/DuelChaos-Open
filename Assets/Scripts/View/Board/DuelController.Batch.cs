using System.Collections;
using System.Collections.Generic;
using DuelChaos.Engine;

namespace DuelChaos.View
{
    // Several cards that move the same plain way in a row (Gilded Warden: every hand discarded, then every player draws) fly together instead of one
    // after another (Jad, 2026-11-22). Only moves with nothing to read on the way are batched: discards from a hand to the Graveyard, and draws that are not
    // a search (a searched card is shown to everybody). The opening deal keeps its one-by-one deal.
    public partial class DuelController
    {
        private readonly List<CardMovedMessage> batch = new List<CardMovedMessage>();
        private int batchRunning;

        private static bool IsPlainDiscard(DuelMessage message) => message is CardMovedMessage move && move.From == Zone.Hand && move.To == Zone.Graveyard;
        private bool IsPlainDraw(DuelMessage message) => !openingDeal && IsDraw(message) && ((CardMovedMessage)message).Cause != MoveCause.Searched;

        // The message just taken from the inbox plus every following message of the same kind; false (and nothing taken) when there is no second one.
        private bool TakeBatch(DuelMessage first)
        {
            batch.Clear();
            bool discards = IsPlainDiscard(first), draws = !discards && IsPlainDraw(first);
            if (!discards && !draws) return false;
            if (inbox.Count == 0 || !(discards ? IsPlainDiscard(inbox.Peek()) : IsPlainDraw(inbox.Peek()))) return false;
            if (draws && !DrawsOfSeveralSeats(((CardMovedMessage)first).Seat)) return false;   // one player's draw (Gilded Keeper) keeps the one-by-one show
            batch.Add((CardMovedMessage)first);
            while (inbox.Count > 0 && (discards ? IsPlainDiscard(inbox.Peek()) : IsPlainDraw(inbox.Peek())))
            {
                var next = (CardMovedMessage)inbox.Dequeue();
                Handle(next);
                batch.Add(next);
            }
            if (draws)
                foreach (var move in batch) drawsInFlight[move.Seat] = (drawsInFlight.TryGetValue(move.Seat, out int n) ? n : 0) + 1;
            return true;
        }

        private bool DrawsOfSeveralSeats(Seat first)
        {
            foreach (var message in inbox)
            {
                if (!IsPlainDraw(message)) return false;
                if (((CardMovedMessage)message).Seat != first) return true;
            }
            return false;
        }

        private readonly Dictionary<Seat, int> batchTaken = new Dictionary<Seat, int>();

        // Round by round (Jad, 2026-11-22): every player's first card at the same time, then every player's second card, and so on. No beam before it:
        // the batch starts at once.
        private IEnumerator RunBatch()
        {
            try
            {
                batchTaken.Clear();
                int rounds = 0;
                foreach (var move in batch)
                {
                    int n = (batchTaken.TryGetValue(move.FromSeat, out int taken) ? taken : 0) + 1;
                    batchTaken[move.FromSeat] = n;
                    if (n > rounds) rounds = n;
                }
                for (int round = 1; round <= rounds; round++)
                {
                    batchTaken.Clear();
                    batchRunning = 0;
                    foreach (var move in batch)
                    {
                        var seat = move.FromSeat;
                        int n = (batchTaken.TryGetValue(seat, out int taken) ? taken : 0) + 1;
                        batchTaken[seat] = n;
                        if (n != round) continue;
                        batchRunning++;
                        StartCoroutine(OneOfBatch(move));
                    }
                    while (batchRunning > 0) yield return null;
                }
            }
            finally
            {
                batch.Clear();
                animating = false;   // the board is redrawn now, with everything that happened
                dirty = true;
                drawsInFlight.Clear();
            }
        }

        private IEnumerator OneOfBatch(CardMovedMessage move)
        {
            try { yield return EffectCardMoved(move, batched: true); }
            finally { batchRunning--; }
        }
    }
}

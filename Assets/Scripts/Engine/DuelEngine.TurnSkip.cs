
namespace DuelChaos.Engine
{
    // Gamble: "skip your next turn". The whole turn passes without a single phase (Jad, 2026-11-03): the turn number still counts.
    public partial class DuelEngine
    {
        // The turn about to start belongs to a seat that skips it: announce it and go straight on to the next seat's turn.
        private bool TurnIsSkipped()
        {
            if (ActiveSeat.SkipTurnOn != TurnNumber) return false;
            ActiveSeat.SkipTurnOn = 0;
            Send(new TurnSkippedMessage(ActiveSeat, TurnNumber));
            return true;
        }

        // Marks the next turn of the seat as skipped. A turn that is already skipped stays one skipped turn.
        internal void SkipNextTurnOf(Seat seat)
        {
            if (seat.SkipTurnOn > TurnNumber) return;
            seat.SkipTurnOn = NextTurnOfSeat(seat);
        }
    }
}

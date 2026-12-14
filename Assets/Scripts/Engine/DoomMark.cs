namespace DuelChaos.Engine
{
    // The countdown on a monster marked by Jade Totem or Velvet Herald (Card.Doom; null = never marked, or the mark ended when it left the field).
    public sealed class DoomMark
    {
        public int TurnsLeft { get; internal set; }   // the End Phases of Team's turns still to wait; 0 = it is destroyed now
        public Card Source { get; }                   // the card that marked it (may be in the Graveyard by now): the viewer names it
        public bool Counting { get; internal set; }   // false during the turn of the attack: the screen shows the countdown from the next turn on (Jad, 2026-10-15)
        internal Team Team { get; }                   // whose turns count
        internal int MarkedOnTurn { get; }

        internal DoomMark(int turns, Card source, Team team, int markedOnTurn)
        {
            TurnsLeft = turns;
            Source = source;
            Team = team;
            MarkedOnTurn = markedOnTurn;
        }
    }
}

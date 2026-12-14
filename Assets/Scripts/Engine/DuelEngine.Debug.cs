using System.Linq;
using System.Text;

namespace DuelChaos.Engine
{
    // Cheats for the debug panel and for tests. They still go through the normal
    // engine paths (MoveCard, ChangeLifePoints, GoToPhase), so the UI gets the usual messages.
    // The UI only shows the debug panel in development builds.
    public partial class DuelEngine
    {
        // Put a brand-new card into a seat's hand (it passes through the deck so a CardMoved is sent).
        public void DebugAddToHand(Seat seat, Card card)
        {
            card.Seat = seat;
            card.Engine = this;   // a card made by the Lab was never in a deck at the start
            card.Zone = Zone.Deck;
            seat.Deck.Add(card);
            MoveCard(card, Zone.Hand);
        }

        // The test lab: a seat draws several cards at once (one "draw" for the triggers, no hand limit).
        public void DebugDrawCards(Seat seat, int count) => DrawMany(seat, count);

        // The Card Lab: put a brand-new card anywhere. The card passes through the seat's deck first, so a CardMoved is sent.
        // zone Deck = on top of the deck (no message). slot = a zone number to use if it is free (otherwise the first free one).
        // The card can be used at once: it counts as placed on turn 0.
        public void DebugPlace(Card card, Seat seat, Zone zone, Position position = Position.FaceUpAttack, int slot = -1)
        {
            card.Seat = seat;
            card.Engine = this;
            if (zone == Zone.SpellTrapZone && card.IsFieldSpell) zone = Zone.FieldZone;   // a Field Spell has its own zone
            card.Zone = Zone.Deck;
            seat.Deck.Add(card);
            if (zone == Zone.Deck) return;
            card.Position = position;
            card.TurnPlaced = 0;
            MoveCard(card, zone, MoveCause.Other, slot);
        }

        // The test lab: destroy a card on purpose. It goes to the Graveyard as "Destroyed", exactly like an effect would send it, so its
        // Equip Cards fall off and "when destroyed" cards can react.
        public void DebugDestroy(Card card)
        {
            if (card.Zone == Zone.Graveyard) return;
            MoveCard(card, Zone.Graveyard, MoveCause.Destroyed);
            RunTriggersIfIdle();
        }

        // The test lab: take a card out of the duel completely (no destruction, nothing reacts except the cards it was holding on to).
        public void DebugRemove(Card card)
        {
            if (card.Zone != Zone.Deck) MoveCard(card, Zone.Deck);
            card.Seat.Deck.Remove(card);
            RunTriggersIfIdle();
        }

        // The test lab: move a card of the duel to its owner's Hand, Graveyard or Deck (top). The move is not a draw or a destruction.
        public void DebugMove(Card card, Zone zone)
        {
            if (card.Zone == zone) return;
            MoveCard(card, zone);
            RunTriggersIfIdle();
        }

        // The test lab: turn a card on the field (face-up / face-down, attack / defense). A flipped monster does not start its FLIP effect.
        public void DebugTurnCard(Card card, Position position)
        {
            Require(CheckCanAct());
            if (card.Position == position) return;
            SetPosition(card, position, false);
        }

        // The Card Lab: change the printed ATK / DEF of a card (-1 = keep).
        public void DebugSetStats(Card card, int attack, int defense)
        {
            if (attack >= 0) card.Attack = attack;
            if (defense >= 0) card.Defense = defense;
        }

        // The test lab's CLEAR button: every card of every player leaves the table (fields, hands, Graveyards, removed cards and Decks), so the next
        // test starts empty. The cards are simply dropped, nothing reacts to it (no Graveyard, no trigger), and the marks of the last test are forgotten
        // (also this turn's Normal Summon, so the next test may summon again). The screen draws the empty table on its next refresh.
        public void DebugClearTable()
        {
            Require(CheckCanAct());
            foreach (var seat in TurnOrder)
            {
                foreach (var slots in new[] { seat.MonsterZones, seat.SpellTrapZones, seat.FieldZones })
                    for (int i = 0; i < slots.Length; i++) slots[i] = null;
                seat.Hand.Clear();
                seat.Graveyard.Clear();
                seat.Banished.Clear();
                seat.Deck.Clear();
                seat.NormalSummonedOnTurn = 0;
                seat.LastMonsterLossTurn = 0;
                seat.SkipNextDraw = false;
            }
            foreach (var team in Teams)
            {
                team.SkipNextDraw = false;
                team.SummonLockTurn = 0;
                team.SummonLockedBy = null;
                team.NoBattleDamageTurn = 0;
            }
            triggerQueue.Clear();
        }

        public void DebugSetLifePoints(Team team, int lifePoints) =>
            ChangeLifePoints(team, lifePoints - team.LifePoints);

        // Jump forward to a later phase of this turn, ignoring the phase rules (End = end the turn).
        // A phase that is not ahead of us does nothing.
        // The test lab: the seat skips its next turn (what Gamble does), so the screens can be checked without playing a card that skips it.
        public void DebugSkipNextTurn(Seat seat) => SkipNextTurnOf(seat);

        public void DebugSkipToPhase(Phase phase)
        {
            Require(CheckCanAct());
            if (phase <= CurrentPhase) return;
            if (phase == Phase.End) Run(EndPhase());   // no "end of the phase" window: a debug jump skips it
            else EnterPhase(phase);
        }

        // A readable dump of the whole duel, for the console.
        public string DebugDescribe()
        {
            var text = new StringBuilder();
            text.AppendLine($"Turn {TurnNumber}, {ActiveSeat} in {CurrentPhase}{(IsOver ? $", OVER winner {Winner}" : "")}");
            if (PendingPrompt != null) text.AppendLine("Prompt: " + PendingPrompt);
            foreach (var team in Teams)
            {
                text.AppendLine($"{team}: {team.LifePoints} LP");
                foreach (var seat in team.Seats)
                {
                    text.AppendLine($"  {seat}: deck {seat.Deck.Count}, grave {seat.Graveyard.Count}");
                    text.AppendLine("    hand: " + string.Join(", ", seat.Hand));
                    text.AppendLine("    monsters: " + string.Join(", ", seat.MonsterZones.Select(c => c == null ? "-" : $"{c} ({c.Position})")));
                    text.AppendLine("    spells/traps: " + string.Join(", ", seat.SpellTrapZones.Select(c => c == null ? "-" : $"{c} ({(c.IsFaceUp ? "up" : "set")})")));
                }
            }
            return text.ToString();
        }
    }
}

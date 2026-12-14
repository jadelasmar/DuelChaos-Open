namespace DuelChaos.Engine
{
    // Everything the engine tells the outside world is a message.
    // The UI only listens to these; the recorded list of them is also the replay.
    public abstract class DuelMessage { }

    public class NewTurnMessage : DuelMessage
    {
        public Seat Seat { get; }
        public int TurnNumber { get; }
        public NewTurnMessage(Seat seat, int turnNumber) { Seat = seat; TurnNumber = turnNumber; }
        public override string ToString() => $"NewTurn {TurnNumber}: {Seat}";
    }

    public class NewPhaseMessage : DuelMessage
    {
        public Phase Phase { get; }
        public NewPhaseMessage(Phase phase) { Phase = phase; }
        public override string ToString() => $"NewPhase {Phase}";
    }

    public class CardMovedMessage : DuelMessage
    {
        public Card Card { get; }
        public Seat Seat { get; }       // the seat the card is NOW at: its controller on a field, its owner anywhere else
        public Seat FromSeat { get; }   // the seat it came from (a monster taken from the opponent's Graveyard starts at the opponent's pile)
        public Zone From { get; }
        public Zone To { get; }
        public int FromSlot { get; }   // which zone number (0-4) of a Monster / Spell & Trap Zone it left, or -1
        public int ToSlot { get; }     // which zone number it arrived in, or -1. The state of the duel may have moved on by the time a view plays this message.
        public MoveCause Cause { get; }
        public bool FaceUp { get; }    // how the card lay when it moved (a field arrival: as it arrives; a field departure: as it left), so a log line names a face-down card only to those who may see it
        public CardMovedMessage(Card card, Seat seat, Zone from, Zone to, int fromSlot = -1, int toSlot = -1, MoveCause cause = MoveCause.Other, Seat fromSeat = null)
        { Card = card; Seat = seat; FromSeat = fromSeat ?? seat; From = from; To = to; FromSlot = fromSlot; ToSlot = toSlot; Cause = cause; FaceUp = card.IsFaceUp; }
        public override string ToString() => $"CardMoved {Card} ({Seat}) {From} -> {To}";
    }

    // A Deck was shuffled (search, return to Deck, the Noblemen...): the view plays the shuffle animation and sound.
    public class DeckShuffledMessage : DuelMessage
    {
        public Seat Seat { get; }
        public DeckShuffledMessage(Seat seat) { Seat = seat; }
        public override string ToString() => $"DeckShuffled {Seat}";
    }

    // An effect looks through a Deck for cards (the Noblemen: "all cards of the same name"). found = how many it found; the view says "No copies found" for 0.
    public class DeckSearchedMessage : DuelMessage
    {
        public Seat Seat { get; }
        public int Found { get; }
        public DeckSearchedMessage(Seat seat, int found) { Seat = seat; Found = found; }
        public override string ToString() => $"DeckSearched {Seat}: {Found} found";
    }

    // A player's Draw Phase was skipped (Mossy Wisp, Slate Beacon): the log says so.
    public class DrawSkippedMessage : DuelMessage
    {
        public Seat Seat { get; }
        public DrawSkippedMessage(Seat seat) { Seat = seat; }
        public override string ToString() => $"DrawSkipped {Seat}";
    }

    public class LifeChangedMessage : DuelMessage
    {
        public Team Team { get; }
        public int NewLifePoints { get; }
        public LifeChangedMessage(Team team, int newLifePoints) { Team = team; NewLifePoints = newLifePoints; }
        public override string ToString() => $"LifeChanged {Team}: {NewLifePoints}";
    }

    public class PositionChangedMessage : DuelMessage
    {
        public Card Card { get; }
        public Position Position { get; }
        public PositionChangedMessage(Card card, Position position) { Card = card; Position = position; }
        public override string ToString() => $"PositionChanged {Card}: {Position}";
    }

    public class AttackMessage : DuelMessage
    {
        public Card Attacker { get; }
        public Card Target { get; }   // null = direct attack
        public AttackMessage(Card attacker, Card target) { Attacker = attacker; Target = target; }
        public override string ToString() => $"Attack {Attacker} -> {(Target == null ? "direct" : Target.Name)}";
    }

    // The ATK / DEF of a face-up monster changed (an effect gave it more, a card left the hand Iron Beacon counts, an Equip Card went on, a bonus ended). The screen
    // rolls the numbers from the old to the new value, one message per step, so a monster that gains +300 for each of 3 cards shows +300, +600, +900
    // (Jad, 2026-10-20: "increase partially after each card").
    public class StatsChangedMessage : DuelMessage
    {
        public Card Card { get; }
        public int FromAttack { get; }
        public int FromDefense { get; }
        public int ToAttack { get; }
        public int ToDefense { get; }
        public StatsChangedMessage(Card card, int fromAttack, int fromDefense, int toAttack, int toDefense)
        {
            Card = card; FromAttack = fromAttack; FromDefense = fromDefense; ToAttack = toAttack; ToDefense = toDefense;
        }
        public override string ToString() => $"StatsChanged {Card}: {FromAttack}/{FromDefense} -> {ToAttack}/{ToDefense}";
    }

    public class ChainStartMessage : DuelMessage
    {
        public override string ToString() => "ChainStart";
    }

    // A card was activated and added to the chain.
    public class ChainLinkMessage : DuelMessage
    {
        public ChainLink Link { get; }
        public ChainLinkMessage(ChainLink link) { Link = link; }
        public override string ToString() => $"ChainLink {Link.Number}: {Link.Card} ({Link.Card.Seat})";
    }

    public class ChainSolvingMessage : DuelMessage
    {
        public ChainLink Link { get; }
        public ChainSolvingMessage(ChainLink link) { Link = link; }
        public override string ToString() => $"ChainSolving {Link.Number}: {Link.Card}{(Link.Negated ? " (negated)" : "")}";
    }

    public class ChainEndMessage : DuelMessage
    {
        public override string ToString() => "ChainEnd";
    }

    // The engine is waiting: the UI shows the prompt to Prompt.Seat and calls an Answer... method.
    public class PromptMessage : DuelMessage
    {
        public Prompt Prompt { get; }
        public PromptMessage(Prompt prompt) { Prompt = prompt; }
        public override string ToString() => $"Prompt {Prompt}";
    }

    // A player looked at a card they may not keep seeing (Inspection, Copper Keeper). Public on purpose: everybody learns THAT it happened and whose card it was,
    // nobody learns WHICH card: the message carries no card, so no log, no screen and no network line can show it.
    public class CardLookedAtMessage : DuelMessage
    {
        public Seat Looker { get; }
        public Seat Owner { get; }
        public bool FromHand { get; }
        public CardLookedAtMessage(Seat looker, Seat owner, bool fromHand) { Looker = looker; Owner = owner; FromHand = fromHand; }
        public override string ToString() => $"{Looker} looked at {(FromHand ? "a card in the hand" : "a face-down card")} of {Owner}";
    }

    // A card declared a card name (a name declaration): the log shows it.
    public class CardDeclaredMessage : DuelMessage
    {
        public Card Card { get; }
        public string DeclaredName { get; }
        public CardDeclaredMessage(Card card, string declaredName) { Card = card; DeclaredName = declaredName; }
        public override string ToString() => $"CardDeclared {Card}: {DeclaredName}";
    }

    // A face-up card stopped an effect (Slate Keeper negating a FLIP effect). The screen shows it, so the player sees why nothing happened.
    public class EffectNegatedMessage : DuelMessage
    {
        public Card Source { get; }    // the card that negates
        public Card Negated { get; }   // the card whose effect did not start
        public EffectNegatedMessage(Card source, Card negated) { Source = source; Negated = negated; }
        public override string ToString() => $"EffectNegated {Negated} by {Source}";
    }

    // What a card's effect did to another card (only a notice for the screen, so the player sees WHO did WHAT to WHICH card; the game state
    // is already changed). Amount: the ATK change for Boosted / Weakened / Equipped (0 when not about ATK).
    public enum AffectKind { Stopped, Negated, Boosted, Weakened, Redirected, PositionForced, Equipped }

    public class CardAffectedMessage : DuelMessage
    {
        public Card Source { get; }
        public Card Target { get; }
        public AffectKind Kind { get; }
        public int Amount { get; }
        public CardAffectedMessage(Card source, Card target, AffectKind kind, int amount = 0) { Source = source; Target = target; Kind = kind; Amount = amount; }
        public override string ToString() => $"Affected {Target} by {Source}: {Kind} {Amount}";
    }

    // A set card that waits for this very moment could not be used, and Reason says why (Hollow Mantle with no Defense Position monster to aim at).
    public class CardNotUsableMessage : DuelMessage
    {
        public Card Card { get; }
        public string Reason { get; }
        public CardNotUsableMessage(Card card, string reason) { Card = card; Reason = reason; }
        public override string ToString() => $"NotUsable {Card}: {Reason}";
    }

    // A turn that is skipped (Gamble): it has no phase at all; the next player's turn starts at once.
    public class TurnSkippedMessage : DuelMessage
    {
        public Seat Seat { get; }
        public int TurnNumber { get; }
        public TurnSkippedMessage(Seat seat, int turnNumber) { Seat = seat; TurnNumber = turnNumber; }
        public override string ToString() => $"TurnSkipped {TurnNumber}: {Seat}";
    }

    public class DuelEndMessage : DuelMessage
    {
        public Team WinningTeam { get; }
        public EndReason Reason { get; }
        public DuelEndMessage(Team winningTeam, EndReason reason) { WinningTeam = winningTeam; Reason = reason; }
        public override string ToString() => $"DuelEnd winner {WinningTeam} ({Reason})";
    }
}

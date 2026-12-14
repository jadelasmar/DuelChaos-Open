using System;
using DuelChaos.Engine;

namespace DuelChaos.View
{
    // One log line in two wordings. The full one names a card; the neutral one does not. SeenBy = the teams (bit of Team.Index) that may read the full one,
    // Everyone = all. A neutral text of "" means the others get no line at all. The log keeps both and picks by the team that looks at the screen right now,
    // so a hot-seat screen that changes hands never shows one team the other's hidden card.
    public readonly struct LogLine
    {
        public const int Everyone = -1;
        public readonly string Full, Neutral;
        public readonly int SeenBy;

        public LogLine(string full, string neutral, int seenBy) { Full = full; Neutral = neutral; SeenBy = seenBy; }
        public static LogLine Plain(string text) => new LogLine(text, text, Everyone);

        public string For(Team viewer) => SeenBy == Everyone || (viewer != null && (SeenBy >> viewer.Index & 1) != 0) ? Full : Neutral;
    }

    // The log lines that name a card, made from the engine's messages. Hidden information (a hand card, a face-down card) is named only to the teams that may see it
    // (the same rule as DuelController.CanSee: your own team's hand and Set cards, a hand that a card shows). Everything else is a plain line.
    // Pure: no Unity, no state besides the engine it asks, so a test can run a whole duel through it.
    public static class LogText
    {
        // The line for a message that names a card, with the seat it is about; null for a message that has no such line.
        public static (LogLine line, Seat about)? Describe(DuelMessage message, IDuelState engine, Func<Seat, string> seatName, Func<AffectKind, int, string> affectLabel)
        {
            switch (message)
            {
                case CardMovedMessage move:
                    return (Move(move, engine, seatName), move.Seat);
                case PositionChangedMessage position:
                    return (PositionChange(position), position.Card.Seat);
                case AttackMessage attack:
                    return (Attack(attack), attack.Attacker.Seat);
                case CardDeclaredMessage declared:
                    return (LogLine.Plain($"{declared.Card} declares \"{declared.DeclaredName}\": it can not be played."), declared.Card.Seat);
                case CardAffectedMessage affected:
                    return (Affected(affected, affectLabel), affected.Source.Seat);
                case ChainLinkMessage link:
                    return (LogLine.Plain($"Chain link {link.Link.Number}: {link.Link.Card} is activated."), link.Link.Card.Seat);
                case ChainSolvingMessage solving:
                    return (LogLine.Plain($"Link {solving.Link.Number} resolves: {solving.Link.Card}{(solving.Link.Negated ? " (negated)" : "")}."), solving.Link.Card.Seat);
                default:
                    return null;
            }
        }

        public static LogLine Move(CardMovedMessage move, IDuelState engine, Func<Seat, string> seatName)
        {
            string player = seatName(move.Seat);
            var card = move.Card;
            bool fromField = IsField(move.From);
            bool toField = IsField(move.To);
            bool fromPublicPile = move.From == Zone.Graveyard || move.From == Zone.Banished;   // everybody has seen the card already
            bool faceDown = !move.FaceUp;

            if (move.From == Zone.Deck && move.To == Zone.Hand)
                return LogLine.Plain(move.Cause == MoveCause.Searched ? $"{player} adds {card} from the Deck to the hand." : $"{player} draws a card.");
            if (move.From == Zone.Hand && move.To == Zone.MonsterZone)
                return LogLine.Plain(move.FaceUp ? $"{player} summons {card}." : $"{player} sets a monster.");
            if (move.From == Zone.Hand && (move.To == Zone.SpellTrapZone || move.To == Zone.FieldZone) && faceDown)
                return LogLine.Plain($"{player} sets a spell/trap.");
            if (move.To == Zone.MonsterZone && move.From == Zone.MonsterZone)
                return Hide(faceDown, $"{player} takes control of {card}.", $"{player} takes control of a face-down monster.", move, engine);
            if (move.To == Zone.MonsterZone)   // a Special Summon; face-down it is a Set monster (SummonFromDeck, OpalMantle, MossyBadger...)
                return Hide(faceDown && !fromPublicPile, $"{card} is special summoned.", "A face-down monster is special summoned.", move, engine);
            if (move.To == Zone.Banished)
                return LogLine.Plain($"{card} is removed from play.");
            if (move.To == Zone.Graveyard)
                return LogLine.Plain($"{card} goes to the graveyard.");   // a pile everybody may look at
            if (move.To == Zone.Hand && (fromField || move.From == Zone.Graveyard))
                return Hide(fromField && faceDown, $"{card} returns to {player}'s hand.", $"A face-down card returns to {player}'s hand.", move, engine);
            if (move.To == Zone.Hand)
                return LogLine.Plain($"{player} adds a card to their hand.");
            if (move.To == Zone.Deck)
            {
                string full = $"{card} goes back to {player}'s Deck.";
                if (move.From == Zone.Hand) return Hide(true, full, $"A card from the hand goes back to {player}'s Deck.", move, engine);
                return Hide(fromField && faceDown, full, $"A face-down card goes back to {player}'s Deck.", move, engine);
            }
            if (toField)
                return Hide(faceDown, $"{card} is placed on the field.", "A face-down card is placed on the field.", move, engine);
            return LogLine.Plain("");
        }

        // A Set card that waited for this window could not be used: only its controller's team reads which card and why. The reason alone would give the card away
        // (Hollow Mantle: "no other face-up monster"), so the others get no line.
        public static LogLine NotUsable(CardNotUsableMessage notUsable) =>
            new LogLine($"{notUsable.Card} could not be used: {notUsable.Reason}", "", Bit(notUsable.Card.Seat));

        public enum ToastRoute { Now, WhenOwnerLooks, Never }

        // Where the toast of NotUsable goes. The viewer is the team at the screen right now. Hot-seat shares one screen: the owner's team gets it when the screen faces
        // them. In a LAN game the owner's own machine shows it at once, the others' never. The test lab is one person's tool.
        public static ToastRoute NotUsableRoute(Team owner, Team viewer, bool testLab, bool hotSeat) =>
            testLab || owner == viewer ? ToastRoute.Now : hotSeat ? ToastRoute.WhenOwnerLooks : ToastRoute.Never;

        // Setting a card (or turning it face-down) is also a position change: only its team may read which card.
        public static LogLine PositionChange(PositionChangedMessage position)
        {
            string full = $"{position.Card} is now in {(position.Position == Position.FaceUpAttack ? "attack" : "defense")} position.";
            return position.Position == Position.FaceDownDefense ? new LogLine(full, "A card is set face-down.", Bit(position.Card.Seat)) : LogLine.Plain(full);
        }

        public static LogLine Attack(AttackMessage attack)
        {
            if (attack.Target == null) return LogLine.Plain($"{attack.Attacker} attacks directly.");
            string full = $"{attack.Attacker} attacks {attack.Target}.";
            if (attack.Target.IsFaceUp || attack.Target.Zone != Zone.MonsterZone) return LogLine.Plain(full);
            return new LogLine(full, $"{attack.Attacker} attacks a face-down monster.", Bit(attack.Target.Seat));
        }

        public static LogLine Affected(CardAffectedMessage affected, Func<AffectKind, int, string> affectLabel)
        {
            string label = affectLabel(affected.Kind, affected.Amount);
            string full = $"{affected.Source}: {label} ({affected.Target}).";
            var target = affected.Target;
            bool hidden = target.Zone == Zone.Hand || ((target.Zone == Zone.MonsterZone || target.Zone == Zone.SpellTrapZone || target.Zone == Zone.FieldZone) && !target.IsFaceUp);
            return hidden ? new LogLine(full, $"{affected.Source}: {label} (a card).", Bit(target.Seat)) : LogLine.Plain(full);
        }

        // A line that names a hidden card: the teams that may read the name are the ones that had the card (its old and its new seat: the controller sees a Set card, the player sees a hand, as in DuelController.CanSee), plus the team that
        // a face-up Eye of Truth / Bell / Umber Keeper entitles to the hand it came from.
        private static LogLine Hide(bool hidden, string full, string neutral, CardMovedMessage move, IDuelState engine)
        {
            if (!hidden) return LogLine.Plain(full);
            int seen = Bit(move.FromSeat) | Bit(move.Seat);
            if (move.From == Zone.Hand)
                foreach (var team in engine.Teams)
                    if (engine.HandShownTo(move.FromSeat, team.Seats[0])) seen |= 1 << team.Index;
            return new LogLine(full, neutral, seen);
        }

        private static int Bit(Seat seat) => 1 << seat.Team.Index;
        private static bool IsField(Zone zone) => zone == Zone.MonsterZone || zone == Zone.SpellTrapZone || zone == Zone.FieldZone;
    }
}

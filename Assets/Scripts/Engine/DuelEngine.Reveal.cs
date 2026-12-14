namespace DuelChaos.Engine
{
    // Hands that must be shown (Night Warden, Ivory Totem, Umber Keeper; Jad's rulings of 2026-11-04 in Docs/rules.md). A shown hand is
    // not a message and not a prompt: it is a state of the duel that every machine computes the same way, and the screen draws the hand face-up for the viewers
    // that are entitled to it. The entitlement is per TEAM (teammates may look at each other's hands, so a hand shown to a player is shown to the team).
    public partial class DuelEngine
    {
        // Does a face-up, un-negated card make the hand of `owner` visible to `viewer`? A player's own team always sees its hands; this is only about the others.
        public bool HandShownTo(Seat owner, Seat viewer)
        {
            if (owner.Team == viewer.Team) return true;
            foreach (var seat in TurnOrder)
                if (HandShownBy(seat.SpellTrapZones, owner, viewer) || HandShownBy(seat.MonsterZones, owner, viewer)) return true;
            return false;
        }

        private bool HandShownBy(Card[] zone, Seat owner, Seat viewer)
        {
            foreach (var card in zone)
            {
                if (card == null || card.RevealMode == null || !card.IsFaceUp || EffectNegated(card)) continue;
                var controller = card.Seat;
                var partner = card.ChosenSeat;   // the opponent picked when the card first applied (1v1: the only opponent)
                switch (card.RevealMode)
                {
                    case "bell":   // the controller and the picked opponent show their hands to each other
                        if (partner == null) break;
                        if ((owner == controller && viewer.Team == partner.Team) || (owner == partner && viewer.Team == controller.Team)) return true;
                        break;
                    case "eye":    // the picked opponent shows their hand to the controller's team
                        if (partner != null && owner == partner && viewer.Team == controller.Team) return true;
                        break;
                    case "respect": // during each turn, the player whose turn it is shows their hand to the other team
                        if (owner == ActiveSeat) return true;
                        break;
                }
            }
            return false;
        }

        // A private look happened: the log learns that, never what was seen.
        internal void NoteLook(Seat looker, Seat owner, bool fromHand) => Send(new CardLookedAtMessage(looker, owner, fromHand));
    }
}

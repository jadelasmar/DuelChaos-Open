namespace DuelChaos.Engine
{
    // Hidden information: the one place that says who may know what a card is right now. It is a pure reading of the
    // duel state, so the screen of a player, the filter that decides what a server sends to a seat (ViewFilter) and the tests all ask the same question.
    //   hand            the owner's team (a teammate sees the hand), and a team that a face-up Night Warden / Ivory Totem / Umber Keeper entitles
    //   Deck, Fusion Deck   the owner only (the Fusion Deck is secret even from the teammate: rulebook section 5)
    //   field cards     face-up cards: everybody; a face-down monster or a Set card: the controller's team
    //   Graveyard, Banished: everybody
    // Counts, life points, the phase, positions and the chain are never hidden: only what a card IS.
    public partial class DuelEngine
    {
        public bool CanSee(Card card, Seat viewer)
        {
            switch (card.Zone)
            {
                case Zone.Hand: return HandShownTo(card.Seat, viewer);
                case Zone.Deck:
                case Zone.ExtraDeck: return card.Seat == viewer;
                case Zone.MonsterZone:
                case Zone.SpellTrapZone:
                case Zone.FieldZone: return card.IsFaceUp || card.Seat.Team == viewer.Team;
                default: return true;
            }
        }
    }
}

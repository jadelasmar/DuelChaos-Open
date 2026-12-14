using System;
using System.Collections.Generic;
using System.Linq;

namespace DuelChaos.Engine
{
    // What ONE seat is told. A server that runs the duel makes one ViewFilter for each seat and turns every message of
    // the engine into zero or more ViewEvents for that seat, so a player's machine never receives a card it may not see. The rule of who may see a card is the engine's
    // (DuelEngine.CanSee); this class only applies it to the 24 kinds of message, at the moment the message is sent (the engine state is the state of that moment).
    //
    //   a card a seat may see   -> its handle, place and code
    //   a card it may not see   -> its handle and place only (a masked ViewCard)
    //   activating a card       -> reveals it to everybody (the chain link carries the code)
    //   a question              -> to its seat only, with the cards that seat may see; every other seat is told "seat Y is deciding" and nothing else
    //   a private look          -> the looker gets the card in the question; nobody else is told which
    //   "could not be used"     -> the owner's team gets the card and the reason; nobody else is told anything (the reason alone would give the card away)
    // A message type that has no case here throws, so a new one cannot be sent unfiltered (ViewFilterTests checks every type by reflection).
    public sealed class ViewFilter
    {
        // The message types this filter knows. A test compares it with every DuelMessage class of the engine.
        public static readonly IReadOnlyList<Type> HandledMessages = new[]
        {
            typeof(NewTurnMessage), typeof(NewPhaseMessage), typeof(CardMovedMessage), typeof(DeckShuffledMessage), typeof(DeckSearchedMessage), typeof(DrawSkippedMessage),
            typeof(LifeChangedMessage), typeof(PositionChangedMessage), typeof(AttackMessage), typeof(StatsChangedMessage), typeof(ChainStartMessage), typeof(ChainLinkMessage),
            typeof(ChainSolvingMessage), typeof(ChainEndMessage), typeof(PromptMessage), typeof(CardLookedAtMessage), typeof(CardDeclaredMessage), typeof(EffectNegatedMessage),
            typeof(CardAffectedMessage), typeof(CardNotUsableMessage), typeof(TurnSkippedMessage), typeof(DuelEndMessage),
        };

        private readonly DuelEngine engine;
        private readonly CardHandles handles;
        private readonly Seat viewer;

        // Tests only: a filter that tells every card to everybody, which is what the old lockstep payload amounted to. The leak test must fail with it (the negative control).
        internal bool RevealEverything;

        public ViewFilter(DuelEngine engine, CardHandles handles, Seat viewer)
        {
            this.engine = engine;
            this.handles = handles;
            this.viewer = viewer;
        }

        public Seat Viewer => viewer;

        private int Index(Seat seat) => seat == null ? -1 : engine.TurnOrder.IndexOf(seat);

        // The card as this seat may know it. reveal: the code goes out whatever the seat may see (a card that is being activated, a private look).
        internal ViewCard Show(Card card, bool reveal = false, int slot = -1)
        {
            if (card == null) return null;
            bool known = RevealEverything || reveal || engine.CanSee(card, viewer);
            var view = new ViewCard
            {
                Handle = handles.HandleOf(card), Zone = card.Zone.ToString(), Seat = Index(card.Seat), Slot = slot, FaceUp = card.IsFaceUp, Position = card.Position.ToString(),
                Code = known ? card.Code ?? "" : null, Token = card.IsToken,
            };
            bool onField = card.Zone == Zone.MonsterZone || card.Zone == Zone.SpellTrapZone || card.Zone == Zone.FieldZone;
            if (known && onField && engine.CanSee(card, viewer))   // the facts of a card on the field that this seat may read (a private look does not give them)
            {
                if (card.Kind == CardKind.Monster) { view.Attack = card.Attack; view.Defense = card.Defense; }
                view.Negated = card.EffectIsNegated;
                view.EquippedTo = card.EquippedMonster == null ? -1 : handles.HandleOf(card.EquippedMonster);
                view.TurnsLeft = card.TurnsLeft;
            }
            return view;
        }

        // The question this filter sent last, so the server can tell the seat when it has been answered (the engine sends no message for an answer).
        private Prompt sentPrompt;
        private List<ViewEvent> sendList;   // the list of the message being filtered: a snapshot also builds a question, but that is not one this seat was sent as an event

        // Call after every engine call (an action or an answer) once its messages have been filtered: a "PromptClosed" event when the question that seat was told about is
        // gone, otherwise nothing. Without it a mirror would keep a question open that nobody asks any more.
        public ViewEvent AfterAction()
        {
            if (sentPrompt == null || engine.PendingPrompt == sentPrompt) return null;
            sentPrompt = null;
            return new ViewEvent { Type = "PromptClosed" };
        }

        // The events for this seat for one message of the engine (none when the seat is told nothing).
        public List<ViewEvent> Filter(DuelMessage message)
        {
            var events = new List<ViewEvent>();
            sendList = events;
            ViewEvent E(string type) { var e = new ViewEvent { Type = type }; events.Add(e); return e; }
            switch (message)
            {
                case NewTurnMessage m: { var e = E("NewTurn"); e.Seat = Index(m.Seat); e.Ints = new[] { m.TurnNumber }; break; }
                case NewPhaseMessage m: { var e = E("NewPhase"); e.Ints = new[] { (int)m.Phase }; break; }
                case TurnSkippedMessage m: { var e = E("TurnSkipped"); e.Seat = Index(m.Seat); e.Ints = new[] { m.TurnNumber }; break; }
                case DeckShuffledMessage m: E("DeckShuffled").Seat = Index(m.Seat); break;
                case DeckSearchedMessage m: { var e = E("DeckSearched"); e.Seat = Index(m.Seat); e.Ints = new[] { m.Found }; break; }
                case DrawSkippedMessage m: E("DrawSkipped").Seat = Index(m.Seat); break;
                case LifeChangedMessage m: { var e = E("LifeChanged"); e.Team = m.Team.Index; e.Ints = new[] { m.NewLifePoints }; break; }
                case DuelEndMessage m: { var e = E("DuelEnd"); e.Team = m.WinningTeam?.Index ?? -1; e.Ints = new[] { (int)m.Reason }; break; }
                case CardMovedMessage m:
                {
                    // The engine has already moved the card, so Show answers for where it lies NOW: a card that went to a public place is told with its code (a discard, a
                    // flip), one that went from a hand to a Set zone or to a Deck stays masked for everybody who may not see it there.
                    var e = E("CardMoved");
                    e.Seat = Index(m.Seat); e.OtherSeat = Index(m.FromSeat); e.Zone = m.From.ToString(); e.OtherZone = m.To.ToString(); e.Flag = m.FaceUp;
                    // The engine reports the Fusion Deck as the Deck; a Fusion Monster never lies in the Main Deck, so this is the only way a mirror can tell the two apart.
                    e.Flags = (m.Card.IsFusionMonster && m.From == Zone.Deck ? "fromExtra" : "") + (m.Card.IsFusionMonster && m.To == Zone.Deck ? "toExtra" : "");
                    e.Ints = new[] { m.FromSlot, m.ToSlot, (int)m.Cause };
                    e.Card = Show(m.Card, slot: m.ToSlot);
                    break;
                }
                case PositionChangedMessage m:
                {
                    var e = E("PositionChanged");
                    e.Card = Show(m.Card);   // a flip face-up makes the card public, so Show carries its code to everybody
                    e.Ints = new[] { (int)m.Position };
                    break;
                }
                case AttackMessage m:
                {
                    var e = E("Attack");
                    e.Card = Show(m.Attacker); e.Other = Show(m.Target); e.Flag = m.Target == null;
                    break;
                }
                case StatsChangedMessage m:
                {
                    var card = Show(m.Card);
                    if (card.Masked) break;   // numbers of a card this seat may not see are not told
                    var e = E("StatsChanged");
                    e.Card = card; e.Ints = new[] { m.FromAttack, m.FromDefense, m.ToAttack, m.ToDefense };
                    break;
                }
                case ChainStartMessage _: E("ChainStart"); break;
                case ChainEndMessage _: E("ChainEnd"); break;
                case ChainLinkMessage m: ChainEvent(E("ChainLink"), m.Link); break;
                case ChainSolvingMessage m: ChainEvent(E("ChainSolving"), m.Link); break;
                case PromptMessage m: PromptEvent(E("Prompt"), events, m.Prompt); break;
                case CardLookedAtMessage m: { var e = E("CardLookedAt"); e.Seat = Index(m.Looker); e.OtherSeat = Index(m.Owner); e.Flag = m.FromHand; break; }
                case CardDeclaredMessage m: { var e = E("CardDeclared"); e.Card = Show(m.Card); e.Text = m.DeclaredName ?? ""; break; }
                case EffectNegatedMessage m: { var e = E("EffectNegated"); e.Card = Show(m.Source); e.Other = Show(m.Negated); break; }
                case CardAffectedMessage m: { var e = E("CardAffected"); e.Card = Show(m.Source); e.Other = Show(m.Target); e.Ints = new[] { (int)m.Kind, m.Amount }; break; }
                case CardNotUsableMessage m:
                {
                    // Only the owner's team: a reason names the card, and a neutral line would still tell the opponent that a Set card waits for this window.
                    if (!RevealEverything && m.Card.Seat.Team != viewer.Team) break;
                    var e = E("CardNotUsable");
                    e.Card = Show(m.Card); e.Text = m.Reason ?? "";
                    break;
                }
                default: throw new NotSupportedException("No view rule for " + message.GetType().Name + ": add one to ViewFilter (and to HandledMessages).");
            }
            return events;
        }

        // Activating a card shows it to everybody, so the link carries the code whatever the seat could see before. The target of a link may be face-down: handle only.
        private void ChainEvent(ViewEvent e, ChainLink link)
        {
            e.Card = Show(link.Card, reveal: true);
            e.Other = Show(link.Target);
            e.Flag = link.Negated;
            e.Ints = new[] { link.Number, link.Fizzled ? 1 : 0 };
        }

        // The question goes to its seat with the cards that seat may see (the answers are indices into this list, so it keeps the order and the length); every other seat is
        // told who is deciding and nothing else (no text, no cards: they can name a hidden card).
        private void PromptEvent(ViewEvent e, List<ViewEvent> events, Prompt prompt)
        {
            if (events == sendList) sentPrompt = prompt;
            if (prompt.Seat != viewer && !RevealEverything)
            {
                e.Type = "PromptOther";
                e.Seat = Index(prompt.Seat);
                return;
            }
            e.Seat = Index(prompt.Seat);
            e.Text = prompt.Text ?? "";
            e.Flags = string.Join(",", new[] { prompt.IsResponse ? "response" : null, prompt.IsLook ? "look" : null, prompt.CanCancel ? "cancel" : null }.Where(f => f != null));
            var ints = new List<int> { (int)prompt.Type, prompt.Min, prompt.Max };
            ints.Add(prompt.Zones?.Count ?? 0);
            if (prompt.Zones != null) foreach (var zone in prompt.Zones) { ints.Add(Index(zone.Seat)); ints.Add(zone.Index); }
            ints.Add(prompt.Seats?.Count ?? 0);
            if (prompt.Seats != null) foreach (var seat in prompt.Seats) ints.Add(Index(seat));
            e.Ints = ints.ToArray();
            if (prompt.Options != null) e.Options.AddRange(prompt.Options);
            if (prompt.Cards != null) foreach (var card in prompt.Cards) e.Cards.Add(Show(card, reveal: prompt.IsLook));
            e.Other = Show(prompt.Source);
        }

        // ---- the state, for a seat that joins or comes back ----

        // The duel as this seat may know it right now (the same masking as the events).
        public ViewSnapshot Snapshot()
        {
            var snapshot = new ViewSnapshot
            {
                Turn = engine.TurnNumber, Phase = (int)engine.CurrentPhase, ActiveSeat = Index(engine.ActiveSeat), IsOver = engine.IsOver,
                Life = engine.Teams.Select(team => team.LifePoints).ToArray(),
            };
            foreach (var seat in engine.TurnOrder)
            {
                var state = new ViewSnapshot.SeatState { Index = Index(seat), DeckCount = seat.Deck.Count, ExtraCount = seat.ExtraDeck.Count };
                foreach (var card in seat.Hand) state.Hand.Add(Show(card));
                for (int slot = 0; slot < seat.MonsterZones.Length; slot++) state.Monsters.Add(Show(seat.MonsterZones[slot], slot: slot));
                for (int slot = 0; slot < seat.SpellTrapZones.Length; slot++) state.SpellTraps.Add(Show(seat.SpellTrapZones[slot], slot: slot));
                state.Field = Show(seat.FieldZones[0], slot: 0);
                foreach (var card in seat.Graveyard) state.Graveyard.Add(Show(card));
                foreach (var card in seat.Banished) state.Banished.Add(Show(card));
                if (seat == viewer) foreach (var card in seat.ExtraDeck) state.Extra.Add(Show(card));   // the Fusion Deck is the owner's to read, in its order
                snapshot.Seats.Add(state);
            }
            foreach (var link in engine.Chain) ChainEvent(snapshot.Chain.AddReturn(new ViewEvent { Type = "ChainLink" }), link);
            if (engine.PendingPrompt != null)
            {
                var shown = new List<ViewEvent>();
                var e = new ViewEvent { Type = "Prompt" };
                PromptEvent(e, shown, engine.PendingPrompt);
                snapshot.Prompt = e;
            }
            return snapshot;
        }
    }

    internal static class ListExtensions
    {
        public static T AddReturn<T>(this List<T> list, T item) { list.Add(item); return item; }
    }
}

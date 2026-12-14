using System.Collections.Generic;
using System.Linq;

namespace DuelChaos.Engine
{
    // What a player's machine knows of a duel it does not run: a shadow of the state, built from nothing but the
    // ViewEvents its seat is sent and the snapshot it started from. It holds what ViewFilter lets through (handles, places, the codes of cards this seat may see, the facts
    // of the cards on the field) and no rules at all: nothing here can decide anything, so it cannot drift from the server by running a rule differently. The test of
    // it is equality: after every event, ToSnapshot() is the text of the server's Snapshot() for the same seat.
    public sealed class Mirror
    {
        public sealed class MirrorSeat
        {
            public int Index, DeckCount, ExtraCount;
            public readonly List<ViewCard> Hand = new List<ViewCard>(), Graveyard = new List<ViewCard>(), Banished = new List<ViewCard>(), Extra = new List<ViewCard>();
            public readonly ViewCard[] Monsters = new ViewCard[5], SpellTraps = new ViewCard[5];
            public ViewCard Field;
        }

        private readonly Dictionary<int, ViewCard> known = new Dictionary<int, ViewCard>();

        public int Me { get; }   // the turn-order index of this seat
        public int Turn, Phase, ActiveSeat;
        public bool IsOver;
        public int[] Life = new int[0];
        public readonly List<MirrorSeat> Seats = new List<MirrorSeat>();
        public readonly List<ViewEvent> Chain = new List<ViewEvent>();
        public ViewEvent Prompt;   // the open question as this seat was told of it, or null

        public Mirror(int me) { Me = me; }

        // A card by its handle, or null for one this mirror has not been told about.
        public ViewCard Find(int handle) => known.TryGetValue(handle, out var card) ? card : null;

        // ---- the state, from a snapshot (the start, or coming back) ----

        public void Load(ViewSnapshot s)
        {
            known.Clear(); Seats.Clear(); Chain.Clear();
            Turn = s.Turn; Phase = s.Phase; ActiveSeat = s.ActiveSeat; IsOver = s.IsOver; Life = (int[])s.Life.Clone(); Prompt = s.Prompt;
            ViewCard Keep(ViewCard card) { if (card == null) return null; var own = card.Copy(); known[own.Handle] = own; return own; }
            foreach (var seat in s.Seats)
            {
                var m = new MirrorSeat { Index = seat.Index, DeckCount = seat.DeckCount, ExtraCount = seat.ExtraCount };
                m.Hand.AddRange(seat.Hand.Select(Keep)); m.Graveyard.AddRange(seat.Graveyard.Select(Keep)); m.Banished.AddRange(seat.Banished.Select(Keep)); m.Extra.AddRange(seat.Extra.Select(Keep));
                for (int i = 0; i < 5 && i < seat.Monsters.Count; i++) m.Monsters[i] = Keep(seat.Monsters[i]);
                for (int i = 0; i < 5 && i < seat.SpellTraps.Count; i++) m.SpellTraps[i] = Keep(seat.SpellTraps[i]);
                m.Field = Keep(seat.Field);
                Seats.Add(m);
            }
            Chain.AddRange(s.Chain);
        }

        // ---- one event ----

        public void Apply(ViewEvent e)
        {
            switch (e.Type)
            {
                case "NewTurn": Turn = e.Ints[0]; ActiveSeat = e.Seat; break;
                case "TurnSkipped": Turn = e.Ints[0]; break;
                case "NewPhase": Phase = e.Ints[0]; break;
                case "LifeChanged": Life[e.Team] = e.Ints[0]; break;
                case "DuelEnd": IsOver = true; break;
                case "CardMoved": Move(e); break;
                case "PositionChanged": case "StatsChanged": Refresh(e.Card); break;
                case "Attack": case "CardDeclared": case "EffectNegated": case "CardAffected": Refresh(e.Card); Refresh(e.Other); break;
                case "ChainStart": Chain.Clear(); break;
                case "ChainEnd": Chain.Clear(); break;
                case "ChainLink": Chain.Add(e); Refresh(e.Card); Refresh(e.Other); break;   // activating turns a Set card face-up with no message of its own: the link says so
                case "ChainSolving": Refresh(e.Card); Refresh(e.Other); break;
                case "Prompt": case "PromptOther": Prompt = e; break;
                case "PromptClosed": Prompt = null; break;
                case "DeckShuffled": case "DeckSearched": case "DrawSkipped": case "CardLookedAt": case "CardNotUsable": break;   // nothing to keep
            }
        }

        // A newer view of a card this mirror already holds (a flip, a stat change): the card keeps its object, and its zone number if the event does not say one.
        private void Refresh(ViewCard card)
        {
            if (card == null || !known.TryGetValue(card.Handle, out var mine)) return;
            int slot = mine.Slot;
            mine.CopyFrom(card);
            if (card.Slot < 0) mine.Slot = slot;
        }

        private static bool IsField(string zone) => zone == "MonsterZone" || zone == "SpellTrapZone" || zone == "FieldZone";

        private void Move(ViewEvent e)
        {
            var info = e.Card;
            string from = e.Zone, to = e.OtherZone;
            var fromSeat = Seats[e.OtherSeat]; var toSeat = Seats[e.Seat];
            int fromSlot = e.Ints[0], toSlot = e.Ints[1];
            bool fromExtra = e.Flags.Contains("fromExtra"), toExtra = e.Flags.Contains("toExtra");
            known.TryGetValue(info.Handle, out var card);

            switch (from)
            {
                case "Hand": RemoveHandle(fromSeat.Hand, info.Handle); break;
                case "Graveyard": RemoveHandle(fromSeat.Graveyard, info.Handle); break;
                case "Banished": RemoveHandle(fromSeat.Banished, info.Handle); break;
                case "MonsterZone": fromSeat.Monsters[fromSlot] = null; break;
                case "SpellTrapZone": fromSeat.SpellTraps[fromSlot] = null; break;
                case "FieldZone": fromSeat.Field = null; break;
                case "Deck":
                    if (info.Token) break;   // a token passes through the Deck list when it is made; it was never counted
                    if (fromExtra) { fromSeat.ExtraCount--; RemoveHandle(fromSeat.Extra, info.Handle); }
                    else fromSeat.DeckCount--;
                    break;
            }

            if (info.Token && IsField(from) && !IsField(to)) { known.Remove(info.Handle); return; }   // a token that leaves the field is gone: no pile, no hand
            if (card == null) card = new ViewCard();
            card.CopyFrom(info);
            card.Handle = info.Handle;
            known[card.Handle] = card;
            switch (to)
            {
                case "Hand": toSeat.Hand.Add(card); break;
                case "Graveyard": toSeat.Graveyard.Add(card); break;
                case "Banished": toSeat.Banished.Add(card); break;
                case "MonsterZone": toSeat.Monsters[toSlot] = card; break;
                case "SpellTrapZone": toSeat.SpellTraps[toSlot] = card; break;
                case "FieldZone": toSeat.Field = card; break;
                case "Deck":
                    if (toExtra) { toSeat.ExtraCount++; if (toSeat.Index == Me) toSeat.Extra.Add(card); }
                    else toSeat.DeckCount++;
                    break;
            }
        }

        private static void RemoveHandle(List<ViewCard> list, int handle) => list.RemoveAll(c => c.Handle == handle);

        // ---- what it holds, in the form of a snapshot (so it can be compared with the server's) ----

        public ViewSnapshot ToSnapshot()
        {
            var s = new ViewSnapshot { Turn = Turn, Phase = Phase, ActiveSeat = ActiveSeat, IsOver = IsOver, Life = (int[])Life.Clone(), Prompt = Prompt };
            foreach (var seat in Seats)
            {
                var state = new ViewSnapshot.SeatState { Index = seat.Index, DeckCount = seat.DeckCount, ExtraCount = seat.ExtraCount, Field = seat.Field };
                state.Hand.AddRange(seat.Hand); state.Graveyard.AddRange(seat.Graveyard); state.Banished.AddRange(seat.Banished); state.Extra.AddRange(seat.Extra);
                state.Monsters.AddRange(seat.Monsters); state.SpellTraps.AddRange(seat.SpellTraps);
                s.Seats.Add(state);
            }
            s.Chain.AddRange(Chain);
            return s;
        }
    }
}

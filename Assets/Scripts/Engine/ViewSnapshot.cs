using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace DuelChaos.Engine
{
    // The duel as ONE seat may know it at a moment (ViewFilter.Snapshot): what a seat that joins late or comes back is sent instead of the history. Plain data, like
    // ViewEvent, and masked the same way: a hand it may not see is handles only, a Deck is a count, the Fusion Deck is a list only for its owner.
    public sealed class ViewSnapshot
    {
        public sealed class SeatState
        {
            public int Index;
            public int DeckCount, ExtraCount;
            public readonly List<ViewCard> Hand = new List<ViewCard>(), Monsters = new List<ViewCard>(), SpellTraps = new List<ViewCard>(), Graveyard = new List<ViewCard>(), Banished = new List<ViewCard>(), Extra = new List<ViewCard>();
            public ViewCard Field;
        }

        public int Turn, Phase, ActiveSeat;
        public bool IsOver;
        public int[] Life = new int[0];
        public readonly List<SeatState> Seats = new List<SeatState>();
        public readonly List<ViewEvent> Chain = new List<ViewEvent>();   // the links of the open chain, bottom first
        public ViewEvent Prompt;                                          // the open question as this seat gets it (or a note that another seat is deciding), null = none

        private static string Cards(IEnumerable<ViewCard> cards)
        {
            var b = new StringBuilder();
            foreach (var card in cards) b.Append(b.Length == 0 ? "" : ";").Append(card?.ToText() ?? "-");
            return b.ToString();
        }

        // The snapshot of a text made by ToText.
        public static ViewSnapshot Parse(string text)
        {
            var snapshot = new ViewSnapshot();
            SeatState seat = null;
            foreach (var raw in text.Split('\n'))
            {
                if (raw.Length == 0) continue;
                string line = raw.TrimStart(), key = line.Split(' ')[0], rest = line.Length > key.Length ? line.Substring(key.Length + 1) : "";
                List<ViewCard> Read() => rest.Length == 0 ? new List<ViewCard>() : rest.Split(';').Select(ViewCard.Parse).ToList();
                switch (key)
                {
                    case "turn":
                        var w = line.Split(' ');
                        snapshot.Turn = int.Parse(w[1]); snapshot.Phase = int.Parse(w[3]); snapshot.ActiveSeat = int.Parse(w[5]); snapshot.IsOver = w[7] == "1";
                        snapshot.Life = w[9].Length == 0 ? new int[0] : w[9].Split(',').Select(int.Parse).ToArray();
                        break;
                    case "seat":
                        var v = line.Split(' ');
                        seat = new SeatState { Index = int.Parse(v[1]), DeckCount = int.Parse(v[3]), ExtraCount = int.Parse(v[5]) };
                        snapshot.Seats.Add(seat);
                        break;
                    case "hand": seat.Hand.AddRange(Read()); break;
                    case "monsters": seat.Monsters.AddRange(Read()); break;
                    case "spelltraps": seat.SpellTraps.AddRange(Read()); break;
                    case "field": seat.Field = ViewCard.Parse(rest); break;
                    case "graveyard": seat.Graveyard.AddRange(Read()); break;
                    case "banished": seat.Banished.AddRange(Read()); break;
                    case "extra": if (seat != null) seat.Extra.AddRange(Read()); break;
                    case "chain": snapshot.Chain.Add(ViewEvent.Parse(rest)); break;
                    case "prompt": snapshot.Prompt = ViewEvent.Parse(rest); break;
                }
            }
            return snapshot;
        }

        // The whole snapshot as text (one fact to a line), the form that travels.
        public string ToText()
        {
            var b = new StringBuilder();
            b.Append("turn ").Append(Turn).Append(" phase ").Append(Phase).Append(" active ").Append(ActiveSeat).Append(" over ").Append(IsOver ? 1 : 0).Append(" life ").Append(string.Join(",", Life)).Append('\n');
            foreach (var seat in Seats)
            {
                b.Append("seat ").Append(seat.Index).Append(" deck ").Append(seat.DeckCount).Append(" extra ").Append(seat.ExtraCount).Append('\n');
                b.Append(" hand ").Append(Cards(seat.Hand)).Append('\n');
                b.Append(" monsters ").Append(Cards(seat.Monsters)).Append('\n');
                b.Append(" spelltraps ").Append(Cards(seat.SpellTraps)).Append('\n');
                b.Append(" field ").Append(seat.Field?.ToText() ?? "-").Append('\n');
                b.Append(" graveyard ").Append(Cards(seat.Graveyard)).Append('\n');
                b.Append(" banished ").Append(Cards(seat.Banished)).Append('\n');
                b.Append(" extra ").Append(Cards(seat.Extra)).Append('\n');
            }
            foreach (var link in Chain) b.Append("chain ").Append(link.ToText()).Append('\n');
            if (Prompt != null) b.Append("prompt ").Append(Prompt.ToText()).Append('\n');
            return b.ToString();
        }
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace DuelChaos.Engine
{
    // A card as ONE seat may know it: a handle (an opaque number, see CardHandles), where it lies, how, and its card code
    // only when this seat may see what it is. A masked card (Code == null) tells no name, no kind, no level and no text: a server sends this to a seat for a card it may
    // not see, and the seat's mirror keeps the handle until a later event reveals the code. The facts (ATK, DEF, ...) are of a card this seat may see on the field, else -1 / "".
    public sealed class ViewCard
    {
        public int Handle;
        public string Zone = "";      // where it lies, as the engine names it ("Hand", "MonsterZone", ...)
        public int Seat = -1;         // the turn-order index of the seat it lies at
        public int Slot = -1;         // the zone number (0-4) when the message says it, else -1
        public bool FaceUp;
        public string Position = "";  // FaceUpAttack, FaceUpDefense or FaceDownDefense
        public string Code;           // null = this seat may not see what the card is

        // The facts the screen draws that the engine works out (auras, negation, equips): only for a card this seat may see on the field.
        public int Attack = -1, Defense = -1;
        public bool Negated;
        public int EquippedTo = -1;   // the handle of the monster an Equip Card is on
        public int TurnsLeft;
        public bool Token;            // made during the duel; it disappears when it leaves the field (public: it is face-up on the field)

        public bool Masked => Code == null;

        public static string Esc(string text) => Uri.EscapeDataString(text ?? "");
        public static string Unesc(string text) => Uri.UnescapeDataString(text ?? "");

        // One token with no spaces, bars or semicolons: handle:zone:seat:slot:faceup:position:code:atk:def:negated:equippedTo:turnsLeft:token ("?" for a masked code).
        public string ToText() =>
            $"{Handle}:{Zone}:{Seat}:{Slot}:{(FaceUp ? 1 : 0)}:{Position}:{(Code == null ? "?" : "=" + Esc(Code))}:{Attack}:{Defense}:{(Negated ? 1 : 0)}:{EquippedTo}:{TurnsLeft}:{(Token ? 1 : 0)}";

        public static ViewCard Parse(string text)
        {
            if (text == null || text == "-") return null;
            var p = text.Split(':');
            if (p.Length != 13) throw new FormatException("A card of a view has 13 fields: " + text);
            return new ViewCard
            {
                Handle = int.Parse(p[0]), Zone = p[1], Seat = int.Parse(p[2]), Slot = int.Parse(p[3]), FaceUp = p[4] == "1", Position = p[5],
                Code = p[6] == "?" ? null : Unesc(p[6].Substring(1)), Attack = int.Parse(p[7]), Defense = int.Parse(p[8]), Negated = p[9] == "1", EquippedTo = int.Parse(p[10]),
                TurnsLeft = int.Parse(p[11]), Token = p[12] == "1",
            };
        }

        public ViewCard Copy() => (ViewCard)MemberwiseClone();

        // Takes everything a newer view of the same card says (the card keeps its object, so the lists that hold it stay as they are).
        public void CopyFrom(ViewCard other)
        {
            Zone = other.Zone; Seat = other.Seat; Slot = other.Slot; FaceUp = other.FaceUp; Position = other.Position; Code = other.Code; Attack = other.Attack; Defense = other.Defense;
            Negated = other.Negated; EquippedTo = other.EquippedTo; TurnsLeft = other.TurnsLeft; Token = other.Token;
        }
    }

    // One thing that happened, as ONE seat is told of it: plain data (numbers, short strings, ViewCards), no object of the engine, so it can be sent as text and a leak can
    // be found by reading the text. The fields mean what the message type says (ViewFilter has the table); an unused field keeps its default.
    public sealed class ViewEvent
    {
        public string Type = "";
        public int Seat = -1, OtherSeat = -1, Team = -1;   // turn-order indices of seats, the index of a team
        public string Zone = "", OtherZone = "";
        public bool Flag;
        public string Text = "";                          // only text this seat may read (a reason, a declared name, a question)
        public string Flags = "";                         // a question: response, look, cancel; a move: fromExtra, toExtra (the Fusion Deck, which the engine reports as the Deck)
        public int[] Ints = new int[0];                   // numbers: turn, life points, the stats of a card, a question's Min / Max, zones and seats it lists
        public ViewCard Card, Other;                      // the main card and a second one (a target)
        public List<ViewCard> Cards = new List<ViewCard>();
        public List<string> Options = new List<string>();

        // The whole event as one line of text, the form that travels.
        public string ToText()
        {
            var b = new StringBuilder();
            b.Append(Type).Append('|').Append(Seat).Append('|').Append(OtherSeat).Append('|').Append(Team).Append('|').Append(Zone).Append('|').Append(OtherZone).Append('|')
             .Append(Flag ? 1 : 0).Append('|').Append(ViewCard.Esc(Text)).Append('|').Append(Flags).Append('|').Append(string.Join(",", Ints)).Append('|')
             .Append(Card?.ToText() ?? "-").Append('|').Append(Other?.ToText() ?? "-").Append('|')
             .Append(string.Join(";", Cards.Select(c => c.ToText()))).Append('|')
             .Append(string.Join(";", Options.Select(ViewCard.Esc)));
            return b.ToString();
        }

        public static ViewEvent Parse(string line)
        {
            var p = line.Split('|');
            if (p.Length != 14) throw new FormatException("An event of a view has 14 fields: " + line);
            var e = new ViewEvent
            {
                Type = p[0], Seat = int.Parse(p[1]), OtherSeat = int.Parse(p[2]), Team = int.Parse(p[3]), Zone = p[4], OtherZone = p[5], Flag = p[6] == "1", Text = ViewCard.Unesc(p[7]),
                Flags = p[8], Ints = p[9].Length == 0 ? new int[0] : p[9].Split(',').Select(int.Parse).ToArray(), Card = ViewCard.Parse(p[10]), Other = ViewCard.Parse(p[11]),
            };
            if (p[12].Length > 0) e.Cards.AddRange(p[12].Split(';').Select(ViewCard.Parse));
            if (p[13].Length > 0) e.Options.AddRange(p[13].Split(';').Select(ViewCard.Unesc));
            return e;
        }
    }
}

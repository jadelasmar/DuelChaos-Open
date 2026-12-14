using System;
using System.Linq;
using DuelChaos.Engine;
using UnityEngine;

namespace DuelChaos.View
{
    // What the card viewer shows for a card, a zone or the opponent's hand. It only builds the text and the pictures; DuelController decides when to show them.
    internal sealed class HoverInfo
    {
        private readonly UiTheme theme;
        private readonly Func<Seat> viewer;
        private readonly Func<IDuelState> engine;
        private readonly Func<Card, bool> canSee;
        private readonly Func<Card, BattleForecast?> forecastFor;

        public HoverInfo(UiTheme theme, Func<Seat> viewer, Func<IDuelState> engine, Func<Card, bool> canSee, Func<Card, BattleForecast?> forecastFor)
        {
            this.theme = theme;
            this.viewer = viewer;
            this.engine = engine;
            this.canSee = canSee;
            this.forecastFor = forecastFor;
        }

        // Hand and prompt cards: the card, with a chip that says where it is.
        public ViewerInfo Hand(Card card)
        {
            var viewerSeat = viewer();
            string chip = card.Zone == Zone.Hand ? (card.Seat == viewerSeat ? "YOUR HAND" : "TEAMMATE'S HAND") : card.Zone == Zone.Graveyard ? "GRAVEYARD" : "CARD";
            return CardInfo(card, chip, theme.focus, null);
        }

        // Whose a seat is, from where the viewer sits: "YOUR", "TEAMMATE" or "OPPONENT" (the chips of the card viewer), and the same as a name
        // in a sentence: "Your", "Teammate's", "Opponent's". In 1v1 only "your" and "opponent" can come up.
        private string OwnerChip(Seat seat) => seat == viewer() ? "YOUR" : seat.Team == viewer().Team ? "TEAMMATE" : "OPPONENT";
        public string OwnerName(Seat seat) => seat == viewer() ? "Your" : seat.Team == viewer().Team ? "Teammate's" : "Opponent's";

        // The opponent's hand: only how many cards, never the faces. seat = whose hand it is (its team picks the card back).
        public ViewerInfo FoeHand(Seat seat, int count) => new ViewerInfo
        {
            Chip = "OPPONENT HAND", ChipColour = theme.foe, Name = "Opponent's hand", TypeText = "Hand",
            Back = true, BackSprite = theme.BackFor(seat.Team.Index).full, Accent = theme.foe,
            Description = $"{count} {(count == 1 ? "card" : "cards")}."
        };

        // Any zone on the board: a chip with owner and zone, the name, the type line,
        // the art, the text and the stats. Face-down cards are only shown to their owner.
        // hovered = the card under the pointer for its Equip partner to glow (null = none).
        public (ViewerInfo info, Card hovered) OfZone(ZoneKind kind, Seat seat, int index)
        {
            bool opponent = seat.Team != viewer().Team;
            // "YOUR" for the viewer's own seat, "TEAMMATE" for the other seat of its team (2v2), "OPPONENT" for the other team. A team has ONE Field Zone
            // tile that both teammates share, so it is "YOUR" for the whole team, whichever teammate's Field Spell lies there.
            string owner = kind == ZoneKind.Field ? (opponent ? "OPPONENT" : "YOUR") : OwnerChip(seat);
            Card card = null;
            Color colour = theme.muted;
            string zoneName = "", zoneLabel = "";
            Sprite tile = null;

            switch (kind)
            {
                case ZoneKind.Monster:
                    card = seat.MonsterZones[index]; colour = theme.monsterColour; tile = theme.zoneMonster;
                    zoneName = "MONSTER ZONE"; zoneLabel = "Monster zone"; break;
                case ZoneKind.SpellTrap:
                    card = seat.SpellTrapZones[index]; colour = theme.spellTrapColour; tile = theme.zoneSpellTrap;
                    zoneName = "SPELL / TRAP"; zoneLabel = "Spell / Trap zone"; break;   // (no "ZONE": the tag must fit the viewer's width at 18 units)
                case ZoneKind.Field:
                    card = seat.FieldSpell; colour = theme.fieldColour; tile = theme.zoneField; zoneName = "FIELD ZONE"; zoneLabel = "Field zone"; break;
                case ZoneKind.Fusion:
                    colour = theme.fieldColour; tile = theme.zoneFusion; zoneName = "FUSION DECK"; zoneLabel = "Fusion deck"; break;
                case ZoneKind.Deck:
                    colour = theme.you; tile = theme.zoneDeck; zoneName = "DECK"; zoneLabel = "Deck"; break;
                case ZoneKind.Banished:
                    card = seat.Banished.LastOrDefault(); colour = theme.foe; tile = theme.zoneBanished != null ? theme.zoneBanished : theme.zoneGrave;
                    zoneName = "BANISHED"; zoneLabel = "Banished"; break;
                default:
                    card = seat.Graveyard.LastOrDefault(); colour = theme.muted; tile = theme.zoneGrave;
                    zoneName = "GRAVEYARD"; zoneLabel = "Graveyard"; break;
            }
            var hovered = kind == ZoneKind.Monster || kind == ZoneKind.SpellTrap ? card : null;
            bool numbered = kind == ZoneKind.Monster || kind == ZoneKind.SpellTrap;
            // Another player's row zone is "OPPONENT · ZONE 3" / "TEAMMATE · ZONE 3" (the colour of the tag and the type line say which row); only your own names the row.
            string chip = seat != viewer() && numbered ? $"{owner} · ZONE {index + 1}" : $"{owner} {zoneName}";

            ViewerInfo info;
            if (kind == ZoneKind.Deck && seat.Deck.Count > 0)
                info = new ViewerInfo
                {
                    Chip = chip, ChipColour = colour, Name = $"{OwnerName(seat)} Deck", TypeText = "Deck",
                    Back = true, BackSprite = theme.BackFor(seat.Team.Index).full, Accent = colour, Description = $"{seat.Deck.Count} cards left."
                };
            else if (kind == ZoneKind.Fusion && seat.ExtraDeck.Count > 0)
                info = new ViewerInfo
                {
                    Chip = chip, ChipColour = colour, Name = $"{OwnerName(seat)} Fusion Deck", TypeText = "Fusion Deck",
                    Back = true, BackSprite = theme.BackFor(seat.Team.Index).full, Accent = colour,
                    Description = $"{seat.ExtraDeck.Count} {(seat.ExtraDeck.Count == 1 ? "card" : "cards")}." + (seat == viewer() ? " Tap it to look through it." : "")
                };
            else if (card == null)
                info = new ViewerInfo
                {
                    Chip = chip, ChipColour = colour, Name = "Empty zone", TypeText = $"{zoneLabel}",
                    Tile = tile, Accent = colour, Description = "Nothing here."
                };
            else if (!canSee(card))
                info = new ViewerInfo
                {
                    Chip = chip, ChipColour = colour, Name = "Face-down card", TypeText = "Face-down",
                    Back = true, Accent = colour, Description = WithForecast(card, "Face-down.")
                };
            else
                info = CardInfo(card, chip, colour, WithForecast(card, Describe(card, kind == ZoneKind.Grave ? seat.Graveyard.Count : 0)));
            return (info, hovered);
        }

        // The zone a card on the field lies in, as OfZone takes it (false for a card anywhere else).
        public static bool ZoneOf(Card card, out ZoneKind kind, out int index)
        {
            index = 0;
            switch (card.Zone)
            {
                case Zone.MonsterZone: kind = ZoneKind.Monster; index = Array.IndexOf(card.Seat.MonsterZones, card); return index >= 0;
                case Zone.SpellTrapZone: kind = ZoneKind.SpellTrap; index = Array.IndexOf(card.Seat.SpellTrapZones, card); return index >= 0;
                case Zone.FieldZone: kind = ZoneKind.Field; return true;
                default: kind = ZoneKind.Grave; return false;
            }
        }

        // What the viewer shows when a card of the viewer's is tapped out of turn: the card as its zone shows it, with the reason nothing else happens.
        public ViewerInfo NotYourTurn(Card card)
        {
            var info = ZoneOf(card, out var kind, out int index) ? OfZone(kind, card.Seat, index).info : Hand(card);
            info.Description = string.IsNullOrEmpty(info.Description) ? NotYourTurnNote : NotYourTurnNote + "\n\n" + info.Description;
            return info;
        }

        public const string NotYourTurnNote = "Not your turn.";

        // While choosing an attack target, the viewer starts with what the attack would do ("If you attack: ...").
        private string WithForecast(Card card, string text)
        {
            var forecast = forecastFor(card);
            if (forecast == null) return text;
            string line = "If you attack: " + forecast.Value.Long;
            return string.IsNullOrEmpty(text) ? line : line + "\n\n" + text;
        }

        // A card for the viewer: name, type line, art, text (plus an extra line about how it sits), ATK | DEF.
        public static ViewerInfo CardInfo(Card card, string chip, Color chipColour, string extra) => new ViewerInfo
        {
            Chip = chip, ChipColour = chipColour, Name = card.Name, TypeText = CardText.ViewerType(card), Card = card,
            Art = ViewerArt(CardText.DataOf(card)),
            ArtOnly = CardDatabase.GetSharpArt(CardText.DataOf(card)) != null,
            Description = CardText.Body(card) + (string.IsNullOrEmpty(extra) ? "" : "\n\n" + extra)
        };

        // The sharp art when the card has it (the viewer shows name, text and ATK | DEF itself), else the whole card picture, not cropped.
        // (Not "??": Unity objects must be compared with == null.)
        private static Sprite ViewerArt(CardData data)
        {
            var sharp = CardDatabase.GetSharpArt(data);
            return sharp != null ? sharp : CardDatabase.GetSprite(data);
        }

        // How the card sits, for the viewer. graveCount > 0 means the card is the top of a graveyard.
        // Effects that are running on the card (countdowns, negations, a declared name) are added by EffectNotes; it needs the engine
        // because a FLIP effect is negated by ANOTHER card on the field.
        private string Describe(Card card, int graveCount)
        {
            if (graveCount > 0) return $"Top of the graveyard ({graveCount} {(graveCount == 1 ? "card" : "cards")}).";
            string position = card.Kind != CardKind.Monster ? (card.IsFaceUp ? "Face-up." : "Set (face-down).")
                            : card.Position == Position.FaceUpAttack ? "Face-up attack position."
                            : card.Position == Position.FaceUpDefense ? "Face-up defense position." : "Set (face-down defense position).";
            string notes = EffectNotes.Lines(engine(), card);
            return notes.Length == 0 ? position : position + "\n" + notes;
        }
    }
}

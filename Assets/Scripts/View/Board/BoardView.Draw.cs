using System;
using System.Collections.Generic;
using System.Linq;
using DuelChaos.Engine;
using UnityEngine;

namespace DuelChaos.View
{
    // Drawing the engine state into the board: Refresh and the pieces it rebuilds (zones, piles, the Field Spell, the cards).
    public partial class BoardView
    {
        // Redraw everything. viewer = the seat the screen faces: its team takes the bottom blocks, the other team the top ones.
        // stateOf decides each card's highlight.
        // Only what changed is rebuilt (see Drawn): the rest stays, with its idle effects running.
        // notDealt: how many cards of a seat's hand are still "in the deck" on screen (the opening deal draws them one by one); null = none.
        public void Refresh(IDuelState engine, Seat viewer, Func<Card, CardState> stateOf, Func<Seat, int> notDealt = null)
        {
            stillUsed.Clear();
            activeSeat = engine.ActiveSeat;
            SeatTheBlocks(engine, viewer);
            int Hidden(Seat seat) => notDealt?.Invoke(seat) ?? 0;

            foreach (var block in blocks)
            {
                DrawField(block, stateOf);
                DrawPiles(block, Hidden(block.Seat));
                DrawBanished(block);
            }
            var fieldSpell = TintingFieldSpell(engine, viewer.Team);
            backdrop?.SetFieldTint(fieldSpell != null ? FieldColour(fieldSpell) : Color.clear);
            DrawHands(engine, viewer, stateOf, Hidden);

            foreach (var key in drawn.Keys.Where(key => !stillUsed.Contains(key)).ToList())   // places that are empty now
            {
                Discard(drawn[key]);
                drawn.Remove(key);
            }
        }

        // Puts a seat in every block: the blocks of the viewer's team take the viewer's team, the others the opposing team. Remembered before anything
        // is drawn: the drawing below and every later question to the board go by it.
        private void SeatTheBlocks(IDuelState engine, Seat viewer)
        {
            viewerSeat = viewer;
            var otherTeam = engine.OpposingTeam(viewer.Team);
            foreach (var block in blocks)
                block.Seat = !block.Plan.Bottom ? otherTeam.Seats[block.Plan.SeatIndex]
                           : block.Plan.SeatIndex == 0 ? viewer : viewer.Teammate;   // the viewer's own block is always the left one (Jad, 2026-10-26)
        }

        // Any face-up Field Spell tints the whole board, whichever team has it. The viewer's team is asked first, so when both teams have one the
        // viewer's colour wins (as it always did).
        private static Card TintingFieldSpell(IDuelState engine, Team viewerTeam)
        {
            foreach (var team in engine.Teams.OrderBy(t => t == viewerTeam ? 0 : 1))
            {
                var fieldSpell = team.FieldSpell;
                if (fieldSpell != null && fieldSpell.IsFaceUp) return fieldSpell;
            }
            return null;
        }

        // True when the place already shows exactly this (it stays as it is). Otherwise the old drawing is removed and
        // the caller builds a new one; Begin() must follow. A kept card gets its highlight set again (an effect may have hidden it).
        private bool Keep(string key, string signature, Func<Card, CardState> stateOf)
        {
            stillUsed.Add(key);
            if (drawn.TryGetValue(key, out var old))
            {
                if (old.Signature == signature)
                {
                    foreach (var (view, card) in old.Views)
                        if (view != null) view.SetState(card != null && stateOf != null ? stateOf(card) : CardState.Normal);
                    return true;
                }
                Discard(old);
                drawn.Remove(key);
            }
            return false;
        }

        private void Begin(string key, string signature)
        {
            current = new Drawn { Signature = signature };
            drawn[key] = current;
        }

        private static void Discard(Drawn old)
        {
            foreach (var go in old.Objects)
            {
                if (go == null) continue;
                go.transform.SetParent(null, false);   // gone from the board right away, destroyed at frame end
                Ui.Discard(go);
            }
        }

        // A short number for a card, to write into signatures.
        private int Id(Card card)
        {
            if (card == null) return 0;
            if (!cardIds.TryGetValue(card, out int id)) cardIds[card] = id = cardIds.Count + 1;
            return id;
        }

        // The Monster and Spell & Trap Zones of a block, and its FZ slot.
        private void DrawField(Block block, Func<Card, CardState> stateOf)
        {
            var seat = block.Seat;
            if (block.Field != null)
            {
                var fieldSpell = seat.Team.FieldSpell;   // the team's: in 2v2 it can lie in either player's Field Zone, and the slot shows it
                block.Field.Occupied = fieldSpell != null;
                DrawSlot(block.Field, seat, fieldSpell, stateOf);
            }
            for (int i = 0; i < 5; i++)
            {
                block.Monster[i].Occupied = seat.MonsterZones[i] != null;
                block.SpellTrap[i].Occupied = seat.SpellTrapZones[i] != null;
                DrawSlot(block.Monster[i], seat, seat.MonsterZones[i], stateOf);
                DrawSlot(block.SpellTrap[i], seat, seat.SpellTrapZones[i], stateOf);
            }
        }

        // The seats across the table face the other way: their cards are rotated 180 degrees (a defense card 180 + 90). AngleOf says which.
        private void DrawSlot(Slot slot, Seat seat, Card card, Func<Card, CardState> stateOf)
        {
            if (card == null) return;

            string key = slot.Rect.name;
            // The effect indicators are part of the signature: a countdown that ticks down or a name that is declared must redraw the card.
            int? countdown = EffectNotes.Countdown(card);
            bool working = EffectNotes.IsWorking(card);
            string battleTag = TargetTag?.Invoke(card);
            int equipCount = card.EquipCards.Count;
            // Jad, 2026-10-19: a face-up Spell / Trap whose effect is negated (Hollow Sprite...) looks greyed out; a monster destroyed by battle that waits for its FLIP
            // effect is tinted red; a card that someone else controls carries a small "ON LOAN" tag in its owner's colour.
            bool negated = card.Kind != CardKind.Monster && card.IsFaceUp && card.EffectIsNegated;
            bool doomed = card.DestroyedByBattle;
            bool onLoan = card.Owner != null && card.Owner.Team != card.Seat.Team;
            bool muted = card.Kind != CardKind.Monster && card.Seat.Team == viewerSeat.Team && ResponseSettings.IsMuted(card.Name);   // "don't ask me to respond with this"
            string signature = $"{Id(card)}|{card.IsFaceUp}|{card.Position}|{stateOf(card)}|{card.Attack}|{card.Defense}|{IsBottom(seat)}|{card.Seat.Team.Index}|{countdown}|{working}|{battleTag}|{equipCount}|{negated}|{doomed}|{onLoan}|{muted}";
            if (Keep(key, signature, stateOf)) return;
            Begin(key, signature);

            bool defense = card.Kind == CardKind.Monster && card.Position != Position.FaceUpAttack;
            var view = MakeCard(slot.Rect, card, card.IsFaceUp, slot.Kind == ZoneKind.Field ? slot.CardScale : defense ? DefenseCardScale(seat) : ZoneCardScale(seat), stateOf);
            view.transform.localRotation = Quaternion.Euler(0, 0, AngleOf(seat) + (defense ? 90 : 0));
            // A monster whose ATK / DEF changed since it was last drawn on this zone: the numbers roll and the card swells (CardView.PlayStatChange).
            if (card.Kind == CardKind.Monster && card.IsFaceUp)
            {
                if (lastStats.TryGetValue(card, out var before) && before.zone == key && (before.attack != card.Attack || before.defense != card.Defense))
                    view.PlayStatChange(card, before.attack, before.defense, card.Attack, card.Defense);
                lastStats[card] = (key, card.Attack, card.Defense);
            }
            if (negated) view.SetStatusTint(Ui.WithAlpha(Color.Lerp(Theme.muted, Theme.bg, 0.4f), 0.62f));
            else if (doomed) view.SetStatusTint(Ui.WithAlpha(Theme.foe, 0.38f));
            if (onLoan) current.Objects.Add(CardTags.Loan(slot.Rect, slot.Width, slot.Height, card.Owner.Team == viewerSeat.Team));
            if (muted) current.Objects.Add(CardTags.Muted(slot.Rect, slot.Width));
            if (countdown != null || working) view.SetEffectBadges(countdown?.ToString(), working);

            var state = stateOf(card);
            if (state == CardState.SelectableYou || state == CardState.SelectableFoe) current.Objects.Add(CardTags.Side(slot.Rect, slot.Width, state == CardState.SelectableYou));
            if (equipCount > 0) current.Objects.Add(CardTags.Equip(slot.Rect, equipCount));
            if (!string.IsNullOrEmpty(battleTag)) current.Objects.Add(CardTags.Battle(slot.Rect, slot.Width, battleTag, CardView.HighlightColour(state, Theme)));
        }

        // The pile row of one player: Deck and Extra (Fusion) Deck counters and the Graveyard counter (all counter chips). Clicking a Graveyard or Banished
        // chip opens the pile browser.
        private void DrawPiles(Block block, int notDealt)
        {
            var seat = block.Seat;
            int deckCount = seat.Deck.Count + notDealt;   // cards still to be dealt in the opening draw are on the deck for now
            block.Deck.Count.text = ChipText("DK", deckCount);
            block.Extra.Count.text = ChipText("EX", seat.ExtraDeck.Count);
            DrawGrave(block);
        }

        // The Graveyard counter of one player (the chip in the top bar). A card whose flight into the pile has not been played yet is not counted
        // (notArrived: the engine is ahead of the screen), so the number grows when the card arrives. Called by the controller when a card is lifted
        // out of the pile or has arrived in it (Jad, 2026-10-21 and 2026-10-22).
        public void ShowGraveyard(Seat seat, ICollection<Card> notArrived = null)
        {
            foreach (var block in blocks)
                if (block.Seat == seat) DrawGrave(block, notArrived);
        }

        private void DrawGrave(Block block, ICollection<Card> notArrived = null)
        {
            var seat = block.Seat;
            int count = seat.Graveyard.Count;
            if (notArrived != null)
                foreach (var card in seat.Graveyard)
                    if (notArrived.Contains(card)) count--;
            block.Grave.Count.text = ChipText("GY", count);
        }

        // Banished: a counter chip with the seat's label and how many cards are removed from play. Clicking it opens the pile browser on its Banished tab.
        private void DrawBanished(Block block)
        {
            var seat = block.Seat;
            block.Banished.Count.text = ChipText("BN", seat.Banished.Count);
        }

        // A card (or a card back when card is null) as a child of parent, centred, at the given scale.
        // Clicking it reports the card; hovering is done by whatever holds it (a zone or a hand slot). A card in a hand (inHand) is not clickable
        // itself: its hand slot is.
        private CardView MakeCard(RectTransform parent, Card card, bool faceUp, float scale, Func<Card, CardState> stateOf, bool inHand = false)
        {
            var view = UnityEngine.Object.Instantiate(cardPrefab, parent);
            var rt = (RectTransform)view.transform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            rt.localScale = Vector3.one * scale;
            view.HideSubtypeIcon = inHand;
            view.Show(card, faceUp);
            view.SetState(card != null && stateOf != null ? stateOf(card) : CardState.Normal);
            if (card != null && !inHand)
            {
                var clicker = view.gameObject.AddComponent<Clickable>();
                clicker.Inspect = true;
                clicker.Clicked = () => CardClicked?.Invoke(card, rt);
                // Card feel: the card lifts under the pointer and a mouse tilts it.
                clicker.HoverStart = () => view.Feel.SetLift(true);
                clicker.HoverEnd = () => view.Feel.SetLift(false);
                clicker.PointerMoved = point => view.Feel.Tilt(point);
                // A finger that taps a card of the field taps the card, not its zone: the card shows what its zone shows (a mouse hovers the zone).
                clicker.Held = () => { if (HoverInfo.ZoneOf(card, out var kind, out int index)) ZoneHovered?.Invoke(kind, card.Seat, index); };
            }
            current.Objects.Add(view.gameObject);
            current.Views.Add((view, card));
            return view;
        }
    }
}

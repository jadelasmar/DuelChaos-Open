using System.Collections;
using System.Collections.Generic;
using System.Linq;
using DuelChaos.Engine;
using PrimeTween;
using UnityEngine;

namespace DuelChaos.View
{
    // Effects of cards that move: draw, summon, to the Graveyard, to the Deck, to the hand, control change, banish.
    public partial class DuelController
    {
        // Where a card that leaves a hand starts: the card as it really sits in the hand (not the middle of the hand), and the real one is hidden
        // while its copy travels, so the card is never seen twice.
        private readonly struct HandOrigin
        {
            public readonly Vector2 Position;
            public readonly float Scale, Angle;
            public HandOrigin(Vector2 position, float scale, float angle) { Position = position; Scale = scale; Angle = angle; }
        }

        private HandOrigin HandOriginOf(CardMovedMessage move)
        {
            var handView = move.From == Zone.Hand && move.To != Zone.Hand ? board.HandViewOf(move.Card, move.FromSeat) : null;
            if (handView == null)
                return new HandOrigin(fx.Local(board.HandCentre(move.FromSeat)), board.HandCardScale(move.FromSeat), board.AngleOf(move.FromSeat));
            var handRt = (RectTransform)handView.transform;
            var origin = new HandOrigin(fx.Local(board.CentreOf(handRt)), fx.ScaleOf(handRt), handRt.eulerAngles.z);
            handView.SetAlpha(0);
            return origin;
        }

        // One engine move, played by where the card goes: control change and banish have their own effects, then draw, deck, hand, summon / set
        // (a zone of the field), the Graveyard from the field, and the Graveyard from the hand.
        private IEnumerator EffectCardMoved(CardMovedMessage move, CardMovedMessage swapPartner = null, bool batched = false)
        {
            var card = move.Card;
            yield return spell.Finish(card);   // an activated Spell / Trap that moves on: its charge collapses first (nothing to do for any other card)
            bool shattered = spell.WasShattered(card);   // a negated card that already broke into pieces does not fly to the Graveyard
            ReleaseResolvingGhost(card);   // the face-up copy of an activated Spell / Trap leaves together with the card
            var origin = HandOriginOf(move);

            if (IsControlMove(move)) { yield return EffectControlChange(move, swapPartner); yield break; }   // a monster changes sides
            if (move.To == Zone.Banished) { yield return EffectBanished(move); yield break; }                 // removed from play

            // The next player's draw happens as their turn starts, while the screen still shows the previous player: skip it,
            // so the one screen can follow the seat first.
            if (IsDraw(move) && move.Seat.Team != Viewer.Team && Engine.ActiveSeat.Team != Viewer.Team)
                yield break;

            if (IsDraw(move)) yield return EffectDraw(move, batched);
            else if (move.To == Zone.Deck) yield return EffectToDeck(move, origin);
            else if (move.To == Zone.Hand && move.From != Zone.Hand) yield return EffectToHand(move);
            else if (IsFieldLanding(move)) yield return EffectSummon(move, origin);
            else if (move.To == Zone.Graveyard && (move.From == Zone.MonsterZone || move.From == Zone.SpellTrapZone || move.From == Zone.FieldZone))
                yield return EffectLeaveField(move, shattered);
            else if (move.To == Zone.Graveyard && move.From == Zone.Hand) yield return EffectDiscard(move, origin);
        }

        private static bool IsFieldLanding(CardMovedMessage move) =>
            (move.From == Zone.Hand || move.From == Zone.Graveyard || (move.From == Zone.Deck && move.To == Zone.MonsterZone))
            && (move.To == Zone.MonsterZone || move.To == Zone.SpellTrapZone || move.To == Zone.FieldZone);

        // Draw (small): the card back leaves the Deck, stops a little bigger above the middle of the hand (turned face-up for you, and for everybody when an
        // effect searched it), then goes into its place in the hand. A small you-colour glint marks the place it lands. About 0.8 s (0.3 s with Reduce effects).
        // batched: one of several cards drawn together (DuelController.Batch.cs): it flies straight to its place in the final hand, with no stop above it.
        private IEnumerator EffectDraw(CardMovedMessage move, bool batched = false)
        {
            var card = move.Card;
            var seat = move.Seat;
            var ghost = fx.Ghost(null, false, fx.Local(board.ZoneCentre(seat, ZoneKind.Deck, 0)), board.ZoneCardScale(seat), board.AngleOf(seat));
            ghost.SetBack(theme.BackFor(seat.Team.Index));
            // The card flies to its own place in the fan of the hand (the opening deal: the next free place), not to the middle.
            if (!batched) drawsInFlight[seat] = 1;   // (a batch counted its cards before they took off)
            int slotIndex = openingDeal ? openingShown[seat] : Mathf.Max(0, seat.Hand.IndexOf(card));
            int slotCount = openingDeal ? slotIndex + 1 : batched ? Mathf.Max(1, seat.Hand.Count) : Mathf.Max(1, seat.Hand.Count - (DrawsNotShown(seat) - 1));   // cards still to be drawn are not in the fan yet
            var place = board.HandSlot(seat, slotIndex, slotCount);
            // The card flies at once; only its sound waits if turn_change has just played, so the two do not pile up.
            AudioLibrary.PlayDelayed(AudioEvents.CardDraw, Mathf.Max(0, lastTurnChange + SoundTiming.TurnChangeLead * fx.TimeScale - Time.unscaledTime));
            Vector2 handAt = fx.Local(place.position);
            bool own = seat == Viewer;
            bool searched = move.Cause == MoveCause.Searched;   // taken from the Deck by an effect: every player sees which card it is
            if (!openingDeal && !batched && !ResponseSettings.ReduceFx)
            {
                // Jad, 2026-11-18: the card first stops a little bigger above the middle of the hand (face-up for you, and for everybody when an effect
                // searched it; the back when a foe draws), holds a moment, then goes into its place in the hand.
                float up = ((RectTransform)ghost.transform).rect.height * place.scale * 1.15f;
                float angle = board.AngleOf(seat);
                Vector2 showAt = fx.Local(board.HandSlot(seat, 0, 1).position) + (Vector2)(Quaternion.Euler(0, 0, angle) * Vector3.up) * up;
                yield return fx.FlyTween(ghost, showAt, place.scale * 1.3f, angle, 0.22f, Ease.OutCubic, 20f, own || searched ? card : null).ToYieldInstruction();
                if (searched) AudioLibrary.Play(AudioEvents.Reveal);
                yield return fx.Wait(searched ? 0.7f : 0.25f);
                yield return fx.FlyTween(ghost, handAt, place.scale, place.angle, 0.25f, Ease.InOutSine, 20f, null, searched && !own ? theme.BackFor(seat.Team.Index) : null).ToYieldInstruction();
            }
            else
                yield return fx.FlyTween(ghost, handAt, place.scale, place.angle, openingDeal ? 0.22f : 0.3f, Ease.OutCubic, 40f, own || searched ? card : null).ToYieldInstruction();
            fx.Release(ghost);
            if (own) fx.Flash(handAt, Ui.WithAlpha(Side(seat), 0.5f), 150, 0.18f, ring: true);
        }

        // A card goes back to a Deck (small, about 0.5 s): it is picked up where it lies, turns to its back and curves into the Deck; a you-colour ring and a
        // pulse of the Deck say it arrived. From a hand it just leaves the fan (your own card turns over on the way).
        private IEnumerator EffectToDeck(CardMovedMessage move, HandOrigin origin)
        {
            AudioLibrary.PlayCardMove();
            var owner = move.Seat;
            CardView ghost;
            if (move.From == Zone.Hand) ghost = fx.Ghost(move.Card, move.FromSeat == Viewer, origin.Position, origin.Scale, origin.Angle);
            else if (move.From == Zone.Graveyard || move.From == Zone.MonsterZone || move.From == Zone.SpellTrapZone || move.From == Zone.FieldZone)
            {
                ghost = GhostAtOldPlace(move);
                yield return PickUp(ghost, owner, turnFaceDown: true);
            }
            else { yield return fx.Wait(0.3f); yield break; }
            Vector2 deckAt = fx.Local(board.ZoneCentre(owner, ZoneKind.Deck, 0));
            yield return fx.FlyTween(ghost, deckAt, board.ZoneCardScale(owner), board.AngleOf(owner), 0.3f, Ease.InOutSine, 30f,
                                     toBack: ghost.FaceUp ? theme.BackFor(owner.Team.Index) : null).ToYieldInstruction();
            fx.Release(ghost);
            fx.Flash(deckAt, Ui.WithAlpha(Side(owner), 0.5f), 150, 0.18f, ring: true);
            fx.Pulse(board.ZoneRect(owner, ZoneKind.Deck, 0), 0.08f);
        }

        // A card goes back to a hand from the field or the graveyard (small, about 0.6 s): a you-colour ring where it is picked up, it turns to its back,
        // curves to the hand of its OWNER (move.Seat), which can be the other player's hand when the card was taken (Frost Beacon from their Graveyard,
        // Opal Warden: Jad, 2026-10-19), and a ring marks the place it lands. Every card that is taken back moves like this (Jad, 2026-10-21).
        private IEnumerator EffectToHand(CardMovedMessage move)
        {
            AudioLibrary.Play(AudioEvents.ReturnToHand);
            var owner = move.Seat;
            var ghost = GhostAtOldPlace(move);
            fx.Flash(((RectTransform)ghost.transform).anchoredPosition, Ui.WithAlpha(Side(owner), 0.6f), 170, 0.2f, ring: true);
            yield return PickUp(ghost, owner, turnFaceDown: true);
            var place = board.HandSlot(owner, Mathf.Max(0, owner.Hand.IndexOf(move.Card)), Mathf.Max(1, owner.Hand.Count));
            Vector2 handAt = fx.Local(place.position);
            yield return fx.FlyTween(ghost, handAt, place.scale, place.angle, 0.32f, Ease.OutCubic, 40f).ToYieldInstruction();
            fx.Release(ghost);
            fx.Flash(handAt, Ui.WithAlpha(Side(owner), 0.5f), 150, 0.18f, ring: true);
        }

        // Where the card that is being summoned lands, and what the landing looks like (read by OnSummonLanded, which the flight calls at that moment).
        private CardMovedMessage landMove;
        private Vector2 landAt;
        private Color landColour;
        private bool landGrand;

        // Summon / set (medium): the card is thrown from the hand (or the pile it was taken from) to its zone, grows as if it fell from above the table,
        // slams down and settles with a small overshoot. On landing: the sound, a glow and a ring in the colour of the summon (you-colour; foe-colour for a
        // special summon, a revive, a fusion or a ritual), a few dots and a small shake. A Set card lands quietly. About 0.45 s.
        private IEnumerator EffectSummon(CardMovedMessage move, HandOrigin origin)
        {
            var card = move.Card;
            var seat = move.Seat;
            var fromSeat = move.FromSeat;
            float angle = board.AngleOf(seat), fromAngle = board.AngleOf(fromSeat);
            bool monster = move.To == Zone.MonsterZone;
            int index = move.ToSlot;   // from the message: the engine may have moved the card on already (a spell resolves at once)
            if (index < 0) yield break;
            Vector2 from = move.From == Zone.Hand ? origin.Position : fx.Local(board.ZoneCentre(fromSeat, move.From == Zone.Deck ? ZoneKind.Deck : ZoneKind.Grave, 0));
            Vector2 to = fx.Local(board.ZoneCentre(seat, monster ? ZoneKind.Monster : move.To == Zone.FieldZone ? ZoneKind.Field : ZoneKind.SpellTrap, index));
            bool defense = monster && card.Position != Position.FaceUpAttack;
            if (!monster && move.From == Zone.Hand && card.IsFaceUp)
            {
                // A spell activated from the hand: it flies to its zone as it was in the hand (your own cards face-up, the opponent's as a back);
                // its chain link (EffectChain) turns a back face-up there and grows the card.
                AudioLibrary.PlayCardMove();   // the card flies to its zone (the activation sound comes with its chain link)
                var flying = fx.Ghost(card, fromSeat == Viewer, from, origin.Scale, origin.Angle);   // only the viewer's own hand shows its faces
                yield return fx.Fly(flying, to, move.To == Zone.FieldZone ? board.FieldCardScale(seat) : board.ZoneCardScale(seat), angle, 0.3f, keep: true);
                activationGhost = flying;
                yield break;
            }
            CardView ghost;
            if (move.From == Zone.Graveyard)
            {
                // Taken out of a Graveyard: picked up, and turned face-down first when it is Set (face-down Defense...); face-up it stays face-up.
                ghost = GhostAtOldPlace(move);
                yield return PickUp(ghost, seat, turnFaceDown: !card.IsFaceUp);
            }
            else ghost = fx.Ghost(card, card.IsFaceUp, from, move.From == Zone.Hand ? origin.Scale : board.ZoneCardScale(fromSeat), move.From == Zone.Hand ? origin.Angle : fromAngle);
            var frame = CardLayout.FrameOf(card);
            landMove = move;
            landAt = to;
            landGrand = card.IsFaceUp && (frame == CardFrame.Fusion || frame == CardFrame.Ritual);
            landColour = Side(seat);
            float landScale = move.To == Zone.FieldZone ? board.FieldCardScale(seat) : defense ? board.DefenseCardScale(seat) : board.ZoneCardScale(seat);
            yield return fx.Slam(ghost, to, landScale, angle + (defense ? 90 : 0), 0.24f, 0.1f, this, static c => c.OnSummonLanded()).ToYieldInstruction();
            // The copy STAYS on its zone until the board is drawn with the real card (Refresh): the card never vanishes while the light plays.
            resolvingGhosts[card] = ghost;
            if (landGrand) yield return GrandSummon(to, landColour);   // fusion and ritual monsters get a longer sequence
            else if (card.IsFaceUp) yield return fx.Wait(0.08f);
        }

        private void OnSummonLanded()
        {
            PlaySummonSounds(landMove);
            if (!landMove.Card.IsFaceUp)
            {
                fx.Flash(landAt, new Color(Palette.Text.r, Palette.Text.g, Palette.Text.b, 0.3f), 170, 0.22f, ring: true, behind: true);   // a Set card lands quietly
                return;
            }
            fx.Flash(landAt, new Color(landColour.r, landColour.g, landColour.b, 0.8f), 300, 0.4f, behind: true);
            fx.Flash(landAt, landColour, 330, 0.45f, ring: true, behind: true);
            fx.SummonBurst(landAt, landColour, 10);
            if (!landGrand) fx.Shake(screen, HitTier.Medium);
        }

        // What a destroy looks like while it plays (read by OnDestroyHit, which the break calls at the moment of the hit).
        private CardMovedMessage destroyMove;
        private Vector2 destroyAt, destroyGraveAt;
        private Vector2 destroySize;
        private Color destroyColour;
        private RectTransform destroyChip;
        private Tween destroyStream;

        // The fragments of a destroyed card are its own edge colour (CardView.EdgeColour; a face-down card: the glass edge of its back), however it broke.
        public static Color DestroyColourFor(Card destroyed, bool destroyedFaceUp, UiTheme theme) => CardView.EdgeColour(destroyed, destroyedFaceUp, theme);

        private Color DestroyColour(Card card) => DestroyColourFor(card, card.IsFaceUp, theme);

        // A card leaves the field for the Graveyard: it breaks (destroyed), dissolves (Tribute) or just folds into the chip (a Spell / Trap that finished).
        //   Destroyed (medium, about 0.7 s): the card takes the hit (it swells a little, a white flash, a small shake), then it breaks into glowing
        //   fragments in the colour of what destroyed it; the fragments are drawn into the Graveyard chip, and the chip pulses when they arrive.
        //   Tribute (small, about 0.7 s): no hit. The card dissolves softly into you-colour motes that drift into the chip.
        private IEnumerator EffectLeaveField(CardMovedMessage move, bool shattered)
        {
            var card = move.Card;
            var seat = move.Seat;
            var fromSeat = move.FromSeat;
            float angle = board.AngleOf(seat), fromAngle = board.AngleOf(fromSeat);
            // The card as the board still shows it; none when it was never drawn there (a spell that resolved at once): then its zone is used.
            var view = board.ViewOf(card);
            bool monsterZone = move.From == Zone.MonsterZone;
            Vector2 at;
            float scale, ghostAngle;
            if (view != null)
            {
                var rt = (RectTransform)view.transform;
                at = fx.Local(board.CentreOf(rt));
                scale = fx.ScaleOf(rt);
                ghostAngle = rt.eulerAngles.z;
                view.SetAlpha(0);   // the real card is hidden while its copy moves
            }
            else if (move.FromSlot >= 0)
            {
                at = fx.Local(board.ZoneCentre(fromSeat, monsterZone ? ZoneKind.Monster : move.From == Zone.FieldZone ? ZoneKind.Field : ZoneKind.SpellTrap, move.FromSlot));
                scale = board.ZoneCardScale(fromSeat);
                ghostAngle = fromAngle;
            }
            else yield break;
            if (move.Cause == MoveCause.Resolved)
            {
                if (shattered) yield break;
                // A spell or trap that finished its effect is not destroyed: it just goes to the Graveyard (the discard sound, no break-apart).
                AudioLibrary.Play(AudioEvents.CardDisappear);
                yield return FoldIntoGrave(fx.Ghost(card, true, at, scale, ghostAngle), seat);
                yield break;
            }
            var ghost = fx.Ghost(card, card.IsFaceUp, at, scale, ghostAngle);
            destroyGraveAt = fx.Local(board.ZoneCentre(seat, ZoneKind.Grave, 0));
            destroyChip = board.ZoneRect(seat, ZoneKind.Grave, 0);
            destroySize = new Vector2(CardLayout.CardWidth, CardLayout.CardHeight) * scale;
            if (move.Cause == MoveCause.Tribute)
            {
                // Offered as a Tribute is not destroyed: it dissolves, softly, and drifts into the Graveyard (Jad, 2026-10-21).
                AudioLibrary.Play(DestroySound(move));
                var motes = fx.Stream(at, Side(seat), destroySize, destroyGraveAt, 14, false, 0.7f, destroyChip);
                yield return fx.FadeOut(ghost, scale * 1.06f, 0.5f, Ease.OutQuad).ToYieldInstruction();
                fx.Release(ghost);
                yield return motes.ToYieldInstruction();   // the board shows the card in the pile only after the motes have arrived (Jad, 2026-10-21)
                yield break;
            }
            destroyMove = move;
            destroyAt = at;
            destroyColour = DestroyColour(card);
            destroyStream = default;
            yield return fx.Fracture(ghost, this, static c => c.OnDestroyHit(), 0.08f, 0.14f).ToYieldInstruction();
            fx.Release(ghost);
            // The board shows the card in the pile only after the fragments have arrived (Jad, 2026-10-21).
            if (destroyStream.isAlive) yield return destroyStream.ToYieldInstruction();
        }

        // The moment of the hit: the sound, a white flash, a small shake (a battle shook at its impact already), and the card breaks into fragments.
        private void OnDestroyHit()
        {
            var card = destroyMove.Card;
            string destroySound = card.IsToken ? AudioEvents.CardDisappear : DestroySound(destroyMove);   // a token just disappears
            if (destroySound == AudioEvents.CardDestroyedByBattle)   // a moment after the hit, measured from the impact
                AudioLibrary.PlayDelayed(destroySound, Mathf.Max(0, lastImpact + SoundTiming.ImpactToDestroyed * fx.TimeScale - Time.unscaledTime));
            else AudioLibrary.Play(destroySound);
            fx.Flash(destroyAt, new Color(Palette.Text.r, Palette.Text.g, Palette.Text.b, 0.8f), 240, 0.25f);
            fx.Flash(destroyAt, new Color(destroyColour.r, destroyColour.g, destroyColour.b, 0.8f), 300, 0.4f, ring: true);
            if (!inBattle && destroyMove.From == Zone.MonsterZone) fx.Shake(screen, HitTier.Medium);
            fx.Sparks(destroyAt, Palette.Rift, 8);
            destroyStream = fx.Stream(destroyAt, destroyColour, destroySize, destroyGraveAt, 24, true, 0.6f, destroyChip);
        }

        // A discard (small, about 0.4 s: hand limit, a cost...): the card is thrown from the hand into the Graveyard chip.
        private IEnumerator EffectDiscard(CardMovedMessage move, HandOrigin origin)
        {
            AudioLibrary.Play(AudioEvents.CardDisappear);
            yield return FoldIntoGrave(fx.Ghost(move.Card, true, origin.Position, origin.Scale, origin.Angle), move.Seat);
        }

        // The card curves into the Graveyard chip, small and fading; a white ring and a soft pulse of the chip say it arrived.
        private IEnumerator FoldIntoGrave(CardView ghost, Seat seat)
        {
            Vector2 graveAt = fx.Local(board.ZoneCentre(seat, ZoneKind.Grave, 0));
            yield return fx.FlyTween(ghost, graveAt, board.GraveCardScale(seat), board.AngleOf(seat), 0.3f, Ease.InCubic, 30f, fadeTo: 0f).ToYieldInstruction();
            fx.Release(ghost);
            fx.Flash(graveAt, new Color(Palette.Text.r, Palette.Text.g, Palette.Text.b, 0.4f), 120, 0.18f, ring: true);
            fx.Pulse(board.ZoneRect(seat, ZoneKind.Grave, 0), 0.1f);
        }

        // The lift: the copy grows a little where it lies. With turnFaceDown, a card that shows its face also turns over and comes back as a card back
        // (the picture and numbers go). A card that already shows its back is only lifted.
        private IEnumerator PickUp(CardView ghost, Seat owner, bool turnFaceDown)
        {
            var rt = (RectTransform)ghost.transform;
            bool turn = turnFaceDown && ghost.FaceUp;
            yield return fx.FlyTween(ghost, rt.anchoredPosition, rt.localScale.x * 1.12f, rt.localEulerAngles.z, turn ? 0.2f : 0.12f, Ease.OutQuad, 0f,
                                     toBack: turn ? theme.BackFor(owner.Team.Index) : null).ToYieldInstruction();
        }

        // A copy of the card where the board still shows it (the field, face as drawn), or on the pile it left (face-up); the real card is hidden
        // while the copy moves.
        private CardView GhostAtOldPlace(CardMovedMessage move)
        {
            var card = move.Card;
            var view = board.ViewOf(card);
            Vector2 at;
            float scale, startAngle;
            bool showFace;
            if (view != null)
            {
                var rt = (RectTransform)view.transform;
                at = fx.Local(board.CentreOf(rt));
                scale = fx.ScaleOf(rt);
                startAngle = rt.eulerAngles.z;
                showFace = view.FaceUp;   // a Set card on the field is lifted as a back
                view.SetAlpha(0);   // the real card is hidden while its copy flies
            }
            else
            {
                var kind = move.From == Zone.Graveyard ? ZoneKind.Grave : move.From == Zone.MonsterZone ? ZoneKind.Monster : move.From == Zone.FieldZone ? ZoneKind.Field : ZoneKind.SpellTrap;
                int slot = move.FromSlot >= 0 ? move.FromSlot : 0;
                at = fx.Local(board.ZoneCentre(move.FromSeat, kind, slot));
                scale = move.From == Zone.Graveyard ? board.GraveCardScale(move.FromSeat) : board.ZoneCardScale(move.FromSeat);   // a Graveyard is a counter now: the card comes out of it small
                startAngle = board.AngleOf(move.FromSeat);
                showFace = move.From == Zone.Graveyard;   // a Graveyard is open
            }
            // Lifted off a pile: the cards below it show at once (Jad, 2026-10-21: the Tribute that was in the Graveyard shows when Lunar Lantern is taken).
            if (move.From == Zone.Graveyard)
            {
                // The engine is ahead of the screen: cards that are still on their way INTO this Graveyard (the Spell that took this card out) stay out.
                var onTheirWay = new HashSet<Card>(inbox.OfType<CardMovedMessage>().Where(m => m.To == Zone.Graveyard).Select(m => m.Card));
                board.ShowGraveyard(move.FromSeat, onTheirWay);
            }
            return fx.Ghost(card, showFace, at, scale, startAngle);
        }

        // What a control change shows when the card lands: a ring in the colour of its new controller (you-colour: yours; foe-colour: the foe's). Two of these
        // exist, for a swap of two monsters that cross at the same time.
        private sealed class ControlLanding
        {
            public FxView Fx;
            public Vector2 At;
            public Color Colour;

            public void Play()
            {
                Fx.Flash(At, new Color(Colour.r, Colour.g, Colour.b, 0.8f), 280, 0.35f, behind: true);
                Fx.Flash(At, Colour, 320, 0.45f, ring: true, behind: true);
                Fx.SummonBurst(At, Colour, 8);
            }
        }

        private readonly ControlLanding[] controlLandings = { new ControlLanding(), new ControlLanding() };

        // A monster changes sides (medium, about 0.7 s: Opal Warden, Dusk Sprite, back at the End Phase). A ring in its old colour marks
        // where it is taken; it rises, swells and curves across the board, turning to face its new controller, comes down on its new zone, and a ring in
        // its new controller's colour marks the landing. A swap (the partner) crosses at the same time. The copies STAY on their new zones until the
        // board is drawn again (Refresh), so a card is never hidden between its leaving and its arriving (Jad, 2026-10-19).
        private IEnumerator EffectControlChange(CardMovedMessage move, CardMovedMessage partner = null)
        {
            AudioLibrary.PlayCardMove();   // a short card sound (the "target" sound is a menu sound and follows the UI volume)
            var first = StartControlFlight(move, controlLandings[0]);
            var second = partner != null ? StartControlFlight(partner, controlLandings[1]) : default;
            if (first.isAlive) yield return first.ToYieldInstruction();
            if (second.isAlive) yield return second.ToYieldInstruction();
        }

        // Starts the flight of one monster to its new zone; a flight that is not alive when there is nothing to show.
        private Sequence StartControlFlight(CardMovedMessage move, ControlLanding landing)
        {
            var card = move.Card;
            ReleaseResolvingGhost(card);
            var view = board.ViewOf(card);
            if (view == null || move.ToSlot < 0) return default;
            var rt = (RectTransform)view.transform;
            var toSeat = move.Seat;   // the new controller: the monster lands in its zone and turns to face its way
            Vector2 at = fx.Local(board.CentreOf(rt));
            float scale = fx.ScaleOf(rt), angle = rt.eulerAngles.z;
            bool defense = card.Position != Position.FaceUpAttack;
            Vector2 to = fx.Local(board.ZoneCentre(toSeat, ZoneKind.Monster, move.ToSlot));
            LogEffect("control:" + card.Name);

            view.SetAlpha(0);
            var ghost = fx.Ghost(card, card.IsFaceUp, at, scale, angle);
            resolvingGhosts[card] = ghost;   // stays on the new zone until Refresh draws the real card there
            var oldColour = Side(move.FromSeat);
            fx.Flash(at, new Color(oldColour.r, oldColour.g, oldColour.b, 0.6f), 240, 0.3f, ring: true);   // taken from its old controller
            landing.Fx = fx;
            landing.At = to;
            landing.Colour = Side(toSeat);
            return fx.Takeover(ghost, to, defense ? board.DefenseCardScale(toSeat) : board.ZoneCardScale(toSeat), board.AngleOf(toSeat) + (defense ? 90 : 0), landing, static l => l.Play());
        }

        // A card is removed from play (medium, about 0.7 s). It is NOT a destroy, so it looks nothing like one: no hit, no fragments, no shake. A ring of
        // white light closes in on the card, the card shrinks into a single point, the point flares, and a comet shoots from it to the Banished chip.
        // From the field the card is shown face-up (the flip played before); from a Deck or a Graveyard the copy comes out face-up, is held for a moment,
        // and then goes the same way.
        private IEnumerator EffectBanished(CardMovedMessage move)
        {
            var card = move.Card;
            var fromSeat = move.FromSeat;   // the copy starts at the seat it came from and flies to the Banished zone of the seat it goes to
            var toSeat = move.Seat;
            Vector2 to = fx.Local(board.ZoneCentre(toSeat, ZoneKind.Banished, 0));
            Vector2 at = to;
            float scale = board.ZoneCardScale(fromSeat), angle = board.AngleOf(fromSeat);
            bool fromField = move.From == Zone.MonsterZone || move.From == Zone.SpellTrapZone;
            if (fromField)
            {
                var real = board.ViewOf(card);
                if (real != null)
                {
                    var realRt = (RectTransform)real.transform;
                    at = fx.Local(board.CentreOf(realRt));
                    scale = fx.ScaleOf(realRt);
                    angle = realRt.eulerAngles.z;
                    real.SetAlpha(0);
                }
                else if (move.FromSlot >= 0)
                    at = fx.Local(board.ZoneCentre(fromSeat, move.From == Zone.MonsterZone ? ZoneKind.Monster : ZoneKind.SpellTrap, move.FromSlot));
            }
            else if (move.From == Zone.Deck) at = fx.Local(board.ZoneCentre(fromSeat, ZoneKind.Deck, 0));
            else if (move.From == Zone.Graveyard) at = fx.Local(board.ZoneCentre(fromSeat, ZoneKind.Grave, 0));
            LogEffect("banish:" + card.Name + ":" + move.From);

            var ghost = fx.Ghost(card, true, at, scale, angle);   // a card removed from play is always shown face-up
            if (!fromField)
            {
                AudioLibrary.PlayCardMove();
                yield return fx.FlyTween(ghost, at, scale * 1.4f, angle, 0.2f, Ease.OutQuad, 0f).ToYieldInstruction();   // the copy is shown
                yield return fx.Wait(0.4f);
            }
            AudioLibrary.Play(AudioEvents.Banished);
            fx.Flash(at, new Color(Palette.Text.r, Palette.Text.g, Palette.Text.b, 0.8f), 300, 0.3f, ring: true, inward: true);
            yield return fx.FadeOut(ghost, 0.02f, 0.3f, Ease.InCubic).ToYieldInstruction();
            fx.Release(ghost);
            fx.Flash(at, new Color(Palette.Text.r, Palette.Text.g, Palette.Text.b, 0.9f), 130, 0.18f);   // the point flares
            yield return fx.Comet(at, to, Side(toSeat), 0.35f, board.ZoneRect(toSeat, ZoneKind.Banished, 0)).ToYieldInstruction();
        }

        // A longer sequence for a fusion or ritual summon (large): a heavy shake, a white flash and rings that follow each other.
        private IEnumerator GrandSummon(Vector2 at, Color colour)
        {
            AudioLibrary.Play(AudioEvents.FusionStart);
            fx.Shake(screen, HitTier.Heavy);
            fx.Flash(at, new Color(Palette.Text.r, Palette.Text.g, Palette.Text.b, 0.9f), 520, 0.6f, behind: true);
            fx.Flash(at, colour, 560, 0.8f, ring: true, behind: true);
            yield return fx.Wait(0.16f);
            fx.Flash(at, Palette.Rift, 760, 0.9f, ring: true, behind: true);   // a grand summon is a big moment: the rift light
            yield return fx.Wait(0.16f);
            fx.Flash(at, new Color(colour.r, colour.g, colour.b, 0.7f), 420, 0.6f, behind: true);
            AudioLibrary.Play(AudioEvents.FusionComplete);
            yield return fx.Wait(0.25f);
        }
    }
}

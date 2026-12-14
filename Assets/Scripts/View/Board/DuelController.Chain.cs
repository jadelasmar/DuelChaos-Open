using System;
using System.Collections;
using System.Collections.Generic;
using DuelChaos.Engine;
using PrimeTween;
using UnityEngine;

namespace DuelChaos.View
{
    // Effects of chains and spells: position change and flip, activation, targeted effects, resolution and beams.
    public partial class DuelController
    {
        // A card changes position.
        //   Flip (medium, 0.5 s): a face-down card lifts, turns over (its width squeezes to a line and opens again, the face is swapped in the middle),
        //   settles, and a glow and a ring in your colour (you-colour; foe-colour for the foe's card) with a few dots mark the reveal. A card that turns face-down
        //   does the same without the light.
        //   Turn (small, 0.3 s): between attack and defense the card hops (it swells a little) and swings to its new angle with a small overshoot,
        //   and a faint white ring marks where it stands.
        private IEnumerator EffectPosition(PositionChangedMessage change)
        {
            var card = change.Card;
            LogEffect((card.IsFaceUp ? "flip:" : "turn:") + card.Name);
            var view = board.ViewOf(card);
            if (view == null) yield break;
            var rt = (RectTransform)view.transform;
            var seat = card.Seat;   // the card ends up turned the way its controller faces, standing or lying on its side
            bool wasFaceUp = view.FaceUp, nowFaceUp = card.IsFaceUp, turnsOver = wasFaceUp != nowFaceUp;
            bool defense = card.Kind == CardKind.Monster && card.Position != Position.FaceUpAttack;
            float fromAngle = rt.eulerAngles.z, toAngle = board.AngleOf(seat) + (defense ? 90 : 0);
            float fromScale = fx.ScaleOf(rt), toScale = defense ? board.DefenseCardScale(seat) : board.ZoneCardScale(seat);
            Vector2 at = fx.Local(board.CentreOf(rt));

            view.SetAlpha(0);   // the real card waits while its copy turns
            var ghost = fx.Ghost(card, wasFaceUp, at, fromScale, fromAngle);
            if (turnsOver) AudioLibrary.Play(AudioEvents.CardFlip);
            else AudioLibrary.PlayCardMove();   // a change between attack and defense
            yield return fx.FlyTween(ghost, at, toScale, toAngle, turnsOver ? SoundTiming.BattleBeat : 0.3f, turnsOver ? Ease.InOutSine : Ease.OutBack, 0f,
                                     peek: turnsOver && nowFaceUp ? card : null, toBack: turnsOver && !nowFaceUp ? theme.BackFor(seat.Team.Index) : null,
                                     bump: turnsOver ? 0.18f : 0.1f).ToYieldInstruction();
            if (turnsOver && nowFaceUp)
            {
                var colour = Side(seat);
                fx.Flash(at, new Color(colour.r, colour.g, colour.b, 0.85f), 300, 0.45f, behind: true);
                fx.Flash(at, colour, 320, 0.5f, ring: true, behind: true);
                fx.SummonBurst(at, colour, 8);
            }
            else if (!turnsOver)
                fx.Flash(at, new Color(Palette.Text.r, Palette.Text.g, Palette.Text.b, 0.3f), 170, 0.2f, ring: true, behind: true);
            fx.Release(ghost);
            if (view != null)
            {
                view.Show(card, nowFaceUp);   // the real card now shows the new face, turned and sized like the copy was
                rt.localRotation = Quaternion.Euler(0, 0, toAngle);
                rt.localScale = Vector3.one * toScale;
                view.SetAlpha(1);
            }
        }

        // ---- A card is activated: it shows itself in its own zone, not in the middle of the board ----
        // A spell from the hand flies to its zone as a back (EffectCardMoved keeps that ghost in activationGhost); a set spell or trap is
        // revealed where it lies. Then the card turns face-up there, grows to 1.3x with a glow while effect_activate plays, and shrinks back.

        private CardView activationGhost;
        private readonly Dictionary<Card, Vector2> activationSpot = new Dictionary<Card, Vector2>();   // where each chain card was shown, for its resolution

        private void ClearActivation()
        {
            if (activationGhost != null) UnityEngine.Object.Destroy(activationGhost.gameObject);
            activationGhost = null;
            activationSpot.Clear();
            resolvingCard = null;
        }

        // The colour of a chain link: its owner's side, whatever the card is.
        private Color ChainColour(Card card) => Side(card.Seat);

        // Whose colour an effect wears: your colour for your team's seats, the foe colour for the others. Alpha untouched (WithAlpha).
        private Color Side(Seat seat) => FxMath.SideColour(seat.Team == Viewer.Team);

        private IEnumerator EffectChain(ChainLinkMessage link)
        {
            var card = link.Link.Card;
            var seat = card.Seat;   // the seat that activated it: its zone, its angle and its card size
            float angle = board.AngleOf(seat);
            var colour = ChainColour(card);

            var ghost = activationGhost;   // arrived from the hand as a back
            activationGhost = null;
            CardView real = null;
            bool setCard = false;
            Vector2 at;
            if (ghost != null)
                at = ((RectTransform)ghost.transform).anchoredPosition;
            else
            {
                // A set card: the board still shows it face-down in its zone; its copy is revealed on top of it.
                real = board.ViewOf(card);
                int index = Array.IndexOf(seat.SpellTrapZones, card);
                setCard = real != null && !real.FaceUp;
                at = real != null ? fx.Local(board.CentreOf((RectTransform)real.transform))
                   : card.IsFieldSpell ? fx.Local(board.ZoneCentre(seat, ZoneKind.Field, 0))
                   : index >= 0 ? fx.Local(board.ZoneCentre(seat, ZoneKind.SpellTrap, index)) : fx.Local(board.BoardCentre());
                float realScale = real != null ? fx.ScaleOf((RectTransform)real.transform) : card.IsFieldSpell ? board.FieldCardScale(seat) : board.ZoneCardScale(seat);
                float realAngle = real != null ? ((RectTransform)real.transform).eulerAngles.z : angle;
                ghost = fx.Ghost(card, !setCard, at, realScale, realAngle);
                if (real != null) real.SetAlpha(0);
            }
            activationSpot[card] = at;
            var rt = (RectTransform)ghost.transform;

            if (setCard) PlayLinkSounds(link, true);   // reveal now, effect_activate a moment later (while it flips and grows)
            if (!ghost.FaceUp)
                yield return fx.FlyTween(ghost, rt.anchoredPosition, rt.localScale.x, rt.localEulerAngles.z, setCard ? 0.15f : 0.25f, Ease.OutQuad, 0f,
                                         peek: card, bump: setCard ? 0.2f : 0.12f).ToYieldInstruction();   // turns face-up in place (a Set card snaps over)
            if (!setCard) PlayLinkSounds(link, false);

            // Phase 1 (SpellTrapFx): the card lifts, a ring of light expands and the subtype icon flashes, then shrinks into the card's corner.
            // A Spell / Trap keeps charging afterwards (its copy stays); a monster's effect is only the ring and the icon.
            if (link.Link.Number > 1) fx.FloatText($"Chain {link.Link.Number}", Palette.Text, at + Vector2.up * 120, 34);
            float baseScale = rt.localScale.x;
            bool keep = card.Kind != CardKind.Monster;
            var style = !keep ? ActivationStyle.Effect : setCard ? ActivationStyle.Ambush : ActivationStyle.Spell;
            yield return spell.Activate(card, ghost, at, baseScale, colour, link.Link.Number, SpellTrapFx.SubtypeIcon(card, theme), style);
            if (keep) ghost.SetState(CardState.Normal);
            else
            {
                fx.Release(ghost);
                if (real != null) real.SetAlpha(1);
            }
        }

        // An effect hit a card: the source pulses, a beam of light flies to the target, the target flashes
        // and a short label floats up from it. The colour says what happened (FxMath.AffectColour): danger for stopped, negated and ATK down, the card owner's colour for ATK up and equipped, text for a move.
        private IEnumerator EffectAffected(Card source, Card target, AffectKind kind, int amount, string label = null, bool sound = true, bool collapse = true)
        {
            var to = SpotOf(target);
            if (to == null) yield break;
            if (source != null && collapse) yield return spell.Collapse(source);   // a charging card releases before its beam
            beamed.Add(target);
            var from = SpotOf(source);
            var colour = FxMath.AffectColour(kind, Side(target.Seat));
            if (from != null) yield return fx.Beam(from.Value, to.Value, colour);   // (no ring at the source: the yellow circle is gone)
            if (sound) AudioLibrary.Play(kind == AffectKind.Stopped || kind == AffectKind.Negated ? AudioEvents.Cancel
                            : kind == AffectKind.Equipped ? AudioEvents.Equip : AudioEvents.Target);
            fx.FloatText(label ?? AffectLabel(kind, amount), colour, to.Value + Vector2.up * 95, 32);
            yield return TargetReacts(target, kind, colour, to.Value);
            yield return fx.Wait(0.15f);
        }

        // The card that was hit reacts, a different way for each kind of effect (Jad, 2026-10-21; small, 0.5 s, the Equip Card 0.85 s). A copy of the card
        // plays it, so the real card (and the way the board lays it out) is not touched. See FxView.React for what each kind does; on top of it
        //   Stopped: red-hot (Targeted) with sparks.   Negated: the same and a cross stamped on it.   Boosted / Weakened: light rises / sinks through it.
        //   Equipped: light wraps around it first.     Redirected / forced position: a ring.
        private IEnumerator TargetReacts(Card target, AffectKind kind, Color colour, Vector2 at)
        {
            var view = board.ViewOf(target);
            if (view == null)
            {
                fx.Flash(at, colour, 360, 0.5f, ring: true);   // the card is not on the board (a resolving Spell): a ring
                yield break;
            }
            var viewRt = (RectTransform)view.transform;
            float scale = fx.ScaleOf(viewRt), angle = viewRt.eulerAngles.z;
            var size = new Vector2(CardLayout.CardWidth, CardLayout.CardHeight) * scale;
            var ghost = fx.Ghost(target, view.FaceUp, at, scale, angle);
            view.SetAlpha(0);
            switch (kind)
            {
                case AffectKind.Stopped:
                case AffectKind.Negated:
                    ghost.SetState(CardState.Targeted);
                    fx.Sparks(at, colour, 14);
                    if (kind == AffectKind.Negated) fx.Cross(at, size.y * 0.9f, colour, 0.6f);
                    break;
                case AffectKind.Boosted: fx.Rise(at, colour, size, true); break;
                case AffectKind.Weakened: fx.Rise(at, colour, size, false); break;
                case AffectKind.Equipped: fx.Charge(at, colour, Mathf.Max(120, size.x * 1.1f), 0.35f, 14); break;
                default: fx.Flash(at, colour, 300, 0.4f, ring: true); break;
            }
            yield return fx.React(ghost, kind, kind == AffectKind.Equipped ? 0.85f : 0.5f).ToYieldInstruction();
            fx.Release(ghost);
            view.SetAlpha(1);
        }

        // Where a card is on the screen right now: the place it was shown when activated (a resolving Spell / Trap), else its card on the board.
        private Vector2? SpotOf(Card card)
        {
            if (card == null) return null;
            if (activationSpot.TryGetValue(card, out var at)) return at;
            var view = board.ViewOf(card);
            if (view != null) return fx.Local(board.CentreOf((RectTransform)view.transform));
            if (card.Zone == Zone.Graveyard) return fx.Local(board.ZoneCentre(card.Seat, ZoneKind.Grave, 0));   // a Graveyard is a counter in the top bar
            return (Vector2?)null;
        }

        private static string AffectLabel(AffectKind kind, int amount)
        {
            switch (kind)
            {
                case AffectKind.Stopped: return "ATTACK STOPPED";
                case AffectKind.Negated: return "NEGATED";
                case AffectKind.Boosted: return $"+{amount} ATK";
                case AffectKind.Weakened: return $"-{amount} ATK";
                case AffectKind.Redirected: return "REDIRECTED";
                case AffectKind.PositionForced: return "FACE-UP ATTACK";
                default: return amount != 0 ? $"EQUIPPED {(amount > 0 ? "+" : "")}{amount} ATK" : "EQUIPPED";
            }
        }

        // A link resolves. Its charge goes on while the game waits for an input; it collapses and sends its beams when the first effect plays
        // (PreBeam), or at once when the link does nothing but burst. A negated link cracks and, if the card leaves, shatters.
        private IEnumerator EffectChainSolving(ChainSolvingMessage solving)
        {
            var card = solving.Link.Card;
            resolvingCard = card;
            beamed.Clear();
            if (!activationSpot.TryGetValue(card, out var at)) yield break;
            if (solving.Link.Negated)
            {
                fx.FloatText("Negated", FxMath.AffectColour(AffectKind.Negated, Palette.Text), at + Vector2.up * 110, 34);
                AudioLibrary.Play(AudioEvents.Ignore);
                LogEffect("negated " + card.Name);
                yield return spell.Negate(card, card.Zone == Zone.Graveyard);
                yield break;
            }
            yield return fx.Wait(0.2f);   // phase 2 is held a moment when nothing is asked
            if (NothingToTouch(card))
            {
                LogEffect("burst " + card.Name);
                yield return spell.Finish(card);
            }
        }

        // ---- Phase 3: beams (Jad, 2026-10-21) ----

        private Card resolvingCard;                                   // the card whose link is resolving now
        private readonly HashSet<object> beamed = new HashSet<object>();   // what this link has sent a beam to (one beam per target)
        private SpellTrapFx spell;
        public BoardView Board => board;   // the tests read what is charging
        private float rushUntil;

        // Does a message show something the effect touches? Looks only at what the effect does to others (not its own card, not costs).
        private static bool Touches(DuelMessage message, Card source) =>
            message is CardMovedMessage move ? move.Card != source && move.Cause != MoveCause.Tribute && move.Cause != MoveCause.Resolved
            : message is LifeChangedMessage || message is StatsChangedMessage || message is PositionChangedMessage || message is CardAffectedMessage;

        // True when the messages waiting show nothing the effect touches before the link is over. Unknown (the queue ends first: a question may
        // come) counts as "touches something", so no burst plays too early.
        private bool NothingToTouch(Card source)
        {
            foreach (var message in inbox)
            {
                if (message is ChainSolvingMessage || message is ChainEndMessage || message is ChainLinkMessage) return true;
                if (Touches(message, source)) return false;
            }
            return false;
        }

        // Where a message lands on the screen and what it counts as one target (a card; a player; a pile or hand, however many cards it gives).
        private bool TargetOf(DuelMessage message, out object key, out Vector2? spot)
        {
            key = null;
            spot = null;
            switch (message)
            {
                case CardMovedMessage move:
                    if (move.From == Zone.Graveyard) { key = ("grave", move.FromSeat); spot = fx.Local(board.ZoneCentre(move.FromSeat, ZoneKind.Grave, 0)); }
                    else if (move.From == Zone.Deck) { key = ("deck", move.FromSeat); spot = fx.Local(board.ZoneCentre(move.FromSeat, ZoneKind.Deck, 0)); }
                    else if (move.From == Zone.Hand) { key = ("hand", move.FromSeat); spot = fx.Local(board.HandCentre(move.FromSeat)); }
                    else { key = move.Card; spot = SpotOf(move.Card); }
                    break;
                case LifeChangedMessage life: key = life.Team; spot = fx.Local(hud.LifeCentre(life.Team)); break;
                case StatsChangedMessage stats: key = stats.Card; spot = SpotOf(stats.Card); break;
                case PositionChangedMessage position: key = position.Card; spot = SpotOf(position.Card); break;
            }
            return key != null && spot != null;
        }

        // An effect that touches three targets or more (Slate Warden, Mossy Keeper) is an AREA effect: one burst to the middle of the field, then every
        // target plays its own animation. Counts the targets of this link in the messages waiting (the one being played comes first).
        private bool IsAreaEffect(DuelMessage first, Card source)
        {
            var keys = new HashSet<object>();
            if (TargetOf(first, out var firstKey, out _)) keys.Add(firstKey);
            foreach (var message in inbox)
            {
                if (message is ChainSolvingMessage || message is ChainEndMessage || message is ChainLinkMessage) break;
                if (Touches(message, source) && TargetOf(message, out var key, out _)) keys.Add(key);
            }
            return keys.Count >= 3;
        }

        // Before an effect shows what it does to a card, a player or a pile, a beam flies there from the card that is resolving. Once per target.
        private IEnumerator PreBeam(DuelMessage message)
        {
            var source = resolvingCard;
            if (source == null || !spell.Owns(source) || !Touches(message, source)) yield break;
            if (message is CardAffectedMessage affected) { beamed.Add(affected.Target); yield break; }   // EffectAffected sends its own beam
            if (!TargetOf(message, out var key, out var to)) yield break;
            if (beamed.Count == 0 && IsAreaEffect(message, source))
            {
                beamed.Add("area");
                LogEffect("area " + source.Name);   // (no beam to the middle of the board any more, Jad 2026-10-22: every target just plays its own animation)
            }
            if (beamed.Contains("area") || !beamed.Add(key)) yield break;
            LogEffect("beam " + source.Name + " -> " + key);
            yield return spell.BeamTo(source, to.Value);
        }
    }
}

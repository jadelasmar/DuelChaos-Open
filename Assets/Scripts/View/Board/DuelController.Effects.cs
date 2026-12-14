using System.Collections;
using System.Collections.Generic;
using DuelChaos.Engine;

namespace DuelChaos.View
{
    // The effect player: takes one engine message and plays the animation of its kind (the pieces live in the partial files next to this one).
    public partial class DuelController
    {
        private static bool HasEffect(DuelMessage message) =>
            message is CardMovedMessage || message is AttackMessage || message is LifeChangedMessage || message is PositionChangedMessage
            || message is ChainLinkMessage || message is ChainSolvingMessage || message is ChainEndMessage || message is DuelEndMessage
            || message is DeckShuffledMessage || message is DeckSearchedMessage || message is CardAffectedMessage || message is EffectNegatedMessage
            || message is StatsChangedMessage;

        private static bool IsControlMove(CardMovedMessage move) => move.From == Zone.MonsterZone && move.To == Zone.MonsterZone;

        private IEnumerator RunEffect(DuelMessage message, CardMovedMessage swapPartner = null)
        {
            try
            {
                yield return PreBeam(message);   // an effect that touches something sends a beam there first (Jad, 2026-10-21)
                switch (message)
                {
                    case CardMovedMessage move: yield return EffectCardMoved(move, swapPartner); break;
                    case AttackMessage attack: yield return EffectAttack(attack); break;
                    case LifeChangedMessage life: yield return EffectLife(life); break;
                    case PositionChangedMessage change: yield return EffectPosition(change); break;
                    case ChainLinkMessage link: yield return EffectChain(link); break;
                    case ChainSolvingMessage solving: yield return EffectChainSolving(solving); break;
                    case ChainEndMessage _: yield return spell.FinishAll(); ClearActivation(); break;
                    case DeckSearchedMessage search: yield return EffectDeckSearched(search); break;
                    case DeckShuffledMessage shuffled: yield return EffectDeckShuffled(shuffled); break;
                    case StatsChangedMessage stats: yield return EffectStatsChanged(stats); break;
                    case CardAffectedMessage affected: yield return EffectAffected(affected.Source, affected.Target, affected.Kind, affected.Amount); break;
                    case EffectNegatedMessage negated: yield return EffectAffected(negated.Source, negated.Negated, AffectKind.Negated, 0, negated.Negated.Kind == CardKind.Monster ? "FLIP NEGATED" : "NEGATED", sound: false); break;   // the toast already plays the cancel sound
                }
            }
            finally
            {
                animating = false;   // the board is redrawn now, with everything that happened
                dirty = true;
                drawsInFlight.Clear();
                if (openingDeal && IsDraw(message))
                {
                    OpeningCardDealt(((CardMovedMessage)message).Seat);
                    Refresh();   // the dealt card appears in the hand now, before the next one flies
                }
                else if (IsDraw(message) && inbox.Count > 0 && IsDraw(inbox.Peek()))
                    Refresh();   // several cards drawn: this one shows in the hand now, before the next one flies
            }
        }

        // The sounds when a card is put on the field (every card of a kind sounds the same):
        //   set (face-down)                      -> card_set
        //   monster from the hand (normal / tribute summon) -> summon (each tribute played tribute before, see DestroySound)
        //   monster from the graveyard (revive)  -> revive
        //   monster from anywhere else (an effect special summons it from the deck...) -> special_summon
        //   fusion / ritual monster              -> silent here: GrandSummon plays fusion_start and fusion_complete
        //   spell / trap laid face-up            -> silent: it is an activation, and its chain link plays effect_activate
        private static void PlaySummonSounds(CardMovedMessage move)
        {
            var card = move.Card;
            if (!card.IsFaceUp) { AudioLibrary.Play(AudioEvents.CardSet); return; }
            if (card.Kind != CardKind.Monster) return;
            if (move.From == Zone.Graveyard) { AudioLibrary.Play(AudioEvents.Revive); return; }
            if (move.From != Zone.Hand) { AudioLibrary.Play(AudioEvents.SpecialSummon); return; }

            var frame = CardLayout.FrameOf(card);
            if (frame == CardFrame.Fusion || frame == CardFrame.Ritual) return;
            AudioLibrary.Play(AudioEvents.Summon);
        }

        // The sound of a chain link: link 1 is an activation (effect_activate), links 2 and up are added to a chain (chain).
        // A set spell or trap that flips face-up to activate plays reveal first, then the activation sound a moment later.
        // Resolving a link is silent, except a negated link (ignore).
        private void PlayLinkSounds(ChainLinkMessage link, bool wasFaceDown)
        {
            string sound = link.Link.Number == 1 ? AudioEvents.EffectActivate : AudioEvents.Chain;
            if (wasFaceDown)
            {
                AudioLibrary.Play(AudioEvents.Reveal);
                AudioLibrary.PlayDelayed(sound, SoundTiming.RevealToActivate * fx.TimeScale);
            }
            else AudioLibrary.Play(sound);
        }

        // A card leaves the field for the graveyard: as a tribute (the summon that needs it comes next), in battle, or destroyed.
        private string DestroySound(CardMovedMessage move) =>
            move.Cause == MoveCause.Tribute ? AudioEvents.Tribute : inBattle ? AudioEvents.CardDestroyedByBattle : AudioEvents.CardDestroyed;

        // What the effects did, in order (the PlayMode tests read it; only filled while LogEffects is on).
        public static bool LogEffects;
        public static readonly List<string> EffectLog = new List<string>();
        private static void LogEffect(string line) { if (LogEffects) EffectLog.Add(line); }

        // The face-up copy that stands in for an activated Spell / Trap while it resolves (see EffectChain).
        private readonly Dictionary<Card, CardView> resolvingGhosts = new Dictionary<Card, CardView>();

        private void ReleaseResolvingGhost(Card card)
        {
            spell.DropGhost(card);
            if (!resolvingGhosts.TryGetValue(card, out var ghost)) return;
            fx.Release(ghost);
            resolvingGhosts.Remove(card);
        }

        private void ReleaseResolvingGhosts()
        {
            spell.DropSettled();   // the copies of finished Spells / Traps; the ones still charging stay
            foreach (var ghost in resolvingGhosts.Values)
                fx.Release(ghost);
            resolvingGhosts.Clear();
        }
    }
}

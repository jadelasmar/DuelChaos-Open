using System;
using System.Collections.Generic;
using System.Linq;

namespace DuelChaos.Engine
{
    // One entry on the chain.
    public class ChainLink
    {
        public int Number { get; }        // 1 = the activation that opened the chain
        public Card Card { get; }
        private bool negated;
        // A negated link does nothing when it resolves. A card that cannot be negated (an unnegatable card) ignores the attempt: its negator is still used up.
        public bool Negated { get => negated; internal set => negated = value && !Card.CannotBeNegated; }

        // The monster a Spell or Trap that designates exactly 1 monster picked when it was activated (ITargeting); null for every other card. A response can change it
        // (Copper Crane, Shift). Fizzled: at resolution the target was no longer a legal pick, so the card did nothing.
        public Card Target { get; internal set; }
        public bool Fizzled { get; internal set; }

        public ChainLink(int number, Card card)
        {
            Number = number;
            Card = card;
        }
    }

    // Activating cards and the chain.
    //
    // 1. The active seat activates a card: the chain opens with link 1.
    // 2. The other team may respond with a card of equal or higher speed (one question for both its players),
    //    then the teammate of the player who added the last link. A response adds a link and starts a new
    //    round after the responder. Teams with no legal response are skipped.
    // 3. When a full round passes, the chain resolves last-in-first-out.
    public partial class DuelEngine
    {
        // The card whose effect is resolving right now (a chain link or a trigger), null otherwise: "an opponent's Spell, Trap or Effect Monster destroys...".
        internal Card EffectSource;

        // The chain being built or resolved right now. A window that opens while another chain resolves (Brass Beacon after a destroy spell,
        // Jade Harrier after Ember Herald) starts its own new chain: RunChain swaps in a fresh list and puts the outer one back at the end,
        // so the outer links are not resolved a second time.
        private List<ChainLink> chain = new List<ChainLink>();
        public IReadOnlyList<ChainLink> Chain => chain;

        // Can the active seat open a chain with this card right now?
        public string CheckActivate(Card card) => CheckCanAct() ?? CheckActivateFor(card, ActiveSeat);

        public void Activate(Card card)
        {
            if (Intercept != null && Intercept("Activate", new object[] { card })) return;
            RequireAction(CheckActivate(card));
            Run(RunChain(card));
        }

        // The activation rules, shared by opening a chain and responding to one.
        private string CheckActivateFor(Card card, Seat seat)
        {
            // 2v2 house rule: only your own hand and zones, never your teammate's.
            if (card.Seat != seat)
                return $"{card} is not your card.";
            if (card.Effect == null)
                return $"{card} has no effect to activate.";
            if (card.IsSpellCard && card.Kind != CardKind.Monster && RuleCard(RuleNames.SetFirst) != null)   // Frost Lantern: Set first, activate in a later turn
            {
                if (card.Zone == Zone.Hand) return $"{RuleCard(RuleNames.SetFirst)}: Spell Cards must be Set first.";
                if (card.TurnPlaced == TurnNumber) return $"{RuleCard(RuleNames.SetFirst)}: a Set Spell Card can be activated from the next turn.";
            }
            // A trap negator: while it is face-up on the field no Trap Card can be activated (any player's, from the Set position or in a window).
            if (card.IsTrapCard)
            {
                var negator = TrapNegator();
                if (negator != null) return $"{negator} is face-up: Trap Cards cannot be activated.";
            }

            // A monster whose effect waits for a window (Opal Totem: when it is attacked): face-up on the field, inside that window.
            if (card.Kind == CardKind.Monster && card.ActivationWindow != null)
            {
                if (card.Zone != Zone.MonsterZone || !card.IsFaceUp)
                    return $"{card} can only use its effect while it is face-up on the field.";
                return CheckWindow(card, seat) ?? card.Effect.CheckActivate(this, card);
            }

            // A Quick effect of a monster (Silver Mantle): face-up on the field, any time it may answer a chain link of equal or lower speed.
            if (card.Kind == CardKind.Monster && card.QuickEffect)
            {
                if (card.Zone != Zone.MonsterZone || !card.IsFaceUp)
                    return $"{card} can only use its effect while it is face-up on the field.";
                if (chain.Count > 0 && card.Speed < chain[chain.Count - 1].Card.Speed)
                    return $"Too slow: {chain[chain.Count - 1].Card} is speed {chain[chain.Count - 1].Card.Speed}, {card} is speed {card.Speed}.";
                return card.Effect.CheckActivate(this, card);
            }

            // The ignition effect of a monster: a face-up monster, your own Main Phase, speed 1 [RB p.9-11].
            if (card.Kind == CardKind.Monster)
            {
                if (!(card.Zone == Zone.MonsterZone && card.IsFaceUp))
                    return $"{card} can only use its effect while it is face-up on the field.";
                if (chain.Count > 0)
                    return "Ignition effects can't be used as a response.";
                if (seat != ActiveSeat || CheckMainPhase() != null)
                    return "Ignition effects are only allowed in your own Main Phase 1 or 2.";
                return card.Effect.CheckActivate(this, card);
            }

            if (card.Zone == Zone.Hand)
            {
                if (card.Kind == CardKind.Trap || card.Kind == CardKind.CounterTrap)
                    return "Traps must be set before they can be activated.";
                if (seat != ActiveSeat)
                    return "Spells can only be activated from the hand on your own turn.";
                if (!card.IsFieldSpell && !seat.SpellTrapZones.Contains(null))
                    return "Your spell/trap zones are full.";
            }
            else if ((card.Zone == Zone.SpellTrapZone || card.Zone == Zone.FieldZone) && !card.IsFaceUp)
            {
                if (card.Speed >= 2 && card.TurnPlaced == TurnNumber)
                    return $"{card} was set this turn.";
            }
            else if (card.ReusableEffect && card.Zone == Zone.SpellTrapZone && card.IsFaceUp)
            {
                // Stone Harrier, Azure Wisp: a face-up Continuous Trap whose effect may be used again and again (not twice in one chain).
                if (chain.Any(link => link.Card == card)) return $"{card} is already in the chain.";
            }
            else
            {
                return $"{card} can't be activated from there.";
            }

            // A card with an activation window can only be used inside that window, and then in any phase.
            string windowWhy = CheckWindow(card, seat);
            if (windowWhy != null) return windowWhy;

            if (chain.Count == 0)
            {
                if (card.Speed == 1 && card.ActivationWindow == null && (seat != ActiveSeat || CheckMainPhase() != null))
                    return "Normal spells are only allowed in your own Main Phase 1 or 2.";
            }
            else
            {
                var last = chain[chain.Count - 1].Card;
                if (card.Speed == 1)
                    return "Normal spells can't be used as a response.";
                if (card.Speed < last.Speed)
                    return $"Too slow: {last} is speed {last.Speed}, {card} is speed {card.Speed}.";
            }

            return card.Effect.CheckActivate(this, card);
        }

        // The whole chain, from first activation to the last resolution, as one pausable process.
        private IEnumerator<Prompt> RunChain(Card first)
        {
            // The cost is paid first, then the activation is declared.
            PromptSource = first;
            var firstPick = PickTarget(first);   // the target is chosen with the activation, before anything is paid (cancelling it changes nothing)
            while (firstPick.MoveNext())
            {
                firstPick.Current.CanCancel = true;
                yield return firstPick.Current;
            }
            var firstTarget = pickedTarget;
            var firstCost = first.Effect.PayCost(this, first);
            while (firstCost.MoveNext())
            {
                firstCost.Current.CanCancel = true;   // the cost is only asked here, nothing is paid before all questions are answered
                yield return firstCost.Current;
            }
            if (ConsumeTributeRefusal()) yield break;   // the teammate would not give a monster as a Tribute: the activation is called off, nothing was paid
            var outerChain = chain;          // empty, unless this chain opened while another one resolves
            chain = new List<ChainLink>();
            Send(new ChainStartMessage());
            AddLink(first, firstTarget);

            // Response window: each team answers with ONE question that lists the usable cards of all its players (teammates agree on one card,
            //). The card's own controller activates it.
            var lastActivator = first.Seat;
            bool someoneResponded = true;
            while (someoneResponded)
            {
                someoneResponded = false;
                foreach (var group in AnswerGroups(lastActivator))
                {
                    var options = GroupOptions(group, ResponseOptions, out Seat asked);
                    if (options.Count == 0)
                        continue;   // nothing legal: don't ask

                    var prompt = Prompt.ChooseCards(asked, $"Respond to {chain[chain.Count - 1].Card}?", options, 0, 1);
                    prompt.IsResponse = true;
                    yield return prompt;
                    if (prompt.Answer.Length == 0)
                        continue;   // passed

                    var responder = prompt.ChosenCards[0];
                    PromptSource = responder;
                    var responsePick = PickTarget(responder);
                    while (responsePick.MoveNext())
                        yield return responsePick.Current;
                    var responseTarget = pickedTarget;
                    var responseCost = responder.Effect.PayCost(this, responder);
                    while (responseCost.MoveNext())
                        yield return responseCost.Current;
                    if (ConsumeTributeRefusal()) continue;   // refused: no response from this card
                    AddLink(responder, responseTarget);
                    lastActivator = responder.Seat;
                    someoneResponded = true;
                    break;          // new round, starting after the responder
                }
            }

            // Resolve last-in-first-out.
            var used = new List<Card>();   // spells / traps that go to the Graveyard once the WHOLE chain has resolved
            for (int i = chain.Count - 1; i >= 0 && !IsOver; i--)
            {
                var link = chain[i];
                PromptSource = link.Card;
                Send(new ChainSolvingMessage(link));

                // Hollow Sprite / Crimson Golem: a Trap or Spell Card whose effect is negated when its turn comes does nothing (it may have been activated before the
                // negating card arrived). It is still activated: a Continuous card stays on the field.
                var negator = link.Negated ? null : NegatorOf(link.Card);
                if (negator != null) Send(new EffectNegatedMessage(negator, link.Card));

                if (!link.Negated && negator == null)
                {
                    // Run the card's effect, passing its prompts on to the UI.
                    var effect = ResolveEffect(link);
                    var outerSource = EffectSource;
                    EffectSource = link.Card;
                    while (!IsOver && effect.MoveNext())
                        yield return effect.Current;
                    EffectSource = outerSource;
                    AnnounceStatChanges();   // what this link gave or took away (a boost card, Jade Warden...)
                }

                // A used spell / trap stays on the field until the whole chain has resolved, then goes to the Graveyard (Docs/rules.md
                // section 6, Normal Spell). A Continuous card (or an Equip Card that is attached to a monster) stays; a negated one does not.
                bool stays = !link.Negated && !link.Fizzled && (link.Card.Continuous || link.Card.EquippedTo != null);
                if (!stays) used.Add(link.Card);

                // Triggers that this link started (a flip, a draw...) resolve before the next link.
                var drain = DrainTriggers();
                while (drain.MoveNext())
                    yield return drain.Current;
            }

            // The used cards that are still on the field (an effect may have moved one already) go to the Graveyard together.
            foreach (var card in used)
                if (!IsOver && (card.Zone == Zone.SpellTrapZone || card.Zone == Zone.FieldZone))   // (a negated Field Spell is in the Field Zone)
                {
                    MoveCard(card, Zone.Graveyard, MoveCause.Resolved);   // finished its effect: not destroyed
                }

            chain = outerChain;   // back to the chain that was resolving when this one opened (usually none)
            PromptSource = null;
            if (!IsOver)
                Send(new ChainEndMessage());
        }

        private void AddLink(Card card, Card target = null)
        {
            if (card.BorrowedOnTurn == TurnNumber && card.Zone == Zone.Hand)   // Cinder Golem: activating it costs its owner 2000 damage
            {
                card.BorrowedOnTurn = 0;
                InflictDamage(card.Seat.Team, 2000);
            }
            if (card.Kind != CardKind.Monster)   // a monster stays where it is: only spells and traps are laid on the field by their activation
            {
                card.Position = Position.FaceUpAttack;   // spells/traps only use face-up vs face-down
                if (card.Zone == Zone.Hand)
                    MoveCard(card, card.IsFieldSpell ? Zone.FieldZone : Zone.SpellTrapZone);
            }

            var link = new ChainLink(chain.Count + 1, card) { Target = target };
            chain.Add(link);
            Send(new ChainLinkMessage(link));
        }

        // Cards this seat could chain right now.
        private List<Card> ResponseOptions(Seat seat) =>
            seat.Hand.Concat(seat.SpellTrapZones.Where(card => card != null)).Concat(seat.Monsters.Where(card => card.QuickEffect))
                .Where(card => CheckActivateFor(card, seat) == null)
                .ToList();

        // Every other seat in table order, starting with the one after "seat".
        private IEnumerable<Seat> SeatsAfter(Seat seat)
        {
            int start = TurnOrder.IndexOf(seat);
            for (int k = 1; k < TurnOrder.Count; k++)
                yield return TurnOrder[(start + k) % TurnOrder.Count];
        }

        // Who may answer a card, in order, as teams: the other team first, then the teammate of the player who added the last link. The player
        // who added it is not asked again right away. In 1v1 this is just the opponent, as before (Docs/rules.md).
        private List<List<Seat>> AnswerGroups(Seat last)
        {
            var groups = new List<List<Seat>> { Opponents(last) };
            if (last.Teammate != null) groups.Add(new List<Seat> { last.Teammate });
            return groups;
        }

        // The cards a team (a group of seats) could activate now, and the seat to ask: the first one of the group that has a usable card.
        private static List<Card> GroupOptions(IEnumerable<Seat> group, Func<Seat, List<Card>> optionsOf, out Seat asked)
        {
            asked = null;
            var cards = new List<Card>();
            foreach (var seat in group)
            {
                var options = optionsOf(seat);
                if (options.Count == 0) continue;
                if (asked == null) asked = seat;
                cards.AddRange(options);
            }
            return cards;
        }
    }
}

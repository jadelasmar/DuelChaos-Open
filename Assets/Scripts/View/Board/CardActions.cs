using System;
using System.Collections.Generic;
using System.Linq;
using DuelChaos.Engine;

namespace DuelChaos.View
{
    // The buttons the card menu offers for a card. Every WhyNot comes from the engine; DuelController runs what a button does.
    internal sealed class CardActions
    {
        private readonly Func<IDuelState> engine;
        private readonly Action<Card> startChoosingTarget;
        private readonly Action clearSelection;
        private readonly Action<Action<IDuelActions>> send;

        public CardActions(Func<IDuelState> engine, Action<Card> startChoosingTarget, Action clearSelection, Action<Action<IDuelActions>> send)
        {
            this.engine = engine;
            this.startChoosingTarget = startChoosingTarget;
            this.clearSelection = clearSelection;
            this.send = send;
        }

        // What `viewer` may do with a card they tapped: all of it for their own card; nothing for anybody else's.
        public List<CardAction> ForViewer(Card card, Seat viewer) => card.Seat == viewer ? For(card) : new List<CardAction>();

        // What the viewer can try with one of their own cards. Every WhyNot comes from the engine.
        public List<CardAction> For(Card card)
        {
            var e = engine();
            var list = new List<CardAction>();
            switch (card.Zone)
            {
                case Zone.Hand when card.Kind == CardKind.Monster:
                    if (card.Procedure != null)   // "can only be Special Summoned by ...": Quiet Crane, the Spirits, the Moths...
                        list.Add(Act("Special summon", e.CheckSpecialSummonProcedure(card), a => a.SpecialSummonProcedure(card)));
                    list.Add(Act("Summon", e.CheckNormalSummon(card), a => a.NormalSummon(card)));
                    list.Add(Act("Set", e.CheckSet(card), a => a.Set(card)));
                    break;
                case Zone.Hand when card.Kind == CardKind.Trap || card.Kind == CardKind.CounterTrap:
                    list.Add(Act("Set", e.CheckSet(card), a => a.Set(card)));
                    break;
                case Zone.Hand:
                    list.Add(Act("Activate", e.CheckActivate(card), a => a.Activate(card)));
                    list.Add(Act("Set", e.CheckSet(card), a => a.Set(card)));
                    break;

                case Zone.MonsterZone:
                    if (card.Effect != null)   // the ignition effect of a monster
                        list.Add(Act("Effect", e.CheckActivate(card), a => a.Activate(card)));
                    if (card.IsFaceUp)
                        list.Add(Act("Change position", e.CheckChangePosition(card), a => a.ChangePosition(card)));
                    else
                        list.Add(Act("Flip summon", e.CheckFlipSummon(card), a => a.FlipSummon(card)));

                    var foeMonster = e.OpposingTeam(card.Seat.Team).Monsters.FirstOrDefault();
                    if (foeMonster != null)
                        list.Add(new CardAction("Attack", e.CheckAttack(card, foeMonster), () => startChoosingTarget(card)));
                    list.Add(Act("Direct attack", e.CheckDirectAttack(card), a => a.DirectAttack(card)));
                    break;

                case Zone.SpellTrapZone:
                case Zone.FieldZone:
                    list.Add(Act("Activate", e.CheckActivate(card), a => a.Activate(card)));
                    if (card.IsFaceUp && e.EquipTributeCandidatesFor(card))   // Amber Beacon, Jade Mantle: the equipped monster is offered for a monster from the Deck
                        list.Add(Act("Summon from Deck", e.CheckEquipTributeSummon(card), a => a.EquipTributeSummon(card)));
                    break;
            }
            return list;
        }

        // The test lab's extra buttons for a card: take it off the field, or move it. They call the engine's Debug... methods.
        public List<CardAction> TestTools(Card card)
        {
            var e = (DuelEngine)engine();   // (the lab is live only)
            var list = new List<CardAction>();
            if (card.Zone != Zone.Graveyard) list.Add(Act("Destroy", null, _ => e.DebugDestroy(card)));
            list.Add(Act("Remove", null, _ => e.DebugRemove(card)));
            if (card.Zone != Zone.Hand) list.Add(Act("To hand", null, _ => e.DebugMove(card, Zone.Hand)));
            if (card.Zone != Zone.Graveyard) list.Add(Act("To graveyard", null, _ => e.DebugMove(card, Zone.Graveyard)));
            if (card.Zone != Zone.Deck) list.Add(Act("To deck", null, _ => e.DebugMove(card, Zone.Deck)));
            if (card.Zone == Zone.MonsterZone || card.Zone == Zone.SpellTrapZone || card.Zone == Zone.FieldZone)
            {
                list.Add(Act(card.IsFaceUp ? "Turn face-down" : "Turn face-up", null, _ => e.DebugTurnCard(card, card.IsFaceUp ? Position.FaceDownDefense : Position.FaceUpAttack)));
                if (card.Kind == CardKind.Monster && card.IsFaceUp)
                    list.Add(Act(card.Position == Position.FaceUpAttack ? "To Defense" : "To Attack", null,
                        _ => e.DebugTurnCard(card, card.Position == Position.FaceUpAttack ? Position.FaceUpDefense : Position.FaceUpAttack)));
            }
            return list;
        }

        // An action that closes the menu and calls the engine.
        private CardAction Act(string label, string whyNot, Action<IDuelActions> call) =>
            new CardAction(label, whyNot, () => { clearSelection(); send(call); });
    }
}

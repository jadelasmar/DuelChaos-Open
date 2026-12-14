using System.Collections.Generic;
using System.Linq;

namespace DuelChaos.Engine
{
    // An effect with a cost: pay life points, discard cards from your hand, offer your monsters as a Tribute (Docs/rules.md).
    // The cost is paid BEFORE the activation is declared and is not given back when the card is negated.
    // A discarded or offered card goes to the Graveyard; the effect can read them afterwards in card.CostCards (Lunar Warden: half the ATK).
    // Settings (written on the card's first effect): costLife, costDiscard, costTribute.
    public class CostedEffect : IEffect, ITargeting
    {
        private readonly IEffect inner;
        private readonly int life, discard, tribute;
        private readonly bool tributeSelf;   // the card offers itself (Silver Mantle)
        private readonly bool halfLife;   // pay half of the team's life points instead of a fixed number (Azure Harrier)

        public CostedEffect(IEffect inner, int life, int discard, int tribute, bool halfLife = false, bool tributeSelf = false)
        {
            this.inner = inner;
            this.life = life;
            this.discard = discard;
            this.tribute = tribute;
            this.halfLife = halfLife;
            this.tributeSelf = tributeSelf;
        }

        public string CheckActivate(DuelEngine engine, Card card) => CheckCost(card) ?? inner.CheckActivate(engine, card);

        // Default (Docs/rules.md): paying life points down to 0. Until decided you need MORE life points than the cost.
        private string CheckCost(Card card)
        {
            if (life > 0 && card.Seat.Team.LifePoints <= life)
                return $"You need more than {life} life points to pay the cost.";
            if (halfLife && card.Seat.Team.LifePoints < 2)
                return "You need at least 2 life points to pay half of them.";
            if (discard > 0 && OtherHandCards(card).Count < discard)
                return $"You need {discard} other card(s) in your hand to discard.";
            if ((tribute > 0 || tributeSelf) && card.Engine != null && card.Engine.TributesBlocked)
                return DuelEngine.TributesBlockedReason;
            if (tributeSelf && !(card.Zone == Zone.MonsterZone && card.IsFaceUp))
                return $"{card} can only be offered as a Tribute while it is face-up on the field.";
            if (tribute > 0 && card.Seat.Team.Monsters.Count() < tribute)
                return $"You need {tribute} monster(s) to offer as a Tribute.";
            if (tribute > 0 && Offerable(card).Count < tribute)   // monsters, but none the effect accepts: the effect says why (Ashen Sprite)
                return inner.CheckActivate(card.Engine, card) ?? $"None of your monsters can be offered as a Tribute for {card}.";
            return null;
        }

        // The monsters of the team that may be offered: the effect may exclude some (Ashen Sprite).
        private List<Card> Offerable(Card card) => card.Seat.Team.Monsters.Where(m => inner.AcceptsTribute(card.Engine, card, m)).ToList();

        // The activating card itself is not in the hand any more once it is activated, so it cannot be discarded for its own cost.
        private static List<Card> OtherHandCards(Card card) => card.Seat.Hand.Where(c => c != card).ToList();

        public IEnumerator<Prompt> PayCost(DuelEngine engine, Card card)
        {
            // Ask everything first, pay afterwards: the player may cancel at any question and nothing is paid.
            List<Card> discarded = new List<Card>(), offered = new List<Card>();
            if (discard > 0)
            {
                var prompt = Prompt.ChooseCards(card.Seat, $"Choose {discard} card(s) from your hand to discard.", OtherHandCards(card), discard, discard);
                yield return prompt;
                discarded = prompt.ChosenCards;
            }
            if (tribute > 0)
            {
                offered = new List<Card>();
                var pick = engine.PickTributes(card.Seat, $"Choose {tribute} monster(s) to offer as a Tribute.", Offerable(card), tribute, tribute, offered);
                while (pick.MoveNext()) yield return pick.Current;
                if (engine.TributeRefused) yield break;   // the activation is called off (DuelEngine.RunChain): nothing is paid
            }

            card.CostCards = new List<Card>();
            card.CostAtk = offered.Where(c => c.Kind == CardKind.Monster).Sum(c => c.Attack);
            if (life > 0)
                engine.ChangeLifePoints(card.Seat.Team, -life);
            if (halfLife)
                engine.ChangeLifePoints(card.Seat.Team, -(card.Seat.Team.LifePoints / 2));   // half of the team's pool (Docs/rules.md D8)
            foreach (var chosen in discarded)
            {
                engine.MoveCard(chosen, Zone.Graveyard);
                card.CostCards.Add(chosen);
            }
            foreach (var chosen in offered)
            {
                engine.MoveCard(chosen, Zone.Graveyard, MoveCause.Tribute);
                card.CostCards.Add(chosen);
            }
            if (tributeSelf)
            {
                engine.MoveCard(card, Zone.Graveyard, MoveCause.Tribute);   // tributing this face-up card is the cost, kept when the effect is negated
                card.CostCards.Add(card);
            }
        }

        public IEnumerator<Prompt> Resolve(DuelEngine engine, Card card) => inner.Resolve(engine, card);

        public List<Card> TargetCandidates(DuelEngine engine, Card card) => (inner as ITargeting)?.TargetCandidates(engine, card);
    }
}

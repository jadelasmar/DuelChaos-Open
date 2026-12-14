using System.Collections.Generic;
using System.Linq;

namespace DuelChaos.Engine
{
    // A Ritual Spell: Ritual Summon the Ritual Monster named in "name" from your hand. The Tributes must add up to at least "amount" Levels
    // from the field or your hand (2v2: your teammate's monsters on the field too). The Tributes go to the Graveyard; the Ritual Monster comes face-up in the position you choose.
    public class RitualSummon : IEffect
    {
        private readonly EffectSpec spec;
        public RitualSummon(EffectSpec spec) { this.spec = spec; }

        public string CheckActivate(DuelEngine engine, Card card)
        {
            if (engine.TributesBlocked) return DuelEngine.TributesBlockedReason;
            if (engine.SummonLockReason(card.Seat) != null) return engine.SummonLockReason(card.Seat);
            var monster = Ritual(card);
            if (monster == null) return $"{spec.name} must be in your hand.";
            return Pool(card, monster).Sum(c => c.Level) >= spec.amount ? null : $"Your monsters do not add up to {spec.amount} Level Stars.";
        }

        private Card Ritual(Card card) => card.Seat.Hand.FirstOrDefault(c => c.Name == spec.name && c.Kind == CardKind.Monster);

        private static List<Card> Pool(Card spell, Card ritual)
        {
            var pool = spell.Seat.Hand.Where(c => c != spell && c != ritual && c.Kind == CardKind.Monster).ToList();
            pool.AddRange(spell.Seat.Team.Monsters.Where(m => !m.IsToken));
            return pool;
        }

        public IEnumerator<Prompt> Resolve(DuelEngine engine, Card card)
        {
            var monster = Ritual(card);
            if (monster == null) yield break;
            var pool = Pool(card, monster);
            if (pool.Sum(c => c.Level) < spec.amount) yield break;
            List<Card> tributes;
            while (true)
            {
                tributes = new List<Card>();
                var pick = engine.PickTributes(card.Seat, $"Offer monsters of at least {spec.amount} Level Stars in all as a Tribute for {monster}.", pool, 1, pool.Count, tributes);
                while (pick.MoveNext()) yield return pick.Current;
                if (engine.ConsumeTributeRefusal()) yield break;
                if (tributes.Sum(c => c.Level) >= spec.amount) break;   // not enough Stars: ask again
            }
            foreach (var t in tributes) engine.MoveCard(t, Zone.Graveyard, MoveCause.Tribute);
            var position = Prompt.ChooseOption(card.Seat, $"{monster}: Special Summon it in Attack or Defense Position?", "Attack Position", "Defense Position");
            yield return position;
            engine.SpecialSummon(monster, position.ChosenOption == 0 ? Position.FaceUpAttack : Position.FaceUpDefense, card.Seat, card);
        }
    }
}

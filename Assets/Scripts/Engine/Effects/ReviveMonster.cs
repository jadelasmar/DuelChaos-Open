using System.Collections.Generic;
using System.Linq;

namespace DuelChaos.Engine
{
    // Placeholder "Test Spell H": special summon 1 monster from your graveyard
    // in the position you choose (attack or defense).
    public class ReviveMonster : IEffect
    {
        public string CheckActivate(DuelEngine engine, Card card)
        {
            if (!GraveMonsters(card.Seat).Any())
                return "There is no monster in your graveyard.";
            if (!card.Seat.HasFreeMonsterZone)
                return "Your monster zones are full.";
            return null;
        }

        public IEnumerator<Prompt> Resolve(DuelEngine engine, Card card)
        {
            var pick = Prompt.ChooseCards(card.Seat, "Choose a monster to revive.", GraveMonsters(card.Seat), 1, 1);
            yield return pick;
            var monster = pick.ChosenCards[0];

            var position = Prompt.ChoosePosition(card.Seat, $"Choose a position for {monster}.", monster);
            yield return position;

            // The zone may have filled up while the chain resolved: then nothing happens.
            if (!card.Seat.HasFreeMonsterZone)
                yield break;

            engine.SpecialSummon(monster, position.ChosenPosition);   // counts as summoned this turn
        }

        private static List<Card> GraveMonsters(Seat seat) =>
            seat.Graveyard.Where(c => c.Kind == CardKind.Monster).ToList();
    }
}

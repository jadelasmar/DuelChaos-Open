using System.Collections.Generic;
using System.Linq;

namespace DuelChaos.Engine
{
    // "Frost Keeper": the materials named by a Fusion Monster are combined into it. The materials come from your hand and from your team's side of the field (2v2:
    // your teammate's monsters too); they are sent to the Graveyard and the Fusion Monster comes from YOUR Fusion Deck, face-up in the position you choose.
    // Mossy Crane uses the same Process (DuelEngine.MossyCrane.cs): no Frost Keeper, and the materials are removed from play instead.
    public class FusionSummon : IEffect
    {
        public string CheckActivate(DuelEngine engine, Card card) => FusionRefusal(engine, card.Seat, card);

        // Why a Fusion Summon for this seat cannot start now (null = it can): a summon lock, stopped Special Summons, or no Fusion Monster that the seat's cards can make.
        public static string FusionRefusal(DuelEngine engine, Seat seat, Card source) =>
            engine.SummonLockReason(seat) ?? engine.SpecialSummonsStopped()
            ?? (Options(engine, seat, source).Count > 0 ? null : "No Fusion Monster in your Fusion Deck can be made from your hand and field.");

        // The cards a Fusion Summon of `seat` may use: the monsters of its hand (not the Summoning card itself) and of its team's side of the field.
        public static List<Card> Pool(Seat seat, Card source)
        {
            var pool = seat.Hand.Where(c => c != source && c.Kind == CardKind.Monster).ToList();
            pool.AddRange(seat.Team.Monsters);
            return pool;
        }

        public static List<Card> Options(DuelEngine engine, Seat seat, Card source)
        {
            var pool = Pool(seat, source);
            return seat.ExtraDeck.Where(f => FusionPlan.CanFuse(f, pool) && RoomAfter(seat, f, pool)).ToList();
        }

        // The Fusion Monster comes to YOUR zones: a free one, or a material of yours that leaves one.
        private static bool RoomAfter(Seat seat, Card fusion, List<Card> pool) =>
            seat.HasFreeMonsterZone || pool.Any(c => c.Zone == Zone.MonsterZone && c.Seat == seat && fusion.FusionMaterials.Contains(c.Name) || c.IsFusionSubstitute && c.Zone == Zone.MonsterZone && c.Seat == seat);

        public IEnumerator<Prompt> Resolve(DuelEngine engine, Card card) => Process(engine, card.Seat, card, banish: false, cancellable: false);

        // The whole Fusion Summon of `seat`, started by `source` (Frost Keeper, or Mossy Crane): pick the Fusion Monster, then one material for each name of its recipe,
        // send them to the Graveyard (removed from play with the Gate), then summon it in the position the player chooses. With `cancellable` the player may step
        // back out of the questions that come before any card has moved (the Gate is not an activation: nothing has been paid yet).
        public static IEnumerator<Prompt> Process(DuelEngine engine, Seat seat, Card source, bool banish, bool cancellable)
        {
            var options = Options(engine, seat, source);
            if (options.Count == 0) yield break;
            var pickFusion = Prompt.ChooseCards(seat, "Choose the Fusion Monster to summon.", options, 1, 1);
            pickFusion.Source = source;
            pickFusion.CanCancel = cancellable;
            yield return pickFusion;
            var fusion = pickFusion.ChosenCards[0];
            var pool = Pool(seat, source);
            var chosen = new List<Card>();
            for (int slot = 0; slot < fusion.FusionMaterials.Length; slot++)
            {
                var candidates = FusionPlan.Candidates(fusion, slot, pool, chosen);
                if (candidates.Count == 0) yield break;   // (cannot happen: Options checked it)
                var pick = Prompt.ChooseCards(seat, $"Choose the material \"{fusion.FusionMaterials[slot]}\" for {fusion}.", candidates, 1, 1);
                pick.Source = source;
                pick.CanCancel = cancellable;
                yield return pick;
                chosen.Add(pick.ChosenCards[0]);
            }
            foreach (var material in chosen)
            {
                material.UsedAsFusionMaterial = true;
                engine.MoveCard(material, banish ? Zone.Banished : Zone.Graveyard);
            }
            var position = Prompt.ChooseOption(seat, $"{fusion}: Special Summon it in Attack or Defense Position?", "Attack Position", "Defense Position");
            yield return position;
            engine.SpecialSummon(fusion, position.ChosenOption == 0 ? Position.FaceUpAttack : Position.FaceUpDefense, seat, source);
        }
    }
}

using System.Collections.Generic;
using System.Linq;

namespace DuelChaos.Engine
{
    // Which cards can be the materials of a Fusion Monster. Each name of the recipe needs one card of that name; ONE Fusion Substitute monster (Thorn Lantern...) may
    // stand for any one name, never for two in the same Fusion [rulebook section 5]. Plain backtracking: recipes have 2 or 3 names and the pool is a hand and two fields.
    public static class FusionPlan
    {
        // Can the names from "index" on be filled from this pool?
        public static bool CanFill(IList<string> recipe, int index, IList<Card> pool, bool substituteUsed)
        {
            if (index >= recipe.Count) return true;
            for (int i = 0; i < pool.Count; i++)
            {
                var card = pool[i];
                bool exact = card.Name == recipe[index];
                if (!exact && !(card.IsFusionSubstitute && !substituteUsed)) continue;
                var rest = pool.Where((_, k) => k != i).ToList();
                if (CanFill(recipe, index + 1, rest, substituteUsed || !exact)) return true;
            }
            return false;
        }

        public static bool CanFuse(Card fusion, IList<Card> pool) => fusion.FusionMaterials != null && CanFill(fusion.FusionMaterials, 0, pool, false);

        // The cards that may fill the slot "index" and still leave a way to fill the others. "chosen" holds the cards picked for the earlier slots.
        public static List<Card> Candidates(Card fusion, int index, IList<Card> pool, IList<Card> chosen)
        {
            var recipe = fusion.FusionMaterials;
            bool substituteUsed = chosen.Where((c, k) => c.Name != recipe[k]).Any();
            var left = pool.Where(c => !chosen.Contains(c)).ToList();
            var result = new List<Card>();
            foreach (var card in left)
            {
                bool exact = card.Name == recipe[index];
                if (!exact && !(card.IsFusionSubstitute && !substituteUsed)) continue;
                var rest = left.Where(c => c != card).ToList();
                if (CanFill(recipe, index + 1, rest, substituteUsed || !exact)) result.Add(card);
            }
            return result;
        }
    }
}

using System.Collections.Generic;
using System.Linq;

namespace DuelChaos.Engine
{
    // A change of ATK / DEF for one turn on chosen or all monsters: Velvet Harrier (DEF -500), Frost Wisp (DEF +700), Gilded Herald (ATK +100 per monster in
    // your Graveyard), Ivory Sprite (Machines on your side: ATK doubled, destroyed at the end of the turn),
    // Azure Mantle (ATK -700 on the attacking monster). The change is on the monsters that are on the field when the effect resolves (summoned later: no change).
    // Settings: side ("you" / "opponent" / "all"), count (0 = every monster of the side; n = choose n), atk, def (the change; times the result of "per"),
    // per ("graveyardMonsters": the monsters in your team's Graveyards; "doubleAtk": plus the monster's current ATK as many times as the setting says),
    // monsterType, faceUp, mode ("attacker": the monster that attacks in the open attack window), destroyAtEnd (the monsters are destroyed in the End Phase).
    public class BoostMonsters : IEffect
    {
        private readonly EffectSpec spec;
        public BoostMonsters(EffectSpec spec) { this.spec = spec; }

        public string CheckActivate(DuelEngine engine, Card card)
        {
            if (spec.mode == "self") return card.Zone == Zone.MonsterZone && card.IsFaceUp ? null : $"{card} must be face-up on the field.";
            if (spec.mode == "attacker")
                return engine.Window != null && engine.Window.Kind == WindowKind.AttackDeclared && engine.Window.Attacker != null ? null : "There is no attacking monster.";
            return Targets(engine, card).Count > 0 ? null : "There is no monster for this card.";
        }

        public IEnumerator<Prompt> Resolve(DuelEngine engine, Card card)
        {
            List<Card> chosen;
            if (spec.mode == "self") chosen = new List<Card> { card };   // Dusk Wisp
            else if (spec.mode == "attacker")
            {
                var attacker = engine.Window?.Attacker;
                chosen = attacker != null && attacker.Zone == Zone.MonsterZone ? new List<Card> { attacker } : new List<Card>();
            }
            else
            {
                var targets = Targets(engine, card);
                if (targets.Count == 0) yield break;
                chosen = targets;
                if (spec.count > 0)
                {
                    var prompt = Prompt.ChooseCards(card.Seat, "Choose the monster.", targets, System.Math.Min(spec.count, targets.Count), System.Math.Min(spec.count, targets.Count));
                    yield return prompt;
                    chosen = prompt.ChosenCards;
                }
            }

            int factor = 1;
            if (spec.per == "graveyardMonsters") factor = card.Seat.Team.Seats.Sum(seat => seat.Graveyard.Count(c => c.Kind == CardKind.Monster));
            foreach (var monster in chosen)
            {
                if (monster.Zone != Zone.MonsterZone) continue;
                if (engine.IsUnaffectedBy(monster, card)) { engine.Affected(card, monster, AffectKind.Stopped); continue; }
                int atk = spec.atk * factor, def = spec.def * factor;
                if (spec.per == "doubleAtk") atk = monster.Attack;   // doubled = as much again
                monster.TempAtk += atk;
                monster.TempDef += def;
                if (spec.destroyAtEnd) monster.DestroyAtEndOfTurn = engine.TurnNumber;
                engine.Affected(card, monster, atk + def >= 0 ? AffectKind.Boosted : AffectKind.Weakened, System.Math.Abs(atk != 0 ? atk : def));
            }
        }

        private List<Card> Targets(DuelEngine engine, Card card) =>
            Choosing(engine, EffectSides.Monsters(engine, card, string.IsNullOrEmpty(spec.side) ? "all" : spec.side)
                .Where(m => m.IsFaceUp && (string.IsNullOrEmpty(spec.monsterType) || m.MonsterType == spec.monsterType)).ToList());

        // A card that picks its monsters ("count") designates them: Slate Sprite protects the Dragons. One that boosts every monster does not.
        private List<Card> Choosing(DuelEngine engine, List<Card> monsters) => spec.count > 0 ? engine.Targetable(monsters) : monsters;
    }
}

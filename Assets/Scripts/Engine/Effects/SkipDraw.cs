using System.Collections.Generic;

namespace DuelChaos.Engine
{
    // "Mossy Wisp" (the opponent skips the Draw Phase of its next turn) and "Slate Beacon" (skip your next Draw Phase). Setting: side ("you" / "opponent").
    // "you" (Slate Beacon): the team skips ONE Draw Phase, the next one of any of its players (2v2: that may be the teammate's turn, Docs/rules.md D12).
    // "opponent" (Mossy Wisp): the activator picks which opponent skips their next Draw Phase; the other opponent still draws (Jad, 2026-10-25).
    // DuelEngine.EnterPhase uses the mark.
    public class SkipDraw : IEffect
    {
        private readonly EffectSpec spec;
        public SkipDraw(EffectSpec spec) { this.spec = spec; }

        public string CheckActivate(DuelEngine engine, Card card) => null;

        public IEnumerator<Prompt> Resolve(DuelEngine engine, Card card)
        {
            if (spec.side == "opponent")
            {
                var chosen = new List<Seat>();
                var ask = EffectSides.ChooseSeats(engine, card, "opponent", opponent => true, $"{card}: choose the opponent who skips their next Draw Phase.", chosen);
                while (ask.MoveNext()) yield return ask.Current;
                foreach (var seat in chosen) seat.SkipNextDraw = true;
                yield break;
            }
            foreach (var team in EffectSides.Teams(engine, card, spec.side))
                team.SkipNextDraw = true;
        }
    }
}

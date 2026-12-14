using System;
using System.Linq;
using DuelChaos.Engine;

namespace DuelChaos.Tests
{
    // Seeded random play for engine tests (replays, the leak test): one engine call at a time, legal or not (the engine refuses what is not allowed with an
    // InvalidOperationException, which the caller catches), and every question answered at random.
    public static class RandomBot
    {
        public static void Act(DuelEngine engine, Random rng)
        {
            var prompt = engine.PendingPrompt;
            if (prompt != null)
            {
                switch (prompt.Type)
                {
                    case PromptType.YesNo: engine.AnswerYesNo(rng.Next(2) == 0); return;
                    case PromptType.ChooseOption: engine.AnswerOption(rng.Next(Math.Max(1, prompt.Options.Count))); return;
                    case PromptType.ChoosePosition: engine.AnswerPosition(rng.Next(2) == 0 ? Position.FaceUpAttack : Position.FaceUpDefense); return;
                    default:
                        int count = Math.Min(prompt.Max, prompt.Min + rng.Next(2));
                        int available = prompt.Type == PromptType.ChooseZones ? prompt.Zones.Count : prompt.Cards.Count;
                        engine.AnswerCards(Enumerable.Range(0, available).OrderBy(_ => rng.Next()).Take(Math.Min(count, available)).ToArray());
                        return;
                }
            }
            var seat = engine.ActiveSeat;
            var monsters = seat.Monsters.ToList();
            switch (rng.Next(12))
            {
                case 0: case 1: case 2:
                    if (seat.Hand.Count > 0) engine.NormalSummon(seat.Hand[rng.Next(seat.Hand.Count)], rng.Next(3) == 0 && monsters.Count > 0 ? monsters.Take(2).ToList() : null);
                    break;
                case 3: case 4:
                    if (seat.Hand.Count > 0) engine.Set(seat.Hand[rng.Next(seat.Hand.Count)]);
                    break;
                case 5:
                    if (monsters.Count > 0) engine.ChangePosition(monsters[rng.Next(monsters.Count)]);
                    break;
                case 6: case 7:
                    if (seat.Hand.Count > 0) engine.Activate(seat.Hand[rng.Next(seat.Hand.Count)]);
                    break;
                case 8:
                    var set = seat.SpellTrapZones.Where(c => c != null).ToList();
                    if (set.Count > 0) engine.Activate(set[rng.Next(set.Count)]);
                    break;
                case 9:
                    if (engine.CurrentPhase != Phase.Battle) engine.GoToPhase(Phase.Battle);
                    else if (monsters.Count > 0)
                    {
                        var foes = engine.Opponents(seat).SelectMany(o => o.Monsters).ToList();
                        if (foes.Count > 0) engine.Attack(monsters[rng.Next(monsters.Count)], foes[rng.Next(foes.Count)]);
                        else engine.DirectAttack(monsters[rng.Next(monsters.Count)]);
                    }
                    else engine.GoToPhase(Phase.Main2);
                    break;
                case 10: engine.GoToPhase(Phase.Main2); break;
                default: engine.EndTurn(); break;
            }
        }
    }
}

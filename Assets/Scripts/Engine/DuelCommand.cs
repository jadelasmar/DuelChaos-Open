using System;
using System.Collections.Generic;
using System.Linq;

namespace DuelChaos.Engine
{
    // One action of a player as plain data: the engine call (Op), the cards it names by number (Ids, see CardNumbers; for an answer the chosen indices) and one number (N: a
    // phase, a position, an option, a team, 1 / 0 for yes / no). The LAN sends it to every machine, which runs it on its own engine (DuelSync), and a replay is the list of
    // them (ReplayLog). Because the engine is deterministic, the same commands in the same order give the same duel. A command the engine refuses is still a command: every
    // machine refuses it the same way.
    public sealed class DuelCommand
    {
        public string Op = "";
        public int[] Ids = new int[0];
        public int N;

        // The text of a command, one line with no spaces or bars in it: "Op;N;id,id,id".
        public string ToLine() => $"{Op};{N};{string.Join(",", Ids)}";

        // The command of a line, or null when the line is not one.
        public static DuelCommand Parse(string line)
        {
            if (string.IsNullOrWhiteSpace(line)) return null;
            var parts = line.Trim().Split(';');
            if (parts.Length != 3 || parts[0].Length == 0 || !int.TryParse(parts[1], out int n)) return null;
            var ids = new List<int>();
            foreach (var text in parts[2].Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries))
            {
                if (!int.TryParse(text, out int id)) return null;
                ids.Add(id);
            }
            return new DuelCommand { Op = parts[0], N = n, Ids = ids.ToArray() };
        }

        // The command for an engine call that Intercept reported (the call's name and arguments).
        public static DuelCommand From(string op, object[] args, CardNumbers numbers)
        {
            var command = new DuelCommand { Op = op };
            var ids = new List<int>();
            foreach (var arg in args)
            {
                switch (arg)
                {
                    case Card card: ids.Add(numbers.Of(card)); break;
                    case IList<Card> list: ids.AddRange(list.Select(numbers.Of)); break;
                    case int[] indices: ids.AddRange(indices); break;
                    case int number: command.N = number; break;
                    case bool flag: command.N = flag ? 1 : 0; break;
                    case Phase phase: command.N = (int)phase; break;
                    case Position position: command.N = (int)position; break;
                    case Team team: command.N = team.Index; break;
                }
            }
            command.Ids = ids.ToArray();
            return command;
        }

        // Runs the command on the engine. An engine refusal (InvalidOperationException) is the caller's to catch: it is the normal "not allowed" answer.
        public void Apply(DuelEngine engine, CardNumbers numbers) => Apply(engine, numbers.At);

        // The command of an entry of a seat's menu (LegalAction): what a client sends back when the player picks it. The ids are the handles the entry carries.
        public static DuelCommand Of(LegalAction action) =>
            new DuelCommand { Op = action.Op, N = action.N, Ids = action.Target >= 0 ? new[] { action.Card, action.Target } : action.Card >= 0 ? new[] { action.Card } : new int[0] };

        // The same with any way of finding a card by the number a command names it by (a server names them by handle).
        public void Apply(DuelEngine engine, Func<int, Card> cardOf)
        {
            Card CardAt(int i) => cardOf(Ids[i]) ?? throw new InvalidOperationException("There is no such card.");
            List<Card> Tributes() => Ids.Length > 1 ? Ids.Skip(1).Select(id => cardOf(id) ?? throw new InvalidOperationException("There is no such card.")).ToList() : null;
            switch (Op)
            {
                case "NormalSummon": engine.NormalSummon(CardAt(0), Tributes()); break;
                case "Set": engine.Set(CardAt(0), Tributes()); break;
                case "FlipSummon": engine.FlipSummon(CardAt(0)); break;
                case "EquipTributeSummon": engine.EquipTributeSummon(CardAt(0)); break;
                case "SpecialSummonProcedure": engine.SpecialSummonProcedure(CardAt(0)); break;
                case "ChangePosition": engine.ChangePosition(CardAt(0)); break;
                case "Attack": engine.Attack(CardAt(0), CardAt(1)); break;
                case "DirectAttack": engine.DirectAttack(CardAt(0)); break;
                case "Activate": engine.Activate(CardAt(0)); break;
                case "GoToPhase": engine.GoToPhase((Phase)N); break;
                case "Surrender": engine.Surrender(engine.Teams[N]); break;
                case "AnswerYesNo": engine.AnswerYesNo(N == 1); break;
                case "AnswerOption": engine.AnswerOption(N); break;
                case "AnswerCards": engine.AnswerCards(Ids); break;
                case "AnswerPosition": engine.AnswerPosition((Position)N); break;
                case "CancelPrompt": engine.CancelPrompt(); break;
                default: throw new InvalidOperationException("Unknown command " + Op);
            }
        }
    }
}

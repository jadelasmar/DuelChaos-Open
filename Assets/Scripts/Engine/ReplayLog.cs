using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace DuelChaos.Engine
{
    // One chair of a recorded duel: the player's name and the cards of the Main and the Extra Deck by code, in the order they were given to the engine.
    public sealed class ReplaySeat
    {
        public string Name = "";
        public List<string> Main = new List<string>(), Extra = new List<string>();
    }

    // A finished (or abandoned) duel as data: everything that makes the duel happen again, and nothing the engine can work out by itself. The setup (who sat where with
    // which cards, the seed, the life points) and the list of commands in the order they were run. The messages are not kept: the engine makes them again. The build
    // identity and the card catalog fingerprint say which game recorded it; a replay is only valid on the same build (the engine changes between builds).
    // Text file, one fact per line, so a bad file is readable and a change shows in a diff:
    //   duelchaos-replay 1 / build ... / catalog ... / recorded ... / mode tag|normal / windows 0|1 / seed N / life N / min N / seat name|main codes|extra codes (a line per chair) /
    //   winner N / result text / commands / Op;N;ids (a line per command)
    public sealed class ReplayLog
    {
        public const int Format = 1;
        private const string Magic = "duelchaos-replay";

        public string Build = "", Catalog = "", RecordedAt = "", Result = "";
        public bool PhaseWindows;             // the engine asked for answers in the phase windows (a setting of the game that changes the questions, so the replay needs it)
        public bool Tag;                      // 2v2 (four chairs in turn order 1A, 2A, 1B, 2B) or 1v1 (two chairs)
        public int Seed, LifePoints = 8000, MinDeckSize = DuelEngine.MinDeckSize;
        public int Winner = -1;               // the winning team's index, -1 = nobody (the duel was left)
        public readonly List<ReplaySeat> Seats = new List<ReplaySeat>();
        public readonly List<DuelCommand> Commands = new List<DuelCommand>();

        public int Turns { get; set; }        // the turn the duel had reached (for "turn n of m" in the viewer)

        // Records the engine calls of one machine that plays by itself (tests, and any engine run outside the LAN): the call goes on to run, and it becomes a command,
        // refused or not. Only the call a player makes counts: the engine may call its own public methods while it runs one, and those are not commands. So call
        // BeginCall before each top-level call; the first intercepted call after it is the one recorded.
        public void Tap(DuelEngine engine, CardNumbers numbers)
        {
            engine.Intercept = (op, args) =>
            {
                if (taken) return false;
                taken = true;
                Commands.Add(DuelCommand.From(op, args, numbers));
                return false;
            };
        }

        private bool taken = true;
        public void BeginCall() => taken = false;

        // Who won and how, from the engine when it is over (nothing when it is not).
        public void Finish(DuelEngine engine)
        {
            Turns = engine.TurnNumber;
            var end = engine.Log.OfType<DuelEndMessage>().LastOrDefault();
            if (end == null) return;
            Winner = end.WinningTeam?.Index ?? -1;
            Result = end.Reason.ToString();
        }

        // ---- text ----

        private static string Clean(string text) => (text ?? "").Replace('|', ' ').Replace('\r', ' ').Replace('\n', ' ').Trim();

        public string ToText()
        {
            var b = new StringBuilder();
            b.Append(Magic).Append(' ').Append(Format).Append('\n');
            b.Append("build ").Append(Clean(Build)).Append('\n');
            b.Append("catalog ").Append(Clean(Catalog)).Append('\n');
            b.Append("recorded ").Append(Clean(RecordedAt)).Append('\n');
            b.Append("mode ").Append(Tag ? "tag" : "normal").Append('\n');
            b.Append("windows ").Append(PhaseWindows ? 1 : 0).Append('\n');
            b.Append("seed ").Append(Seed).Append('\n');
            b.Append("life ").Append(LifePoints).Append('\n');
            b.Append("min ").Append(MinDeckSize).Append('\n');
            b.Append("turns ").Append(Turns).Append('\n');
            foreach (var seat in Seats)
                b.Append("seat ").Append(Clean(seat.Name)).Append('|').Append(string.Join(" ", seat.Main)).Append('|').Append(string.Join(" ", seat.Extra)).Append('\n');
            b.Append("winner ").Append(Winner).Append('\n');
            b.Append("result ").Append(Clean(Result)).Append('\n');
            b.Append("commands\n");
            foreach (var command in Commands) b.Append(command.ToLine()).Append('\n');
            return b.ToString();
        }

        // The log of a text, or null with the reason in `problem` when it is not a replay of this format.
        public static ReplayLog Parse(string text, out string problem)
        {
            problem = "";
            if (text == null) { problem = "empty file"; return null; }
            var lines = text.Replace("\r", "").Split('\n');
            if (lines.Length == 0 || lines[0] != $"{Magic} {Format}") { problem = "not a replay of this game"; return null; }
            var log = new ReplayLog();
            bool inCommands = false;
            for (int i = 1; i < lines.Length; i++)
            {
                string line = lines[i];
                if (line.Length == 0) continue;
                if (inCommands)
                {
                    var command = DuelCommand.Parse(line);
                    if (command == null) { problem = $"line {i + 1} is not a command"; return null; }
                    log.Commands.Add(command);
                    continue;
                }
                int space = line.IndexOf(' ');
                string key = space < 0 ? line : line.Substring(0, space), value = space < 0 ? "" : line.Substring(space + 1);
                switch (key)
                {
                    case "build": log.Build = value; break;
                    case "catalog": log.Catalog = value; break;
                    case "recorded": log.RecordedAt = value; break;
                    case "mode": log.Tag = value == "tag"; break;
                    case "windows": log.PhaseWindows = value == "1"; break;
                    case "seed": if (!int.TryParse(value, out log.Seed)) { problem = "bad seed"; return null; } break;
                    case "life": if (!int.TryParse(value, out log.LifePoints)) { problem = "bad life points"; return null; } break;
                    case "min": if (!int.TryParse(value, out log.MinDeckSize)) { problem = "bad deck size"; return null; } break;
                    case "turns": int.TryParse(value, out int turns); log.Turns = turns; break;
                    case "winner": if (!int.TryParse(value, out log.Winner)) { problem = "bad winner"; return null; } break;
                    case "result": log.Result = value; break;
                    case "seat":
                        var parts = value.Split('|');
                        if (parts.Length != 3) { problem = "bad seat line"; return null; }
                        log.Seats.Add(new ReplaySeat
                        {
                            Name = parts[0],
                            Main = parts[1].Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).ToList(),
                            Extra = parts[2].Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).ToList(),
                        });
                        break;
                    case "commands": inCommands = true; break;
                }
            }
            if (!inCommands) { problem = "no commands section"; return null; }
            int expected = log.Tag ? 4 : 2;
            if (log.Seats.Count != expected) { problem = $"{log.Seats.Count} chairs, a {(log.Tag ? "2v2" : "1v1")} duel has {expected}"; return null; }
            return log;
        }
    }
}

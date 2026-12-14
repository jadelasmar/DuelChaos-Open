using System;
using System.Collections.Generic;
using System.Linq;
using DuelChaos.Engine;
using NUnit.Framework;
using UnityEngine;

namespace DuelChaos.View.Tests
{
    // Seeded duels with the starter decks and the sample card data, played by a simple random bot. Every message that the engine sends is turned into the log line of each team
    // (LogText), and no line may name a card that team may not see: a card in an opponent's hand, in a Deck, or face-down on the field, before AND after the move
    // (a card that was face-down and lands in a Graveyard is public from then on, a face-up card that goes into a Deck was public before).
    //
    // Covers: the lines LogText.Describe makes (moves, position changes, attacks, declared names, effects on a card, chain links) and the "could not be used"
    // line, for both teams, in 1v1 (4 seeds) and 2v2 (2 seeds), with the Decks and Fusion Decks of the three starter decks (Ground, Sky, Tide).
    // Cards on a chain count as public (their activation showed them), so a chain line may name a card that has left the field since (the "known cards" question of the plan, decision 3).
    // Does NOT cover: toasts that do not go through LogText (EffectNegated, the response-mute toast: they name a face-up or own card), the text of prompts (questions go to
    // one seat), hot-seat cover logic, what the board draws, and any situation the bot never reaches (the counts at the end say how many hidden cards it did reach).
    public class LogScanTests
    {
        private static readonly string[] DeckFiles = CardFactory.StarterDecks().Select(d => d.id).ToArray();

        private class Tally { public int Lines, Masked, Hidden, Turns; public readonly List<string> Violations = new List<string>(); }

        [TestCase(1), TestCase(2), TestCase(3), TestCase(4)]
        public void NoLogLine_Of1v1Duels_NamesACardTheTeamMayNotSee(int seed)
        {
            var tally = Scan(Duel(1, seed), seed, turns: 40);
            Report("1v1", seed, tally);
        }

        [TestCase(11), TestCase(12)]
        public void NoLogLine_Of2v2Duels_NamesACardTheTeamMayNotSee(int seed)
        {
            var tally = Scan(Duel(2, seed), seed, turns: 40);
            Report("2v2", seed, tally);
        }

        // The bot has to have met hidden cards, or the scan proves nothing.
        [Test]
        public void TheBotReachesHiddenCards_SoTheScanIsNotEmpty()
        {
            int masked = 0, lines = 0;
            for (int seed = 1; seed <= 4; seed++)
            {
                var tally = Scan(Duel(1, seed), seed, 40);
                masked += tally.Masked;
                lines += tally.Lines;
            }
            Debug.Log($"LOGSCAN 1v1 seeds 1-4: {lines} lines, {masked} lines worded differently for a team that may not see the card");
            Assert.Greater(masked, 0, "no line was ever worded for a hidden card: the bot never set, summoned face-down or returned one");
        }

        private static void Report(string mode, int seed, Tally tally)
        {
            Debug.Log($"LOGSCAN {mode} seed {seed}: {tally.Lines} lines checked, {tally.Hidden} hidden cards met, reached turn {tally.Turns}, {tally.Masked} lines with a neutral wording");
            Assert.IsEmpty(tally.Violations, string.Join("\n", tally.Violations.Take(10)));
        }

        // ---------------------------------------------------------------- the duel

        private static DuelEngine Duel(int perTeam, int seed)
        {
            var decks = new List<Card>[2][];
            var extras = new List<Card>[2][];
            int n = 0;
            for (int team = 0; team < 2; team++)
            {
                decks[team] = new List<Card>[perTeam];
                extras[team] = new List<Card>[perTeam];
                for (int s = 0; s < perTeam; s++)
                {
                    string file = DeckFiles[n++ % DeckFiles.Length];
                    decks[team][s] = CardFactory.MakeDeckFromFile(file);
                    extras[team][s] = CardFactory.MakeExtraDeckFromFile(file);
                }
            }
            var engine = new DuelEngine(decks, perTeam == 1 ? 8000 : 16000, seed, 0, DuelEngine.MinDeckSize, false, extras);
            return engine;
        }

        private static Tally Scan(DuelEngine engine, int seed, int turns)
        {
            var tally = new Tally();
            var rng = new System.Random(seed);
            engine.MessageSent += message => Check(engine, message, tally);
            engine.Start();
            for (int guard = 0; guard < 4000 && !engine.IsOver && engine.TurnNumber <= turns; guard++)
            {
                if (engine.PendingPrompt != null) Answer(engine, rng);
                else PlayTurn(engine, rng);
            }
            tally.Turns = engine.TurnNumber;
            return tally;
        }

        // ---------------------------------------------------------------- the check

        private static void Check(DuelEngine engine, DuelMessage message, Tally tally)
        {
            (LogLine line, Seat about)? described = message is CardNotUsableMessage note
                ? (LogText.NotUsable(note), note.Card.Seat)
                : LogText.Describe(message, engine, seat => seat.Label, (kind, amount) => kind.ToString().ToUpperInvariant());
            if (!described.HasValue) return;
            var cards = CardsOf(message);
            foreach (var team in engine.Teams)
            {
                string text = described.Value.line.For(team);
                if (string.IsNullOrEmpty(text)) continue;
                tally.Lines++;
                if (text != described.Value.line.Full) tally.Masked++;
                // The names of the cards the team may see are taken out first (another card of the same name may be public); what is left must hold no hidden name.
                string rest = text;
                foreach (var card in cards.Where(c => !Hidden(engine, message, c, team)).OrderByDescending(c => c.Name.Length))
                    rest = rest.Replace(card.Name, "§");
                foreach (var card in cards.Where(c => Hidden(engine, message, c, team)))
                {
                    tally.Hidden++;
                    if (rest.Contains(card.Name))
                        tally.Violations.Add($"turn {engine.TurnNumber}: {message.GetType().Name} names the hidden card \"{card.Name}\" for {team}: \"{text}\"");
                }
            }
        }

        // A card is hidden from a team when, after the message AND (for a move) before it, the team could not see it.
        private static bool Hidden(DuelEngine engine, DuelMessage message, Card card, Team team)
        {
            if (message is ChainLinkMessage || message is ChainSolvingMessage) return false;   // a card on the chain was shown by its activation, wherever it went since
            if (!HiddenNow(engine, card, team)) return false;
            if (message is CardMovedMessage move && move.Card == card)
            {
                switch (move.From)
                {
                    case Zone.Hand: return move.FromSeat.Team != team && !engine.HandShownTo(move.FromSeat, team.Seats[0]);
                    case Zone.Deck: return move.FromSeat.Team != team && move.Cause != MoveCause.Searched;   // a card an effect took from the Deck is shown to every player (b6a9c47a)
                    case Zone.ExtraDeck: return move.FromSeat.Team != team;
                    case Zone.MonsterZone:
                    case Zone.SpellTrapZone:
                    case Zone.FieldZone: return !move.FaceUp && move.FromSeat.Team != team;
                    default: return false;   // a Graveyard or removed card was public
                }
            }
            return true;
        }

        private static bool HiddenNow(DuelEngine engine, Card card, Team team)
        {
            switch (card.Zone)
            {
                case Zone.Hand: return card.Seat.Team != team && !engine.HandShownTo(card.Seat, team.Seats[0]);
                case Zone.Deck:
                case Zone.ExtraDeck: return card.Seat.Team != team;
                case Zone.MonsterZone:
                case Zone.SpellTrapZone:
                case Zone.FieldZone: return !card.IsFaceUp && card.Seat.Team != team;
                default: return false;
            }
        }

        private static List<Card> CardsOf(DuelMessage message)
        {
            switch (message)
            {
                case CardMovedMessage m: return new List<Card> { m.Card };
                case PositionChangedMessage m: return new List<Card> { m.Card };
                case AttackMessage m: return new List<Card> { m.Attacker, m.Target }.Where(c => c != null).ToList();
                case CardDeclaredMessage m: return new List<Card> { m.Card };
                case CardAffectedMessage m: return new List<Card> { m.Source, m.Target };
                case ChainLinkMessage m: return new List<Card> { m.Link.Card };
                case ChainSolvingMessage m: return new List<Card> { m.Link.Card };
                case CardNotUsableMessage m: return new List<Card> { m.Card };
                default: return new List<Card>();
            }
        }

        // ---------------------------------------------------------------- the bot

        private static void PlayTurn(DuelEngine e, System.Random rng)
        {
            var seat = e.ActiveSeat;
            for (int i = 0; i < 5 && !e.IsOver; i++)
            {
                var options = new List<Action>();
                foreach (var card in seat.Hand.ToList())
                {
                    var c = card;
                    if (c.Kind == CardKind.Monster) { options.Add(() => e.NormalSummon(c)); options.Add(() => e.Set(c)); }
                    else { options.Add(() => e.Activate(c)); options.Add(() => e.Set(c)); }
                }
                foreach (var card in seat.SpellTrapZones.Where(c => c != null)) { var c = card; options.Add(() => e.Activate(c)); }
                foreach (var card in seat.Monsters.ToList()) { var c = card; options.Add(() => e.ChangePosition(c)); options.Add(() => e.FlipSummon(c)); options.Add(() => e.Activate(c)); }
                if (options.Count == 0) break;
                Try(options[rng.Next(options.Count)]);
                Drain(e, rng);
            }
            if (e.IsOver) return;
            if (Try(() => e.GoToPhase(Phase.Battle)))
            {
                Drain(e, rng);
                foreach (var attacker in seat.Monsters.ToList())
                {
                    var foes = e.Opponents(seat).SelectMany(s => s.Monsters).ToList();
                    var a = attacker;
                    if (foes.Count == 0) Try(() => e.DirectAttack(a));
                    else { var target = foes[rng.Next(foes.Count)]; Try(() => e.Attack(a, target)); }
                    Drain(e, rng);
                    if (e.IsOver) return;
                }
            }
            if (!Try(() => e.GoToPhase(Phase.End))) Try(() => e.EndTurn());
            Drain(e, rng);
        }

        private static bool Try(Action action)
        {
            try { action(); return true; }
            catch (InvalidOperationException) { return false; }   // the engine refused: it changed nothing
        }

        private static void Drain(DuelEngine e, System.Random rng)
        {
            for (int guard = 0; guard < 300 && e.PendingPrompt != null && !e.IsOver; guard++) Answer(e, rng);
        }

        private static void Answer(DuelEngine e, System.Random rng)
        {
            var prompt = e.PendingPrompt;
            bool done = Try(() =>
            {
                switch (prompt.Type)
                {
                    case PromptType.YesNo: e.AnswerYesNo(rng.Next(2) == 0); break;
                    case PromptType.ChooseOption: e.AnswerOption(rng.Next(prompt.Options.Count)); break;
                    case PromptType.ChoosePosition: e.AnswerPosition(Position.FaceUpAttack); break;
                    case PromptType.ChooseZones:
                        e.AnswerCards(Enumerable.Range(0, prompt.Zones.Count).OrderBy(_ => rng.Next()).Take(prompt.Min).ToArray()); break;
                    default:
                        int count = prompt.Min + rng.Next(Math.Min(prompt.Max, prompt.Cards.Count) - prompt.Min + 1);
                        e.AnswerCards(Enumerable.Range(0, prompt.Cards.Count).OrderBy(_ => rng.Next()).Take(count).ToArray()); break;
                }
            });
            if (!done && e.PendingPrompt == prompt && !Try(() => e.Pass()) && e.PendingPrompt == prompt) Try(() => e.CancelPrompt());
        }
    }
}

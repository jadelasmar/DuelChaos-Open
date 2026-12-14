using System.Collections.Generic;
using System.Linq;

namespace DuelChaos.Engine
{
    public enum PromptType
    {
        YesNo,
        ChooseOption,   // pick one labelled option
        ChooseCards,    // pick between Min and Max cards from a list (targets, costs, search...)
        ChoosePosition, // attack or defense for Cards[0]
        ChooseZones     // pick between Min and Max empty Monster Zones on the board (Gilded Golem); answered like ChooseCards, with indices into Zones
    }

    // A Monster Zone of one player: the player and the place (0-4).
    public readonly struct ZoneRef
    {
        public Seat Seat { get; }
        public int Index { get; }
        public ZoneRef(Seat seat, int index) { Seat = seat; Index = index; }
    }

    // A question the engine asks one seat. The duel pauses until the UI answers it
    // with DuelEngine.AnswerYesNo / AnswerOption / AnswerCards.
    public class Prompt
    {
        public Seat Seat { get; }
        public PromptType Type { get; }
        public string Text { get; }
        public IReadOnlyList<string> Options { get; }   // ChooseOption only
        public IReadOnlyList<Card> Cards { get; }       // ChooseCards only (empty for ChooseZones)
        public IReadOnlyList<ZoneRef> Zones { get; private set; }   // ChooseZones only
        public IReadOnlyList<Seat> Seats { get; private set; }   // ChooseSeat only: the players to choose from (the options are their labels; the answer is the index)
        public int Min { get; }
        public int Max { get; }

        // True for a response window ("do you want to respond?"): the view marks it with a sound. New windows (after a summon, after an
        // attack declaration) set it too.
        public bool IsResponse { get; set; }

        // A private look (Inspection, Copper Keeper): Cards[0] is shown to Seat alone, who answers OK. The card is never named in Text, the log or a message:
        // its identity travels only inside this prompt, and the screen of any other seat does not open it.
        public bool IsLook { get; private set; }

        // The player may cancel: the question comes before anything has happened (the Tribute of a summon, the cost of an activation),
        // so DuelEngine.CancelPrompt just forgets the action and everything is as before.
        public bool CanCancel { get; set; }

        // The card that caused the question (the Spell that is resolving, the monster being summoned...): the view shows a small question box next to it.
        // The engine fills it in; null = no card (the hand limit, a window after direct damage).
        public Card Source { get; internal set; }

        // The answer, stored as numbers: 1/0 for yes/no, the option index, or the card indices.
        // Numbers are easy to record for replays and to send over the network later.
        public int[] Answer { get; internal set; }

        // Handy readers for effects, used after the prompt was answered.
        public bool Yes => Answer[0] == 1;
        public int ChosenOption => Answer[0];
        public List<Card> ChosenCards => Answer.Select(i => Cards[i]).ToList();
        public List<ZoneRef> ChosenZones => Answer.Select(i => Zones[i]).ToList();
        public Position ChosenPosition => (Position)Answer[0];

        private Prompt(Seat seat, PromptType type, string text,
                       IReadOnlyList<string> options, IReadOnlyList<Card> cards, int min, int max)
        {
            Seat = seat;
            Type = type;
            Text = text;
            Options = options;
            Cards = cards;
            Min = min;
            Max = max;
        }

        // The constructor is private: use one of these, so each prompt type gets exactly the data it needs.
        public static Prompt YesNo(Seat seat, string text) =>
            new Prompt(seat, PromptType.YesNo, text, null, null, 1, 1);

        public static Prompt ChooseOption(Seat seat, string text, params string[] options) =>
            new Prompt(seat, PromptType.ChooseOption, text, options, null, 1, 1);

        // Choose one player (2v2: "choose an opponent", Docs/rules.md). A ChooseOption prompt, so the answer is AnswerOption(index into seats);
        // the screen can name and light up the players through Seats.
        public static Prompt ChooseSeat(Seat seat, string text, IReadOnlyList<Seat> seats)
        {
            var prompt = ChooseOption(seat, text, seats.Select(player => "Player " + player.Label).ToArray());
            prompt.Seats = seats;
            return prompt;
        }

        public static Prompt Look(Seat seat, string text, Card card)
        {
            var prompt = new Prompt(seat, PromptType.ChooseOption, text, new[] { "OK" }, new[] { card }, 1, 1);
            prompt.IsLook = true;
            return prompt;
        }

        public static Prompt ChooseCards(Seat seat, string text, IReadOnlyList<Card> cards, int min, int max) =>
            new Prompt(seat, PromptType.ChooseCards, text, null, cards, min, max);

        public static Prompt ChooseZones(Seat seat, string text, IReadOnlyList<ZoneRef> zones, int min, int max)
        {
            var prompt = new Prompt(seat, PromptType.ChooseZones, text, null, new Card[0], min, max);
            prompt.Zones = zones;
            return prompt;
        }

        public static Prompt ChoosePosition(Seat seat, string text, Card card) =>
            new Prompt(seat, PromptType.ChoosePosition, text, null, new[] { card }, 1, 1);

        public override string ToString() => $"{Type} for {Seat}: {Text}";
    }
}

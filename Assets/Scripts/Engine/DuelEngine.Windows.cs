using System.Collections.Generic;
using System.Linq;

namespace DuelChaos.Engine
{
    // What is going on in a response window: read by the cards that wait for it (their CheckActivate / Resolve look at engine.Window).
    public class WindowContext
    {
        public WindowKind Kind;
        public Seat Seat;          // whose monster inflicted the damage / attacked / left the field / was Set: the seat the event "belongs" to
        public int Amount;         // direct damage
        public Card Attacker;      // AttackDeclared
        public Card Target;        // AttackDeclared: the monster that is attacked (null = a direct attack); Hollow Mantle changes it
        public bool AttackNegated; // Thorn Beacon
        public Card Subject;       // MonsterLeftField / DestroyedInBattle / MonsterSet / Summoned: the monster; TrapDestroyed: the Trap Card
        public SummonKind Summon;  // Summoned: how it was summoned
    }

    // Response windows: the engine tells the players that something happened, and every seat that has a card for it may activate it.
    // Optional "you can" effects never miss their timing (Docs/rules.md 12.4): a window is simply asked every time it opens.
    public partial class DuelEngine
    {
        // The window that is open right now (null = none).
        public WindowContext Window { get; private set; }

        // Open a window now, as part of the process that calls it. The teams (groups of seats) are asked in the given order (the opposing team first,
        // as in a chain), each with ONE question that lists the usable cards of all its players (Docs/rules.md);
        // after an activation (and its chain) everybody may respond again; the window closes when a whole round passes.
        // A window has NO timer (Jad, 2026-10-22): each team is asked and the duel waits for its answer. A player who does not want to be asked turns
        // the question off in the view (for a card or for all cards); the view then answers "pass" by itself.
        // An attack can be answered with ONE chain only (Docs/rules.md 12.14); the other windows ask again after each chain.
        private IEnumerator<Prompt> OpenWindow(WindowContext context, IEnumerable<IEnumerable<Seat>> groups, string question)
        {
            var teams = groups.Select(group => group.ToList()).ToList();
            var saved = Window;
            Window = context;
            bool oneChain = context.Kind == WindowKind.AttackDeclared;
            bool again = true;
            var explained = new HashSet<Card>();   // each unusable card is explained once per window, not in every round
            while (again && !IsOver && !context.AttackNegated)
            {
                again = false;
                foreach (var team in teams)
                {
                    foreach (var seat in team) ExplainSetCards(seat, context, explained);
                    var options = GroupOptions(team, seat => WindowOptions(seat, context), out Seat asked);
                    if (options.Count == 0) continue;   // nothing legal: don't ask

                    var prompt = Prompt.ChooseCards(asked, question, options, 0, 1);
                    prompt.IsResponse = true;
                    yield return prompt;
                    if (prompt.Answer.Length == 0) continue;   // passed

                    var chosen = prompt.ChosenCards[0];
                    chosen.TriggerAmount = context.Amount;     // read by the effect (Frost Harrier gains as much)
                    var chain = RunChain(chosen);
                    while (chain.MoveNext())
                        yield return chain.Current;
                    again = !oneChain;
                    break;   // a new round, starting again with the first seat
                }
            }
            Window = saved;
        }

        // A set card of this seat that waits for exactly this window (right kind, right seat) but can not be activated: the player is told why,
        // so "nothing was asked" never looks like a bug (Hollow Mantle needs a Defense Position monster on the attacker's side).
        private void ExplainSetCards(Seat seat, WindowContext context, HashSet<Card> explained)
        {
            if (context.Kind == WindowKind.PhaseStep) return;
            foreach (var card in seat.SpellTrapZones)
            {
                if (card == null || card.IsFaceUp || card.ActivationWindow != context.Kind || explained.Contains(card)) continue;
                if (CheckWindow(card, seat) != null) continue;   // another window or another seat's moment: not this card's business
                string why = CheckActivateFor(card, seat);
                if (why == null) continue;
                explained.Add(card);
                Send(new CardNotUsableMessage(card, why));
            }
        }

        // A window that opens in the middle of something else (a monster was destroyed): it waits in the same queue as the triggers and runs as soon as nothing else is running.
        internal void QueueEquipWindow(Card equip) =>
            QueueWindow(new WindowContext { Kind = WindowKind.EquipAttached, Seat = equip.Seat, Subject = equip }, $"{equip} was equipped. Activate a card?");

        private void QueueWindow(WindowContext context, string question)
        {
            triggerQueue.Enqueue(OpenWindow(context, WindowGroups(context.Seat), question));
        }

        // The opposing team first, then the team the event belongs to (the player it happened to first).
        private List<List<Seat>> WindowGroups(Seat subject) => new List<List<Seat>> { Opponents(subject), OwnTeamGroup(subject) };

        // A player and their teammate (just the player in 1v1).
        private static List<Seat> OwnTeamGroup(Seat seat)
        {
            var group = new List<Seat> { seat };
            if (seat.Teammate != null) group.Add(seat.Teammate);
            return group;
        }

        // The cards of this seat that could be activated now: in the hand, the Spell / Trap Zones, or a face-up monster with such an effect.
        // A phase window (after the draw, Standby, End Phase) offers every card that may be activated right now and does not wait for a special moment
        // (set Traps, Quick-Play Spells); the other windows offer only the cards that wait for exactly that window.
        private List<Card> WindowOptions(Seat seat, WindowContext context) =>
            seat.Hand.Concat(seat.SpellTrapZones.Where(c => c != null)).Concat(seat.Monsters)
                .Where(c => (context.Kind == WindowKind.PhaseStep ? c.ActivationWindow == null : c.ActivationWindow == context.Kind)
                            && CheckActivateFor(c, seat) == null)
                .ToList();

        // ---------- Phase windows (Docs/rules.md 12.13 and 12.18) ----------

        // Phase windows are on in the game (DuelController switches them on); off by default, so the engine tests that do not test them
        // are not interrupted by an extra question after every draw.
        public bool PhaseWindows { get; set; }

        // A window in the current phase: the turn player's team is asked first, then the opponents. No team with a usable card = no question at all.
        private IEnumerator<Prompt> PhaseWindow(string question)
        {
            if (!PhaseWindows || IsOver) yield break;
            var order = PriorityOrder();
            var groups = new[] { order.Where(seat => seat.Team == ActiveSeat.Team), order.Where(seat => seat.Team != ActiveSeat.Team) };
            var window = OpenWindow(new WindowContext { Kind = WindowKind.PhaseStep, Seat = ActiveSeat }, groups, question);
            while (window.MoveNext())
                yield return window.Current;
        }

        // The part of CheckActivateFor that is about the window: is it open, and is it this seat's.
        private string CheckWindow(Card card, Seat seat)
        {
            if (card.ActivationWindow == null) return null;
            if (card.AlsoInChain && chain.Count > 0) return null;   // Azure Harrier: it may also answer a link of a chain, whatever window is open
            string wrongTime = $"{card} can only be activated {WindowText(card.ActivationWindow.Value)}.";
            if (Window == null || Window.Kind != card.ActivationWindow) return wrongTime;
            bool own = Window.Seat.Team == seat.Team;   // "your monster" / "your opponent": by team, so a teammate counts as you (Docs/rules.md)
            if (card.WindowSeat == "own" && !own) return wrongTime;
            if (card.WindowSeat == "foe" && own) return wrongTime;
            return null;
        }

        private static string WindowText(WindowKind kind)
        {
            switch (kind)
            {
                case WindowKind.DirectDamage: return "when your monster inflicts direct damage";
                case WindowKind.AttackDeclared: return "when an attack is declared";
                case WindowKind.MonsterLeftField: return "when a monster is sent from the field to the Graveyard";
                case WindowKind.DestroyedInBattle: return "when a monster is destroyed by battle";
                case WindowKind.PhaseStep: return "after the draw, in the Standby Phase or in the End Phase";
                case WindowKind.Summoned: return "when a monster is summoned";
                case WindowKind.DamageTaken: return "when you take damage";
                case WindowKind.HandDiscard: return "when you discard from your hand";
                case WindowKind.DrawnOutside: return "when your opponent draws outside of the Draw Phase";
                case WindowKind.MonsterReturned: return "when your monsters are returned from the field to your hand";
                case WindowKind.EquipAttached: return "when a monster is equipped with an Equip Card";
                case WindowKind.SpellDestroyed: return "when a Spell Card of yours is destroyed by an opponent's card effect";
                case WindowKind.TrapDestroyed: return "when a Trap Card of yours is destroyed by an opponent's card effect";
                default: return "when a monster is Set";
            }
        }

        // The Battle Phase ends (Thorn Beacon): the turn goes on in Main Phase 2.
        internal void EndBattlePhase()
        {
            if (CurrentPhase == Phase.Battle) EnterPhase(Phase.Main2);
        }
    }
}

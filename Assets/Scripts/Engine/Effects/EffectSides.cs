using System;
using System.Collections.Generic;
using System.Linq;

namespace DuelChaos.Engine
{
    // What the "side" word in an effect's settings means, in 1v1 and 2v2 (Docs/rules.md).
    //   "you"      your team: its life points, its monsters and Spell / Trap cards (both teammates in 2v2).
    //   "opponent" the opposing team (both opposing seats in 2v2).
    //   "all"      everybody.
    // For HANDS, DECKS and GRAVEYARDS the rules say the activator picks ONE opposing seat: ChooseSeats below.
    public static class EffectSides
    {
        public static List<Team> Teams(DuelEngine engine, Card card, string side)
        {
            switch (side)
            {
                case "you": return new List<Team> { card.Seat.Team };
                case "opponent": return new List<Team> { engine.OpposingTeam(card.Seat.Team) };
                default: return engine.Teams.ToList();
            }
        }

        // Seats of those teams, the seat whose turn it is first ("the turn player chooses first", RB p.50).
        // "you" is the card's own seat only (your hand, your Deck), not your teammate.
        public static List<Seat> Seats(DuelEngine engine, Card card, string side)
        {
            if (side == "you") return new List<Seat> { card.Seat };
            var teams = Teams(engine, card, side);
            return engine.SeatsFromActive().Where(seat => teams.Contains(seat.Team)).ToList();
        }

        // ---- Choosing players (2v2, Docs/rules.md): effects about a HAND, a Deck or a Graveyard act on ONE opposing player ----

        // The players an effect with this side could act on, before anybody is chosen: "you" = you, "opponent" = the opposing players,
        // "all" = you and the opposing players. CheckActivate asks "could it do anything to one of them?".
        public static List<Seat> PossibleSeats(DuelEngine engine, Card card, string side)
        {
            var seats = new List<Seat>();
            if (side != "opponent") seats.Add(card.Seat);
            if (side != "you") seats.AddRange(engine.Opponents(card.Seat));
            return seats;
        }

        // The players the effect acts on (put into result, the turn player's seat first, "the turn player chooses first" RB p.50).
        // "you" = you; "opponent" = ONE opponent you choose; "all" ("both players", "each player") = EVERY player, nobody is asked (Jad, 2026-10-21, replaces D4).
        // opponentFits: can the effect do anything to that opponent? With only one opponent who fits nobody is asked ; in 1v1 never.
        public static IEnumerator<Prompt> ChooseSeats(DuelEngine engine, Card card, string side, Func<Seat, bool> opponentFits, string question, List<Seat> result)
        {
            result.Clear();
            if (side == "all")
            {
                result.AddRange(engine.SeatsFromActive());   // already in turn order, the turn player first
                yield break;
            }
            if (side != "opponent") result.Add(card.Seat);
            if (side != "you")
            {
                var opponents = engine.Opponents(card.Seat).Where(opponentFits).ToList();
                Seat chosen = opponents.Count == 1 ? opponents[0] : null;
                if (opponents.Count > 1)
                {
                    var prompt = Prompt.ChooseSeat(card.Seat, question, opponents);
                    yield return prompt;
                    chosen = opponents[prompt.ChosenOption];
                }
                if (chosen != null) result.Add(chosen);
            }
            var inOrder = engine.SeatsFromActive();
            result.Sort((a, b) => inOrder.IndexOf(a).CompareTo(inOrder.IndexOf(b)));
        }

        public static List<Card> Monsters(DuelEngine engine, Card card, string side) =>
            Teams(engine, card, side).SelectMany(team => team.Monsters).ToList();

        // Spell and Trap cards on the field: the Spell / Trap Zones and the Field Zone (a Field Spell is a Spell Card on the field too, so Rust Golem
        // and Frost Herald reach it). The activating card itself is never included: it is still on the field while it resolves.
        public static List<Card> SpellTraps(DuelEngine engine, Card card, string side) =>
            Teams(engine, card, side).SelectMany(team => team.Seats).SelectMany(seat => seat.SpellTrapZones.Concat(seat.FieldZones))
                .Where(other => other != null && other != card).ToList();

        public static bool IsSpell(Card card) => card.Kind == CardKind.Spell || card.Kind == CardKind.QuickSpell;
        public static bool IsTrap(Card card) => card.Kind == CardKind.Trap || card.Kind == CardKind.CounterTrap;

        // kind: "spell", "trap" or anything else = both.
        public static bool MatchesKind(Card card, string kind) =>
            kind == "spell" ? IsSpell(card) : kind == "trap" ? IsTrap(card) : true;
    }
}

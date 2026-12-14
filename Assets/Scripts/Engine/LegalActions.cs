using System;
using System.Collections.Generic;
using System.Linq;

namespace DuelChaos.Engine
{
    // One thing a seat may try, with the engine's own reason when it may not: the card menu of a player as DATA, so a client that has no engine can draw it (a button for each
    // entry, greyed with the reason when Reason is not null). Op is the command to send back (DuelCommand.Op), Card and Target are handles (-1 = none), N the number a command
    // carries (a phase). A server works it out from its engine; a client never works anything out.
    public sealed class LegalAction
    {
        public string Label = "", Op = "", Reason;   // Reason == null: the engine accepts it now
        public int Card = -1, Target = -1, N;

        public bool Allowed => Reason == null;

        public string ToText() => $"{ViewCard.Esc(Label)}|{Op}|{Card}|{Target}|{N}|{(Reason == null ? "-" : "=" + ViewCard.Esc(Reason))}";

        public static LegalAction Parse(string text)
        {
            var p = text.Split('|');
            if (p.Length != 6) throw new FormatException("A legal action has 6 fields: " + text);
            return new LegalAction { Label = ViewCard.Unesc(p[0]), Op = p[1], Card = int.Parse(p[2]), Target = int.Parse(p[3]), N = int.Parse(p[4]), Reason = p[5] == "-" ? null : ViewCard.Unesc(p[5].Substring(1)) };
        }
    }

    // What a seat may do now (the menu of every card it owns, the phase buttons), from the engine's own checks. The rules are those of the card menu of the screen
    // (View/Board/CardActions.cs: "Every WhyNot comes from the engine"), moved here so a server can send them. Nothing is listed for a seat that is not the one to decide, or
    // while a question waits: the engine refuses every action then.
    public static class LegalActions
    {
        public static List<LegalAction> ForSeat(DuelEngine engine, Seat seat, CardHandles handles)
        {
            var list = new List<LegalAction>();
            if (engine.IsOver || engine.PendingPrompt != null || engine.ActiveSeat != seat) return list;
            foreach (var card in seat.Hand.ToList()) list.AddRange(For(engine, card, handles));
            foreach (var card in seat.MonsterZones.Where(c => c != null)) list.AddRange(For(engine, card, handles));
            foreach (var card in seat.SpellTrapZones.Where(c => c != null)) list.AddRange(For(engine, card, handles));
            if (seat.FieldZones[0] != null) list.AddRange(For(engine, seat.FieldZones[0], handles));
            foreach (var phase in new[] { Phase.Battle, Phase.Main2, Phase.End })
            {
                bool can = engine.CanGoToPhase(phase, out string reason);
                list.Add(new LegalAction { Label = "Go to " + phase, Op = "GoToPhase", N = (int)phase, Reason = can ? null : reason ?? "Not now." });
            }
            return list;
        }

        // The actions of one card of the seat (the buttons of its menu).
        public static List<LegalAction> For(DuelEngine e, Card card, CardHandles h)
        {
            var list = new List<LegalAction>();
            switch (card.Zone)
            {
                case Zone.Hand when card.Kind == CardKind.Monster:
                    if (card.Procedure != null) list.Add(Make("Special summon", "SpecialSummonProcedure", card, h, e.CheckSpecialSummonProcedure(card)));
                    list.Add(Make("Summon", "NormalSummon", card, h, e.CheckNormalSummon(card)));
                    list.Add(Make("Set", "Set", card, h, e.CheckSet(card)));
                    break;
                case Zone.Hand when card.Kind == CardKind.Trap || card.Kind == CardKind.CounterTrap:
                    list.Add(Make("Set", "Set", card, h, e.CheckSet(card)));
                    break;
                case Zone.Hand:
                    list.Add(Make("Activate", "Activate", card, h, e.CheckActivate(card)));
                    list.Add(Make("Set", "Set", card, h, e.CheckSet(card)));
                    break;
                case Zone.MonsterZone:
                    if (card.Effect != null) list.Add(Make("Effect", "Activate", card, h, e.CheckActivate(card)));
                    if (card.IsFaceUp) list.Add(Make("Change position", "ChangePosition", card, h, e.CheckChangePosition(card)));
                    else list.Add(Make("Flip summon", "FlipSummon", card, h, e.CheckFlipSummon(card)));
                    foreach (var foe in e.OpposingTeam(card.Seat.Team).Monsters)   // one entry for each monster it could attack: the client picks the target
                    {
                        var attack = Make("Attack", "Attack", card, h, e.CheckAttack(card, foe));
                        attack.Target = h.HandleOf(foe);
                        list.Add(attack);
                    }
                    list.Add(Make("Direct attack", "DirectAttack", card, h, e.CheckDirectAttack(card)));
                    break;
                case Zone.SpellTrapZone:
                case Zone.FieldZone:
                    list.Add(Make("Activate", "Activate", card, h, e.CheckActivate(card)));
                    if (card.IsFaceUp && e.EquipTributeCandidatesFor(card)) list.Add(Make("Summon from Deck", "EquipTributeSummon", card, h, e.CheckEquipTributeSummon(card)));
                    break;
            }
            return list;
        }

        private static LegalAction Make(string label, string op, Card card, CardHandles handles, string whyNot) =>
            new LegalAction { Label = label, Op = op, Card = handles.HandleOf(card), Reason = whyNot };
    }
}

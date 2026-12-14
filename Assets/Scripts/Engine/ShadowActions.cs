using System;
using System.Collections.Generic;
using System.Linq;

namespace DuelChaos.Engine
{
    // What a screen drawn from a ShadowDuel does when the player acts: each call becomes a DuelCommand that names its cards by handle, and goes to the server as a line of
    // text. The server's answer is its events (the shadow takes those) or a refusal, which send reports by throwing InvalidOperationException with the engine's reason, exactly
    // as a live engine does, so the screen shows the same toast either way.
    public sealed class ShadowActions : IDuelActions
    {
        private readonly ShadowDuel shadow;
        private readonly Action<string> send;

        public ShadowActions(ShadowDuel shadow, Action<string> send) { this.shadow = shadow; this.send = send; }

        private void Send(string op, int n = 0, params int[] ids) => send(new DuelCommand { Op = op, N = n, Ids = ids }.ToLine());
        private int[] Handles(Card first, IList<Card> more = null) => new[] { shadow.HandleOf(first) }.Concat(more == null ? new int[0] : more.Select(shadow.HandleOf)).ToArray();

        public void NormalSummon(Card card, IList<Card> tributes = null) => Send("NormalSummon", 0, Handles(card, tributes));
        public void Set(Card card, IList<Card> tributes = null) => Send("Set", 0, Handles(card, tributes));
        public void FlipSummon(Card card) => Send("FlipSummon", 0, Handles(card));
        public void ChangePosition(Card card) => Send("ChangePosition", 0, Handles(card));
        public void Attack(Card attacker, Card target) => Send("Attack", 0, shadow.HandleOf(attacker), shadow.HandleOf(target));
        public void DirectAttack(Card attacker) => Send("DirectAttack", 0, Handles(attacker));
        public void Activate(Card card) => Send("Activate", 0, Handles(card));
        public void SpecialSummonProcedure(Card card) => Send("SpecialSummonProcedure", 0, Handles(card));
        public void EquipTributeSummon(Card equip) => Send("EquipTributeSummon", 0, Handles(equip));
        public void GoToPhase(Phase target) => Send("GoToPhase", (int)target);
        public void EndTurn() => GoToPhase(Phase.End);   // the engine's own definition of EndTurn
        public void Surrender(Team team) => Send("Surrender", team.Index);

        public void AnswerYesNo(bool yes) => Send("AnswerYesNo", yes ? 1 : 0);
        public void AnswerOption(int index) => Send("AnswerOption", index);
        public void AnswerCards(params int[] indices) => Send("AnswerCards", 0, indices);
        public void AnswerPosition(Position position) => Send("AnswerPosition", (int)position);
        public void CancelPrompt() => Send("CancelPrompt");
        public void Pass() => AnswerCards();   // the engine's own definition of Pass
    }
}

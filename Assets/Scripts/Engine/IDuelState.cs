using System.Collections.Generic;

namespace DuelChaos.Engine
{
    // What a duel screen reads: the state of the table and the checks that decide which buttons it draws. DuelEngine is the live one; a shadow of a mirror (online client)
    // is the other, built from what one seat may be told. The screen holds no rule of its own, so this is all it needs to ask.
    public interface IDuelState
    {
        List<Team> Teams { get; }
        List<Seat> TurnOrder { get; }
        Seat ActiveSeat { get; }
        bool IsTagDuel { get; }
        int FirstBattleTurn { get; }
        Phase CurrentPhase { get; }
        int TurnNumber { get; }
        bool IsOver { get; }
        Prompt PendingPrompt { get; }
        IReadOnlyList<ChainLink> Chain { get; }

        List<Seat> Opponents(Seat seat);
        Team OpposingTeam(Team team);
        bool CanSee(Card card, Seat viewer);
        bool HandShownTo(Seat owner, Seat viewer);
        Card NegatorOf(Card card);
        bool CanGoToPhase(Phase target, out string reason);
        bool EquipTributeCandidatesFor(Card equip);

        // "" or null = allowed, otherwise the reason in words (the engine's own wording).
        string CheckNormalSummon(Card card, IList<Card> tributes = null, bool setting = false);
        string CheckSet(Card card, IList<Card> tributes = null);
        string CheckFlipSummon(Card card);
        string CheckChangePosition(Card card);
        string CheckAttack(Card attacker, Card target);
        string CheckDirectAttack(Card attacker);
        string CheckActivate(Card card);
        string CheckSpecialSummonProcedure(Card card);
        string CheckEquipTributeSummon(Card equip);
    }

    // What a duel screen may do: every action a player can take. DuelEngine runs them; a client sends each as a command to the server (ShadowActions).
    public interface IDuelActions
    {
        void NormalSummon(Card card, IList<Card> tributes = null);
        void Set(Card card, IList<Card> tributes = null);
        void FlipSummon(Card card);
        void ChangePosition(Card card);
        void Attack(Card attacker, Card target);
        void DirectAttack(Card attacker);
        void Activate(Card card);
        void SpecialSummonProcedure(Card card);
        void EquipTributeSummon(Card equip);
        void GoToPhase(Phase target);
        void EndTurn();
        void Surrender(Team team);

        void AnswerYesNo(bool yes);
        void AnswerOption(int index);
        void AnswerCards(params int[] indices);
        void AnswerPosition(Position position);
        void CancelPrompt();
        void Pass();
    }
}

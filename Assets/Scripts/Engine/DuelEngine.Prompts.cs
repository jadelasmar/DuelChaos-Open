using System;
using System.Collections.Generic;
using System.Linq;

namespace DuelChaos.Engine
{
    // The prompt loop: the engine asks, the UI answers.
    //
    // Anything that may need to ask questions (a chain and the effects in it) runs as an
    // IEnumerator<Prompt>. Each "yield return prompt" pauses it; an Answer... call resumes it.
    public partial class DuelEngine
    {
        // The question waiting for an answer, or null. While set, every other action is refused.
        public Prompt PendingPrompt { get; private set; }

        private IEnumerator<Prompt> running;
        internal Card PromptSource;   // the card whose effect or action is asking right now: copied into every question (Prompt.Source)

        private void Run(IEnumerator<Prompt> process)
        {
            running = process;
            Continue();
        }

        // Runs the process until it asks a question (pause) or finishes.
        private void Continue()
        {
            // MoveNext() runs the code up to its next "yield return".
            bool asked;
            try
            {
                asked = running.MoveNext();
            }
            catch
            {
                // The process failed (an effect threw, or an answer broke a rule check): it is over. Without this the engine would think it is still
                // busy for ever, and RunTriggersIfIdle (which waits for "nothing running") would never run a queued trigger again.
                running = null;
                PendingPrompt = null;
                throw;
            }
            if (asked)
            {
                PendingPrompt = running.Current;
                if (PendingPrompt.Source == null) PendingPrompt.Source = PromptSource;
                Send(new PromptMessage(PendingPrompt));
                return;   // wait for an Answer... call
            }
            running = null;
            PromptSource = null;   // nothing is resolving any more (Stone Herald asks "whose card effect destroyed it?")
            if (triggerQueue.Count > 0 && !IsOver)   // triggers that were queued while the process ran
                Run(DrainTriggers());
        }

        // ---------- Answers from the UI ----------

        public void AnswerYesNo(bool yes)
        {
            if (Intercept != null && Intercept("AnswerYesNo", new object[] { yes })) return;
            RequirePrompt(PromptType.YesNo);
            GiveAnswer(new[] { yes ? 1 : 0 });
        }

        public void AnswerOption(int index)
        {
            if (Intercept != null && Intercept("AnswerOption", new object[] { index })) return;
            RequirePrompt(PromptType.ChooseOption);
            if (index < 0 || index >= PendingPrompt.Options.Count)
                throw new InvalidOperationException($"There is no option {index}.");
            GiveAnswer(new[] { index });
        }

        public void AnswerCards(params int[] indices)
        {
            if (Intercept != null && Intercept("AnswerCards", new object[] { indices })) return;
            bool zones = PendingPrompt != null && PendingPrompt.Type == PromptType.ChooseZones;   // a zone question is answered with the same call (the LAN carries nothing new)
            if (!zones) RequirePrompt(PromptType.ChooseCards);
            var prompt = PendingPrompt;
            if (indices.Length < prompt.Min || indices.Length > prompt.Max)
                throw new InvalidOperationException($"Choose between {prompt.Min} and {prompt.Max} {(zones ? "zones" : "cards")}.");
            if (indices.Any(i => i < 0 || i >= (zones ? prompt.Zones.Count : prompt.Cards.Count)))
                throw new InvalidOperationException(zones ? "A chosen zone is not in the list." : "A chosen card is not in the list.");
            if (indices.Distinct().Count() != indices.Length)
                throw new InvalidOperationException("The same card was chosen twice.");
            GiveAnswer(indices);
        }

        // Only face-up attack or face-up defense can be chosen.
        public void AnswerPosition(Position position)
        {
            if (Intercept != null && Intercept("AnswerPosition", new object[] { position })) return;
            RequirePrompt(PromptType.ChoosePosition);
            if (position == Position.FaceDownDefense)
                throw new InvalidOperationException("Choose attack or defense.");
            GiveAnswer(new[] { (int)position });
        }

        // Cancel the action that asked this question (summon, activation). Only for a prompt that says CanCancel: nothing has been paid or moved yet.
        public void CancelPrompt()
        {
            if (Intercept != null && Intercept("CancelPrompt", new object[] {  })) return;
            if (PendingPrompt == null)
                throw new InvalidOperationException("There is no prompt to cancel.");
            if (!PendingPrompt.CanCancel)
                throw new InvalidOperationException("This choice can't be cancelled.");
            PendingPrompt = null;
            running = null;   // the process is dropped; it had not changed anything
            PromptSource = null;
        }

        // Decline a chain response (same as choosing no card).
        public void Pass() => AnswerCards();

        private void RequirePrompt(PromptType type)
        {
            if (PendingPrompt == null)
                throw new InvalidOperationException("There is no prompt to answer.");
            if (PendingPrompt.Type != type)
                throw new InvalidOperationException($"The prompt wants a {PendingPrompt.Type} answer.");
        }

        private void GiveAnswer(int[] answer)
        {
            PendingPrompt.Answer = answer;
            PendingPrompt = null;
            Continue();
        }
    }
}

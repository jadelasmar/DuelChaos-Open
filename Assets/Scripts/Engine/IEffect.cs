using System.Collections.Generic;

namespace DuelChaos.Engine
{
    // What a card does when activated. Each effect card gets one small class implementing this.
    public interface IEffect
    {
        // null = the effect can be activated right now; otherwise the reason why not
        // (for example "There is no monster to destroy.").
        string CheckActivate(DuelEngine engine, Card card);

        // Does the effect. Written as an iterator: every "yield return prompt" pauses the duel
        // until the seat answers, then the code continues on the next line with prompt.Answer filled in.
        // Same idea as a Unity coroutine that waits.
        IEnumerator<Prompt> Resolve(DuelEngine engine, Card card);

        // The cost of the activation (pay life points, discard, offer a Tribute). It is paid BEFORE the activation is declared and stays paid when
        // the card is negated [RB p.53-54]. May ask prompts. Most effects have no cost: this default does nothing.
        IEnumerator<Prompt> PayCost(DuelEngine engine, Card card) { yield break; }

        // May this monster be offered as the Tribute cost of the card? An effect that needs a Tribute of a certain kind (Ashen Sprite: one whose Level + 1 has an Insect in the Deck)
        // says so here, so the player is never offered a Tribute that would make the effect do nothing.
        bool AcceptsTribute(DuelEngine engine, Card card, Card tribute) => true;
    }
}

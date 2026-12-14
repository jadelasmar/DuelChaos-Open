namespace DuelChaos.View
{
    // Timing of the battle and turn sounds, in seconds at normal animation speed (the Animation speed setting scales them).
    // Change a number here to change when a sound plays; the animations follow where they are tied to it.
    public static class SoundTiming
    {
        // attack plays when the lunge starts; damage plays this long after, when the hit lands (the lunge is made this long).
        public const float AttackToImpact = 0.4f;
        public const float HitStop = 0.06f;            // the short pause on impact, part of AttackToImpact

        // card_destroyed_by_battle plays this long after the impact.
        public const float ImpactToDestroyed = 0.3f;

        // After turn_change the first draw sound waits until this long has passed (the card still flies at once).
        public const float TurnChangeLead = 0.5f;

        // What the player must be able to read in a duel, in seconds at normal animation speed: the attack (draw back, lunge, hit, return), the flip that shows
        // a face-down card, the damage number, the destruction (fracture, then the fragments flying to the pile). Each lasts at least this long; presentation only.
        public const float BattleBeat = 0.5f;

        // A set spell or trap that flips to activate: reveal, then this long later effect_activate (or chain).
        public const float RevealToActivate = 0.25f;
    }
}

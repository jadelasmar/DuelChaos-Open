using UnityEngine;

namespace DuelChaos.View
{
    // One card back: its picture layers and its idle effect. A new back is data only:
    // make a new asset (Assets > Create > DuelChaos > Card Back), pick the sprites, mode and colour.
    // The assets are created by DuelChaos > Build Duel UI (DuelUiBuilder.BuildCardBacks); the table of effects lives there.
    [CreateAssetMenu(menuName = "DuelChaos/Card Back")]
    public class CardBackDefinition : ScriptableObject
    {
        // Sweep = a slanted band of light crosses the card in the given direction. Ripple = a ring grows from the centre and fades.
        // Spin = a beam of light turns around the centre. Pulse = a glow beats twice like a heartbeat, then rests.
        public enum EffectMode { Sweep, Ripple, Spin, Pulse }

        public Sprite full;     // the whole back (used where no effect plays, e.g. the card viewer)
        public Sprite noCore;   // the back without its centre gem, so the gem can pulse on its own
        public Sprite core;     // the gem, 96 x 96, centred on the card

        public EffectMode mode = EffectMode.Sweep;
        public Vector2 direction = Vector2.right;   // for Sweep: which way the band moves
        public float seconds = 4f;                  // one loop of the effect
        public Color tint = Color.white;            // colour of the light
        public float coreSeconds = 2.6f;            // the gem pulses at this rate on every back
    }
}

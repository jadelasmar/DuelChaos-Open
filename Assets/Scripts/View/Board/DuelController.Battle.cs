using System.Collections;
using System.Linq;
using DuelChaos.Engine;
using UnityEngine;

namespace DuelChaos.View
{
    // Effects of battle and life points.
    public partial class DuelController
    {
        // The seat a direct attack lunges at (the aim is its Spell / Trap row). A direct attack hits the whole opposing team, so this is only about the
        // picture: with two opponents the lunge goes to the one who sits ACROSS the table, whose seat letter is the other one (1A faces 2B, 1B faces 2A;
        // the board puts the seats like that). In 1v1 there is one opponent, and it is the one.
        private Seat AttackedSeat(Card attacker)
        {
            var opponents = Engine.Opponents(attacker.Seat);
            return opponents.FirstOrDefault(opponent => opponent.Index != attacker.Seat.Index) ?? opponents.First();
        }

        // The attack that is playing: where the two monsters stand (the LP number of battle damage pops up over the one that lost) and how hard it hits.
        private Card battleAttacker;
        private Vector2 battleAttackerSpot, battleTargetSpot;
        private HitTier battleTier;

        private const float AttackDraw = 0.1f, AttackBack = 0.18f;   // the lunge is what is left of AttackToImpact once the draw back and the hit-stop are taken out

        // Attack (large for a direct attack, medium on a monster): the attacker draws back and rises a little (the beat before the hit), lunges at
        // its target, holds for the hit-stop, and on impact the damage sound, a foe-colour flash with a white ring, sparks and the screen shake play
        // together. Then it returns. The impact lands AttackToImpact (0.4 s) after the attack sound starts, so the sounds stay in step.
        private IEnumerator EffectAttack(AttackMessage attack)
        {
            var view = board.ViewOf(attack.Attacker);
            if (view == null) yield break;
            var rt = (RectTransform)view.transform;
            var targetView = attack.Target != null ? board.ViewOf(attack.Target) : null;
            Vector2 start = fx.Local(board.CentreOf(rt));
            // A direct attack lunges through the empty monster row to the middle of the attacked side's Spell / Trap row (the row next to their hand):
            // the card stays on the board, it never flies out to the LP panel.
            Vector2 target = targetView != null ? fx.Local(board.CentreOf((RectTransform)targetView.transform))
                                                : fx.Local(board.ZoneCentre(AttackedSeat(attack.Attacker), ZoneKind.SpellTrap, 2));
            float scale = fx.ScaleOf(rt), angle = rt.eulerAngles.z;
            battleAttacker = attack.Attacker;
            battleAttackerSpot = start;
            battleTargetSpot = target;
            battleTier = attack.Target == null ? HitTier.Heavy : HitTier.Medium;

            view.SetAlpha(0);   // the real card waits while its copy lunges
            var ghost = fx.Ghost(attack.Attacker, attack.Attacker.IsFaceUp, start, scale, angle);
            AudioLibrary.Play(attack.Target == null ? AudioEvents.DirectAttack : AudioEvents.Attack);
            float lunge = SoundTiming.AttackToImpact - SoundTiming.HitStop - AttackDraw;
            yield return fx.Strike(ghost, target, this, static c => c.OnAttackImpact(), AttackDraw, lunge, SoundTiming.HitStop, AttackBack).ToYieldInstruction();
            fx.Release(ghost);
            if (view != null) view.SetAlpha(1);
        }

        private void OnAttackImpact()
        {
            lastImpact = Time.unscaledTime;
            AudioLibrary.Play(AudioEvents.Damage);
            bool heavy = battleTier == HitTier.Heavy;
            fx.Shake(screen, battleTier);
            var side = Side(battleAttacker.Seat);   // the attacker's colour; a direct attack is a big hit: rift light
            fx.Flash(battleTargetSpot, Ui.WithAlpha(side, 0.9f), heavy ? 340 : 260, 0.35f);
            fx.Flash(battleTargetSpot, Palette.Text, heavy ? 280 : 220, 0.3f, ring: true);
            if (heavy) fx.Flash(battleTargetSpot, Palette.Rift, 420, 0.4f, ring: true);
            fx.Sparks(battleTargetSpot, heavy ? Palette.Rift : side, heavy ? 12 : 8, heavy ? 1.3f : 1f);
        }

        // Life points: a floating "-500" / "+1000" at the LP number (which rolls by itself, see HudView). The number, its size and its colour
        // follow how big the change is (FxMath): a gain is your colour, a loss is danger, and a heavy loss is rift light and swells more.
        private IEnumerator EffectLife(LifeChangedMessage life)
        {
            if (lastLifeDelta == 0) yield break;
            bool loss = lastLifeDelta < 0;
            int amount = Mathf.Abs(lastLifeDelta);
            var tier = FxMath.TierOfDamage(amount);
            // Battle damage: over the monster that lost (a direct attack: over the attacked player's side of the field).
            // Effect damage and life gain: next to the LP block they change.
            Vector2 at;
            if (inBattle && !chainResolving && loss && battleAttacker != null)
                at = battleAttacker.Seat.Team == life.Team ? battleAttackerSpot : battleTargetSpot;
            else
                at = fx.Local(hud.LifeCentre(life.Team)) + new Vector2(150, 30);
            float direction = at.y > 0 ? -1 : 1;   // always toward the centre of the screen: down from the top half, up from the bottom half
            var colour = FxMath.LifeColour(loss, tier);
            fx.FloatText((loss ? "-" : "+") + Ui.Format(amount), colour, at, FxMath.NumberSize(tier), direction, "LpNumber", FxMath.NumberPop(tier));
            fx.Sparks(at, colour, tier == HitTier.Heavy ? 14 : tier == HitTier.Medium ? 10 : 6);   // sparks at the damage / healing number
            if (loss && !inBattle && tier != HitTier.Light)   // battle damage shook the screen at the hit already
            {
                fx.Shake(screen, tier == HitTier.Heavy ? HitTier.Medium : HitTier.Light);
                fx.Flash(at, new Color(colour.r, colour.g, colour.b, 0.8f), 260, 0.3f, ring: true);
            }
            if (!loss) AudioLibrary.Play(AudioEvents.LpGain);
            else if (!inBattle) AudioLibrary.Play(AudioEvents.Damage);   // battle damage already played its sound at the hit
            yield return fx.Wait(inBattle ? SoundTiming.BattleBeat : 0.25f);   // battle damage is read slowly: what was hit, and how hard
        }
    }
}

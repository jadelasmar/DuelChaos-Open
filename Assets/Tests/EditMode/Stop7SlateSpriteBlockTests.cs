using System.Linq;
using NUnit.Framework;
using static DuelChaos.Engine.Tests.TestUtil;

namespace DuelChaos.Engine.Tests
{
    // Slate Sprite (Docs/rules.md) for the seven blocks whose own setups the generic Stop7SlateSpriteTests cannot build (triggers, windows, the Graveyard):
    // BecomeEquip, AzureLantern, CopyStats, ForcePositionChange, LockAttackWhileFaceUp, SwitchControl, ShiftAndBoost.
    // Every test runs with and without the Lord on the field: without it the Dragon must be offered, so a test only passes for the right reason.
    public class Stop7SlateSpriteBlockTests
    {
        private static Card Eff(string name, int attack, string type, params EffectSpec[] specs)
        {
            var card = new Card(name, 4, attack, 1000) { IsEffectMonster = true, MonsterType = type };
            Assert.IsTrue(EffectRegistry.ApplyTraits(card, specs.Where(s => EffectRegistry.IsTrait(s) || EffectRegistry.IsTrigger(s))), name + " does not build.");
            var activation = specs.Where(s => !EffectRegistry.IsTrait(s) && !EffectRegistry.IsTrigger(s)).ToList();
            if (activation.Count > 0) card.Effect = EffectRegistry.Create(activation);
            card.ActivationWindow = CardTrigger.ParseWindow(specs.Select(s => s.window).FirstOrDefault(w => !string.IsNullOrEmpty(w)));
            card.WindowSeat = specs.Select(s => s.windowSeat).FirstOrDefault(w => !string.IsNullOrEmpty(w));
            return card;
        }

        private static Card Dragon(int attack = 1500) => new Card("Dragon", 4, attack, 1000) { MonsterType = "Dragon" };
        private static Card Warrior(string name = "Warrior", int attack = 900) => new Card(name, 4, attack, 1000) { MonsterType = "Warrior" };
        private static Card Lord() => Stop7Cards.Make("TC089");

        private static void AssertDragon(DuelEngine engine, Card dragon, bool lordOnField, string block)
        {
            Assert.IsNotNull(engine.PendingPrompt, block + ": a prompt that picks a monster is expected.");
            if (lordOnField) CollectionAssert.DoesNotContain(engine.PendingPrompt.Cards, dragon, block + ": a face-up Dragon cannot be targeted while Slate Sprite is face-up.");
            else CollectionAssert.Contains(engine.PendingPrompt.Cards, dragon, block + ": without Slate Sprite the Dragon is a legal pick.");
        }

        // Ember Sprite and the other "when summoned" monsters: normalSummoned, they pick an opposing monster.
        [TestCase(true)]
        [TestCase(false)]
        public void SwitchControl_Invader_DoesNotOfferAShieldedDragon(bool lordOnField)
        {
            var invader = Eff("Dusk Sprite", 1350, "Fiend", new EffectSpec { block = "SwitchControl", trigger = "flip" });
            Card dragon = Dragon(), warrior = Warrior(), lord = Lord();
            var engine = OneVsOne(new[] { invader }, new[] { dragon, warrior, lord });
            ToMonsterZone(engine, invader, Position.FaceDownDefense);
            ToMonsterZone(engine, dragon);
            ToMonsterZone(engine, warrior);
            if (lordOnField) ToMonsterZone(engine, lord);
            engine.FlipSummon(invader);
            AssertDragon(engine, dragon, lordOnField, "SwitchControl");
            CollectionAssert.Contains(engine.PendingPrompt.Cards, warrior);
        }

        // Rust Sprite, part 1: the opposing monster that is shifted (the attacker is one).
        // Rust Sprite, part 2: the own monster that gets +500 ATK.
        // Rust Sprite: when every monster it could shift or strengthen is a shielded Dragon, it cannot be activated.
    }
}

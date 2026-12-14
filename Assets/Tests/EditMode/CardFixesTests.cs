using System.Linq;
using NUnit.Framework;
using static DuelChaos.Engine.Tests.TestUtil;

namespace DuelChaos.Engine.Tests
{
    // Bugs found by the card check of 2026-10-17 (git history: Docs/DeckCardEffects.md, "What the check found"), fixed in 1v1 before 2v2 is built:
    // Field Spells were invisible to "Spell / Trap Card on the field" effects, Willow Keeper lost the monster's bonuses, a temporary ATK bonus
    // stayed on a monster that left the field, Dusk Mantle did not count your Field Spell, Crimson Herald looked only at your own side.
    public class CardFixesTests
    {
        // A Spell / Trap built the way CardFactory does (a Field Spell's aura is a trait).
        private static Card Make(string name, CardKind kind, params EffectSpec[] specs)
        {
            var activation = specs.Where(s => !EffectRegistry.IsTrigger(s) && !EffectRegistry.IsTrait(s)).ToList();
            IEffect effect = activation.Count > 0 ? EffectRegistry.Create(activation) : new ContinuousOnly();
            var card = new Card(name, effect, kind);
            Assert.IsTrue(EffectRegistry.ApplyTraits(card, specs.Where(s => EffectRegistry.IsTrigger(s) || EffectRegistry.IsTrait(s))), name + " does not build.");
            card.Continuous = card.IsFieldSpell;   // a Field Spell stays on the field
            return card;
        }

        // A Field Spell that changes nothing for the monsters of these tests (they have no attribute).
        private static Card FieldSpell(string name) => Make(name, CardKind.Spell, new EffectSpec { block = "FieldAura", atk = 500, def = -400, attribute = "WATER" });

        private static Card Monster(string name, int attack) => new Card(name, 4, attack, 1000) { MonsterType = "Warrior" };

        // A Field Spell straight into its seat's Field Zone.
        private static void ToFieldZone(DuelEngine engine, Card card, bool faceUp = true)
        {
            card.Position = faceUp ? Position.FaceUpAttack : Position.FaceDownDefense;
            engine.MoveCard(card, Zone.FieldZone);
        }

        private static void Choose(DuelEngine engine, params Card[] cards)
        {
            var offered = engine.PendingPrompt.Cards.ToList();
            engine.AnswerCards(cards.Select(c => offered.IndexOf(c)).ToArray());
        }

        [Test]
        public void RustGolem_AlsoDestroysFieldSpells()
        {
            var storm = Make("Rust Golem", CardKind.Spell, new EffectSpec { block = "DestroySpellTrap", side = "all", kind = "any" });
            var field = FieldSpell("Crimson Wisp");
            var engine = OneVsOne(new[] { storm }, new[] { field });
            ToFieldZone(engine, field);
            ToHand(engine, storm);

            engine.Activate(storm);

            Assert.AreEqual(Zone.Graveyard, field.Zone, "A Field Spell is a Spell Card on the field.");
            Assert.AreEqual(MoveCause.Destroyed, engine.Log.OfType<CardMovedMessage>().Last(m => m.Card == field).Cause);
        }

        [Test]
        public void FrostHerald_CanChooseAFieldSpell()
        {
            var frostHerald = Make("Frost Herald", CardKind.Spell, new EffectSpec { block = "DestroySpellTrap", side = "all", kind = "spell", count = 1, flipCheck = true });
            var field = FieldSpell("Crimson Wisp");
            var engine = OneVsOne(new[] { frostHerald }, new[] { field });
            ToFieldZone(engine, field);
            ToHand(engine, frostHerald);

            Assert.IsNull(engine.CheckActivate(frostHerald), "The Field Spell is a Spell Card it can destroy.");
            engine.Activate(frostHerald);
            CollectionAssert.Contains(engine.PendingPrompt.Cards.ToList(), field);
            Choose(engine, field);

            Assert.AreEqual(Zone.Graveyard, field.Zone);
        }

        [Test]
        public void VelvetCrane_ReturnsFieldSpellsToTheirOwnersHands()
        {
            var trunade = Make("Velvet Crane", CardKind.Spell, new EffectSpec { block = "DestroySpellTrap", side = "all", kind = "any", mode = "return" });
            var field = FieldSpell("Crimson Wisp");
            var engine = OneVsOne(new[] { trunade }, new[] { field });
            ToFieldZone(engine, field);
            ToHand(engine, trunade);

            engine.Activate(trunade);

            Assert.AreEqual(Zone.Hand, field.Zone);
            Assert.AreSame(engine.Teams[1].Seats[0], field.Seat, "Back to its owner's hand.");
        }

        [Test]
        public void WillowKeeper_DamageIsTheAtkTheMonsterHadOnTheField()
        {
            var ring = Make("Willow Keeper", CardKind.Trap, new EffectSpec { block = "DestroyMonsters", side = "all", count = 1, faceUp = true, damageBoth = true });
            var sword = Make("Sword", CardKind.Spell, new EffectSpec { block = "Equip", atk = 700 });
            var foe = Monster("Foe", 1500);
            var engine = OneVsOne(new[] { ring, sword }, new[] { foe });
            ToMonsterZone(engine, foe);
            ToHand(engine, sword);
            engine.Activate(sword);
            Choose(engine, foe);
            Assert.AreEqual(2200, foe.Attack);
            ToSpellTrapZone(engine, ring, faceUp: false);

            engine.Activate(ring);
            Choose(engine, foe);

            Assert.AreEqual(Zone.Graveyard, foe.Zone);
            Assert.AreEqual(8000 - 2200, engine.Teams[0].LifePoints, "The ATK it had on the field, its Equip Card included.");
            Assert.AreEqual(8000 - 2200, engine.Teams[1].LifePoints);
        }

        [Test]
        public void TemporaryAtkBonus_EndsWhenTheMonsterLeavesTheField()
        {
            var boost = Make("Boost", CardKind.Spell, new EffectSpec { block = "BoostAtk", amount = 500 });   // an attack-boost card's effect
            var monster = Monster("Boosted", 1000);
            var engine = OneVsOne(new[] { boost, monster }, new Card[0]);
            ToMonsterZone(engine, monster);
            ToHand(engine, boost);
            engine.Activate(boost);
            Choose(engine, monster);
            Assert.AreEqual(1500, monster.Attack);

            engine.MoveCard(monster, Zone.Graveyard, MoveCause.Destroyed);
            Assert.AreEqual(1000, monster.Attack, "In the Graveyard it has its printed ATK.");
            ToMonsterZone(engine, monster);   // back on the field in the same turn (Lunar Wisp, Frost Beacon)
            Assert.AreEqual(1000, monster.Attack, "A card that comes back is a new card: the bonus is gone.");
        }

        [Test]
        public void DuskMantle_CountsYourFieldSpell()
        {
            var target = Monster("Target", 1000);
            var power = Make("Dusk Mantle", CardKind.Spell, new EffectSpec { block = "Equip", atk = 500, def = 500, per = "spellTrapOnYourSide" });
            var field = FieldSpell("Crimson Wisp");
            var engine = OneVsOne(new[] { target, power, field }, new Card[0]);
            ToMonsterZone(engine, target);
            ToFieldZone(engine, field);
            ToHand(engine, power);

            engine.Activate(power);
            Choose(engine, target);

            Assert.AreEqual(2000, target.Attack, "Dusk Mantle itself + your Field Spell: 2 Spell / Trap Cards on your side.");
        }

        // Thorn Lantern: its only text is "Fusion substitute", which matters only when Fusion exists. The trait is known (so the card
        // counts as built and is dealt in Jad's duel deck) and changes nothing: it plays with its stats.
        [Test]
        public void FusionSubstitute_ThornLantern_BuildsAndPlaysWithItsStats()
        {
            var beastking = new Card("Thorn Lantern", 4, 1000, 1100);

            Assert.IsTrue(EffectRegistry.ApplyTraits(beastking, new[] { new EffectSpec { block = "FusionSubstitute" } }), "A known trait.");
            Assert.AreEqual(1000, beastking.Attack);
            Assert.IsNull(beastking.Effect, "Nothing to activate.");
        }

        [Test]
        public void CrimsonHerald_AMossyGolemOnTheOpponentsFieldIsEnough()
        {
            var egotist = Make("Crimson Herald", CardKind.Spell, new EffectSpec { block = "SummonNamed", requiresName = "Mossy Golem", name = "Mossy Golem|Night Golem" });
            var myHarpie = new Card("Mossy Golem", 4, 1300, 1400);
            var foeHarpie = new Card("Mossy Golem", 4, 1300, 1400);
            var engine = OneVsOne(new[] { egotist, myHarpie }, new[] { foeHarpie });
            ToMonsterZone(engine, foeHarpie);
            ToHand(engine, egotist);

            Assert.IsNull(engine.CheckActivate(egotist), "The text says 'on the field': either side.");
        }

        // ---------- Found by the whole-branch review of 2026-10-18 ----------

        // A negated Field Spell stayed in the Field Zone and kept giving its bonus: Frost Mantle and the cleanup of a chain only looked at the Spell & Trap Zones.
        [Test]
        public void FrostMantle_AlsoNegatesAFieldSpell_AndSendsItToTheGraveyard()
        {
            var field = FieldSpell("Crimson Wisp");
            var jammer = Make("Frost Mantle", CardKind.CounterTrap, new EffectSpec { block = "NegateSpell", costDiscard = 1 });
            var swimmer = new Card("Swimmer", 4, 1000, 1000) { MonsterType = "Aqua", Attribute = "WATER" };
            var engine = OneVsOne(new[] { field, swimmer }, new[] { jammer });
            ToMonsterZone(engine, swimmer);
            ToSpellTrapZone(engine, jammer, faceUp: false);
            ToHand(engine, field);

            engine.Activate(field);
            Choose(engine, jammer);
            engine.AnswerCards(0);   // the cost: discard 1 card
            while (engine.PendingPrompt != null) engine.Pass();

            Assert.AreEqual(Zone.Graveyard, field.Zone, "A Field Spell is a Spell Card, so it is stopped and destroyed.");
            Assert.IsNull(engine.TurnOrder[0].FieldSpell);
            Assert.AreEqual(1000, swimmer.Attack, "Its bonus is gone with it.");
        }

        // An effect that fails on purpose (a rule check that throws, a bug): the process is over, the engine must not stay "busy" for ever.
        private class FailsOnPurpose : IEffect
        {
            public string CheckActivate(DuelEngine engine, Card card) => null;

            public System.Collections.Generic.IEnumerator<Prompt> Resolve(DuelEngine engine, Card card)
            {
                if (card != null) throw new System.InvalidOperationException("The effect failed on purpose.");
                yield break;
            }
        }

        [Test]
        public void AProcessThatThrows_DoesNotLeaveTheEngineBusy_SoLaterTriggersStillRun()
        {
            var failing = new Card("Failing Spell", new FailsOnPurpose(), CardKind.Spell);
            var flipper = new Card("Flipper", 4, 1000, 1000) { MonsterType = "Warrior", HasFlipEffect = true };
            Assert.IsTrue(EffectRegistry.ApplyTraits(flipper, new[] { new EffectSpec { block = "ChangeLife", side = "opponent", mode = "damage", amount = 500, trigger = "flip" } }));
            var engine = OneVsOne(new[] { failing, flipper }, new Card[0]);
            ToHand(engine, failing);
            ToMonsterZone(engine, flipper, Position.FaceDownDefense);

            Assert.Throws<System.InvalidOperationException>(() => engine.Activate(failing));
            Assert.IsNull(engine.PendingPrompt);

            engine.FlipSummon(flipper);

            Assert.AreEqual(7500, engine.Teams[1].LifePoints, "The FLIP effect ran at once: the failed process was forgotten, the engine is idle.");
        }
    }
}

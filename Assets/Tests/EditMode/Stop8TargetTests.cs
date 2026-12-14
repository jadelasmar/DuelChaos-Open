using System.Linq;
using NUnit.Framework;
using static DuelChaos.Engine.Tests.TestUtil;

namespace DuelChaos.Engine.Tests
{
    // Stop 8, step A: a Spell or Trap that designates exactly 1 monster records the target on its chain link when it is activated (ITargeting, Docs/rules.md 12.34),
    // and the four cards that answer such a link: Cobalt Keeper, Copper Crane, Velvet Lantern, Shift (the Spell / Trap part).
    public class Stop8TargetTests
    {
        private static readonly EffectSpec EquipSpec = new EffectSpec { block = "Equip", atk = 500 };

        private static Card Spell(string name, params EffectSpec[] specs) => new Card(name, EffectRegistry.Create(specs), CardKind.Spell);
        private static Card Trap(string name, params EffectSpec[] specs) => new Card(name, EffectRegistry.Create(specs), CardKind.Trap);
        private static Card CobaltKeeper() => Trap("Cobalt Keeper", new EffectSpec { block = "NegateSpell", mode = "targeted" });

        private static Card Warrior(string name, int attack = 1000) => new Card(name, 4, attack, 1000) { MonsterType = "Warrior" };

        private static void Choose(DuelEngine engine, params Card[] cards)
        {
            var offered = engine.PendingPrompt.Cards.ToList();
            engine.AnswerCards(cards.Select(c => offered.IndexOf(c)).ToArray());
        }

        private static void PassAll(DuelEngine engine) { while (engine.PendingPrompt != null) engine.Pass(); }

        // The target of the newest chain link (the chain itself is gone once it has resolved; the log keeps the link).
        private static Card LastLinkTarget(DuelEngine engine) => engine.Log.OfType<ChainLinkMessage>().Last().Link.Target;

        // ---------- the target on the chain link ----------

        [Test]
        public void ASpellThatDesignatesOneMonster_IsAskedForItWithTheActivation_AndRecordsItOnTheLink()
        {
            Card sword = Spell("Sword", EquipSpec), a = Warrior("A"), b = Warrior("B");
            var engine = OneVsOne(new[] { sword, a, b }, new Card[0]);
            ToMonsterZone(engine, a); ToMonsterZone(engine, b);
            ToHand(engine, sword);

            engine.Activate(sword);

            Assert.IsFalse(engine.PendingPrompt.IsResponse, "The first question is the target, not an answer window.");
            CollectionAssert.AreEquivalent(new[] { a, b }, engine.PendingPrompt.Cards);
            Choose(engine, b);
            Assert.AreSame(b, LastLinkTarget(engine), "Recorded on the link.");
            Assert.IsNull(engine.PendingPrompt, "Nobody can answer: the chain resolves without a second question.");
            Assert.AreSame(b, sword.EquippedTo, "The recorded target is the one that is equipped.");
            Assert.AreEqual(Zone.MonsterZone, a.Zone);
        }

        // Every Spell block that makes the player pick exactly 1 monster (Docs/rules.md 12.34), with the settings of cards.json. One of them without the opt-in fails here.
        public static readonly EffectSpec[] Designating =
        {
            new EffectSpec { block = "Equip", atk = 500 },
            new EffectSpec { block = "TakeControl" },
            new EffectSpec { block = "BoostAtk", amount = 500 },
            new EffectSpec { block = "DestroyMonsters", side = "opponent", count = 1 },
            new EffectSpec { block = "ReturnToHand", side = "opponent", count = 1 },
            new EffectSpec { block = "ChangeMonsterPosition", side = "opponent", count = 1, mode = "defense" },
        };

        [Test]
        public void EverySpellBlockThatPicksOneMonster_RecordsTheTargetOnTheLink([ValueSource(nameof(Designating))] EffectSpec spec)
        {
            var spell = Spell("Picker", spec);
            Card a = Warrior("A"), b = Warrior("B");
            var engine = OneVsOne(new[] { spell }, new[] { a, b });
            ToMonsterZone(engine, a); ToMonsterZone(engine, b);
            ToHand(engine, spell);

            engine.Activate(spell);

            Assert.IsNotNull(engine.PendingPrompt, spec.block);
            Assert.IsFalse(engine.PendingPrompt.IsResponse, spec.block + ": the pick comes with the activation.");
            Choose(engine, b);
            Assert.AreSame(b, LastLinkTarget(engine), spec.block + ": recorded on the link.");
            PassAll(engine);
            Assert.AreNotEqual(Zone.Hand, spell.Zone);
        }

        [Test]
        public void CancellingTheTargetPick_ChangesNothing()
        {
            Card sword = Spell("Sword", EquipSpec), a = Warrior("A");
            var engine = OneVsOne(new[] { sword, a }, new Card[0]);
            ToMonsterZone(engine, a);
            ToHand(engine, sword);
            engine.Activate(sword);
            Assert.IsTrue(engine.PendingPrompt.CanCancel, "Nothing is placed or paid yet.");
            engine.CancelPrompt();
            Assert.AreEqual(Zone.Hand, sword.Zone);
            Assert.AreEqual(0, engine.Chain.Count);
        }

        [Test]
        public void ASpellThatDesignatesNothing_RecordsNoTarget_AndStillPicksAtResolution()
        {
            Card mossyKeeper = Spell("Mossy Keeper", new EffectSpec { block = "DestroyMonsters", side = "opponent" });
            Card destroyer = Spell("Iron Crane", new EffectSpec { block = "DestroyMonsters", side = "opponent", count = 1, lowestAtk = true, faceUp = true });
            Card pick2 = Spell("Pick two", new EffectSpec { block = "DestroyMonsters", side = "opponent", count = 2 });
            Card x = Warrior("X"), y = Warrior("Y", 1500), z = Warrior("Z", 1800);
            var engine = OneVsOne(new[] { mossyKeeper, destroyer, pick2 }, new[] { x, y, z });
            foreach (var m in new[] { x, y, z }) ToMonsterZone(engine, m);
            foreach (var s in new[] { mossyKeeper, destroyer, pick2 }) ToHand(engine, s);

            engine.Activate(pick2);
            Assert.IsNull(LastLinkTarget(engine), "Picking 2 monsters is not 'exactly 1'.");
            Assert.AreEqual(2, engine.PendingPrompt.Max, "The two are picked while the Spell resolves.");
            Choose(engine, x, y);
            PassAll(engine);

            engine.Activate(destroyer);
            Assert.IsNull(LastLinkTarget(engine), "The lowest ATK is not a pick.");
            PassAll(engine);

            engine.Activate(mossyKeeper);
            Assert.IsNull(LastLinkTarget(engine), "Destroy all designates nothing.");
        }

        [Test]
        public void ATargetThatIsGoneAtResolution_FizzlesTheSpell_AndItGoesToTheGraveyard()
        {
            Card sword = Spell("Sword", EquipSpec), a = Warrior("A"), b = Warrior("B");
            var smash = Trap("Smash", new EffectSpec { block = "DestroyMonsters", side = "opponent", count = 0 });   // destroys every monster of the player who activated the Equip Spell
            var engine = OneVsOne(new[] { sword, a, b }, new[] { smash });
            ToMonsterZone(engine, a); ToMonsterZone(engine, b);
            ToSpellTrapZone(engine, smash, faceUp: false);
            ToHand(engine, sword);

            engine.Activate(sword);
            Choose(engine, a);
            Choose(engine, smash);   // the opponent answers: both monsters are destroyed first
            PassAll(engine);

            Assert.AreEqual(Zone.Graveyard, a.Zone);
            Assert.AreEqual(Zone.Graveyard, sword.Zone, "Its target is gone: the Spell does nothing and goes to the Graveyard (Docs/rules.md 12.34).");
            Assert.IsNull(sword.EquippedTo);
        }

        [Test]
        public void AContinuousSpell_WhoseTargetIsGone_GoesToTheGraveyardInsteadOfStaying()
        {
            var lockSpell = Spell("Lasting Boost", new EffectSpec { block = "BoostAtk", amount = 500 });   // a Continuous Spell that designates one monster
            lockSpell.Continuous = true;
            Card a = Warrior("A"), smash = Trap("Smash", new EffectSpec { block = "DestroyMonsters", side = "opponent", count = 0 });
            var engine = OneVsOne(new[] { lockSpell, a }, new[] { smash });
            ToMonsterZone(engine, a);
            ToSpellTrapZone(engine, smash, faceUp: false);
            ToHand(engine, lockSpell);
            engine.Activate(lockSpell);
            Choose(engine, a);
            Choose(engine, smash);
            PassAll(engine);
            Assert.AreEqual(Zone.Graveyard, lockSpell.Zone, "A Continuous Spell that never found its target does not stay on the field (Docs/rules.md 12.34).");

            var kept = Spell("Lasting Boost", new EffectSpec { block = "BoostAtk", amount = 500 });
            kept.Continuous = true;
            var b = Warrior("B");
            var calm = OneVsOne(new[] { kept, b }, new Card[0]);
            ToMonsterZone(calm, b);
            ToHand(calm, kept);
            calm.Activate(kept);
            Choose(calm, b);
            PassAll(calm);
            Assert.AreEqual(Zone.SpellTrapZone, kept.Zone, "the control: with its target still there, the same Continuous Spell stays");
        }

        [Test]
        public void ATargetThatIsNoLongerALegalPick_FizzlesTheSpell_NotRedirected()
        {
            // The Equip Spell targets A; before it resolves A is destroyed: it must not silently pick B.
            Card sword = Spell("Sword", EquipSpec), a = Warrior("A"), b = Warrior("B");
            var flip = Trap("Smash", new EffectSpec { block = "DestroyMonsters", side = "opponent", count = 1 });
            var engine = OneVsOne(new[] { sword, a, b }, new[] { flip });
            ToMonsterZone(engine, a); ToMonsterZone(engine, b);
            ToSpellTrapZone(engine, flip, faceUp: false);
            ToHand(engine, sword);

            engine.Activate(sword);
            Choose(engine, a);
            Choose(engine, flip);
            Choose(engine, a);   // the Trap itself designates A (a recorded target too)
            PassAll(engine);

            Assert.AreEqual(Zone.Graveyard, a.Zone);
            Assert.IsNull(b.Equips.FirstOrDefault(), "The Spell had designated A: it does not move to B.");
            Assert.AreEqual(Zone.Graveyard, sword.Zone);
        }

        // ---------- Cobalt Keeper ----------

        [Test]
        public void CobaltKeeper_NegatesASpellThatDesignatesOneMonster_AndDestroysIt()
        {
            Card sword = Spell("Sword", EquipSpec), a = Warrior("A"), field = CobaltKeeper();
            var engine = OneVsOne(new[] { sword, a }, new[] { field });
            ToMonsterZone(engine, a);
            ToSpellTrapZone(engine, field, faceUp: false);
            ToHand(engine, sword);

            engine.Activate(sword);
            Choose(engine, a);
            Assert.IsTrue(engine.PendingPrompt.IsResponse);
            CollectionAssert.Contains(engine.PendingPrompt.Cards, field);
            Choose(engine, field);
            PassAll(engine);

            Assert.AreEqual(Zone.Graveyard, sword.Zone, "Negated and destroyed.");
            Assert.IsNull(sword.EquippedTo);
            Assert.AreEqual(Zone.Graveyard, field.Zone);
        }

        [Test]
        public void CobaltKeeper_IsNotOfferedAgainstASpellThatDesignatesNothing()
        {
            Card mossyKeeper = Spell("Mossy Keeper", new EffectSpec { block = "DestroyMonsters", side = "opponent" }), x = Warrior("X"), field = CobaltKeeper();
            var engine = OneVsOne(new[] { mossyKeeper }, new[] { x, field });
            ToMonsterZone(engine, x);
            ToSpellTrapZone(engine, field, faceUp: false);
            ToHand(engine, mossyKeeper);
            engine.Activate(mossyKeeper);
            Assert.IsTrue(engine.PendingPrompt == null || !engine.PendingPrompt.Cards.Contains(field), "Destroy all designates no monster.");
        }
    }
}

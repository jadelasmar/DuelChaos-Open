using System.Linq;
using NUnit.Framework;
using static DuelChaos.Engine.Tests.TestUtil;

namespace DuelChaos.Engine.Tests
{
    // Stop 7, step 1: Hollow Herald and Copper Wisp ("When Cobalt Wisp is face-up on the field, unaffected by any Spell Cards";
    // the Fisherman also "cannot be attacked by your opponent's monsters"), and Umber Totem. Jad's rulings of 2026-11-05: Docs/rules.md.
    public class Stop7UnaffectedTests
    {
        private static readonly EffectSpec Aura = new EffectSpec { block = "FieldAura", atk = 200, def = 200 };   // Cobalt Wisp, for every monster (the real Cobalt Wisp also lists Types)

        private static Card Spell(string name, params EffectSpec[] specs) => new Card(name, EffectRegistry.Create(specs), CardKind.Spell);
        private static Card Trap(string name, params EffectSpec[] specs) => new Card(name, EffectRegistry.Create(specs), CardKind.Trap);

        private static Card CobaltWisp()
        {
            var cobaltWisp = new Card("Cobalt Wisp", new ContinuousOnly(), CardKind.Spell) { Continuous = true };
            Assert.IsTrue(EffectRegistry.ApplyTraits(cobaltWisp, new[] { Aura }));
            return cobaltWisp;
        }

        private static Card Warrior(string name, int atk = 1000) => new Card(name, 4, atk, 1000) { MonsterType = "Warrior" };
        private static EffectSpec DestroyOne => new EffectSpec { block = "DestroyMonsters", side = "opponent", count = 1 };
        private static Card AnySpell => new Card("Any Spell", new ContinuousOnly(), CardKind.Spell);

        private static void Choose(DuelEngine engine, params Card[] cards)
        {
            var offered = engine.PendingPrompt.Cards.ToList();
            engine.AnswerCards(cards.Select(c => offered.IndexOf(c)).ToArray());
        }

        private static void PassAll(DuelEngine engine) { while (engine.PendingPrompt != null) engine.Pass(); }

        // Answers the "choose the target" question of a resolving Spell when there is one (a question that is not a response window).
        private static void ChooseIfAsked(DuelEngine engine, Card target)
        {
            if (engine.PendingPrompt != null && engine.PendingPrompt.Type == PromptType.ChooseCards && !engine.PendingPrompt.IsResponse) Choose(engine, target);
        }

        private static void PlayFieldSpell(DuelEngine engine, Card cobaltWisp) { ToHand(engine, cobaltWisp); engine.Activate(cobaltWisp); PassAll(engine); }

        // ---------- Hollow Herald and the Fisherman: unaffected by Spells ----------

        [TestCase("TC082")]
        [TestCase("TC079")]
        public void WithTheFieldSpell_ASpellThatDestroysMonsters_DoesNothingToIt(string code)
        {
            var guard = Stop7Cards.Make(code);
            var cobaltWisp = CobaltWisp();
            var bolt = Spell("Bolt", DestroyOne);
            var engine = OneVsOne(new[] { cobaltWisp, bolt }, new[] { guard });
            ToMonsterZone(engine, guard);
            PlayFieldSpell(engine, cobaltWisp);

            ToHand(engine, bolt);
            engine.Activate(bolt);
            ChooseIfAsked(engine, guard);
            PassAll(engine);

            Assert.AreEqual(Zone.MonsterZone, guard.Zone, "No Spell Card affects it while Cobalt Wisp is face-up.");
            Assert.AreEqual(Zone.Graveyard, bolt.Zone, "The Spell itself resolves and is used up.");
        }

        [Test]
        public void WithoutUmi_ASpellDestroysIt()
        {
            var guard = Stop7Cards.Make("TC082");
            var bolt = Spell("Bolt", DestroyOne);
            var engine = OneVsOne(new[] { bolt }, new[] { guard });
            ToMonsterZone(engine, guard);
            ToHand(engine, bolt);
            engine.Activate(bolt);
            ChooseIfAsked(engine, guard);
            PassAll(engine);
            Assert.AreEqual(Zone.Graveyard, guard.Zone, "The text says 'when Cobalt Wisp is face-up': without it nothing protects the monster.");
        }

        [Test]
        public void TheProtectionEndsWhenUmiLeaves()
        {
            var guard = Stop7Cards.Make("TC082");
            var cobaltWisp = CobaltWisp();
            var engine = OneVsOne(new[] { cobaltWisp }, new[] { guard });
            ToMonsterZone(engine, guard);
            PlayFieldSpell(engine, cobaltWisp);
            Assert.IsTrue(engine.IsUnaffectedBy(guard, AnySpell));
            engine.MoveCard(cobaltWisp, Zone.Graveyard, MoveCause.Destroyed);
            Assert.IsFalse(engine.IsUnaffectedBy(guard, AnySpell), "Cobalt Wisp left the field.");
        }

        [Test]
        public void ADefenseSetMonster_HasNoEffectYet_SoASpellAffectsIt()
        {
            var guard = Stop7Cards.Make("TC082");
            var cobaltWisp = CobaltWisp();
            var engine = OneVsOne(new[] { cobaltWisp }, new[] { guard });
            ToMonsterZone(engine, guard, Position.FaceDownDefense);
            PlayFieldSpell(engine, cobaltWisp);
            Assert.IsFalse(engine.IsUnaffectedBy(guard, AnySpell), "A face-down monster has no effect.");
        }

        [Test]
        public void ATrapCard_StillDestroysIt_OnlySpellsAreMeant()
        {
            var guard = Stop7Cards.Make("TC082");
            var cobaltWisp = CobaltWisp();
            var snare = Trap("Snare", new EffectSpec { block = "DestroyMonsters", side = "all", count = 0 });
            var engine = OneVsOne(new[] { cobaltWisp }, new[] { guard, snare });
            ToMonsterZone(engine, guard);
            PlayFieldSpell(engine, cobaltWisp);
            Assert.IsFalse(engine.IsUnaffectedBy(guard, snare), "A Trap Card is not a Spell Card.");
            engine.MoveCard(guard, Zone.Graveyard, MoveCause.Destroyed);   // no resolving Spell: not blocked
            Assert.AreEqual(Zone.Graveyard, guard.Zone);
        }

        [Test]
        public void ASpellThatBoostsOrChangesPosition_DoesNothing()
        {
            var guard = Stop7Cards.Make("TC082");
            var cobaltWisp = CobaltWisp();
            var boost = Spell("Boost", new EffectSpec { block = "BoostAtk", amount = 500 });
            var toggle = Spell("Toggle", new EffectSpec { block = "ChangeMonsterPosition", side = "opponent", count = 1, mode = "defense" });
            var engine = OneVsOne(new[] { cobaltWisp, boost, toggle }, new[] { guard });
            ToMonsterZone(engine, guard);
            PlayFieldSpell(engine, cobaltWisp);
            int atk = guard.Attack;
            ToHand(engine, boost);
            engine.Activate(boost);
            ChooseIfAsked(engine, guard);
            PassAll(engine);
            Assert.AreEqual(atk, guard.Attack, "+500 ATK from a Spell is ignored.");

            ToHand(engine, toggle);
            engine.Activate(toggle);
            ChooseIfAsked(engine, guard);
            PassAll(engine);
            Assert.AreEqual(Position.FaceUpAttack, guard.Position, "Its position does not change.");
        }

        [Test]
        public void ASpellThatTakesControl_DoesNothing()
        {
            var guard = Stop7Cards.Make("TC082");
            var cobaltWisp = CobaltWisp();
            var heart = Spell("Heart", new EffectSpec { block = "TakeControl" });
            var engine = OneVsOne(new[] { cobaltWisp, heart }, new[] { guard });
            ToMonsterZone(engine, guard);
            PlayFieldSpell(engine, cobaltWisp);
            ToHand(engine, heart);
            engine.Activate(heart);
            ChooseIfAsked(engine, guard);
            PassAll(engine);
            Assert.AreSame(engine.Teams[1].Seats[0], guard.Seat);
        }

        [Test]
        public void AnEquipSpell_IsNotAttached_AndGoesToTheGraveyard()
        {
            var guard = Stop7Cards.Make("TC082");
            var cobaltWisp = CobaltWisp();
            var sword = Spell("Sword", new EffectSpec { block = "Equip", atk = 700 });
            var engine = OneVsOne(new[] { cobaltWisp, sword }, new[] { guard });
            ToMonsterZone(engine, guard);
            PlayFieldSpell(engine, cobaltWisp);
            ToHand(engine, sword);
            engine.Activate(sword);
            ChooseIfAsked(engine, guard);
            PassAll(engine);
            Assert.AreEqual(1000, guard.Attack);
            Assert.AreEqual(0, guard.Equips.Count);
            Assert.AreEqual(Zone.Graveyard, sword.Zone, "It could not be equipped: it is used up.");
        }

        [Test]
        public void AnEquipCardAttachedBeforeUmi_GivesNothingWhileUmiIsFaceUp_AndGivesItAgainWhenUmiLeaves()
        {
            var guard = Stop7Cards.Make("TC082");
            var cobaltWisp = CobaltWisp();
            var sword = Spell("Sword", new EffectSpec { block = "Equip", atk = 700 });
            var engine = OneVsOne(new[] { cobaltWisp, sword }, new[] { guard });
            ToMonsterZone(engine, guard);
            ToHand(engine, sword);
            engine.Activate(sword);
            ChooseIfAsked(engine, guard);
            PassAll(engine);
            Assert.AreEqual(1700, guard.Attack, "no Cobalt Wisp yet");
            PlayFieldSpell(engine, cobaltWisp);
            Assert.AreEqual(1000, guard.Attack, "Cobalt Wisp is up: an Equip Spell does nothing to it (Cobalt Wisp's own +200 neither).");
            engine.MoveCard(cobaltWisp, Zone.Graveyard, MoveCause.Destroyed);
            Assert.AreEqual(1700, guard.Attack);
        }

        [Test]
        public void TheFieldSpellsOwnAura_DoesNotReachIt_ButReachesOtherMonsters()
        {
            var guard = Stop7Cards.Make("TC082");
            var other = Warrior("Other");
            var cobaltWisp = CobaltWisp();
            var engine = OneVsOne(new[] { cobaltWisp, other }, new[] { guard });
            ToMonsterZone(engine, guard);
            ToMonsterZone(engine, other);
            PlayFieldSpell(engine, cobaltWisp);
            Assert.AreEqual(1000, guard.Attack);
            Assert.AreEqual(1200, other.Attack);
        }

        // ---------- Copper Wisp: cannot be attacked ----------

        [Test]
        public void Fisherman_WithTheFieldSpell_CannotBeAttacked_ButAnotherMonsterCanBe()
        {
            var fisherman = Stop7Cards.Make("TC079");
            var other = Warrior("Other", 500);
            var attacker = Warrior("Attacker", 1500);
            var cobaltWisp = CobaltWisp();
            var engine = OneVsOne(new[] { fisherman, other, cobaltWisp }, new[] { attacker });
            ToMonsterZone(engine, attacker);
            ToMonsterZone(engine, fisherman);
            ToMonsterZone(engine, other);
            PlayFieldSpell(engine, cobaltWisp);
            NextTurn(engine, Phase.Battle);

            StringAssert.Contains("cannot be attacked", engine.CheckAttack(attacker, fisherman));
            Assert.IsNull(engine.CheckAttack(attacker, other), "The other monster is attacked as usual.");
        }

        [Test]
        public void Fisherman_WithTheFieldSpell_AloneOnTheField_CannotBeAttackedAndThereIsNoDirectAttack()
        {
            var fisherman = Stop7Cards.Make("TC079");
            var attacker = Warrior("Attacker", 1500);
            var cobaltWisp = CobaltWisp();
            var engine = OneVsOne(new[] { fisherman, cobaltWisp }, new[] { attacker });
            ToMonsterZone(engine, attacker);
            ToMonsterZone(engine, fisherman);
            PlayFieldSpell(engine, cobaltWisp);
            NextTurn(engine, Phase.Battle);

            Assert.IsNotNull(engine.CheckAttack(attacker, fisherman));
            Assert.IsNotNull(engine.CheckDirectAttack(attacker), "The opponent still has a monster: no direct attack.");
        }

        [Test]
        public void Fisherman_WithoutUmi_CanBeAttacked()
        {
            var fisherman = Stop7Cards.Make("TC079");
            var attacker = Warrior("Attacker", 1500);
            var engine = OneVsOne(new[] { fisherman }, new[] { attacker });
            ToMonsterZone(engine, attacker);
            ToMonsterZone(engine, fisherman);
            NextTurn(engine, Phase.Battle);
            Assert.IsNull(engine.CheckAttack(attacker, fisherman));
        }

        [Test]
        public void Fisherman_FaceDown_CanBeAttacked_EvenWithTheFieldSpell()
        {
            var fisherman = Stop7Cards.Make("TC079");
            var attacker = Warrior("Attacker", 1500);
            var cobaltWisp = CobaltWisp();
            var engine = OneVsOne(new[] { fisherman, cobaltWisp }, new[] { attacker });
            ToMonsterZone(engine, attacker);
            ToMonsterZone(engine, fisherman, Position.FaceDownDefense);
            PlayFieldSpell(engine, cobaltWisp);
            NextTurn(engine, Phase.Battle);
            Assert.IsNull(engine.CheckAttack(attacker, fisherman), "A face-down monster has no effect yet.");
        }

        [Test]
        public void Deepsea_WithTheFieldSpell_CanStillBeAttacked()
        {
            var guard = Stop7Cards.Make("TC082");
            var attacker = Warrior("Attacker", 1500);
            var cobaltWisp = CobaltWisp();
            var engine = OneVsOne(new[] { guard, cobaltWisp }, new[] { attacker });
            ToMonsterZone(engine, attacker);
            ToMonsterZone(engine, guard);
            PlayFieldSpell(engine, cobaltWisp);
            NextTurn(engine, Phase.Battle);
            Assert.IsNull(engine.CheckAttack(attacker, guard), "Only the Fisherman's text says it cannot be attacked.");
        }

        [Test]
        public void TheFieldSpellOnTheOpponentsSide_ProtectsToo_ItIsOnTheField_NotOnYourSide()
        {
            var guard = Stop7Cards.Make("TC082");
            var cobaltWisp = CobaltWisp();
            var engine = OneVsOne(new[] { guard }, new[] { cobaltWisp });
            ToMonsterZone(engine, guard);
            NextTurn(engine);
            PlayFieldSpell(engine, cobaltWisp);
            Assert.AreNotSame(guard.Seat.Team, cobaltWisp.Seat.Team);
            Assert.IsTrue(engine.IsUnaffectedBy(guard, AnySpell), "The text says Cobalt Wisp on the field, either side.");
        }
    }
}

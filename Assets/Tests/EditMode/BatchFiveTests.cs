using System.Linq;
using NUnit.Framework;
using static DuelChaos.Engine.Tests.TestUtil;

namespace DuelChaos.Engine.Tests
{
    // Jad's deck, batch 5 (the 6 cards added 2026-10-14): Field Zone + Crimson Wisp, Crimson Sprite, Crimson Herald.
    // (Velvet Sprite is in TriggerEffectTests.) The settings below are the same as in cards.json.
    // Crimson Sprite, Jad 2026-10-14: no card can be Set or turned face-down; it is played face-up instead (a monster in Defense, no Flip effect).
    public class BatchFiveTests
    {
        private static readonly EffectSpec[] CrimsonWisp = { new EffectSpec { block = "FieldAura", atk = 500, def = -400, attribute = "WATER" } };
        private static readonly EffectSpec[] CrimsonSprite = { new EffectSpec { block = "ForcesFaceUp" } };
        private static readonly EffectSpec[] CrimsonHerald = { new EffectSpec { block = "SummonNamed", requiresName = "Mossy Golem", name = "Mossy Golem|Night Golem" } };

        // A Spell / Trap built the way CardFactory does.
        private static Card Make(string name, CardKind kind, params EffectSpec[] specs)
        {
            var activation = specs.Where(s => !EffectRegistry.IsTrigger(s) && !EffectRegistry.IsTrait(s)).ToList();
            IEffect effect = activation.Count > 0 ? EffectRegistry.Create(activation) : new ContinuousOnly();
            var card = new Card(name, effect, kind);
            Assert.IsTrue(EffectRegistry.ApplyTraits(card, specs.Where(s => EffectRegistry.IsTrigger(s) || EffectRegistry.IsTrait(s))), name + " does not build.");
            card.Continuous = card.IsFieldSpell || kind == CardKind.Trap;
            return card;
        }

        private static Card Monster(string name, int attack, string attribute = null) => new Card(name, 4, attack, 1000) { Attribute = attribute, MonsterType = "Warrior" };

        private static void Choose(DuelEngine engine, params Card[] cards)
        {
            var offered = engine.PendingPrompt.Cards.ToList();
            engine.AnswerCards(cards.Select(c => offered.IndexOf(c)).ToArray());
        }

        // ---------- Field Zone + Crimson Wisp ----------

        [Test]
        public void CrimsonWisp_GoesInTheFieldZone_WaterMonstersOfBothSidesGet500Atk_Minus400Def()
        {
            var sea = Monster("Sea", 800, "WATER");
            var flame = Monster("Flame", 800, "FIRE");
            var foeSea = Monster("Foe Sea", 800, "Water");
            var cobaltWisp = Make("Crimson Wisp", CardKind.Spell, CrimsonWisp);
            var engine = OneVsOne(new[] { sea, flame, cobaltWisp }, new[] { foeSea });
            var seat = engine.Teams[0].Seats[0];
            ToMonsterZone(engine, sea); ToMonsterZone(engine, flame); ToMonsterZone(engine, foeSea);
            ToHand(engine, cobaltWisp);

            engine.Activate(cobaltWisp);
            Assert.AreEqual(cobaltWisp, seat.FieldSpell);
            Assert.AreEqual(Zone.FieldZone, cobaltWisp.Zone);
            Assert.IsTrue(seat.SpellTrapZones.All(c => c == null), "A Field Spell does not use a Spell & Trap Zone.");
            Assert.AreEqual(1300, sea.Attack);
            Assert.AreEqual(600, sea.Defense);
            Assert.AreEqual(1300, foeSea.Attack, "It works for the opponent's monsters too.");
            Assert.AreEqual(800, flame.Attack);
            Assert.AreEqual(1000, flame.Defense);
        }

        [Test]
        public void FieldZone_ANewFieldSpellSendsTheOldOneToTheGraveyard_AndTheBonusEnds()
        {
            var sea = Monster("Sea", 800, "WATER");
            var cobaltWisp = Make("Crimson Wisp", CardKind.Spell, CrimsonWisp);
            var other = Make("Other Field", CardKind.Spell, new EffectSpec { block = "FieldAura", atk = 100, attribute = "FIRE" });
            var engine = OneVsOne(new[] { sea, cobaltWisp, other }, new Card[0]);
            var seat = engine.Teams[0].Seats[0];
            ToMonsterZone(engine, sea);
            ToHand(engine, cobaltWisp);
            ToHand(engine, other);
            engine.Activate(cobaltWisp);
            engine.Activate(other);

            Assert.AreEqual(other, seat.FieldSpell);
            Assert.AreEqual(Zone.Graveyard, cobaltWisp.Zone);
            Assert.AreNotEqual(MoveCause.Destroyed, engine.Log.OfType<CardMovedMessage>().Last(m => m.Card == cobaltWisp).Cause, "Replaced by game rule, not destroyed.");
            Assert.AreEqual(800, sea.Attack);
        }

        [Test]
        public void FieldSpell_CanBeSetFaceDown_NoBonusUntilItIsActivated()
        {
            var sea = Monster("Sea", 800, "WATER");
            var cobaltWisp = Make("Crimson Wisp", CardKind.Spell, CrimsonWisp);
            var engine = OneVsOne(new[] { sea, cobaltWisp }, new Card[0]);
            var seat = engine.Teams[0].Seats[0];
            ToMonsterZone(engine, sea);
            ToHand(engine, cobaltWisp);

            engine.Set(cobaltWisp);
            Assert.AreEqual(cobaltWisp, seat.FieldSpell);
            Assert.IsFalse(cobaltWisp.IsFaceUp);
            Assert.AreEqual(800, sea.Attack, "A face-down Field Spell does nothing.");

            NextTurn(engine); NextTurn(engine);   // back to Player 1's turn
            Assert.IsNull(engine.CheckActivate(cobaltWisp));
            engine.Activate(cobaltWisp);
            Assert.AreEqual(1300, sea.Attack);
        }

        // ---------- Crimson Sprite ----------

        [Test]
        public void CrimsonSprite_ASetMonsterIsPlayedFaceUpInDefense_AndCountsAsSummoned()
        {
            var light = Make("Crimson Sprite", CardKind.Trap, CrimsonSprite);
            var monster = Monster("Monster", 1000);
            var engine = OneVsOne(new[] { light, monster }, new Card[0]);
            ToSpellTrapZone(engine, light, true);
            ToHand(engine, monster);

            engine.Set(monster);
            Assert.AreEqual(Zone.MonsterZone, monster.Zone);
            Assert.AreEqual(Position.FaceUpDefense, monster.Position);
            Assert.AreEqual(engine.TurnNumber, monster.SummonedOnTurn, "Considered summoned.");
            Assert.IsNull(engine.PendingPrompt, "Not Set, so no 'monster was Set' window.");
        }

        [Test]
        public void CrimsonSprite_ASetSpellOrTrapStaysFaceDown()
        {
            var light = Make("Crimson Sprite", CardKind.Trap, CrimsonSprite);
            var trap = Make("Plain Trap", CardKind.Trap, new EffectSpec { block = "DamageOpponents", amount = 100 });
            var engine = OneVsOne(new[] { light, trap }, new Card[0]);
            ToSpellTrapZone(engine, light, true);
            ToHand(engine, trap);

            engine.Set(trap);
            Assert.AreEqual(Zone.SpellTrapZone, trap.Zone);
            Assert.IsFalse(trap.IsFaceUp, "Crimson Sprite only affects monsters.");
        }

        [Test]
        public void CrimsonSprite_NothingIsTurnedFaceDown_AndSetWorksAgainWhenItLeaves()
        {
            var light = Make("Crimson Sprite", CardKind.Trap, CrimsonSprite);
            var monster = Monster("Monster", 1000);
            var next = Monster("Next", 1000);
            var engine = OneVsOne(new[] { light, monster, next }, new Card[0]);
            ToSpellTrapZone(engine, light, true);
            ToMonsterZone(engine, monster);

            engine.SetPosition(monster, Position.FaceDownDefense);
            Assert.IsTrue(monster.IsFaceUp, "It can not be turned face-down.");

            engine.MoveCard(light, Zone.Graveyard);
            ToHand(engine, next);
            engine.Set(next);
            Assert.AreEqual(Position.FaceDownDefense, next.Position, "Without the Trap a Set is face-down again.");
        }

        // ---------- Crimson Herald ----------

        [Test]
        public void CrimsonHerald_NeedsAMossyGolem_ThenSummonsOneFromTheDeckOrHand()
        {
            var egotist = Make("Crimson Herald", CardKind.Spell, CrimsonHerald);
            var lady = Monster("Mossy Golem", 1300);
            var sisters = Monster("Night Golem", 1950);
            var engine = OneVsOne(new[] { egotist, lady, sisters }, new Card[0]);
            ToHand(engine, egotist);
            StringAssert.Contains("Mossy Golem", engine.CheckActivate(egotist));

            ToMonsterZone(engine, lady);
            Assert.IsNull(engine.CheckActivate(egotist));
            engine.Activate(egotist);
            Choose(engine, sisters);
            engine.AnswerOption(0);   // Attack Position

            Assert.AreEqual(Zone.MonsterZone, sisters.Zone);
            Assert.AreEqual(Position.FaceUpAttack, sisters.Position);
            Assert.AreEqual(Zone.Graveyard, egotist.Zone);
        }
    }
}

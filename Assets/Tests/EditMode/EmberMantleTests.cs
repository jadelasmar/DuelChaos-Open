using System.Linq;
using NUnit.Framework;
using static DuelChaos.Engine.Tests.TestUtil;

namespace DuelChaos.Engine.Tests
{
    // Ember Mantle, Ivory Herald / Lunar Totem / Iron Golem, Night Keeper (data fixed 2026-11-17). The settings are the same as in cards.json.
    public class EmberMantleTests
    {

        private static Card Make(string name, CardKind kind, params EffectSpec[] specs) => new Card(name, EffectRegistry.Create(specs.ToList()), kind);

        [TestCase("LIGHT", "LIGHT", true)]
        [TestCase("LIGHT", "DARK", false)]
        [TestCase("WATER", "WATER", true)]
        [TestCase("WIND", "EARTH", false)]
        public void AttributeEquip_OnlyFitsItsAttribute(string equipAttribute, string monsterAttribute, bool fits)
        {
            var spec = new EffectSpec { block = "Equip", atk = 400, def = -200, attribute = equipAttribute };
            var equip = new Card("Equip", new Equip(spec), CardKind.Spell);
            var monster = new Card("Monster", 4, 1000, 1000) { Attribute = monsterAttribute };
            var engine = OneVsOne(new[] { equip }, new[] { monster });
            ToMonsterZone(engine, monster);
            ToHand(engine, equip);
            Assert.AreEqual(fits, new Equip(spec).TargetCandidates(engine, equip).Contains(monster));
        }

        [Test]
        public void NightKeeper_Takes300FromTheOpponent()
        {
            var nightKeeper = Make("Night Keeper", CardKind.Spell, new EffectSpec { block = "ChangeLife", side = "opponent", mode = "damage", amount = 300 });
            var engine = OneVsOne(new[] { nightKeeper }, new[] { new Card("Filler", 4, 1000, 1000) });
            ToHand(engine, nightKeeper);
            engine.Activate(nightKeeper);
            while (engine.PendingPrompt != null) engine.Pass();
            Assert.AreEqual(7700, engine.Teams[1].LifePoints);
            Assert.AreEqual(8000, engine.Teams[0].LifePoints);
        }
    }
}

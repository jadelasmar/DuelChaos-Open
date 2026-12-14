using System.Linq;
using NUnit.Framework;
using static DuelChaos.Engine.Tests.TestUtil;

namespace DuelChaos.Engine.Tests
{
    // 2v2 behaviour of generic blocks: whose field, whose graveyard, which opponent. Cards are built in code from one block each.
    public class TagBlockTests
    {
        private static Card Monster(string name, int attack = 1000) => new Card(name, 4, attack, 1000);

        private static Card Spell(string name, CardKind kind, bool continuous, params EffectSpec[] specs)
        {
            var card = new Card(name, EffectRegistry.Create(specs.ToList()), kind) { Continuous = continuous };
            Assert.IsTrue(EffectRegistry.ApplyTraits(card, new EffectSpec[0]));
            return card;
        }

        private static Card FlipMonster(string name, EffectSpec spec)
        {
            var card = Monster(name);
            card.IsEffectMonster = true;
            Assert.IsTrue(EffectRegistry.ApplyTraits(card, new[] { spec }), name + " does not build.");
            return card;
        }

        private static void Choose(DuelEngine engine, params Card[] cards)
        {
            Assert.IsNotNull(engine.PendingPrompt, "a question was expected");
            var offered = engine.PendingPrompt.Cards.ToList();
            foreach (var card in cards) CollectionAssert.Contains(offered, card);
            engine.AnswerCards(cards.Select(c => offered.IndexOf(c)).ToArray());
        }

        private static void PassAll(DuelEngine engine)
        {
            while (engine.PendingPrompt != null) engine.Pass();
        }

        [Test]
        public void SummonToken_InTag_TheTokenIsOnTheFieldOfThePlayerWhoPlayedIt()
        {
            var spell = Spell("Token Spell", CardKind.Spell, false,
                new EffectSpec { block = "SummonToken", name = "Test Token", atk = 500, def = 500, monsterType = "Rock", attribute = "EARTH" });
            var engine = TwoVsTwo(new[] { spell }, new Card[0], new Card[0], new Card[0]);
            ToHand(engine, spell);

            engine.Activate(spell);
            PassAll(engine);

            Assert.AreEqual("Test Token", engine.TurnOrder[0].Monsters.Single().Name);
            Assert.AreEqual(0, engine.TurnOrder[2].Monsters.Count(), "Not on the teammate's field.");
        }

        [Test]
        public void SwitchControl_InTag_OffersTheMonstersOfBothOpponents_AndTheCardGoesToTheNightBadger()
        {
            var switcher = FlipMonster("Switcher", new EffectSpec { block = "SwitchControl", trigger = "flip" });
            var foeA = Monster("Foe A");
            var foeB = Monster("Foe B");
            var engine = TwoVsTwo(new[] { switcher }, new Card[0], new[] { foeA }, new[] { foeB });
            ToMonsterZone(engine, switcher, Position.FaceDownDefense);
            ToMonsterZone(engine, foeA);
            ToMonsterZone(engine, foeB);

            engine.FlipSummon(switcher);

            CollectionAssert.AreEquivalent(new[] { foeA, foeB }, engine.PendingPrompt.Cards, "'The opponent's monsters' = both opposing players.");
            Choose(engine, foeB);
            PassAll(engine);

            Assert.AreSame(engine.TurnOrder[0], foeB.Seat);
            Assert.AreSame(foeB.Owner, switcher.Seat, "The switched card goes to the player whose monster was taken.");
            Assert.AreSame(engine.TurnOrder[1].Team, switcher.Seat.Team);
        }

        [Test]
        public void RemoveFromGraveyards_AllSides_InTag_OffersTheGraveyardsOfAllFourPlayers()
        {
            var spell = Spell("Graveyard Sweep", CardKind.Spell, false, new EffectSpec { block = "RemoveFromGraveyards", side = "all", count = 4 });
            var dead = Enumerable.Range(0, 4).Select(i => Monster("Dead " + i)).ToArray();
            var engine = TwoVsTwo(new[] { spell, dead[0] }, new[] { dead[2] }, new[] { dead[1] }, new[] { dead[3] });
            foreach (var card in dead) engine.MoveCard(card, Zone.Graveyard);
            ToHand(engine, spell);

            engine.Activate(spell);

            CollectionAssert.AreEquivalent(dead, engine.PendingPrompt.Cards, "The teammate's Graveyard is offered too.");
            Choose(engine, dead[2]);

            Assert.AreEqual(Zone.Banished, dead[2].Zone);
        }

        [Test]
        public void Equip_OnYourSide_InTag_OffersTheTeammatesMonster_NotTheOpponents()
        {
            var equip = Spell("Your-Side Blade", CardKind.Spell, true, new EffectSpec { block = "Equip", atk = 500, side = "you" });
            var mine = Monster("Mine");
            var mates = Monster("Teammate's");
            var foe = Monster("Foe");
            var engine = TwoVsTwo(new[] { equip, mine }, new[] { mates }, new[] { foe }, new Card[0]);
            ToMonsterZone(engine, mine);
            ToMonsterZone(engine, mates);
            ToMonsterZone(engine, foe);
            ToHand(engine, equip);

            engine.Activate(equip);

            CollectionAssert.AreEquivalent(new[] { mine, mates }, engine.PendingPrompt.Cards, "'Your side' = your team.");
            Choose(engine, mates);
            PassAll(engine);

            Assert.AreEqual(1500, mates.Attack);
        }
    }
}

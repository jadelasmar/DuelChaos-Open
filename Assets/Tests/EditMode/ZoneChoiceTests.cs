using System.Linq;
using NUnit.Framework;
using static DuelChaos.Engine.Tests.TestUtil;
using DuelChaos.Tests.Support;

namespace DuelChaos.Engine.Tests
{
    // The zone question (PromptType.ChooseZones) and blocked Monster Zones, on the test-only ZoneBlocker card.
    public class ZoneChoiceTests
    {
        private static Card Monster(string name) => new Card(name, 4, 1000, 1000);

        private static void PassAll(DuelEngine engine)
        {
            while (engine.PendingPrompt != null) engine.Pass();
        }

        private static Seat Me(DuelEngine engine) => engine.Teams[0].Seats[0];
        private static Seat Foe(DuelEngine engine) => engine.Teams[1].Seats[0];

        private static int BlockedCount(DuelEngine engine) =>
            engine.TurnOrder.Sum(seat => Enumerable.Range(0, Seat.MonsterZoneCount).Count(seat.IsMonsterZoneBlocked));

        private static void ClearHand(DuelEngine engine, Seat seat)
        {
            foreach (var card in seat.Hand.ToList()) engine.MoveCard(card, Zone.Deck);
        }

        private static DuelEngine BlockerDuel(out Card blocker, params Card[] more)
        {
            blocker = ZoneBlocker.Make();
            var engine = OneVsOne(new[] { blocker }.Concat(more).ToArray(), new Card[0]);
            ClearHand(engine, Me(engine));
            ToHand(engine, blocker);
            return engine;
        }

        private static void Pick(DuelEngine engine, Seat seat, int first, int second)
        {
            var zones = engine.PendingPrompt.Zones.ToList();
            engine.AnswerCards(zones.FindIndex(z => z.Seat == seat && z.Index == first), zones.FindIndex(z => z.Seat == seat && z.Index == second));
            PassAll(engine);
        }

        [Test]
        public void TheActivatorPicksTwoEmptyMonsterZonesOfAnyPlayer_AndTheyCannotBeUsed()
        {
            var engine = BlockerDuel(out var blocker);
            var foe = Foe(engine);

            engine.Activate(blocker);
            Assert.AreEqual(PromptType.ChooseZones, engine.PendingPrompt.Type);
            Assert.AreEqual((2, 2), (engine.PendingPrompt.Min, engine.PendingPrompt.Max));
            Assert.AreEqual(10, engine.PendingPrompt.Zones.Count, "5 + 5 empty zones: any player's");
            Assert.IsEmpty(engine.PendingPrompt.Cards);
            Pick(engine, foe, 1, 3);

            Assert.IsTrue(foe.IsMonsterZoneBlocked(1));
            Assert.IsTrue(foe.IsMonsterZoneBlocked(3));
            Assert.IsFalse(foe.IsMonsterZoneBlocked(0));
            Assert.AreEqual(Zone.SpellTrapZone, blocker.Zone, "a Continuous Spell stays on the field");
        }

        [Test]
        public void NoMonsterCanArriveInABlockedZone_SoTheSeatHasFewerZones()
        {
            var engine = BlockerDuel(out var blocker);
            var me = Me(engine);
            engine.Activate(blocker);
            Pick(engine, me, 0, 1);

            var monsters = Enumerable.Range(1, 3).Select(i => Monster("Monster " + i)).ToList();
            foreach (var monster in monsters) engine.DebugPlace(monster, me, Zone.MonsterZone);   // the first free zone each time

            CollectionAssert.AreEqual(new[] { 2, 3, 4 }, monsters.Select(m => System.Array.IndexOf(me.MonsterZones, m)).ToArray(), "zones 0 and 1 are skipped");
            Assert.IsFalse(me.HasFreeMonsterZone, "only 3 zones are usable");
        }

        [Test]
        public void APreferredZoneThatIsBlocked_IsNotUsed()
        {
            var engine = BlockerDuel(out var blocker);
            var me = Me(engine);
            engine.Activate(blocker);
            Pick(engine, me, 0, 1);
            var monster = Monster("Wants zone 0");

            engine.DebugPlace(monster, me, Zone.MonsterZone, Position.FaceUpAttack, slot: 0);

            Assert.AreEqual(2, System.Array.IndexOf(me.MonsterZones, monster), "zone 0 is blocked: the first usable one is taken");
        }

        [Test]
        public void ASummonIsRefused_WhenOnlyBlockedZonesAreLeft()
        {
            var summoned = Monster("To summon");
            var engine = BlockerDuel(out var blocker, summoned);
            var me = Me(engine);
            ToHand(engine, summoned);
            for (int i = 0; i < 3; i++) engine.DebugPlace(Monster("Filler " + i), me, Zone.MonsterZone);
            engine.Activate(blocker);
            Pick(engine, me, 3, 4);

            StringAssert.Contains("full", engine.CheckNormalSummon(summoned));
        }

        [Test]
        public void OccupiedZonesAreNotOffered()
        {
            var engine = BlockerDuel(out var blocker);
            var me = Me(engine);
            engine.DebugPlace(Monster("Standing"), me, Zone.MonsterZone);   // zone 0

            engine.Activate(blocker);

            Assert.AreEqual(9, engine.PendingPrompt.Zones.Count);
            Assert.IsFalse(engine.PendingPrompt.Zones.Any(z => z.Seat == me && z.Index == 0));
        }

        [Test]
        public void TheZonesAreFreeAgain_WhenTheCardLeavesTheField_OrIsTurnedFaceDown()
        {
            var engine = BlockerDuel(out var blocker);
            engine.Activate(blocker);
            engine.AnswerCards(0, 1);
            PassAll(engine);
            Assert.AreEqual(2, BlockedCount(engine));

            engine.DebugTurnCard(blocker, Position.FaceDownDefense);
            Assert.AreEqual(0, BlockedCount(engine), "only while it is face-up");
            engine.DebugTurnCard(blocker, Position.FaceUpAttack);
            Assert.AreEqual(2, BlockedCount(engine));

            engine.DebugDestroy(blocker);
            Assert.AreEqual(0, BlockedCount(engine), "gone from the field");
        }

        [Test]
        public void IsRefused_WithFewerFreeMonsterZonesThanItSelects()
        {
            var engine = BlockerDuel(out var blocker);
            for (int i = 0; i < 5; i++) engine.DebugPlace(Monster("Mine " + i), Me(engine), Zone.MonsterZone);
            for (int i = 0; i < 4; i++) engine.DebugPlace(Monster("Foe " + i), Foe(engine), Zone.MonsterZone);

            StringAssert.Contains("2", engine.CheckActivate(blocker), "one free zone is not two");
            engine.DebugPlace(Monster("Foe 4"), Foe(engine), Zone.MonsterZone);
            Assert.IsNotNull(engine.CheckActivate(blocker), "none");
        }

        [Test]
        public void TheAnswerMustBeTheRightNumberOfDifferentZonesOfTheList()
        {
            var engine = BlockerDuel(out var blocker);
            engine.Activate(blocker);

            Assert.Throws<System.InvalidOperationException>(() => engine.AnswerCards(0), "one zone is not enough");
            Assert.Throws<System.InvalidOperationException>(() => engine.AnswerCards(0, 99), "a zone that is not in the list");
            Assert.Throws<System.InvalidOperationException>(() => engine.AnswerCards(3, 3), "the same zone twice");
            engine.AnswerCards(0, 1);
            Assert.AreEqual(2, BlockedCount(engine));
        }

        [Test]
        public void ASecondBlockerCannotSelectTheZonesOfTheFirst()
        {
            var second = ZoneBlocker.Make("Second Blocker");
            var engine = BlockerDuel(out var first, second);
            ToHand(engine, second);
            engine.Activate(first);
            engine.AnswerCards(0, 1);
            PassAll(engine);

            engine.Activate(second);

            Assert.AreEqual(8, engine.PendingPrompt.Zones.Count);
        }

        [Test]
        public void ABlockerWhoseEffectIsNegated_BlocksNothing()
        {
            var engine = BlockerDuel(out var blocker);
            engine.Activate(blocker);
            engine.AnswerCards(0, 1);
            PassAll(engine);
            var negator = new Card("Spell negator", new ContinuousOnly(), CardKind.Trap);
            Assert.IsTrue(EffectRegistry.ApplyTraits(negator, new[] { new EffectSpec { block = "NegatesSpells" } }));

            engine.DebugPlace(negator, Foe(engine), Zone.SpellTrapZone);

            Assert.AreEqual(0, BlockedCount(engine));
        }

        [Test]
        public void In2v2_TheZonesOfAllFourPlayersAreOffered()
        {
            var blocker = ZoneBlocker.Make();
            var engine = TwoVsTwo(new[] { blocker }, new Card[0], new Card[0], new Card[0]);
            ClearHand(engine, Me(engine));
            ToHand(engine, blocker);

            engine.Activate(blocker);

            Assert.AreEqual(20, engine.PendingPrompt.Zones.Count);
            Assert.AreEqual(4, engine.PendingPrompt.Zones.Select(z => z.Seat).Distinct().Count());
        }
    }
}

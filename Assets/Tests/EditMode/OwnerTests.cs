using NUnit.Framework;
using static DuelChaos.Engine.Tests.TestUtil;

namespace DuelChaos.Engine.Tests
{
    // Jad, 2026-10-19: "a card should always know who the owner is". A card you took from the opponent's Graveyard (Frost Beacon) or swapped (Dusk Sprite,
    // Opal Warden) stays the OPPONENT's card: when it leaves the field it goes to ITS OWNER's hand, Graveyard or Deck, never to yours.
    public class OwnerTests
    {
        // Player 2's monster is in Player 2's Graveyard, then Player 1 Special Summons it (Frost Beacon does exactly this): Player 1 controls it, Player 2 owns it.
        private static (DuelEngine engine, Card stolen, Seat me, Seat foe) StolenFromTheOpponentsGraveyard()
        {
            var stolen = new Card("Foe's monster", 4, 1800, 1000);
            var engine = OneVsOne(new Card[0], new[] { stolen });
            Seat me = engine.TurnOrder[0], foe = engine.TurnOrder[1];
            engine.MoveCard(stolen, Zone.Graveyard);
            engine.SpecialSummon(stolen, Position.FaceUpAttack, me);
            Assert.AreSame(me, stolen.Seat, "Player 1 controls it now.");
            Assert.AreSame(foe, stolen.Owner, "...but it belongs to Player 2.");
            return (engine, stolen, me, foe);
        }

        [Test]
        public void ReturnedToTheHand_FromTheOpponentsGraveyard_GoesToTheOwnersHand()
        {
            var (engine, stolen, me, foe) = StolenFromTheOpponentsGraveyard();

            engine.MoveCard(stolen, Zone.Hand);   // Lunar Golem, Ember Keeper and every other bounce do exactly this

            CollectionAssert.Contains(foe.Hand, stolen, "To its OWNER's hand.");
            CollectionAssert.DoesNotContain(me.Hand, stolen);
            Assert.AreSame(foe, stolen.Seat, "Once it left the field the owner controls it again.");
        }

        [Test]
        public void Destroyed_FromTheOpponentsGraveyard_GoesToTheOwnersGraveyard()
        {
            var (engine, stolen, me, foe) = StolenFromTheOpponentsGraveyard();

            engine.MoveCard(stolen, Zone.Graveyard, MoveCause.Destroyed);

            CollectionAssert.Contains(foe.Graveyard, stolen);
            CollectionAssert.DoesNotContain(me.Graveyard, stolen);
        }

        [Test]
        public void SentBackToTheDeck_FromTheOpponentsGraveyard_GoesToTheOwnersDeck()
        {
            var (engine, stolen, me, foe) = StolenFromTheOpponentsGraveyard();

            engine.MoveCard(stolen, Zone.Deck);

            CollectionAssert.Contains(foe.Deck, stolen);
            CollectionAssert.DoesNotContain(me.Deck, stolen);
        }

        [Test]
        public void TributeSummon_UsingAMonsterYouTook_SendsItToItsOwnersGraveyard()
        {
            var stolen = new Card("Foe's monster", 4, 1800, 1000);
            var big = new Card("Big monster", 5, 2000, 1000);   // needs 1 Tribute
            var engine = OneVsOne(new[] { big }, new[] { stolen });
            Seat me = engine.TurnOrder[0], foe = engine.TurnOrder[1];
            engine.MoveCard(stolen, Zone.Graveyard);
            engine.SpecialSummon(stolen, Position.FaceUpAttack, me);
            ToHand(engine, big);

            engine.NormalSummon(big, new[] { stolen });

            Assert.AreEqual(Zone.MonsterZone, big.Zone);
            CollectionAssert.Contains(foe.Graveyard, stolen, "A Tribute goes to its owner's Graveyard.");
            CollectionAssert.DoesNotContain(me.Graveyard, stolen);
        }

        [Test]
        public void SwappedMonsters_EachGoesBackToItsOwnersHand()
        {
            var mine = new Card("My monster", 4, 1500, 1000);
            var theirs = new Card("Their monster", 4, 1600, 1000);
            var engine = OneVsOne(new[] { mine }, new[] { theirs });
            Seat me = engine.TurnOrder[0], foe = engine.TurnOrder[1];
            ToMonsterZone(engine, mine);
            ToMonsterZone(engine, theirs);

            engine.SwapControl(mine, theirs);   // Dusk Sprite
            Assert.AreSame(foe, mine.Seat);
            Assert.AreSame(me, theirs.Seat);

            engine.MoveCard(mine, Zone.Hand);
            engine.MoveCard(theirs, Zone.Hand);

            CollectionAssert.Contains(me.Hand, mine, "My monster comes back to MY hand, even from the opponent's field.");
            CollectionAssert.Contains(foe.Hand, theirs, "Their monster goes to THEIR hand, even from my field.");
        }

        [Test]
        public void ATakenMonster_DestroyedInBattle_GoesToTheOwnersGraveyard()
        {
            var mine = new Card("My monster", 4, 1500, 1000);
            var theirs = new Card("Their monster", 4, 1600, 1000);
            var engine = OneVsOne(new[] { mine }, new[] { theirs });
            Seat me = engine.TurnOrder[0], foe = engine.TurnOrder[1];
            ToMonsterZone(engine, mine);
            ToMonsterZone(engine, theirs);
            engine.SwapControl(mine, theirs);   // I now control their (stronger) monster; they control mine
            NextTurn(engine, Phase.Battle);     // Player 2's turn: my old monster (1500) attacks the one that was theirs (1600)

            engine.Attack(mine, theirs);

            CollectionAssert.Contains(me.Graveyard, mine, "The destroyed monster is in its OWNER's Graveyard.");
            Assert.AreEqual(Zone.Graveyard, mine.Zone);
            CollectionAssert.DoesNotContain(foe.Graveyard, mine);
        }
    }
}

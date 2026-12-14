using NUnit.Framework;
using static DuelChaos.Engine.Tests.TestUtil;

namespace DuelChaos.Engine.Tests
{
    // Cards that Jad added for testing outside the batches.
    public class ExtraCardTests
    {
        // "Gilded Keeper": draw 2 cards. The settings are the same as in cards.json.
        [Test]
        public void GildedKeeper_Draws2Cards_AndGoesToTheGraveyard()
        {
            var pot = new Card("Gilded Keeper", EffectRegistry.Create(new[] { new EffectSpec { block = "DrawCards", side = "you", amount = 2 } }));
            var engine = OneVsOne(new[] { pot }, new Card[0]);
            ToHand(engine, pot);
            var seat = engine.ActiveSeat;
            int hand = seat.Hand.Count;   // includes the Pot itself

            engine.Activate(pot);

            Assert.AreEqual(hand + 1, seat.Hand.Count, "The Pot leaves the hand, 2 cards come in.");
            Assert.AreEqual(Zone.Graveyard, pot.Zone);
        }
    }
}

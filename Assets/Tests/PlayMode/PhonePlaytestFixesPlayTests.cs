#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using System.Reflection;
using DuelChaos.Engine;
using NUnit.Framework;
using UnityEngine.TestTools;

namespace DuelChaos.View.PlayTests
{
    // The phone playtest fixes (2026-11-12): a tap shows your own Set card, a tap out of turn inspects, the Battle Phase attack needs no menu. Every tap goes
    // through the Clickable of the card view, the object a finger really presses.
    public class PhonePlaytestFixesPlayTests : TapInspectBase
    {
        private static Clickable OfCard(DuelController controller, Card card) => controller.Board.ViewOf(card).GetComponent<Clickable>();

        private static bool Field(DuelController controller, string name) =>
            (bool)typeof(DuelController).GetField(name, BindingFlags.NonPublic | BindingFlags.Instance).GetValue(controller);

        // Turn 3, Main Phase 1 of seat 0 (the first turn with a Battle Phase is 2, and the screen is fixed to seat 0).
        private IEnumerator MyTurnThree()
        {
            var engine = Controller.LiveEngine;
            EndTurn(engine);
            yield return Frames(4);
            EndTurn(engine);
            yield return Frames(4);
            Assert.AreSame(Controller.Viewer, engine.ActiveSeat);
        }

        [UnityTest]
        public IEnumerator TappingMyOwnSetCardShowsItAndTheFoesStaysHidden([Values(true, false)] bool compact)
        {
            yield return Boot(compact, 0);
            var engine = Controller.LiveEngine;
            var me = engine.TurnOrder[0];
            var foe = engine.TurnOrder[1];
            var mine = CardFactory.FromCode("T01");
            var theirs = CardFactory.FromCode("T03");
            engine.DebugPlace(mine, me, Zone.SpellTrapZone, Position.FaceDownDefense);
            engine.DebugPlace(theirs, foe, Zone.SpellTrapZone, Position.FaceDownDefense);
            yield return Frames(4);

            Tap(OfCard(Controller, mine));
            Assert.AreEqual(mine.Name, ViewerName, "my own Set card shows its details");

            Tap(OfCard(Controller, theirs));
            Assert.AreEqual("Face-down card", ViewerName);
            Assert.IsFalse(ViewerText.Contains(theirs.Name));
        }

        [UnityTest]
        public IEnumerator ATapOnMyCardOutOfTurnShowsItWithANoteAndOpensNoMenu([Values(true, false)] bool compact)
        {
            yield return Boot(compact, 0);
            var engine = Controller.LiveEngine;
            var me = engine.TurnOrder[0];
            var monster = CardFactory.FromCode("N04");
            var hand = CardFactory.FromCode("N05");   // a named card: no test depends on what the shuffled opening hand holds
            engine.DebugPlace(monster, me, Zone.MonsterZone, Position.FaceUpAttack);
            engine.DebugPlace(hand, me, Zone.Hand);
            EndTurn(engine);   // the foe's turn
            yield return Frames(6);
            Assert.AreNotSame(me, engine.ActiveSeat);

            Tap(OfCard(Controller, monster));
            yield return Frames(3);
            Assert.IsTrue(ViewerOpen, "the card is shown");
            Assert.AreEqual(monster.Name, ViewerName);
            StringAssert.Contains("Not your turn", ViewerText);
            Assert.IsNull(Find("ActionMenu"), "nothing to do out of turn");

            // a card of the hand too
            Tap(HandCard("Hand", me.Hand.ToList().IndexOf(hand)));
            yield return Frames(3);
            Assert.AreEqual(hand.Name, ViewerName);
            StringAssert.Contains("Not your turn", ViewerText);
        }

        [UnityTest]
        public IEnumerator InTheBattlePhaseTappingMyMonsterThenTheTargetAttacks([Values(true, false)] bool compact)
        {
            yield return Boot(compact, 0);
            yield return MyTurnThree();
            var engine = Controller.LiveEngine;
            var me = engine.TurnOrder[0];
            var foe = engine.TurnOrder[1];
            var dragon = CardFactory.FromCode("N15");   // Dark Dragon, 2500 ATK
            var warrior = CardFactory.FromCode("N04");   // Earth Warrior, 1200 ATK
            engine.DebugPlace(dragon, me, Zone.MonsterZone, Position.FaceUpAttack);
            engine.DebugPlace(warrior, foe, Zone.MonsterZone, Position.FaceUpAttack);
            yield return Frames(4);

            // Main Phase: the legal action is Change position, so the menu stays.
            Tap(OfCard(Controller, dragon));
            yield return Frames(3);
            Assert.IsNotNull(Find("ActionMenu"), "another legal action: the menu stays");
            Tap(OfCard(Controller, dragon));   // closes it again
            yield return Frames(3);

            engine.DebugSkipToPhase(Phase.Battle);
            yield return Frames(4);
            Tap(OfCard(Controller, dragon));
            yield return Frames(3);
            Assert.IsNull(Find("ActionMenu"), "attack is the only legal action: no menu");
            Assert.IsTrue(Field(Controller, "choosingTarget"), "the target is asked for at once");
            int before = foe.Team.LifePoints;
            Tap(OfCard(Controller, warrior));
            yield return Frames(8);
            Assert.AreEqual(Zone.Graveyard, warrior.Zone, "the tapped target was attacked");
            Assert.Less(foe.Team.LifePoints, before);
        }

        [UnityTest]
        public IEnumerator InTheBattlePhaseAgainstAnEmptyFieldTheTapIsADirectAttack([Values(true, false)] bool compact)
        {
            yield return Boot(compact, 0);
            yield return MyTurnThree();
            var engine = Controller.LiveEngine;
            var me = engine.TurnOrder[0];
            var foe = engine.TurnOrder[1];
            var dragon = CardFactory.FromCode("N15");
            engine.DebugPlace(dragon, me, Zone.MonsterZone, Position.FaceUpAttack);
            engine.DebugSkipToPhase(Phase.Battle);
            yield return Frames(4);
            int before = foe.Team.LifePoints;
            Tap(OfCard(Controller, dragon));
            yield return Frames(8);
            Assert.IsNull(Find("ActionMenu"));
            Assert.AreEqual(before - 2500, foe.Team.LifePoints, "a direct attack at once");
        }
    }
}
#endif

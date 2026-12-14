#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using DuelChaos.Engine;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace DuelChaos.View.PlayTests
{
    // Tap to inspect in the real duel scene (a phone layout and a desktop one), with a finger made of touch pointer events. A tap fills the card viewer with
    // exactly what a hover shows (the opponent's face-down cards and hand stay hidden) and still does what a tap does.
    public class TapInspectPlayTests : TapInspectBase
    {

        [UnityTest]
        public IEnumerator TappingTheOpponentsHandShowsHowManyCardsAndNeverTheirFaces([Values(true, false)] bool compact)
        {
            yield return Boot(compact, -1);
            var engine = Controller.LiveEngine;
            var foe = engine.TurnOrder[1];
            Tap(HandCard("FoeHand", 0));
            Assert.IsTrue(ViewerOpen);
            Assert.AreEqual("Opponent's hand", ViewerName);
            Assert.IsFalse(foe.Hand.Any(c => ViewerName.Contains(c.Name) || ViewerText.Contains(c.Name)), "no card of their hand is named");
            StringAssert.Contains(foe.Hand.Count.ToString(), ViewerText);
        }

        [UnityTest]
        public IEnumerator TappingMyOwnHandCardShowsItAndAlsoOpensItsActionMenu([Values(true, false)] bool compact)
        {
            yield return Boot(compact, -1);
            var me = Controller.LiveEngine.TurnOrder[0];
            int index = me.Hand.ToList().FindIndex(c => Controller.ActionsFor(c).Any(a => a.WhyNot == null));   // (a card whose actions are all greyed only explains why)
            Assert.GreaterOrEqual(index, 0, "a card with something to do");
            var card = me.Hand[index];

            Tap(HandCard("Hand", index));
            yield return Frames(3);
            Assert.IsTrue(ViewerOpen);
            Assert.AreEqual(card.Name, ViewerName, "the viewer shows the card");
            Assert.IsNotNull(Find("ActionMenu"), "and the tap still opens the action menu");
        }

        [UnityTest]
        public IEnumerator ThePhoneViewerIsDockedAtTheRightAndNoZoneOrListCoversIt()
        {
            yield return Boot(true, 0);
            var viewer = (RectTransform)Viewer;
            var corners = new Vector3[4];
            viewer.GetWorldCorners(corners);
            var viewerRect = Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
            foreach (var zone in Object.FindObjectsByType<Clickable>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).Where(c => c.name.StartsWith("Slot_")))
            {
                ((RectTransform)zone.transform).GetWorldCorners(corners);
                var rect = Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
                Assert.IsFalse(rect.Overlaps(viewerRect), zone.name + " lies under the viewer");
            }
            Assert.AreEqual(1f, Viewer.Find("Fill").GetComponent<UnityEngine.UI.Image>().color.a, "opaque");
        }

        // ---- unparked (Part 3) ----
        [UnityTest]
        public IEnumerator TappingAFaceUpCardOfTheBoardShowsIt([Values(true, false)] bool compact)
        {
            yield return Boot(compact, -1);
            var engine = Controller.LiveEngine;
            var me = engine.TurnOrder[0];
            var monster = CardFactory.FromCode("T06");   // a Continuous Trap, face-up
            engine.DebugPlace(monster, me, Zone.SpellTrapZone, Position.FaceUpAttack);
            yield return Frames(4);
            var slot = Find("Slot_MySpellTrap" + System.Array.IndexOf(me.SpellTrapZones, monster)).GetComponent<Clickable>();
            Tap(slot);
            Assert.AreEqual(monster.Name, ViewerName, "my own face-up card shows its name");
        }
        [UnityTest]
        public IEnumerator TappingAnOpponentsFaceDownCardShowsOnlyThatItIsFaceDown([Values(true, false)] bool compact)
        {
            yield return Boot(compact, -1);
            var engine = Controller.LiveEngine;
            var foe = engine.TurnOrder[1];
            var secret = CardFactory.FromCode("T01");
            engine.DebugPlace(secret, foe, Zone.SpellTrapZone, Position.FaceDownDefense);
            yield return Frames(4);
            var slot = Find("Slot_FoeSpellTrap" + System.Array.IndexOf(foe.SpellTrapZones, secret)).GetComponent<Clickable>();

            Assert.IsFalse(ViewerOpen);
            Tap(slot);
            Assert.IsTrue(ViewerOpen, "the tap filled the viewer");
            Assert.AreEqual("Face-down card", ViewerName);
            Assert.IsFalse(ViewerName.Contains(secret.Name) || ViewerText.Contains(secret.Name), "the name of the card is not shown");
        }

    }
}
#endif

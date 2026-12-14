#if UNITY_EDITOR
using System.Collections;
using NUnit.Framework;
using UnityEngine.TestTools;

namespace DuelChaos.View.PlayTests
{
    // The hidden-information cards in the real duel scene, one screen and LAN machine, desktop and phone shape (the steps are in LookPlayBase).
    // The screenshots of the same walks are made by LookPlayScreenshots.
    public class LookPlayTests : LookPlayBase
    {
        private static IEnumerator NoShot(string file) { yield break; }

        [UnityTest]
        public IEnumerator OneScreen_ARevealShowsTheHand_AHandLookShowsOneCardToItsPlayer([Values(false, true)] bool compact) => WalkOneScreen(compact, NoShot);

        [UnityTest]
        public IEnumerator Lan_OnlyTheLookersMachineOpensTheLook([Values(true, false)] bool looksHere, [Values(false, true)] bool compact) => WalkLan(looksHere, compact, NoShot);
    }
}
#endif

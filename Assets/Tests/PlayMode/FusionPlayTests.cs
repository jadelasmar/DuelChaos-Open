#if UNITY_EDITOR
using System.Collections;
using NUnit.Framework;
using UnityEngine.TestTools;

namespace DuelChaos.View.PlayTests
{
    // A Fusion Summon with Merge in the real duel scene, from the click on the EXTRA tile to the board after it, in the desktop and in the phone shape
    // (the steps are in FusionPlayBase). The screenshots of the same walk are made by FusionPlayScreenshots.
    public class FusionPlayTests : FusionPlayBase
    {
        private static IEnumerator NoShot(string file) { yield break; }

        [UnityTest]
        public IEnumerator AFusionSummonWithMerge_FromTheExtraTileToTheBoardAfterIt([Values(false, true)] bool compact) => Walk(compact, NoShot);
    }
}
#endif

#if UNITY_EDITOR
using System.Collections;
using NUnit.Framework;
using UnityEngine.TestTools;

namespace DuelChaos.View.PlayTests
{
    // A target chosen with the activation, then the Spell negated by Spell Block, in the real duel scene (steps in TargetPlayBase), desktop and phone shape.
    public class TargetPlayTests : TargetPlayBase
    {
        private static IEnumerator NoShot(string file) { yield break; }

        [UnityTest]
        public IEnumerator AnEquipSpellAsksForItsMonsterFirst_AndSpellBlockAnswersIt([Values(false, true)] bool compact) => Walk(compact, NoShot);
    }
}
#endif

#if DEVTOOLS || UNITY_EDITOR
using System.Linq;
using UnityEngine;

namespace DuelChaos.View
{
    // Build check, no clicks needed: start a dev build with the command line argument  -smoketest  and it loads the card library, seats the starter decks
    // (SmokeDecks: two seats share one), starts a 2v2 engine, writes the result to the log ("SMOKETEST OK ..." or "SMOKETEST FAIL ...") and quits. It proves
    // that stripping kept JSON loading and the card effects, and that the card library (data and icons) is inside the build. (Dev builds and the Editor only.)
    public static class SmokeTest
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Run()
        {
            if (!System.Environment.GetCommandLineArgs().Contains("-smoketest")) return;
            try
            {
                int cards = CardDatabase.Count;
                var built = CardFactory.BuiltCards();
                int withEffect = built.Count(card => card.Effect != null);
                var setup = SmokeDecks.Setup(4);
                var problems = setup.Problems();
                if (problems.Count > 0) throw new System.InvalidOperationException(problems[0]);
                var decks = Enumerable.Range(0, 4).Select(setup.MainCards).ToList();
                int icons = built.Count(card => CardDatabase.GetIcon(CardText.AttributeIcon(card)) != null);
                var engine = DuelBuilder.MakeEngine(DuelMode.Tag, setup, 1);
                engine.Start();
                int hand = engine.TurnOrder.Sum(seat => seat.Hand.Count);
                bool ok = cards >= 40 && built.Count == cards && withEffect >= 10 && icons == built.Count && hand > 0;
                Debug.Log($"SMOKETEST {(ok ? "OK" : "FAIL")} cards={cards} built={built.Count} withEffect={withEffect} withIcon={icons} decks={string.Join("/", decks.Select(d => d.Count))} openingHands={hand}");
            }
            catch (System.Exception e)
            {
                Debug.Log("SMOKETEST FAIL " + e);
            }
            Application.Quit();
        }
    }
}
#endif

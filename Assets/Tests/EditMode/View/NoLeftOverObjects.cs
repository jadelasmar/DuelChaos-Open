using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using NUnit.Framework.Interfaces;
using UnityEngine;
using UnityEngine.SceneManagement;

[assembly: DuelChaos.View.Tests.NoLeftOverObjects]

namespace DuelChaos.View.Tests
{
    // Fails every test of this assembly that leaves a GameObject in the scene (Jad, 2026-11-10: the Hierarchy of the test scene held hundreds of LanListener and PileCard
    // objects). The objects a test left are removed again, so one leak makes one failure and not a growing scene.
    [AttributeUsage(AttributeTargets.Assembly | AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = false)]
    public sealed class NoLeftOverObjectsAttribute : Attribute, ITestAction
    {
        // Singletons of the game that live as long as the editor session (they are made once, DontDestroyOnLoad): not a leak of a test.
        private static readonly string[] Singletons = { "AudioLibrary" };

        public ActionTargets Targets => ActionTargets.Test;

        [ThreadStatic] private static HashSet<GameObject> before;

        public void BeforeTest(ITest test) => Begin();

        public void AfterTest(ITest test) => Check(test.Name);

        internal static void Begin() => before = new HashSet<GameObject>(Roots());

        internal static void Check(string testName)
        {
            if (before == null) return;
            var left = Roots().Where(go => !before.Contains(go) && !Singletons.Contains(go.name)).ToList();
            before = null;
            if (left.Count == 0) return;
            var names = string.Join(", ", left.GroupBy(go => go.name).Select(group => group.Count() > 1 ? $"{group.Key} x{group.Count()}" : group.Key).Take(8));
            foreach (var go in left) if (go != null) UnityEngine.Object.DestroyImmediate(go);
            Assert.Fail($"{testName} left {left.Count} object(s) in the scene: {names}");
        }

        // The root objects of every loaded scene that a test can have made (not the editor's own hidden ones).
        private static IEnumerable<GameObject> Roots()
        {
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                var scene = SceneManager.GetSceneAt(i);
                if (!scene.isLoaded) continue;
                foreach (var go in scene.GetRootGameObjects())
                    if ((go.hideFlags & HideFlags.HideAndDontSave) == 0) yield return go;
            }
        }
    }
}

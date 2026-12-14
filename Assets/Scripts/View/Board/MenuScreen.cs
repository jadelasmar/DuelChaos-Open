using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace DuelChaos.View
{
    // The menu state: the start screens on one opaque backdrop, and nothing of the duel screen (no board, HUD, effects, prompts, tilt camera or bloom).
    // It follows the window shape (the one thing a menu still does every frame) and hands the screen to the duel when one begins (DuelController.Begin).
    public sealed class MenuScreen : MonoBehaviour
    {
        public const string BackdropName = "MenuBackdrop";

        private RectTransform screen;
        private ScreenMetrics builtMetrics;
        private readonly ShapeSettle settle = new ShapeSettle();
        private GameObject backdrop;
        private int builtTuning = LayoutTuning.Version;   // the LayoutTuning.Version this menu was laid out with

        public static MenuScreen Create(RectTransform screen, ScreenMetrics metrics)
        {
            var menu = new GameObject("Menu").AddComponent<MenuScreen>();
            menu.screen = screen;
            menu.builtMetrics = metrics;
            // Full-bleed and under the screen root: a menu fades in over this, so the fade never shows anything behind it.
            var canvas = (RectTransform)screen.parent;
            var rect = Ui.Rect(canvas, BackdropName).Fill();
            rect.gameObject.AddComponent<Image>().color = Ui.Theme.bg;
            rect.SetAsFirstSibling();
            menu.backdrop = rect.gameObject;
            return menu;
        }

        // The duel takes the screen: the backdrop and this object go.
        public void Close()
        {
            Ui.Discard(backdrop);
            Ui.Discard(gameObject);
        }

        private void Update()
        {
            CardFeel.MotionScale = AnimationSpeed.Delay * DevSlowMotion.Factor;   // the Animation speed of the settings panel reaches the menu's own fades
            var now = ScreenMetrics.Current;
            if (now.SameLayoutAs(builtMetrics))
            {
                screen.localScale = Vector3.one;
                settle.Reset();
                // LayoutTuning edited while playing (Editor only): the same reload as for a new shape, once the edit has rested (a slider drag changes it every frame).
                if (builtTuning != LayoutTuning.Version && Time.realtimeSinceStartup - LayoutTuning.ChangedAt > 0.3f && NetSession.Current == null)
                {
                    StartScreens.RememberForReload();
                    builtTuning = LayoutTuning.Version;
                    SceneManager.LoadScene(SceneManager.GetActiveScene().name);
                }
                return;
            }
            float fit = Mathf.Min(now.SafeWidth / builtMetrics.SafeWidth, now.SafeHeight / builtMetrics.SafeHeight);
            screen.localScale = new Vector3(fit, fit, 1);
            if (!settle.Settled(now, Time.unscaledTime)) return;
            // A reload destroys the network session (its object does not survive the scene): the lobby keeps the scaled screen until the session is gone.
            if (NetSession.Current != null) return;
            StartScreens.RememberForReload();
            builtMetrics = now;
            SceneManager.LoadScene(SceneManager.GetActiveScene().name);
        }
    }
}

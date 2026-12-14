#if DEVTOOLS || UNITY_EDITOR
// Dev tools: compiled into the Editor and development builds only (the build script sets DEVTOOLS). Release builds leave this file out.
using TMPro;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.UI;

namespace DuelChaos.View
{
    // The frame-time overlay (dev builds): the average and the worst frame of the last 2 seconds, the garbage made per frame, and the switches that
    // change the cost (phone layout, Reduce shake and flashes, bloom). A tap in the top-left corner (a clear 64 x 64 square) shows or hides it. The text
    // is written twice a second, so the overlay's own strings stay out of most frames; the garbage counter is the Profiler's "GC Allocated In Frame".
    public class DevStatsOverlay : MonoBehaviour
    {
        private const float Corner = 64, RefreshSeconds = 0.5f;
        private const string ShownKey = "DuelChaos.DevStats";

        private readonly FrameStats stats = new FrameStats();
        private ProfilerRecorder garbage;
        private RectTransform panel;
        private TextMeshProUGUI text;
        private float nextText;
        private System.Func<bool> bloomOn;

        public void Build(RectTransform screen, System.Func<bool> bloom)
        {
            bloomOn = bloom;
            var corner = Ui.Image(screen, "DevStatsCorner", Color.clear).rectTransform.At(0, 0, Corner, Corner);
            Ui.OnClick(corner.gameObject, Toggle);

            panel = Ui.Panel(screen, "DevStats", PanelKind.Solid).rectTransform.At(Corner, 4, 420, 92);
            panel.GetComponent<Image>().raycastTarget = false;
            text = Ui.Text(panel, "Text", "", 16, Ui.Theme.text, Ui.Theme.labelFont);
            text.rectTransform.Fill(8);
            text.textWrappingMode = TextWrappingModes.NoWrap;
            panel.gameObject.SetActive(PlayerPrefs.GetInt(ShownKey, 0) == 1);
            corner.SetAsLastSibling();
            panel.SetAsLastSibling();
        }

        private void OnEnable() => garbage = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame");
        private void OnDisable() => garbage.Dispose();

        private void Toggle()
        {
            bool shown = !panel.gameObject.activeSelf;
            panel.gameObject.SetActive(shown);
            PlayerPrefs.SetInt(ShownKey, shown ? 1 : 0);
        }

        private void Update()
        {
            stats.Add(Time.unscaledTime, Time.unscaledDeltaTime, garbage.Valid ? garbage.LastValue : 0);
            if (panel == null || !panel.gameObject.activeSelf || Time.unscaledTime < nextText) return;
            nextText = Time.unscaledTime + RefreshSeconds;
            text.text = $"frame avg {stats.AverageMs:0.0} ms · worst {stats.WorstMs:0.0} ms (2 s)\n" +
                        $"GC {stats.AverageGcBytes:0} B/frame · {Screen.width}x{Screen.height}\n" +
                        $"Compact {(HudView.Compact ? "on" : "off")} · Reduce fx {(ResponseSettings.ReduceFx ? "on" : "off")} · Bloom {(bloomOn() ? "on" : "off")}";
        }
    }
}
#endif

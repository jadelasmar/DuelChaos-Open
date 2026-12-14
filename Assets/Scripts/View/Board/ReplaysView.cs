using System;
using System.Collections.Generic;
using System.Globalization;
using DuelChaos.Engine;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace DuelChaos.View
{
    // The Replays screen: the finished duels saved on this device, newest first, a row each (when, who played, how it ended) with Watch and
    // Delete. A replay of another build or card set is greyed and says why. Delete asks twice on the same button ("Sure?") so a slip does not lose a duel. The screen
    // only reads the replay folder (ReplayStore); Watch hands the replay to the duel screen, which plays it (DuelController.Replay.cs).
    public sealed class ReplaysView
    {
        private readonly RectTransform screen, root, work;
        private readonly Action<DuelMode> chosen;
        private readonly ReplaysLayout layout;
        private readonly UiTheme theme;
        private readonly float k;
        private TextMeshProUGUI statusText;
        private List<ReplayEntry> entries = new List<ReplayEntry>();
        private int armed = -1;   // the row whose Delete asked "Sure?"

        public int Rows => entries.Count;

        public ReplaysView(RectTransform screen, Action<DuelMode> chosen)
        {
            this.screen = screen;
            this.chosen = chosen;
            theme = Ui.Theme;
            StartScreens.Open = StartScreen.Replays;
            root = MenuLayout.Screen(screen, "Replays");
            layout = ReplaysLayout.Make(root.rect.width, root.rect.height);
            k = layout.K;
            BuildTop();
            statusText = Label(root, "Status", "", 18 * k, theme.muted, theme.bodyFont, TextAlignmentOptions.MidlineLeft, layout.Status);
            work = Ui.Rect(root, "Work").Fill();
            Ui.DisableNavigation(root);
            root.SetAsLastSibling();
            ShowList();
        }

        // ---- small builders ----

        private static void Place(RectTransform rt, Rect r) => rt.At(r.x, r.y, r.width, r.height);

        private TextMeshProUGUI Label(Transform parent, string name, string text, float size, Color colour, TMP_FontAsset font, TextAlignmentOptions align, Rect at)
        {
            size = Mathf.Max(size, layout.MinText);
            var tmp = Ui.Text(parent, name, text, size, colour, font, align);
            tmp.fontSize = size;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.overflowMode = TextOverflowModes.Ellipsis;
            Place(tmp.rectTransform, at);
            return tmp;
        }

        private Button Btn(Transform parent, string name, string label, ButtonStyle style, Rect at, UnityAction onClick)
        {
            var button = Ui.Button(parent, name, label, style, onClick, Mathf.Max(16 * k, layout.MinText));
            Place((RectTransform)button.transform, at);
            button.GetComponentInChildren<TextMeshProUGUI>().textWrappingMode = TextWrappingModes.NoWrap;
            return button;
        }

        private void BuildTop()
        {
            var bar = layout.TopBar;
            float pad = 8 * k;
            Elevation.E1(root, "DecorTopBar", new Rect(Mathf.Max(0, bar.x - pad), bar.y - 4 * k, Mathf.Min(root.rect.width, bar.width + 2 * pad), bar.height + 8 * k), theme.GlassFill(HudView.Compact));
            Btn(root, "BackButton", "Back", ButtonStyle.Ghost, layout.BackButton, Back).AsCancel();
            Label(root, "Title", "REPLAYS", 24 * k, theme.text, theme.headingFont, TextAlignmentOptions.MidlineLeft, layout.Title);
        }

        private void SetStatus(string text, bool problem = false)
        {
            statusText.text = text;
            statusText.color = problem ? theme.danger : theme.muted;
        }

        // ---- the list ----

        private void ShowList()
        {
            Ui.Clear(work);
            armed = -1;
            entries = ReplayStore.List();
            var list = layout.List;
            if (entries.Count == 0)
            {
                Label(work, "Empty", "Your finished duels are saved here.", 22 * k, theme.muted, theme.bodyFont, TextAlignmentOptions.Top, new Rect(list.x, list.y + 24 * k, list.width, 40 * k));
                SetStatus("");
                return;
            }
            var viewport = Ui.Rect(work, "List");
            Place(viewport, list);
            viewport.gameObject.AddComponent<RectMask2D>();
            var content = Ui.Rect(viewport, "ListContent");
            content.anchorMin = new Vector2(0, 1); content.anchorMax = new Vector2(1, 1); content.pivot = new Vector2(0.5f, 1);
            float gap = 8 * k, pitch = layout.RowHeight + gap;
            content.sizeDelta = new Vector2(0, Mathf.Max(list.height, entries.Count * pitch - gap + 8 * k));
            var scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.content = content; scroll.viewport = viewport; scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped; scroll.scrollSensitivity = pitch / 2;
            for (int i = 0; i < entries.Count; i++) BuildRow(content, new Rect(0, i * pitch + 4 * k, list.width, layout.RowHeight), i);
            SetStatus($"{entries.Count} saved (the newest {ReplayStore.Keep} are kept)");
        }

        private void BuildRow(RectTransform content, Rect at, int index)
        {
            var entry = entries[index];
            var row = Elevation.E1(content, "Replay_" + index, at, theme.raised).rectTransform;
            string why = Sentence(entry.Log == null ? entry.Problem : ReplayStore.WhyNot(entry.Log));
            bool playable = why == "";
            Label(row, "Title", TitleOf(entry), 22 * k, playable ? theme.text : theme.muted, theme.headingFont, TextAlignmentOptions.MidlineLeft, layout.RowTitle);
            Label(row, "Players", entry.Log == null ? "" : PlayersOf(entry.Log), 18 * k, theme.muted, theme.bodyFont, TextAlignmentOptions.MidlineLeft, layout.RowSub);
            Label(row, "Note", playable ? EndOf(entry.Log) : why, 18 * k, playable ? theme.muted : theme.danger, theme.bodyFont, TextAlignmentOptions.MidlineLeft, layout.RowNote);
            Btn(row, "WatchButton", "Watch", playable ? ButtonStyle.Primary : ButtonStyle.Disabled, layout.RowWatch, () => Watch(index));
            var delete = Btn(row, "DeleteButton", "Delete", ButtonStyle.Neutral, layout.RowDelete, null);
            delete.onClick.AddListener(() => Delete(index, delete));
        }

        // ---- the words (pure, so a test can read them) ----

        // A reason as a sentence: a capital letter and a full stop (the store's reasons are short phrases).
        public static string Sentence(string reason) => reason == "" ? "" : char.ToUpperInvariant(reason[0]) + reason.Substring(1) + (reason.EndsWith(".") ? "" : ".");

        public static string TitleOf(ReplayEntry entry)
        {
            if (entry.Log == null) return "Damaged file";
            string when = DateTime.TryParse(entry.Log.RecordedAt, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var at) ? at.ToLocalTime().ToString("d MMM  HH:mm", CultureInfo.InvariantCulture) : "Unknown date";
            return $"{when} · {(entry.Log.Tag ? "2v2" : "1v1")}";
        }

        // The chairs are in turn order 1A, 2A, 1B, 2B: team 1 = chairs 0 and 2, team 2 = chairs 1 and 3 (a 1v1: chair 0 against chair 1).
        public static List<string> TeamNames(ReplayLog log, int team) =>
            log.Tag ? new List<string> { log.Seats[team].Name, log.Seats[team + 2].Name } : new List<string> { log.Seats[team].Name };

        public static string PlayersOf(ReplayLog log) => string.Join(" & ", TeamNames(log, 0)) + "  vs  " + string.Join(" & ", TeamNames(log, 1));

        public static string EndOf(ReplayLog log)
        {
            if (log.Winner < 0 || log.Winner > 1) return "Not finished";
            return $"{string.Join(" & ", TeamNames(log, log.Winner))} won · {ReasonOf(log.Result)}";
        }

        public static string ReasonOf(string result)
        {
            switch (result)
            {
                case nameof(EndReason.LifePointsZero): return "life points reached 0";
                case nameof(EndReason.DeckOut): return "could not draw";
                case nameof(EndReason.Surrender): return "surrender";
                default: return result == "" ? "no result" : result;
            }
        }

        // ---- the buttons ----

        private void Watch(int index)
        {
            var entry = entries[index];
            string why = Sentence(entry.Log == null ? entry.Problem : ReplayStore.WhyNot(entry.Log));
            if (why != "") { SetStatus(why, true); return; }
            DuelController.PendingReplay = entry.Log;
            DuelController.PendingSetup = ReplayStore.SetupOf(entry.Log);
            Ui.Discard(root.gameObject);
            chosen(entry.Log.Tag ? DuelMode.Tag : DuelMode.Normal);
        }

        // The first tap asks, the second deletes; any other tap on the screen (another row's button, Back) puts the question away.
        private void Delete(int index, Button button)
        {
            if (armed != index)
            {
                armed = index;
                Ui.SetLabel(button, "Sure?");
                Ui.Restyle(button, ButtonStyle.Danger);
                SetStatus("Tap Delete again to remove this replay.");
                return;
            }
            bool done = ReplayStore.Delete(entries[index].Path);
            ShowList();
            SetStatus(done ? "Replay deleted" : "The file could not be deleted", !done);
        }

        public void Back()
        {
            Ui.Discard(root.gameObject);
            StartScreens.KeepSelectedRow();
            new ModePicker(screen, chosen);
        }
    }
}

using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DuelChaos.View
{
    // The scrolling card grid of the deck builder: each group of the deck (an "x2" badge and a minus on each card) followed by its vault (the spare copies the
    // player owns, dimmed, "2 spare" under each and a plus on it).
    // Only the cells in view exist: a fixed set is reused while the grid scrolls (cell n of the list lives in slot n % slots), so scrolling makes no objects and no
    // garbage. The positions of the whole list are worked out when the list is set (reused lists, no allocation after the first), never while scrolling.
    public sealed class CardGridView
    {
        private const int HeaderSlots = 8;   // four groups of the deck and their four vaults: the list never has more headers
        private static readonly string[] Counts = { "", "x1", "x2", "x3" };
        private static readonly Color VaultTint = new Color(0.62f, 0.62f, 0.62f, 1f);   // a vault card's picture is dimmed: it is not in the deck

        private readonly DeckBuilderView owner;
        private readonly DeckBuilderLayout layout;
        private readonly UiTheme theme;
        private readonly Func<DeckEntry, string> statusOf;
        private readonly RectTransform viewport, content;
        private readonly TextMeshProUGUI emptyText;
        private readonly float k, cellHeight, pitch, viewWidth, viewHeight;
        private readonly int slots, rowsInView;

        private readonly int[] cellItem;
        private readonly RectTransform[] cellRoot;
        private readonly Image[] cellFace, cellThumb, cellSelect, cellBadge, cellActionIcon;
        private readonly TextMeshProUGUI[] cellMark, cellName, cellStatus, cellCount;
        private readonly Button[] cellAction;
        private readonly int[] headerItem = new int[HeaderSlots];
        private readonly RectTransform[] headerRoot = new RectTransform[HeaderSlots];
        private readonly TextMeshProUGUI[] headerText = new TextMeshProUGUI[HeaderSlots], headerCount = new TextMeshProUGUI[HeaderSlots];
        private readonly RectTransform[] headerPill = new RectTransform[HeaderSlots];
        private readonly Image[] cellStack1, cellStack2;   // the silhouettes behind a deck card of two / three copies
        private readonly RectTransform[] cellStatusPill;
        private readonly List<string> headerTitle = new List<string>(), headerNumber = new List<string>();   // a header's text split once, when the list is set

        private IReadOnlyList<DeckEntry> entries = new List<DeckEntry>();
        private readonly List<float> xs = new List<float>(), ys = new List<float>();   // where each entry sits (top-left in the content)
        private readonly List<int> rowOf = new List<int>(), columnOf = new List<int>(), headerOrdinal = new List<int>();
        private float contentHeight;
        private string selected;

        public Action<int> Tapped, ActionTapped;   // an entry's index: a tap on the card, a tap on its minus / plus
        public Action<string> Held;                // a finger held on a card (its code)
        public Action HoldEnd;

        public CardGridView(DeckBuilderView owner, RectTransform parent, string name, Rect at, Func<DeckEntry, string> statusOf)
        {
            this.owner = owner;
            layout = owner.Layout;
            theme = owner.Theme;
            this.statusOf = statusOf;
            k = layout.K;
            cellHeight = layout.CellHeight;
            pitch = cellHeight + layout.CellGap;
            viewWidth = at.width; viewHeight = at.height;

            viewport = Ui.Rect(parent, name);
            viewport.At(at.x, at.y, at.width, at.height);
            viewport.gameObject.AddComponent<RectMask2D>();
            content = Ui.Rect(viewport, name + "Content");
            content.anchorMin = new Vector2(0, 1); content.anchorMax = new Vector2(1, 1); content.pivot = new Vector2(0.5f, 1);
            var scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.content = content; scroll.viewport = viewport; scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped; scroll.scrollSensitivity = pitch / 2;
            scroll.onValueChanged.AddListener(_ => UpdateGrid());
            emptyText = owner.Label(viewport, "Empty", "", 15 * k, theme.muted, theme.bodyFont, TextAlignmentOptions.Top, new Rect(0, 20 * k, at.width, 60 * k), wrap: true);

            rowsInView = Mathf.CeilToInt(viewHeight / pitch) + 2;
            slots = rowsInView * layout.GridColumns + HeaderSlots;   // (a window shows at most rowsInView rows of cards and four headers)
            cellItem = new int[slots];
            cellRoot = new RectTransform[slots];
            cellFace = new Image[slots]; cellThumb = new Image[slots]; cellSelect = new Image[slots]; cellBadge = new Image[slots]; cellActionIcon = new Image[slots];
            cellMark = new TextMeshProUGUI[slots]; cellName = new TextMeshProUGUI[slots]; cellStatus = new TextMeshProUGUI[slots]; cellStatusShown = new string[slots]; cellCount = new TextMeshProUGUI[slots];
            cellAction = new Button[slots];
            cellStack1 = new Image[slots]; cellStack2 = new Image[slots]; cellStatusPill = new RectTransform[slots];
            for (int i = 0; i < slots; i++) { BuildCell(i); cellItem[i] = -1; }
            for (int i = 0; i < HeaderSlots; i++) { BuildHeader(i); headerItem[i] = -1; }
        }

        public bool Visible => viewport.gameObject.activeSelf;
        public float Scroll => content.anchoredPosition.y;
        public int Count => entries.Count;
        public string Empty { set => emptyText.text = value; }
        public int LiveCells { get { int n = 0; for (int i = 0; i < slots; i++) if (cellItem[i] >= 0 && cellRoot[i].gameObject.activeSelf) n++; return n; } }

        // ---- building ----

        // A header is its title and, after it, the number of cards in a pill (no rule line).
        private void BuildHeader(int i)
        {
            var root = Ui.Rect(content, "Header" + i);
            root.anchorMin = root.anchorMax = root.pivot = new Vector2(0, 1);
            root.sizeDelta = new Vector2(viewWidth, layout.HeaderHeight);
            headerText[i] = owner.Label(root, "Text", "", 18 * k, theme.text, theme.labelFont, TextAlignmentOptions.MidlineLeft, new Rect(4 * k, 0, viewWidth - 8 * k, layout.HeaderHeight));
            float height = Mathf.Min(layout.HeaderHeight - 4 * k, 28 * k);
            var pill = owner.Pill(root, "DecorCountPill", height);
            pill.rectTransform.At(0, (layout.HeaderHeight - height) / 2, height, height);
            headerPill[i] = pill.rectTransform;
            headerCount[i] = owner.Label(pill.transform, "DecorCount", "", 16 * k, theme.muted, theme.labelFont, TextAlignmentOptions.Center, new Rect(0, 0, height, height));
            headerCount[i].rectTransform.Fill();
            root.gameObject.SetActive(false);
            headerRoot[i] = root;
        }

        // One cell: the card (a frame-coloured face with the picture over it), an orange outline when selected, the "x2" badge and the minus / plus on the card, the
        // name (two lines) and the status line.
        private void BuildCell(int i)
        {
            float cw = layout.CellWidth, cardX = (cw - layout.CardWidth) / 2;
            var cell = Ui.Rect(content, "Cell" + i);
            cell.anchorMin = cell.anchorMax = cell.pivot = new Vector2(0, 1);
            cell.sizeDelta = new Vector2(cw, cellHeight);
            cellRoot[i] = cell;
            var tap = Ui.Image(cell, "Tap", Color.clear);   // the whole cell takes the tap
            tap.rectTransform.Fill();
            var button = tap.gameObject.AddComponent<Button>();
            button.transition = Selectable.Transition.None;
            button.targetGraphic = tap;
            int slot = i;
            button.onClick.AddListener(() => { if (!Clickable.ClickFollowsHold && cellItem[slot] >= 0) Tapped?.Invoke(cellItem[slot]); });
            var hold = tap.gameObject.AddComponent<Clickable>();   // a finger held on the card shows its details; lifting puts the old pick back
            hold.Held = () => { if (cellItem[slot] >= 0) Held?.Invoke(entries[cellItem[slot]].Code); };
            hold.HoldEnd = () => HoldEnd?.Invoke();
            BuildSleeve(i, tap.transform, cardX);
            var face = Ui.Image(cell, "Face", theme.panel, UiSprites.Solid(5));
            face.type = Image.Type.Sliced; face.raycastTarget = false;
            face.rectTransform.At(cardX, 0, layout.CardWidth, layout.CardHeight);
            cellFace[i] = face;
            cellMark[i] = owner.Label(face.transform, "Mark", "", 40 * k, Ui.WithAlpha(theme.text, 0.6f), theme.displayFont, TextAlignmentOptions.Center, new Rect(0, 0, layout.CardWidth, layout.CardHeight));
            var thumb = Ui.Image(face.transform, "Thumb", Color.white);
            thumb.raycastTarget = false; thumb.preserveAspect = false;
            thumb.rectTransform.Fill();
            cellThumb[i] = thumb;
            var select = Ui.Image(cell, "Selected", theme.focus, UiSprites.Ring(5));
            select.type = Image.Type.Sliced; select.raycastTarget = false;
            select.rectTransform.At(cardX - 2 * k, -2 * k, layout.CardWidth + 4 * k, layout.CardHeight + 4 * k);
            cellSelect[i] = select;

            var badge = owner.Pill(cell, "Badge", 28 * k);
            badge.rectTransform.At(cardX + 4 * k, 4 * k, 44 * k, 28 * k);
            cellBadge[i] = badge;
            cellCount[i] = owner.Label(badge.transform, "Text", "", 18 * k, theme.text, theme.labelFont, TextAlignmentOptions.Center, new Rect(0, 0, 44 * k, 28 * k));
            cellCount[i].rectTransform.Fill();
            // The minus (deck) or plus (vault) in the lower corner of the card: a plain square, not a menu button, so a screenful of them stays cheap.
            // Drawn small so it does not cover the card art; the tap area stays layout.ActionSize (48+) through raycastPadding, anchored to the card's corner.
            float size = layout.ActionSize, visual = Mathf.Min(size, 30 * k), pad = size - visual;
            var action = Ui.Image(cell, "Action", theme.raised, UiSprites.Solid(8));
            action.type = Image.Type.Sliced;
            action.rectTransform.At(cardX + layout.CardWidth - visual - 4 * k, layout.CardHeight - visual - 4 * k, visual, visual);
            action.raycastPadding = new Vector4(-pad / 2, -pad / 2, -pad / 2, -pad / 2);
            var press = action.gameObject.AddComponent<Button>();
            press.transition = Selectable.Transition.None;
            press.targetGraphic = action;
            press.onClick.AddListener(() => { if (cellItem[slot] >= 0) ActionTapped?.Invoke(cellItem[slot]); });
            var icon = Ui.Image(action.transform, "Icon", theme.text, theme.iconMinus);
            icon.raycastTarget = false; icon.preserveAspect = true;
            icon.rectTransform.anchorMin = new Vector2(0.2f, 0.2f); icon.rectTransform.anchorMax = new Vector2(0.8f, 0.8f);
            icon.rectTransform.offsetMin = icon.rectTransform.offsetMax = Vector2.zero;
            cellAction[i] = press; cellActionIcon[i] = icon;

            cellName[i] = owner.Label(cell, "Name", "", 14 * k, theme.text, theme.bodyBold, TextAlignmentOptions.TopLeft, new Rect(2 * k, layout.CardHeight + 4 * k, cw - 4 * k, layout.NameHeight), wrap: true);
            cellName[i].overflowMode = TextOverflowModes.Ellipsis;
            float statusHeight = cellHeight - (layout.CardHeight + 4 * k + layout.NameHeight);
            float pillHeight = Mathf.Min(statusHeight, Mathf.Max(12 * k, layout.MinText) * 1.3f);   // a line of the status text; the pill is as wide as its words
            var statusPill = owner.Pill(cell, "DecorStatusPill", pillHeight);
            statusPill.rectTransform.At(0, layout.CardHeight + 4 * k + layout.NameHeight, 10, pillHeight);
            cellStatusPill[i] = statusPill.rectTransform;
            statusPill.gameObject.SetActive(false);   // (shown when the cell has a status)
            cellStatus[i] = owner.Label(cell, "Status", "", 12 * k, theme.muted, theme.bodyFont, TextAlignmentOptions.TopLeft, new Rect(2 * k, layout.CardHeight + 4 * k + layout.NameHeight, cw - 4 * k, statusHeight), wrap: true);
            cellStatus[i].overflowMode = TextOverflowModes.Ellipsis;
            cell.gameObject.SetActive(false);
        }

        // The sleeve the card sits in: a rounded slot 4 units bigger than the card with a light rim along its top; for a deck card one or two more silhouettes peek
        // out behind it for two or three copies. They are children of the tap area, which is the first child of the cell, so they draw under the card and move no
        // sibling index. All static pictures: nothing here changes except which are on, when a cell is bound.
        private void BuildSleeve(int slot, Transform parent, float cardX)
        {
            float cw = layout.CardWidth, ch = layout.CardHeight, step = 4 * k;
            cellStack2[slot] = Silhouette(parent, "DecorStack2", theme.line, cardX + 2 * step, -2 * step - 2 * k, cw + 4 * k, ch + 4 * k);
            cellStack1[slot] = Silhouette(parent, "DecorStack1", theme.hover, cardX + step, -step - 2 * k, cw + 4 * k, ch + 4 * k);
            var sleeve = Silhouette(parent, "DecorSleeve", theme.raised, cardX - 2 * k, -2 * k, cw + 4 * k, ch + 4 * k);
            sleeve.enabled = true;
            Elevation.Rim(sleeve.rectTransform, 7);
        }

        private static Image Silhouette(Transform parent, string name, Color colour, float x, float y, float w, float h)
        {
            var image = Ui.Image(parent, name, colour, UiSprites.Solid(7));
            image.type = Image.Type.Sliced; image.raycastTarget = false;
            image.rectTransform.At(x, y, w, h);
            image.enabled = false;
            return image;
        }

        // ---- the list ----

        // The list to show; toTop: the grid goes back to the top (a filter changed), otherwise it keeps its place (an edit). The list is kept by reference: the caller
        // makes it again and calls Show again when it changes.
        public void Show(IReadOnlyList<DeckEntry> list, bool toTop)
        {
            entries = list;
            PlaceEntries();
            content.sizeDelta = new Vector2(0, Mathf.Max(viewHeight, contentHeight));
            float y = toTop ? 0 : Mathf.Clamp(content.anchoredPosition.y, 0, Mathf.Max(0, contentHeight - viewHeight));
            content.anchoredPosition = new Vector2(0, y);
            for (int i = 0; i < slots; i++) { cellItem[i] = -1; if (cellRoot[i].gameObject.activeSelf) cellRoot[i].gameObject.SetActive(false); }
            for (int i = 0; i < HeaderSlots; i++) { headerItem[i] = -1; if (headerRoot[i].gameObject.activeSelf) headerRoot[i].gameObject.SetActive(false); }
            emptyText.gameObject.SetActive(list.Count == 0);
            UpdateGrid();
        }

        // Row by row: a header takes a row of its own, cards fill rows left to right, a header ends the row before it.
        private void PlaceEntries()
        {
            xs.Clear(); ys.Clear(); rowOf.Clear(); columnOf.Clear(); headerOrdinal.Clear(); headerTitle.Clear(); headerNumber.Clear();
            int columns = layout.GridColumns, column = 0, row = -1, headers = 0;
            float y = 0;
            for (int i = 0; i < entries.Count; i++)
            {
                if (entries[i].IsHeader)
                {
                    if (column > 0) y += pitch;
                    row++; column = 0;
                    xs.Add(0); ys.Add(y); rowOf.Add(row); columnOf.Add(0); headerOrdinal.Add(headers++);
                    int cut = entries[i].Text.LastIndexOf("  ", StringComparison.Ordinal);   // "Monsters  20": the model puts the count after two spaces
                    headerTitle.Add(cut < 0 ? entries[i].Text : entries[i].Text.Substring(0, cut));
                    headerNumber.Add(cut < 0 ? "" : entries[i].Text.Substring(cut + 2));
                    y += layout.HeaderHeight;
                    continue;
                }
                headerTitle.Add(null); headerNumber.Add(null);
                if (column == columns) { y += pitch; column = 0; }
                if (column == 0) row++;
                xs.Add(layout.GridX + column * (layout.CellWidth + layout.CellGap)); ys.Add(y); rowOf.Add(row); columnOf.Add(column); headerOrdinal.Add(-1);
                column++;
            }
            contentHeight = column > 0 ? y + pitch : y;
        }

        // Puts the entries of the scroll position in the slots; a slot that already shows its entry is left alone.
        private void UpdateGrid()
        {
            int count = entries.Count;
            if (count == 0) return;
            float top = content.anchoredPosition.y, bottom = top + viewHeight;
            for (int i = FirstVisible(top); i < count && ys[i] < bottom; i++)
            {
                if (entries[i].IsHeader) BindHeader(i);
                else BindCell(i % slots, i);
            }
        }

        // The first entry whose row ends below the top of the window (the rows end in increasing order, so a binary search finds it).
        private int FirstVisible(float top)
        {
            int low = 0, high = entries.Count - 1, found = entries.Count;
            while (low <= high)
            {
                int mid = (low + high) / 2;
                float end = ys[mid] + (entries[mid].IsHeader ? layout.HeaderHeight : cellHeight);
                if (end > top) { found = mid; high = mid - 1; } else low = mid + 1;
            }
            return Mathf.Min(found, entries.Count - 1);
        }

        private void BindHeader(int index)
        {
            int slot = headerOrdinal[index] % HeaderSlots;
            if (headerItem[slot] == index) return;
            headerItem[slot] = index;
            var root = headerRoot[slot];
            root.anchoredPosition = new Vector2(0, -ys[index]);
            root.gameObject.SetActive(true);
            var title = headerText[slot];
            title.text = headerTitle[index];
            title.color = entries[index].IsVault ? theme.muted : theme.text;
            headerCount[slot].text = headerNumber[index];
            bool counted = headerNumber[index].Length > 0;
            headerPill[slot].gameObject.SetActive(counted);
            if (!counted) return;
            float pillWidth = Mathf.Max(headerPill[slot].sizeDelta.y, headerCount[slot].preferredWidth + 16 * k);
            headerPill[slot].anchoredPosition = new Vector2(title.rectTransform.anchoredPosition.x + title.preferredWidth + 10 * k, headerPill[slot].anchoredPosition.y);
            headerPill[slot].sizeDelta = new Vector2(pillWidth, headerPill[slot].sizeDelta.y);
        }

        private void BindCell(int slot, int index)
        {
            if (cellItem[slot] == index) return;
            var entry = entries[index];
            var card = owner.Model.Pool.CardOf(entry.Code);
            cellItem[slot] = index;
            cellRoot[slot].anchoredPosition = new Vector2(xs[index], -ys[index]);
            cellRoot[slot].gameObject.SetActive(true);
            cellFace[slot].color = owner.FaceColour(entry.Frame);
            var sprite = owner.PictureOf(card);
            cellThumb[slot].sprite = sprite;
            bool vault = entry.IsVault;
            cellThumb[slot].color = vault ? VaultTint : Color.white;
            cellThumb[slot].enabled = sprite != null;
            bool monster = card != null && card.IsMonster;
            cellMark[slot].text = DeckBuilderView.Marks[monster ? 0 : entry.Frame == CardFrame.Trap ? 2 : 1];
            cellMark[slot].enabled = sprite == null;
            cellName[slot].text = entry.Text;
            cellName[slot].color = vault ? theme.muted : theme.text;
            cellCount[slot].text = Counts[Mathf.Clamp(entry.Count, 0, 3)];
            cellBadge[slot].gameObject.SetActive(!vault && entry.Count > 0);
            cellStack1[slot].enabled = !vault && entry.Count >= 2;
            cellStack2[slot].enabled = !vault && entry.Count >= 3;
            cellActionIcon[slot].sprite = vault ? theme.iconPlus : theme.iconMinus;
            StyleCell(slot, entry);
        }

        // What an edit or a selection changes in a live cell: the status line, the plus of a vault card (dim when the card cannot be added) and the outline.
        private void StyleCell(int slot, DeckEntry entry)
        {
            string status = statusOf(entry);
            if (!ReferenceEquals(cellStatusShown[slot], status) && cellStatusShown[slot] != status)
            {
                cellStatusShown[slot] = status;
                cellStatus[slot].text = status;
                var pill = cellStatusPill[slot];
                bool any = status.Length > 0;
                if (pill.gameObject.activeSelf != any) pill.gameObject.SetActive(any);
                if (any) pill.sizeDelta = new Vector2(StatusPillWidth(status, cellStatus[slot]), pill.sizeDelta.y);
            }
            cellActionIcon[slot].color = !entry.IsVault || owner.Model.Edit.CanAdd(entry.Code).Length == 0 ? theme.text : theme.muted;
            bool on = entry.Code == selected;
            if (cellSelect[slot].enabled != on) cellSelect[slot].enabled = on;
        }

        // preferredWidth runs a text layout and makes garbage; the few distinct status lines are measured once.
        private string[] cellStatusShown;   // (what each status label shows: reading a TMP text back makes a copy)
        private readonly Dictionary<string, float> statusWidth = new Dictionary<string, float>();
        private float StatusPillWidth(string status, TextMeshProUGUI label)
        {
            if (!statusWidth.TryGetValue(status, out float width)) statusWidth[status] = width = Mathf.Min(layout.CellWidth - 2 * k, label.preferredWidth + 8 * k);
            return width;
        }

        public void SetSelected(string code)
        {
            selected = code;
            for (int i = 0; i < slots; i++)
            {
                if (cellItem[i] < 0 || cellItem[i] >= entries.Count) continue;
                bool on = entries[cellItem[i]].Code == code;
                if (cellSelect[i].enabled != on) cellSelect[i].enabled = on;
            }
        }

        // ---- finding and moving ----

        public int IndexOf(string code)
        {
            if (code == null) return -1;
            for (int i = 0; i < entries.Count; i++) if (!entries[i].IsHeader && entries[i].Code == code) return i;
            return -1;
        }

        // The cell that shows this entry, null when it is not in view.
        public RectTransform CellOf(int index)
        {
            if (index < 0 || index >= entries.Count || entries[index].IsHeader) return null;
            int slot = index % slots;
            return cellItem[slot] == index && cellRoot[slot].gameObject.activeSelf ? cellRoot[slot] : null;
        }

        public string StatusOf(int index) => CellOf(index) == null ? null : cellStatus[index % slots].text;
        public bool ShowsPicture(int index) => CellOf(index) != null && cellThumb[index % slots].enabled;
        public string BadgeOf(int index) => CellOf(index) == null ? null : cellBadge[index % slots].gameObject.activeSelf ? cellCount[index % slots].text : "";
        public bool IsSelectedCell(int index) => CellOf(index) != null && cellSelect[index % slots].enabled;
        public Button ActionOf(int index) => CellOf(index) == null ? null : cellAction[index % slots];
        public int FirstCard { get { for (int i = 0; i < entries.Count; i++) if (!entries[i].IsHeader) return i; return -1; } }

        public void SetScroll(float y)
        {
            content.anchoredPosition = new Vector2(0, Mathf.Clamp(y, 0, Mathf.Max(0, contentHeight - viewHeight)));
            UpdateGrid();
        }

        public void EnsureVisible(int index)
        {
            if (index < 0 || index >= entries.Count) return;
            float top = ys[index], bottom = top + (entries[index].IsHeader ? layout.HeaderHeight : cellHeight), y = content.anchoredPosition.y;
            if (top < y) y = top;
            else if (bottom > y + viewHeight) y = bottom - viewHeight;
            else return;
            SetScroll(y);
        }

        // The card a key moves to from this entry (-1 = from nowhere): across a row, to the row above or below at the same column, a page of rows, the ends.
        public int Step(int from, PoolKey key)
        {
            int first = FirstCard;
            if (first < 0) return -1;
            if (from < 0 || from >= entries.Count || entries[from].IsHeader) return first;
            int page = Mathf.Max(1, (int)(viewHeight / pitch));
            switch (key)
            {
                case PoolKey.Left: return Sideways(from, -1);
                case PoolKey.Right: return Sideways(from, 1);
                case PoolKey.Up: return Vertical(from, -1);
                case PoolKey.Down: return Vertical(from, 1);
                case PoolKey.PageUp: for (int i = 0; i < page; i++) from = Vertical(from, -1); return from;
                case PoolKey.PageDown: for (int i = 0; i < page; i++) from = Vertical(from, 1); return from;
                case PoolKey.Home: return first;
                case PoolKey.End: for (int i = entries.Count - 1; i >= 0; i--) if (!entries[i].IsHeader) return i; return first;
                default: return from;
            }
        }

        private int Sideways(int from, int direction)
        {
            for (int i = from + direction; i >= 0 && i < entries.Count; i += direction) if (!entries[i].IsHeader) return i;
            return from;
        }

        private int Vertical(int from, int direction)
        {
            int row = rowOf[from], column = columnOf[from], i = from + direction, n = entries.Count;
            while (i >= 0 && i < n && (entries[i].IsHeader || rowOf[i] == row)) i += direction;
            if (i < 0 || i >= n) return from;
            int target = rowOf[i], start = i, end = i;
            while (start > 0 && rowOf[start - 1] == target) start--;
            while (end + 1 < n && rowOf[end + 1] == target) end++;
            return start + Mathf.Min(column, end - start);
        }
    }
}

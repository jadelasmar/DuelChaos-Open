using System.Collections.Generic;
using System.Linq;
using DuelChaos.Engine;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DuelChaos.View
{
    // The Card Lab's picker (the test lab only): a small window that opens next to the zone you clicked. It lists the cards
    // that fit there (LabCards), with a search box and three filters (Attribute, Type, Stars: a click opens a drop-down list of the values). Pick a card, then press how it goes in:
    //   a Monster Zone:              Attack, Defense or Face-down (type the card's own ATK / DEF first for other numbers)
    //   a Spell & Trap or Field Zone: Face-up or Set
    //   a Deck:                      Hand, Graveyard or Deck top (of that player)
    // A click outside the window closes it. It only calls DuelEngine.Debug... methods, through DuelController.SendQuiet.
    public class LabPicker
    {
        private const float W = 380, H = 490, RowH = 32;

        private readonly DuelController duel;
        private readonly RectTransform screen, blocker, window, list, buttons, dropdownCover, dropdownList;
        private readonly TextMeshProUGUI title, hint;
        private readonly TMP_InputField search, atk, def;
        private readonly Dictionary<LabCards.Entry, Button> shown = new Dictionary<LabCards.Entry, Button>();
        private List<LabCards.Entry> entries = new List<LabCards.Entry>();
        private LabCards.Entry selected;
        private ZoneKind kind;
        private Seat seat;
        private int index;
        private readonly Filter attributeFilter = new Filter("Attribute"), typeFilter = new Filter("Type"), starsFilter = new Filter("Stars");

        // One filter: "Any" plus the values found among the cards that fit the place. A click on its button moves to the next value.
        private class Filter
        {
            public readonly string Name;
            public List<string> Values = new List<string>();
            public int Current;       // 0 = Any
            public Button Button;
            public Filter(string name) { Name = name; }
            public string Selected => Current == 0 ? null : Values[Current - 1];
            public bool Matches(string value) => Current == 0 || Values[Current - 1] == value;
        }

        // What the filters look at: a monster has its attribute, Type and Stars; a Spell or Trap has "Spell" / "Trap" as attribute and its own sort as Type.
        private static string AttributeOf(CardData data) => data.stats.category == "Monster" ? data.stats.attribute : data.stats.category;
        private static string TypeOf(CardData data) => data.stats.category == "Monster" ? data.stats.monster_type : data.stats.card_type;
        private static string StarsOf(CardData data) => data.stats.category == "Monster" && data.stats.level > 0 ? data.stats.level.ToString() : null;

        public bool IsOpen => window.gameObject.activeSelf;

        public LabPicker(RectTransform screen, DuelController controller)
        {
            this.screen = screen;
            duel = controller;
            var theme = Ui.Theme;

            // Behind the window, over the whole screen: an invisible cover. A click on it closes the picker and does not reach the board.
            blocker = Ui.Image(screen, "LabPickerBlocker", Color.clear).rectTransform.Fill();
            Ui.OnClick(blocker.gameObject, Close);

            window = Ui.Box(screen, "LabPicker", theme.panel, theme.focus).rectTransform.At(0, 0, W, H);
            Ui.OnClick(window.gameObject, () => { });   // clicks on the window stay in it
            title = Ui.Text(window, "Title", "", 17, theme.focus, theme.bodyBold);
            title.rectTransform.At(14, 10, W - 66, 26);
            var close = Ui.CloseButton(window, "LabPickerClose", Close);
            ((RectTransform)close.transform).At(W - 46, 8, 34, 30);

            search = Ui.Input(window, "LabPickerSearch", "search a card...", 16);
            ((RectTransform)search.transform).At(14, 44, W - 28, 36);
            search.onValueChanged.AddListener(_ => ApplySearch());
            // The filters: three buttons in a row under the search box.
            float third = (W - 28 - 16) / 3;
            var filters = new[] { attributeFilter, typeFilter, starsFilter };
            for (int i = 0; i < filters.Length; i++)
            {
                var filter = filters[i];
                filter.Button = Ui.Button(window, "LabFilter_" + filter.Name, filter.Name + ": Any", ButtonStyle.Secondary, () => OpenDropdown(filter), 13);
                ((RectTransform)filter.Button.transform).At(14 + i * (third + 8), 86, third, 28);
            }
            list = MakeList(14, 120, W - 28, 230);
            // The drop-down of a filter: a click-away cover over the window, and a scrolling list of the values under the filter's button (made when it opens).
            dropdownCover = Ui.Image(window, "LabDropdownCover", Color.clear).rectTransform.Fill();
            Ui.OnClick(dropdownCover.gameObject, CloseDropdown);
            dropdownList = MakeList(0, 0, third, 100, "LabDropdown");
            dropdownList.parent.GetComponent<Image>().color = theme.bg;
            CloseDropdown();

            float half = (W - 36) / 2;
            atk = Ui.Input(window, "LabPickerAtk", "own ATK (optional)", 15);
            ((RectTransform)atk.transform).At(14, 358, half, 32);
            def = Ui.Input(window, "LabPickerDef", "own DEF (optional)", 15);
            ((RectTransform)def.transform).At(22 + half, 358, half, 32);
            atk.contentType = def.contentType = TMP_InputField.ContentType.IntegerNumber;

            buttons = Ui.Rect(window, "Buttons").At(14, 398, W - 28, 40);   // "how it goes in": made again for each place
            hint = Ui.Text(window, "Hint", "", 14, theme.muted, theme.bodyFont);
            hint.rectTransform.At(14, 446, W - 28, 36);
            Close();
        }

        // Opens the window next to a zone of a player: kind / player / slot say where the card goes, zoneCentre is the zone's world position.
        public void Open(ZoneKind zone, Seat player, int slot, Vector3 zoneCentre, List<LabCards.Entry> cards)
        {
            kind = zone;
            seat = player;
            index = slot;
            entries = cards;
            selected = null;
            title.text = $"Add for {duel.SeatName(seat)}: {PlaceName()}";
            search.SetTextWithoutNotify("");
            atk.text = def.text = "";
            atk.gameObject.SetActive(kind == ZoneKind.Monster);
            def.gameObject.SetActive(kind == ZoneKind.Monster);
            MakeButtons();
            CloseDropdown();
            Fill();
            blocker.gameObject.SetActive(true);
            window.gameObject.SetActive(true);
            blocker.SetAsLastSibling();
            window.SetAsLastSibling();
            MoveNear(zoneCentre);
            search.ActivateInputField();   // type right away
        }

        public void Close()
        {
            blocker.gameObject.SetActive(false);
            window.gameObject.SetActive(false);
        }

        private string PlaceName()
        {
            switch (kind)
            {
                case ZoneKind.Monster: return "Monster Zone";
                case ZoneKind.SpellTrap: return "Spell & Trap Zone";
                case ZoneKind.Field: return "Field Zone";
                default: return "hand, Graveyard or Deck";
            }
        }

        // The window stands beside the zone (right of it when there is room, otherwise left), inside the screen.
        private void MoveNear(Vector3 zoneCentre)
        {
            Vector2 local = screen.InverseTransformPoint(zoneCentre);
            var area = screen.rect;
            float zoneX = local.x - area.xMin, zoneY = area.yMax - local.y;   // top-left based, y down: the way RectTransform.At places things
            float x = zoneX + 90 + W <= area.width - 8 ? zoneX + 90 : zoneX - 90 - W;
            x = Mathf.Clamp(x, 8, area.width - W - 8);
            float y = Mathf.Clamp(zoneY - H / 2, 8, area.height - H - 8);
            window.At(x, y, W, H);
        }

        // The "how it goes in" buttons of the place that was clicked.
        private void MakeButtons()
        {
            Ui.Clear(buttons);
            string[][] choices = kind == ZoneKind.Monster ? new[] { new[] { "Attack", "Attack" }, new[] { "Defense", "Defense" }, new[] { "Face-down", "FaceDown" } }
                               : kind == ZoneKind.Deck ? new[] { new[] { "Hand", "Hand" }, new[] { "Graveyard", "Graveyard" }, new[] { "Deck top", "DeckTop" } }
                               : new[] { new[] { "Face-up", "FaceUp" }, new[] { "Set", "Set" } };
            float w = (W - 28 - (choices.Length - 1) * 8) / choices.Length;
            for (int i = 0; i < choices.Length; i++)
            {
                string how = choices[i][1];
                var button = Ui.Button(buttons, "LabPlace_" + how, choices[i][0], ButtonStyle.Secondary, () => Place(how), 16);
                ((RectTransform)button.transform).At(i * (w + 8), 0, w, 40);
            }
        }

        // The rows of the cards that fit the place, made once when the picker opens.
        private void Fill()
        {
            Ui.Clear(list);
            shown.Clear();
            BuildFilters();
            foreach (var entry in entries)
            {
                if (!LabCards.Fits(entry, kind)) continue;
                var pick = entry;
                var button = Ui.Button(list, "LabPick_" + entry.Data.name, entry.Data.name,
                    entry == selected ? ButtonStyle.Primary : ButtonStyle.Secondary, () => Select(pick), 15).Height(RowH);
                var label = button.GetComponentInChildren<TextMeshProUGUI>();
                label.alignment = TextAlignmentOptions.Left;
                label.margin = new Vector4(10, 0, 0, 0);
                shown[entry] = button;
            }
            ApplySearch();
        }

        // The values of each filter come from the cards that fit this place (Stars sorted as numbers); all filters start at Any.
        private void BuildFilters()
        {
            var fitting = entries.Where(entry => LabCards.Fits(entry, kind)).Select(entry => entry.Data).ToList();
            attributeFilter.Values = fitting.Select(AttributeOf).Where(v => !string.IsNullOrEmpty(v)).Distinct().OrderBy(v => v).ToList();
            typeFilter.Values = fitting.Select(TypeOf).Where(v => !string.IsNullOrEmpty(v)).Distinct().OrderBy(v => v).ToList();
            starsFilter.Values = fitting.Select(StarsOf).Where(v => v != null).Distinct().OrderBy(int.Parse).ToList();
            foreach (var filter in new[] { attributeFilter, typeFilter, starsFilter })
            {
                filter.Current = 0;
                ShowFilter(filter);
            }
        }

        // Opens the list of values ("Any" first) under the filter's button; a click on a value picks it and closes the list.
        private void OpenDropdown(Filter filter)
        {
            Ui.Clear(dropdownList);
            var choices = new List<string> { "Any" };
            choices.AddRange(filter.Values);
            for (int i = 0; i < choices.Count; i++)
            {
                int value = i;
                var row = Ui.Button(dropdownList, "LabChoice_" + choices[i], choices[i], i == filter.Current ? ButtonStyle.Primary : ButtonStyle.Secondary,
                                    () => { filter.Current = value; ShowFilter(filter); CloseDropdown(); ApplySearch(); }, 14).Height(RowH - 4);
            }
            var button = (RectTransform)filter.Button.transform;
            float height = Mathf.Min(choices.Count * (RowH - 4 + 4) + 8, H - 122 - 8);   // as tall as its values, at most down to the window's bottom
            var viewport = (RectTransform)dropdownList.parent;
            viewport.At(button.anchoredPosition.x, button.anchoredPosition.y + button.rect.height + 2, button.rect.width, height);
            dropdownCover.gameObject.SetActive(true);
            viewport.gameObject.SetActive(true);
            dropdownCover.SetAsLastSibling();
            viewport.SetAsLastSibling();
        }

        private void CloseDropdown()
        {
            dropdownCover.gameObject.SetActive(false);
            dropdownList.parent.gameObject.SetActive(false);
        }

        // "Attribute: Any" / "Attribute: DARK"; a chosen filter is drawn highlighted so it is easy to see which ones are on.
        private void ShowFilter(Filter filter)
        {
            Ui.SetLabel(filter.Button, filter.Name + ": " + (filter.Selected ?? "Any"));
            Ui.Restyle(filter.Button, filter.Current == 0 ? ButtonStyle.Secondary : ButtonStyle.Primary);
        }

        // The search box and the filters: only the rows that match all of them stay visible.
        private void ApplySearch()
        {
            string text = search.text.Trim().ToLowerInvariant();
            int visible = 0;
            foreach (var row in shown)
            {
                var data = row.Key.Data;
                bool match = (text.Length == 0 || data.name.ToLowerInvariant().Contains(text))
                             && attributeFilter.Matches(AttributeOf(data)) && typeFilter.Matches(TypeOf(data)) && starsFilter.Matches(StarsOf(data));
                row.Value.gameObject.SetActive(match);
                if (match) visible++;
            }
            bool filtered = text.Length > 0 || attributeFilter.Current + typeFilter.Current + starsFilter.Current > 0;
            if (visible == 0) hint.text = filtered ? "No card matches the search and filters." : "No card fits here.";
            else if (selected == null) hint.text = "Pick a card, then how it goes in.";
        }

        private void Select(LabCards.Entry entry)
        {
            if (selected != null && shown.TryGetValue(selected, out var old)) Ui.Restyle(old, ButtonStyle.Secondary);
            selected = entry;
            if (shown.TryGetValue(entry, out var now)) Ui.Restyle(now, ButtonStyle.Primary);
            duel.ShowCardInViewer(CardFactory.FromData(entry.Data));
            hint.text = entry.Data.name + ": now press how it goes in.";
        }

        private void Place(string how)
        {
            if (selected == null) { hint.text = "Pick a card from the list first."; return; }
            if (!duel.CanUseLab) { hint.text = "Wait: the duel is busy (an effect or a question)."; return; }
            if ((kind == ZoneKind.Monster && seat.MonsterZones[index] != null) || (kind == ZoneKind.SpellTrap && seat.SpellTrapZones[index] != null))
            {
                hint.text = "That zone is taken now.";
                return;
            }

            int attack = Number(atk), defense = Number(def);
            var data = selected.Data;
            var player = seat;
            int slot = index;
            bool monsterZone = kind == ZoneKind.Monster;
            duel.SendQuiet(e =>
            {
                var card = CardFactory.FromData(data);
                if (monsterZone) e.DebugSetStats(card, attack, defense);
                switch (how)
                {
                    case "Attack": e.DebugPlace(card, player, Zone.MonsterZone, Position.FaceUpAttack, slot); break;
                    case "Defense": e.DebugPlace(card, player, Zone.MonsterZone, Position.FaceUpDefense, slot); break;
                    case "FaceDown": e.DebugPlace(card, player, Zone.MonsterZone, Position.FaceDownDefense, slot); break;
                    case "FaceUp": e.DebugPlace(card, player, Zone.SpellTrapZone, Position.FaceUpAttack, slot); break;   // (a Field Spell goes to its Field Zone)
                    case "Set": e.DebugPlace(card, player, Zone.SpellTrapZone, Position.FaceDownDefense, slot); break;
                    case "Hand": e.DebugPlace(card, player, Zone.Hand); break;
                    case "Graveyard": e.DebugPlace(card, player, Zone.Graveyard); break;
                    default: e.DebugPlace(card, player, Zone.Deck); break;   // the top of the Deck
                }
            });
            Close();
        }

        private static int Number(TMP_InputField field) => int.TryParse(field.text, out int value) ? value : -1;

        // A scrolling column: a viewport with a vertical layout inside.
        private RectTransform MakeList(float x, float y, float w, float h, string name = "LabPickerList")
        {
            var viewport = Ui.Image(window, name, Ui.Theme.Scrim(0.25f)).rectTransform.At(x, y, w, h);
            viewport.gameObject.AddComponent<RectMask2D>();
            var content = Ui.Rect(viewport, "Content");
            content.anchorMin = new Vector2(0, 1);
            content.anchorMax = new Vector2(1, 1);
            content.pivot = new Vector2(0.5f, 1);
            content.sizeDelta = Vector2.zero;
            var column = Ui.Column(content, 4);
            column.childForceExpandHeight = false;
            content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = viewport;
            scroll.content = content;
            scroll.horizontal = false;
            scroll.scrollSensitivity = 30;
            return content;
        }
    }
}

using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DuelChaos.View
{
    public enum PoolFocus { List, Search }

    // The filter bar: the search (name and effect text), "Showing n of m", Sort and Clear on one row; the kind chips, Level (several may be picked), Attribute,
    // Monster type and ATK under it. Every change goes to the model's one set of filters (CardPoolModel), which the deck and its vaults both pass through.
    public sealed partial class DeckBuilderView
    {
        private static readonly string[] ChipNames = { "All", "Monsters", "Spells", "Traps", "Fusion" };
        private static readonly string[] SortNames = { "Name", "Level", "ATK", "DEF" };
        private static readonly PoolSort[] Sorts = { PoolSort.Name, PoolSort.Level, PoolSort.Attack, PoolSort.Defense };

        private readonly LevelPicker levelPicker;
        private TMP_InputField search;
        private TextMeshProUGUI showing;
        private readonly Button[] chipButtons = new Button[5];
        private Button clearButton;
        private TextMeshProUGUI levelText, attributeText, typeText, attackText, sortText;

        private void BuildFilters()
        {
            search = Ui.Input(deckPanel, "SearchField", "Search cards", 15 * k);
            Place((RectTransform)search.transform, layout.Search);
            foreach (var text in search.GetComponentsInChildren<TextMeshProUGUI>(true)) text.fontSize = Mathf.Max(text.fontSize, layout.MinText);
            var magnifier = Ui.Image(search.transform, "SearchIcon", theme.muted, theme.iconSearch);   // (the picture says what the field is; the text starts after it)
            magnifier.raycastTarget = false;
            magnifier.rectTransform.anchorMin = magnifier.rectTransform.anchorMax = new Vector2(0, 0.5f);
            magnifier.rectTransform.pivot = new Vector2(0, 0.5f);
            magnifier.rectTransform.anchoredPosition = new Vector2(10 * k, 0);
            magnifier.rectTransform.sizeDelta = new Vector2(30 * k, 30 * k);
            search.textViewport.offsetMin = new Vector2(46 * k, search.textViewport.offsetMin.y);
            search.characterLimit = MaxSearchChars;
            search.onValueChanged.AddListener(OnSearch);

            showing = Label(deckPanel, "Showing", "", 14 * k, theme.muted, theme.bodyFont, TextAlignmentOptions.MidlineRight, layout.Showing);
            Dropdown("SortDropdown", layout.SortDrop, OpenSort, out sortText, theme.iconSort);
            clearButton = Btn(deckPanel, "ClearButton", "Clear", ButtonStyle.Ghost, layout.Clear, ClearFilters, 14);
            for (int i = 0; i < chipButtons.Length; i++)
            {
                var chip = (PoolChip)i;
                chipButtons[i] = ChipBtn(deckPanel, "Chip_" + ChipNames[i], ChipNames[i], ButtonStyle.Neutral, layout.Chips[i], () => SetChip(chip), 12);
            }
            Dropdown("LevelDropdown", layout.LevelDrop, OpenLevel, out levelText);
            Dropdown("AttributeDropdown", layout.AttributeDrop, OpenAttribute, out attributeText);
            Dropdown("TypeDropdown", layout.TypeDrop, OpenType, out typeText);
            Dropdown("AttackDropdown", layout.AttackDrop, OpenAttack, out attackText);
        }

        // A drop-down of the filter bar: a pill with its words and, at the right end, a chevron (or `icon` when it is there: the sort arrows).
        private void Dropdown(string name, Rect at, UnityEngine.Events.UnityAction open, out TextMeshProUGUI text, Sprite icon = null)
        {
            var button = ChipBtn(deckPanel, name, "", ButtonStyle.Neutral, at, open, 13);
            text = button.GetComponentInChildren<TextMeshProUGUI>();
            text.rectTransform.offsetMin = new Vector2(14 * k, 0); text.rectTransform.offsetMax = new Vector2(-24 * k, 0);
            text.alignment = TextAlignmentOptions.MidlineLeft;
            text.overflowMode = TextOverflowModes.Ellipsis;
            var chevron = Ui.Image(button.transform, "Chevron", theme.muted, icon != null ? icon : theme.iconChevron);
            chevron.raycastTarget = false;
            chevron.rectTransform.anchorMin = chevron.rectTransform.anchorMax = new Vector2(1, 0.5f);
            chevron.rectTransform.pivot = new Vector2(1, 0.5f);
            chevron.rectTransform.anchoredPosition = new Vector2(-4 * k, 0);
            chevron.rectTransform.sizeDelta = new Vector2(18 * k, 18 * k);
        }

        // The words and states of the bar (the filters themselves live in the model).
        private void RefreshFilters()
        {
            var pool = model.Pool;
            showing.text = $"Showing {model.ShownInDeck} of {model.DeckCards}";   // (the deck's cards; the vaults below them are not counted)
            for (int i = 0; i < chipButtons.Length; i++) Ui.Restyle(chipButtons[i], (int)pool.Chip == i ? ButtonStyle.ChipOn : ButtonStyle.Neutral);
            int levels = LevelsOn;
            levelText.text = levels == 0 ? "Level" : levels == 1 ? "Level " + FirstLevelOn : $"Levels ({levels})";
            attributeText.text = pool.Only(PoolFilter.Attribute) ?? "Attribute";
            typeText.text = pool.Only(PoolFilter.MonsterType) ?? "Type";
            attackText.text = pool.Only(PoolFilter.Attack) ?? "ATK";
            sortText.text = "Sort: " + SortNames[Array.IndexOf(Sorts, pool.Sort)];
            Ui.Restyle(clearButton, pool.AnyActive ? ButtonStyle.Ghost : ButtonStyle.GhostOff);
        }

        public int LevelsOn { get { int n = 0; foreach (var level in model.Pool.Options(PoolFilter.Level)) if (model.Pool.IsOn(PoolFilter.Level, level)) n++; return n; } }

        private string FirstLevelOn { get { foreach (var level in model.Pool.Options(PoolFilter.Level)) if (model.Pool.IsOn(PoolFilter.Level, level)) return level; return ""; } }

        // A search, a chip or a drop-down changed the one set of filters: both grids' lists are made again and the open one goes back to the top.
        private void AfterFilterChange()
        {
            model.Refilter();
            RefreshFilters();
            RefreshGrid(true);
        }

        private void OnSearch(string text)
        {
            model.Pool.Search = text;
            AfterFilterChange();
        }

        public void SetChip(PoolChip chip)
        {
            if (dialog.Kind != DeckModal.None) return;
            model.Pool.SetChip(chip);
            AfterFilterChange();
        }

        // Search and every filter off (the sort stays).
        public void ClearFilters()
        {
            if (dialog.Kind != DeckModal.None) return;
            model.Pool.Clear();
            search.SetTextWithoutNotify("");
            AfterFilterChange();
        }

        public void ToggleLevel(string level)
        {
            model.Pool.Toggle(PoolFilter.Level, level);
            AfterFilterChange();
        }

        public void OpenLevel()
        {
            if (dialog.Kind != DeckModal.None) return;
            if (levelPicker.IsOpen) { levelPicker.Close(); return; }
            dropdown.Close();
            levelPicker.Open(DeckRect(layout.LevelDrop), model.Pool.Options(PoolFilter.Level), level => model.Pool.IsOn(PoolFilter.Level, level), ToggleLevel,
                             layout.LevelCell, 6 * k, Mathf.Max(layout.ListFont * k, layout.MinText));
        }

        public void OpenAttribute() => OpenOptions(layout.AttributeDrop, "Any attribute", PoolFilter.Attribute, option => option);
        public void OpenType() => OpenOptions(layout.TypeDrop, "Any type", PoolFilter.MonsterType, option => option, 180 * k);
        public void OpenAttack() => OpenOptions(layout.AttackDrop, "Any ATK", PoolFilter.Attack, option => "ATK " + option, 160 * k);

        private void OpenOptions(Rect anchor, string any, PoolFilter group, Func<string, string> text, float minWidth = 0)
        {
            if (dialog.Kind != DeckModal.None) return;
            levelPicker.Close();
            if (dropdown.IsOpen) { dropdown.Close(); return; }
            var options = model.Pool.Options(group);
            var texts = new List<string> { any };
            foreach (var option in options) texts.Add(text(option));
            string only = model.Pool.Only(group);
            int selected = only == null ? 0 : 1 + IndexIn(options, only);
            dropdown.Open(DeckRect(anchor), texts, selected, index => { model.Pool.SetOnly(group, index == 0 ? null : options[index - 1]); AfterFilterChange(); },
                          Mathf.Max(layout.ListFont * k, layout.MinText), layout.ListRow * k, int.MaxValue, minWidth);
        }

        public void OpenSort()
        {
            if (dialog.Kind != DeckModal.None) return;
            levelPicker.Close();
            if (dropdown.IsOpen) { dropdown.Close(); return; }
            var texts = new List<string> { "Name", "Level (high first)", "ATK (high first)", "DEF (high first)" };
            dropdown.Open(DeckRect(layout.SortDrop), texts, Array.IndexOf(Sorts, model.Pool.Sort), index => { model.Pool.Sort = Sorts[index]; AfterFilterChange(); },
                          Mathf.Max(layout.ListFont * k, layout.MinText), layout.ListRow * k);
        }

        private static int IndexIn(IReadOnlyList<string> list, string value)
        {
            for (int i = 0; i < list.Count; i++) if (list[i] == value) return i;
            return 0;
        }

        // A rect inside the deck panel in the coordinates of the screen (where the drop-down layer lives).
        private Rect DeckRect(Rect inPanel) => new Rect(layout.DeckPanel.x + inPanel.x, layout.DeckPanel.y + inPanel.y, inPanel.width, inPanel.height);
    }
}

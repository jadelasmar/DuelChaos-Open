using System;
using System.Collections.Generic;
using DuelChaos.Engine;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DuelChaos.View
{
    // The pile browser: an overlay with every card of a pile in ONE row that scrolls from left to right: the Graveyard, the Banished cards and (your own only) the Fusion
    // Deck, each on its own tab (ShowTabs), or any list with a title (Show). The caller decides the order (newest first for a graveyard).
    // Hover a card = CardHovered (the card viewer on the left fills). Click outside the panel, or Close, to leave.
    // The backdrop covers the board only, so the card viewer stays visible and works.
    public enum PileTab { Graveyard, Banished, Fusion }

    public class PileView
    {
        private const float Margin = 12, TabGap = 8, CloseW = 140;

        // Copied from LayoutTuning when the browser is built (Fill runs on every open: it never reads the asset). The tabs look tabH high; on a phone a tap in a
        // tapH-unit column counts (like the gear button).
        private readonly float cardW, cardH, tabH, tapH;

        private readonly RectTransform root;
        public RectTransform Root => root;
        private readonly RectTransform content;
        private readonly ScrollRect scroll;
        private readonly TextMeshProUGUI title, empty;
        private readonly CardView cardPrefab;
        private readonly Button[] tabButtons = new Button[3];   // the tabs of ShowTabs, in PileTab order (hidden for a plain Show)
        private readonly IReadOnlyList<Card>[] tabCards = new IReadOnlyList<Card>[3];
        private readonly string[] tabNames = { "Graveyard", "Banished cards", "Fusion Deck" };
        private string tabOwner;
        private Color? tabColour;

        public Action<Card> CardHovered;   // the pointer is over a card of the pile

        public PileView(RectTransform screen, CardView cardPrefab, float left, float width)
        {
            this.cardPrefab = cardPrefab;
            var theme = Ui.Theme;
            var t = LayoutTuning.Current;
            cardW = t.prompts.pileCardWidth;
            cardH = t.prompts.pileCardHeight;
            tabH = t.prompts.pileTab;
            tapH = t.touch.tabHit;
            float gap = t.prompts.pileGap;

            float height = screen.rect.height;
            root = Ui.Image(screen, "PileOverlay", theme.Scrim(0.62f)).rectTransform.At(left, 0, width, height);
            Ui.OnClick(root.gameObject, Hide);   // a click outside the panel closes it

            // The panel never grows past the board: a phone's board is narrower than 1500 units.
            float panelW = Mathf.Min(t.prompts.pileWidth, width - 2 * Margin), panelH = Mathf.Min(t.prompts.pileHeight, height - 2 * Margin);
            LayoutTuning.Report("prompts.pileWidth", panelW);
            LayoutTuning.Report("prompts.pileHeight", panelH);
            var panel = Ui.Box(root, "PilePanel", theme.panel, theme.focus).rectTransform.At((width - panelW) / 2, (height - panelH) / 2, panelW, panelH);
            Ui.OnClick(panel.gameObject, () => { });   // clicks on the panel itself must not reach the backdrop behind it

            var close = Ui.Button(panel, "PileClose", "Close", ButtonStyle.Secondary, Hide).AsCancel(null);   // Hide plays the cancel sound itself
            ((RectTransform)close.transform).At(panelW - CloseW - 32, 20, CloseW, tabH);
            Pad(close);

            // Tabs (Jad, 2026-10-22): the Graveyard and the Banished cards of one player; the Banished counter in the top bar opens the second one. Your own Fusion Deck
            // (Stop 5) is a third tab. They are packed against the Close button; the title takes the room that is left.
            float titleRoom = panelW < 900 ? 100 : 160;   // (a phone board is narrow: the tabs keep a tap target, the title shrinks)
            float tabW = Mathf.Min(150, (panelW - CloseW - 32 - 32 - 16 - 3 * TabGap - titleRoom) / 3), x = panelW - CloseW - 32 - 16;
            for (int i = tabButtons.Length - 1; i >= 0; i--)
            {
                int index = i;
                x -= tabW;
                tabButtons[i] = Ui.Button(panel, "PileTab_" + (PileTab)i, TabLabel((PileTab)i), ButtonStyle.Secondary, () => SwitchTab((PileTab)index), 20);
                ((RectTransform)tabButtons[i].transform).At(x, 20, tabW, tabH);
                Pad(tabButtons[i]);
                tabButtons[i].gameObject.SetActive(false);
                x -= TabGap;
            }
            title = Ui.Text(panel, "PileTitle", "", 30, theme.text, theme.headingFont, TextAlignmentOptions.Left);
            title.rectTransform.At(32, 22, Mathf.Max(100, x - 32), 44);
            Ui.AutoSize(title, 18, 30);   // a long heading ("Teammate's Banished cards") shrinks instead of running into the tabs

            empty = Ui.Text(panel, "PileEmpty", "No cards here.", 24, theme.muted, theme.bodyFont, TextAlignmentOptions.Center);
            empty.rectTransform.At(32, 160, panelW - 64, 40);

            // One row: the cards sit side by side and the row scrolls left and right (drag, or the mouse wheel).
            var viewport = Ui.Image(panel, "PileViewport", Color.clear).rectTransform.At(32, 90, panelW - 64, panelH - 112);
            viewport.gameObject.AddComponent<RectMask2D>();
            content = Ui.Rect(viewport, "PileContent");
            content.anchorMin = new Vector2(0, 0);
            content.anchorMax = new Vector2(0, 1);
            content.pivot = new Vector2(0, 0.5f);
            content.sizeDelta = Vector2.zero;
            var row = content.gameObject.AddComponent<HorizontalLayoutGroup>();
            row.spacing = gap;
            row.padding = new RectOffset(4, 4, 4, 4);
            row.childAlignment = TextAnchor.MiddleLeft;
            row.childControlWidth = row.childControlHeight = false;
            row.childForceExpandWidth = row.childForceExpandHeight = false;
            content.gameObject.AddComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;

            scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = viewport;
            scroll.content = content;
            scroll.horizontal = true;
            scroll.vertical = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 40;

            root.gameObject.SetActive(false);
        }

        public bool IsOpen => root.gameObject.activeSelf;

        // Opens the overlay with the Graveyard and the Banished cards of one player on two tabs, starting on `start`. `fusionDeck` (only for the viewer's own seat:
        // its contents are secret) adds the third tab.
        public void ShowTabs(string owner, IReadOnlyList<Card> graveyard, IReadOnlyList<Card> banished, PileTab start, Color? headingColour = null, IReadOnlyList<Card> fusionDeck = null)
        {
            tabOwner = owner;
            tabCards[(int)PileTab.Graveyard] = graveyard;
            tabCards[(int)PileTab.Banished] = banished;
            tabCards[(int)PileTab.Fusion] = fusionDeck;
            tabColour = headingColour;
            SwitchTab(start);
        }

        private void SwitchTab(PileTab tab)
        {
            Fill(tabOwner + " " + tabNames[(int)tab], tabCards[(int)tab], tabColour);
            for (int i = 0; i < tabButtons.Length; i++)
            {
                tabButtons[i].gameObject.SetActive(tabCards[i] != null);
                Ui.Restyle(tabButtons[i], i == (int)tab ? ButtonStyle.Primary : ButtonStyle.Secondary);   // the open tab is filled
            }
        }

        private static string TabLabel(PileTab tab) => tab == PileTab.Fusion ? "Fusion" : tab == PileTab.Banished ? "Banished" : "Graveyard";

        // On a phone the tabs and Close take a tap in a tapH-unit column although they look tabH high.
        private void Pad(Button button)
        {
            if (HudView.Compact) button.targetGraphic.raycastPadding = new Vector4(0, -(tapH - tabH) / 2, 0, -(tapH - tabH) / 2);
        }

        // Opens the overlay with these cards, in this order (the first card is top left).
        public void Show(string heading, IReadOnlyList<Card> cards, Color? headingColour = null)
        {
            Fill(heading, cards, headingColour);
            foreach (var tab in tabButtons) tab.gameObject.SetActive(false);
        }

        private void Fill(string heading, IReadOnlyList<Card> cards, Color? headingColour)
        {
            title.color = headingColour ?? Ui.Theme.text;   // the colour of the side the pile belongs to
            for (int i = content.childCount - 1; i >= 0; i--)   // backwards: detaching a child changes the list
            {
                var old = content.GetChild(i);
                old.SetParent(null, false);
                Ui.Discard(old.gameObject);
            }

            title.text = $"{heading} ({cards.Count})";
            empty.gameObject.SetActive(cards.Count == 0);
            for (int i = 0; i < cards.Count; i++)
            {
                var card = cards[i];
                var cell = Ui.Image(content, "PileCard" + i, Color.clear).rectTransform;   // the cell: receives the pointer
                cell.sizeDelta = new Vector2(cardW, cardH);
                var view = UnityEngine.Object.Instantiate(cardPrefab, cell);
                var rt = (RectTransform)view.transform;
                rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
                rt.anchoredPosition = Vector2.zero;
                rt.localScale = Vector3.one * (cardW / 300f);
                view.Show(card, true);
                view.SetState(CardState.Normal);
                foreach (var graphic in view.GetComponentsInChildren<Graphic>()) graphic.raycastTarget = false;
                cell.GetComponent<Image>().raycastTarget = true;
                var clicker = cell.gameObject.AddComponent<Clickable>();
                clicker.Inspect = true;
                clicker.HoverStart = () => CardHovered?.Invoke(card);
            }

            content.anchoredPosition = Vector2.zero;   // back to the newest card (the left end)
            root.gameObject.SetActive(true);
        }

        // The player closes it (Close, a click outside): cancel sound.
        public void Hide()
        {
            if (IsOpen) AudioLibrary.Play(AudioEvents.Cancel);
            root.gameObject.SetActive(false);
        }

        // Closed by the game (a hot-seat hand-over): silent.
        public void HideSilently() => root.gameObject.SetActive(false);
    }
}

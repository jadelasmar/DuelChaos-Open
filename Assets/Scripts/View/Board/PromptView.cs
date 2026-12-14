using System;
using System.Collections.Generic;
using System.Linq;
using DuelChaos.Engine;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DuelChaos.View
{
    // Everything that sits on top of the board (Docs/mockups/prompts.png):
    // the prompt dialog, and the end screen.
    // Answers go straight to the engine's Answer... methods through "send"; the engine checks them.
    public partial class PromptView
    {
        // The design sizes come from LayoutTuning (read when a prompt is placed, never per frame).
        private static LayoutTuning.PromptGroup Sizes => LayoutTuning.Current.prompts;
        private static float DockedWidth => Sizes.dockedWidth;   // the chain window sits at the bottom of the board, above your hand
        private static float SmallWidth => Sizes.smallWidth;     // a small question (Yes / No, an option, a position) sits in a box this wide, next to the card that asked
        private static float BarW => Sizes.barWidth;
        private static float BarH => Sizes.barHeight;
        private static float BarMargin => Sizes.barMargin;
        private static float DrawerMaxH => Sizes.drawerMaxHeight;
        private static float DrawerFraction => Sizes.drawerFraction;   // the drawer is a share of the screen height, never taller than DrawerMaxH
        private static float OptionRow => Sizes.optionRow;
        private const float CloseSeconds = 0.15f;   // the prompt fades out this fast the moment a choice is made, BEFORE any effect plays
        private readonly float longPressPeek = LayoutTuning.Current.touch.longPressSeconds;   // copied: Tick reads it every frame
        private const float PeekClearance = 88;   // the Peek button of a box: 76 wide, 10 from the corner, and 2 to spare

        public Action<Card> CardHovered;

        // How a player is named in a question ("Player 1 decides.", the buttons of a "choose a player" question). DuelController sets it; the default is
        // the 1v1 name.
        public Func<Seat, string> SeatName = seat => "Player " + (seat.Team.Index + 1);

        private readonly RectTransform root, dialog, content, endScreen;
        private readonly RectTransform bar, drawer, drawerContent;   // the slim bar (choose on the board) and the drawer (choose from a pile)
        private readonly CanvasGroup dialogGroup, barGroup, drawerGroup;
        private readonly TextMeshProUGUI barText, barCount, drawerTitle, drawerCount;
        private readonly Button barConfirm, barCancel, drawerConfirm, drawerCancel, barMuteCards, barMuteAll;   // the last two: only on a response window
        private readonly Func<Card, RectTransform> locate;   // the board picture of a card (a small question is placed next to it); may return null
        private readonly float boardLeft, boardWidth;
        private bool closing;
        private float closingStart, barPressedAt = -1;
        private bool peekButton;
        private readonly Image timerBar;
        private readonly CardView cardPrefab;
        private readonly Action<Action<IDuelActions>> send;   // runs an engine call, shows a toast if it is refused
        private readonly TextMeshProUGUI endTitle, endReason;
        private readonly VerticalLayoutGroup column;
        private readonly float boardCentre;   // 0..1 across the screen

        private Prompt prompt;
        private readonly List<int> picked = new List<int>();
        private Func<Card, bool> canSee;

        private UiTheme Theme => Ui.Theme;

        public bool IsOpen => dialog.gameObject.activeSelf || bar.gameObject.activeSelf || drawer.gameObject.activeSelf;
        public bool IsClosing => closing;            // fading out after a choice: the effects wait for it
        public Prompt Current => prompt;             // the question that is on screen (null while it fades out)
        public bool IsBarPick => prompt != null && bar.gameObject.activeSelf;   // choosing on the board: the other cards are dimmed a little
        private Prompt lastDecidePrompt;   // the response prompt that already played the decide sound

        public Func<float> CentreLine;   // the board's centre line from the top of the root (DuelController sets it): where the bar goes when it must not cover your hand

        public PromptView(RectTransform parent, CardView cardPrefab, Action<Action<IDuelActions>> send, float boardLeft, float boardWidth, Func<Card, RectTransform> locate = null)
        {
            this.cardPrefab = cardPrefab;
            this.send = send;
            this.locate = locate;
            this.boardLeft = boardLeft;
            this.boardWidth = boardWidth;
            root = Ui.Rect(parent, "Overlays").Fill();

            // Dialog: centred over the board. The dim layer lets clicks through so board cards can still be picked.
            var dim = Ui.Image(root, "Dim", Theme.Scrim(0.45f));
            dim.rectTransform.At(boardLeft, 0, boardWidth, parent.rect.height);
            dim.raycastTarget = false;
            dialog = Ui.Box(root, "PromptDialog", Theme.panel, Theme.critical, PanelKind.Glass, 0, 1.35f).rectTransform;
            boardCentre = (boardLeft + boardWidth / 2) / parent.rect.width;
            dialog.sizeDelta = new Vector2(SmallWidth, 300);
            content = Ui.Rect(dialog, "Content").Fill();
            column = Ui.Column(content, 14);
            PlaceDialog(docked: false);
            var fitter = dialog.gameObject.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            // The fitter needs the layout on the dialog itself: forward the content's preferred size.
            var dialogLayout = dialog.gameObject.AddComponent<VerticalLayoutGroup>();
            dialogLayout.childControlHeight = dialogLayout.childControlWidth = true;
            dialogLayout.childForceExpandHeight = false;
            dialog.Find("Fill").gameObject.AddComponent<LayoutElement>().ignoreLayout = true;   // the box's fill stays stretched

            // Timer bar along the bottom edge (full when the prompt has no time limit).
            var timerBack = Ui.Image(dialog, "TimerBack", Theme.raised);
            timerBack.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            timerBack.rectTransform.anchorMin = new Vector2(0, 0);
            timerBack.rectTransform.anchorMax = new Vector2(1, 0);
            timerBack.rectTransform.pivot = new Vector2(0.5f, 0);
            timerBack.rectTransform.sizeDelta = new Vector2(-4, 6);
            timerBack.rectTransform.anchoredPosition = new Vector2(0, 2);
            timerBar = Ui.Image(timerBack.transform, "Timer", Theme.focus);
            timerBar.rectTransform.Fill();
            dim.transform.SetSiblingIndex(0);
            dialog.gameObject.SetActive(false);
            dim.gameObject.SetActive(false);
            dimLayer = dim.gameObject;
            dialogGroup = dialog.gameObject.AddComponent<CanvasGroup>();

            // The slim bar for choosing cards that lie on the board (targets, tributes, discards from your hand): the cards are picked directly on the
            // board, the bar only says what to choose. It sits above the top row of zones, so it covers no zone.
            bar = Ui.Box(root, "PromptBar", Theme.panel, Theme.critical, PanelKind.Glass, 0, 1.35f).rectTransform.At(boardLeft + (boardWidth - BarW) / 2, 4, BarW, BarH);
            barGroup = bar.gameObject.AddComponent<CanvasGroup>();
            barText = Ui.Text(bar, "BarText", "", 28, Theme.text, Theme.bodyBold, TextAlignmentOptions.Left);
            barText.rectTransform.At(22, 14, 630, 44);
            Ui.AutoSize(barText, 18, 28);   // a long question shrinks instead of running into the count
            barCount = Ui.Text(bar, "BarCount", "", 26, Theme.focus, Theme.bodyBold, TextAlignmentOptions.Right);
            barCount.rectTransform.At(650, 14, 110, 44);
            barCancel = Ui.Button(bar, "Cancel", "Cancel", ButtonStyle.Secondary, () => send(e => e.CancelPrompt())).AsCancel();
            ((RectTransform)barCancel.transform).At(772, 12, 104, 48);
            barConfirm = Ui.Button(bar, "Confirm", "Confirm", ButtonStyle.Primary, () => send(e => e.AnswerCards(picked.ToArray())));
            ((RectTransform)barConfirm.transform).At(886, 12, 112, 48);
            ((RectTransform)MakePeek(bar).transform).At(1008, 12, 84, 48);
            // A response window can be turned off (Jad, 2026-10-22): for the cards it offers, or for every card. Both answer "pass" at once.
            barMuteCards = Ui.Button(bar, "MuteCards", "Don't ask for these", ButtonStyle.Secondary, MuteTheseCards, 16);
            ((RectTransform)barMuteCards.transform).At(556, 12, 190, 48);
            barMuteAll = Ui.Button(bar, "MuteAll", "Never ask", ButtonStyle.Secondary, MuteAll, 16);
            ((RectTransform)barMuteAll.transform).At(754, 12, 130, 48);
            var barPress = bar.gameObject.AddComponent<Clickable>();   // a long press on the bar itself also peeks
            barPress.PressStart = () => barPressedAt = Time.unscaledTime;
            barPress.PressEnd = () => barPressedAt = -1;
            bar.gameObject.SetActive(false);

            // The drawer for choosing from a pile you can not see on the board (Graveyard, Deck, banished cards...): docked to the bottom edge, at most 35% of the
            // screen high, one row of cards that scrolls sideways, a little see-through so the board stays visible above it.
            var drawerFill = Theme.panel;
            drawerFill.a = 0.92f;
            drawer = Ui.Box(root, "PromptDrawer", drawerFill, Theme.critical, PanelKind.Glass, 0, 1.35f).rectTransform;
            drawerGroup = drawer.gameObject.AddComponent<CanvasGroup>();
            drawerTitle = Ui.Text(drawer, "DrawerTitle", "", 22, Theme.text, Theme.headingFont, TextAlignmentOptions.Left);
            drawerCount = Ui.Text(drawer, "DrawerCount", "", 20, Theme.focus, Theme.bodyBold, TextAlignmentOptions.Right);
            drawerCancel = Ui.Button(drawer, "Cancel", "Cancel", ButtonStyle.Secondary, () => send(e => e.CancelPrompt())).AsCancel();
            drawerConfirm = Ui.Button(drawer, "Confirm", "Confirm", ButtonStyle.Primary, () => send(e => e.AnswerCards(picked.ToArray())));
            MakePeek(drawer);
            var viewport = Ui.Image(drawer, "DrawerViewport", Color.clear).rectTransform;
            viewport.gameObject.AddComponent<RectMask2D>();
            drawerContent = Ui.Rect(viewport, "DrawerContent");
            drawerContent.anchorMin = new Vector2(0, 0);
            drawerContent.anchorMax = new Vector2(0, 1);
            drawerContent.pivot = new Vector2(0, 0.5f);
            drawerContent.sizeDelta = Vector2.zero;
            var drawerRow = drawerContent.gameObject.AddComponent<HorizontalLayoutGroup>();
            drawerRow.spacing = 34;
            drawerRow.padding = new RectOffset(4, 4, 2, 2);
            drawerRow.childAlignment = TextAnchor.UpperLeft;
            drawerRow.childControlWidth = drawerRow.childControlHeight = false;
            drawerRow.childForceExpandWidth = drawerRow.childForceExpandHeight = false;
            drawerContent.gameObject.AddComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            var scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = viewport;
            scroll.content = drawerContent;
            scroll.horizontal = true;
            scroll.vertical = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 40;
            drawer.gameObject.SetActive(false);

            var size = MenuLayout.Current;
            float width = 2 * size.ButtonWidth + size.ColumnGap, titleH = size.LineHeight(size.Title);

            // End screen: the board stays visible but dimmed, with the result in a glass panel in the middle of the safe area.
            endScreen = Ui.Image(root, "EndScreen", new Color(Theme.bg.r, Theme.bg.g, Theme.bg.b, 0.8f)).rectTransform.Fill();
            float reasonH = 2 * size.LineHeight(size.Body);
            var endBox = size.Column(endScreen, width, titleH + reasonH + 2 * size.Gap + size.ButtonHeight, "Centre");
            endPanel = (RectTransform)endBox.parent;
            endTitle = Ui.Text(endBox, "Title", "", size.Title, Theme.text, Theme.headingFont, TextAlignmentOptions.Center);
            endTitle.rectTransform.At(0, 0, width, titleH);
            // The result is a hero banner: a chamfered bar (banners keep the cut) behind the title, in the rift light's edge. Decor: it takes no pointer and moves no rect.
            var hero = Ui.Box(endBox, "DecorHeroBanner", Theme.bannerFill, Theme.critical, PanelKind.Glass, 0, 0, chamfer: true);
            hero.raycastTarget = false;
            hero.rectTransform.At(-size.Gap, -size.Gap / 2, width + 2 * size.Gap, titleH + size.Gap);
            hero.transform.SetAsFirstSibling();
            endReason = Ui.Text(endBox, "Reason", "", size.Body, Theme.muted, Theme.labelFont, TextAlignmentOptions.Center);
            endReason.rectTransform.At(0, titleH, width, reasonH);
            EndButton = Ui.Button(endBox, "NewDuelButton", "New duel", ButtonStyle.Primary, null, size.ButtonLabel);
            endButtonY = titleH + reasonH + 2 * size.Gap;
            endButtonX = (width - size.ButtonWidth) / 2;
            endLeaveX = size.ButtonWidth + size.ColumnGap;
            ((RectTransform)EndButton.transform).At(endButtonX, endButtonY, size.ButtonWidth, size.ButtonHeight);
            LeaveButton = Ui.Button(endBox, "LeaveButton", "Leave", ButtonStyle.Neutral, null, size.ButtonLabel).AsCancel();
            ((RectTransform)LeaveButton.transform).At(endLeaveX, endButtonY, size.ButtonWidth, size.ButtonHeight);
            LeaveButton.gameObject.SetActive(false);
            endScreen.gameObject.SetActive(false);
        }

        private readonly RectTransform endPanel;   // the glass panel of the end screen (it comes in with the screen fade)

        private readonly GameObject dimLayer;
        public Button EndButton { get; }
        public Button LeaveButton { get; }   // a LAN or online duel: "Play again" and "Leave" (a hot-seat duel has the one "New duel" button)
        private readonly float endButtonY, endButtonX, endLeaveX;

        // A LAN or online duel ends with two buttons: Play again (back to the room, same session) on the left, Leave on the right.
        public void SetNetworkEnd(bool network)
        {
            Ui.SetLabel(EndButton, network ? "Play again" : "New duel");
            var size = MenuLayout.Current;
            ((RectTransform)EndButton.transform).At(network ? 0 : endButtonX, endButtonY, size.ButtonWidth, size.ButtonHeight);
            LeaveButton.gameObject.SetActive(network);
        }

        // ---------------- Prompt dialog ----------------

        // Normal prompts sit in the middle of the board. The chain window is "docked": narrow, at the bottom centre
        // above your hand, growing upward, so the cards that can respond stay visible.
        private void PlaceDialog(bool docked)
        {
            float x = boardCentre;
            dialog.anchorMin = dialog.anchorMax = new Vector2(x, docked ? 0 : 0.5f);
            dialog.pivot = new Vector2(0.5f, docked ? 0 : 0.5f);
            dialog.anchoredPosition = new Vector2(0, docked ? 150 : 0);
            dialog.sizeDelta = new Vector2(docked ? DockedWidth : SmallWidth, dialog.sizeDelta.y);
            int side = docked ? 18 : 28;
            column.padding = new RectOffset(side, side, 24, 30);
        }

        // chainWindow: the prompt is "respond to the chain?" (a ChooseCards prompt before the chain resolves).
        // Where the question appears depends on what it asks:
        //   cards on the board (targets, tributes, discards from your hand) -> the slim bar at the top, you pick on the board;
        //   cards in a Graveyard / Deck / banished pile, or mixed -> the drawer at the bottom edge;
        //   Yes / No, an option, a position -> a small box next to the card that asked;
        //   the chain window -> the docked window above your hand.
        public void Show(Prompt newPrompt, IDuelState engine, bool chainWindow, Func<Card, bool> canSee)
        {
            if (newPrompt == prompt && IsOpen && !closing) return;   // already showing it; keep the picks
            HideNow();   // a question that was still fading out gives way to the new one
            prompt = newPrompt;
            // A response window (chain response now; the after-summon and after-attack windows set IsResponse too): the decide sound plays when it is
            // actually shown to a player, once per prompt. A window skipped because nobody has a usable card never becomes a prompt.
            if (prompt.IsResponse && prompt != lastDecidePrompt)
            {
                lastDecidePrompt = prompt;
                AudioLibrary.Play(AudioEvents.Decide);
            }
            this.canSee = canSee;
            picked.Clear();
            pickRow = null;
            peekButton = false;
            barPressedAt = -1;
            isChainWindow = chainWindow && prompt.Type == PromptType.ChooseCards;
            Ui.Clear(content);
            dimLayer.SetActive(false);   // the board is never covered or darkened

            if (prompt.Type == PromptType.ChooseZones) { BuildZoneBar(); return; }   // the zones are chosen on the board (PromptView.Zones.cs)
            if (prompt.Type == PromptType.ChooseCards && !chainWindow)
            {
                if (UsesDrawer()) BuildDrawer();
                else BuildBar();
                return;
            }

            if (isChainWindow) PlaceDialog(docked: true);
            else { dialog.sizeDelta = new Vector2(SmallWidth, dialog.sizeDelta.y); }
            dialog.gameObject.SetActive(true);
            switch (prompt.Type)
            {
                case PromptType.YesNo: BuildYesNo(); break;
                case PromptType.ChooseOption: if (prompt.IsLook) BuildLook(); else BuildOptions(); break;
                case PromptType.ChoosePosition: BuildPosition(); break;
                default: BuildChainWindow(engine); break;
            }
            // A Peek button in the corner of the box (it hides the box while held).
            var peek = MakePeek(dialog);
            peek.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            var peekRt = (RectTransform)peek.transform;
            peekRt.anchorMin = peekRt.anchorMax = peekRt.pivot = new Vector2(1, 1);
            peekRt.sizeDelta = new Vector2(76, 34);
            peekRt.anchoredPosition = new Vector2(-10, -10);
            if (!isChainWindow) PlaceSmall();
        }

        // Everything off at once (a new question, the end of the duel).
        public void Hide() => HideNow();

        private void HideNow()
        {
            prompt = null;
            closing = false;
            peekButton = false;
            barPressedAt = -1;
            dialog.gameObject.SetActive(false);
            bar.gameObject.SetActive(false);
            drawer.gameObject.SetActive(false);
            dimLayer.SetActive(false);
            dialogGroup.alpha = barGroup.alpha = drawerGroup.alpha = 1;
            dialogGroup.blocksRaycasts = barGroup.blocksRaycasts = drawerGroup.blocksRaycasts = true;
        }

        // The engine has moved on (a choice was made): fade out fast. The duel waits for IsClosing, so nothing of the effect plays while the question is still there.
        public void CloseFast()
        {
            if (!IsOpen || closing) return;
            closing = true;
            closingStart = Time.unscaledTime;
            prompt = null;
        }

        public void Tick()
        {
            if (!IsOpen) return;
            if (closing)
            {
                float t = (Time.unscaledTime - closingStart) / CloseSeconds;
                if (t >= 1) { HideNow(); return; }
                SetGroups(1 - t, false);
                return;
            }

            // Peek: the question is hidden while the Peek button is held, Space is held, or the bar is pressed for a moment, so the board can be looked at.
            bool typing = nameSearch != null && nameSearch.isFocused;   // a space typed in the name search is not a peek
            bool space = !typing && UnityEngine.InputSystem.Keyboard.current != null && UnityEngine.InputSystem.Keyboard.current.spaceKey.isPressed;
            bool longPress = barPressedAt >= 0 && Time.unscaledTime - barPressedAt > longPressPeek;
            bool hidden = peekButton || space || longPress;
            SetGroups(hidden ? 0 : 1, !(hidden && space && !peekButton));   // with Space only, clicks pass through to the board
        }

        private void SetGroups(float alpha, bool blocks)
        {
            foreach (var group in new[] { dialogGroup, barGroup, drawerGroup })
            {
                group.alpha = alpha;
                group.blocksRaycasts = blocks;
            }
        }

        private Button MakePeek(RectTransform parent)
        {
            var button = Ui.Button(parent, "PeekButton", "Peek", ButtonStyle.Secondary, () => { });
            var press = button.gameObject.AddComponent<Clickable>();
            press.PressStart = () => peekButton = true;
            press.PressEnd = () => peekButton = false;
            return button;
        }

        // The part of the board where a question may appear: the board area, inside the safe area (phones: notch, rounded corners). Coordinates of "root".
        // The root is already the safe area, so no inset is cut again.
        private Rect BoardArea() => SafeLayout.BoardArea(root.rect, boardLeft, boardWidth);

        // A small question sits next to the card that caused it (on the other half of the board, so it never covers that card); without a card it
        // stands above your hand. It always stays inside the board area and the safe area.
        private void PlaceSmall()
        {
            LayoutRebuilder.ForceRebuildLayoutImmediate(dialog);
            Vector2 size = dialog.rect.size;
            dialog.anchorMin = dialog.anchorMax = dialog.pivot = new Vector2(0.5f, 0.5f);
            var area = BoardArea();
            var source = prompt.Source != null && locate != null ? locate(prompt.Source) : null;
            Vector2 at;
            if (source != null)
            {
                var corners = new Vector3[4];
                source.GetWorldCorners(corners);
                Vector2 low = root.InverseTransformPoint(corners[0]), high = root.InverseTransformPoint(corners[2]);
                Vector2 centre = (low + high) / 2;
                float y = centre.y > area.center.y ? low.y - 16 - size.y / 2 : high.y + 16 + size.y / 2;
                at = new Vector2(centre.x, y);
            }
            else at = new Vector2(area.center.x, area.yMin + size.y / 2 + 150);
            at.x = Mathf.Clamp(at.x, area.xMin + size.x / 2, area.xMax - size.x / 2);
            at.y = Mathf.Clamp(at.y, area.yMin + size.y / 2, area.yMax - size.y / 2);
            at.y = Mathf.Min(at.y, area.yMax - size.y / 2 - (HudView.PhaseBarY + HudView.PhaseBarHeight + 8));   // (not over the phase buttons)
            dialog.localPosition = new Vector3(at.x, at.y, 0);
        }

        // Cards the board should highlight for this prompt, and which of them are picked.
        public IReadOnlyList<Card> PromptCards => prompt != null && prompt.Type == PromptType.ChooseCards ? prompt.Cards : null;
        public bool IsPicked(Card card) => prompt?.Cards != null && picked.Any(i => prompt.Cards[i] == card);

        // A board card was clicked while this prompt is open.
        public void BoardCardClicked(Card card)
        {
            if (prompt?.Type != PromptType.ChooseCards) return;
            int index = IndexOf(prompt.Cards, card);
            if (index < 0) return;
            if (isChainWindow)
                send(e => e.AnswerCards(index));   // chain window: tapping a card responds with it
            else
                Toggle(index);
        }

        private void BuildYesNo()
        {
            Title(prompt.Text);
            Subtitle($"{SeatName(prompt.Seat)} decides.");
            var row = Row(64);
            RowButton(row, "Yes", ButtonStyle.Primary, () => send(e => e.AnswerYesNo(true)));
            RowButton(row, "No", ButtonStyle.Secondary, () => send(e => e.AnswerYesNo(false))).AsCancel();
        }

        // A short list of options is a column of buttons. A long one (a name declaration: every card name) gets a search field and shows only the first
        // few names that match what was typed, so the box stays small.
        private const int ShownOptions = 6;
        private TMP_InputField nameSearch;   // the search field of a long list (null when there is none): Space types a space there instead of peeking

        private void BuildOptions()
        {
            Title(prompt.Text);
            nameSearch = null;
            if (prompt.Options.Count <= ShownOptions)
            {
                Subtitle(Decider() + (prompt.Seats != null ? "Choose a player." : "Pick what happens."));
                for (int i = 0; i < prompt.Options.Count; i++)
                    OptionButton(content, i);
                return;
            }

            // A card name is a big decision (it can not be taken back), so it takes two steps: the first tap SELECTS a name and shows
            // that card in the card viewer on the left; the "Declare" button then answers. (Works with a tap alone; no hover needed.)
            Subtitle("Type a few letters of the name, tap it to see the card, then declare it.");
            nameSearch = Ui.Input(content, "NameSearch", "search a card name...");
            nameSearch.Height(52);
            var matches = Ui.Rect(content, "Matches");
            Ui.Column(matches, 8);
            selectedOption = -1;
            declareButton = Ui.Button(content, "DeclareButton", "Declare", ButtonStyle.Primary, () =>
            {
                int chosen = selectedOption;
                if (chosen >= 0) send(e => e.AnswerOption(chosen));
            }, 22).Height(OptionRow);
            declareButton.interactable = false;
            void ShowMatches()
            {
                Ui.Clear(matches);
                string typed = nameSearch.text.Trim();
                int shown = 0;
                for (int i = 0; i < prompt.Options.Count && shown < ShownOptions; i++)
                    if (prompt.Options[i].IndexOf(typed, StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        int option = i;   // a copy: a lambda inside a "for" would otherwise see the loop variable's last value
                        OptionButton(matches, option, () => SelectName(ShowMatches, option));
                        shown++;
                    }
                if (shown == 0)
                    Ui.Text(matches, "NoMatch", "No card has that name.", 19, Theme.muted, Theme.bodyFont).Height(40);
            }
            nameSearch.onValueChanged.AddListener(_ => ShowMatches());
            ShowMatches();
        }

        private int selectedOption = -1;   // the name tapped in the long list, not yet declared (-1 = none)
        private Button declareButton;
        public Action<Card> NamePreview;   // the card of the tapped name: the card viewer shows it

        private void SelectName(Action redrawList, int index)
        {
            selectedOption = index;
            declareButton.interactable = true;
            var data = CardDatabase.Find(prompt.Options[index]);
            if (data != null) NamePreview?.Invoke(CardFactory.FromData(data));
            redrawList();   // the tapped name is drawn highlighted
        }

        // The text of an option. A "choose a player" question (Prompt.Seats, 2v2) names the players the way the screen names them everywhere else
        // ("2A · ROWAN"); the engine's own labels ("Player 2A") are only a fallback.
        // 2v2: teammates share the screen and a team's question may be for either of them, so the question says who decides ("1B · ROWAN: ...").
        // 1v1 has no such line.
        private string Decider() => prompt.Seat.Teammate != null ? SeatName(prompt.Seat) + ": " : "";

        private string OptionText(int index) => prompt.Seats != null ? SeatName(prompt.Seats[index]) : prompt.Options[index];

        // onClick = null: a short list, where the tap answers at once.
        private void OptionButton(Transform parent, int index, Action onClick = null)
        {
            var button = Ui.Button(parent, "Option" + index, OptionText(index), ButtonStyle.Secondary, () => { if (onClick != null) onClick(); else send(e => e.AnswerOption(index)); }, 20).Height(OptionRow);
            var label = button.GetComponentInChildren<TextMeshProUGUI>();
            label.alignment = TextAlignmentOptions.Left;
            label.rectTransform.Fill(18);
            if (onClick != null && index == selectedOption) Ui.Restyle(button, ButtonStyle.Primary);   // the tapped name is filled (a plain outline looked the same as the others)
        }

        private RectTransform pickRow;
        private CardView[] pickViews = new CardView[0];   // one per card of the prompt, in the order of prompt.Cards
        private bool isChainWindow;

        // A pick-cards prompt that is not the chain window: the cards wear the colour of their side (blue = yours, orange = the opponent's).
        public bool IsSidePick => IsOpen && prompt != null && prompt.Type == PromptType.ChooseCards && !isChainWindow;

        private CardState SideState(Card card) => card.Seat.Team == prompt.Seat.Team ? CardState.SelectableYou : CardState.SelectableFoe;

        private static string GroupName(bool yours, Zone zone)
        {
            string what = zone == Zone.Graveyard ? "Graveyard" : zone == Zone.MonsterZone ? "Monsters" : zone == Zone.SpellTrapZone ? "Spells / Traps"
                        : zone == Zone.FieldZone ? "Field Spells" : zone == Zone.Hand ? "Hand" : zone == Zone.Deck ? "Deck" : zone == Zone.ExtraDeck ? "Fusion Deck" : "Banished cards";
            return (yours ? "Your " : "Opponent's ") + what;
        }

        // Cards on the board (a monster, a Spell / Trap, a Field Spell, or a card in YOUR hand) are picked right there; any card in a pile needs the drawer.
        // 2v2: your teammate's hand lies on the board too (face-up, small), so a team's question can offer its cards there as well.
        private bool UsesDrawer() => prompt.Cards.Any(c => !(c.Zone == Zone.MonsterZone || c.Zone == Zone.SpellTrapZone || c.Zone == Zone.FieldZone
                                                           || (c.Zone == Zone.Hand && (c.Seat == prompt.Seat || c.Seat == prompt.Seat.Teammate))));

        private void BuildDrawer()
        {
            drawer.gameObject.SetActive(true);
            var area = BoardArea();
            float rootHeight = root.rect.height, h = Mathf.Min(DrawerMaxH, rootHeight * DrawerFraction);
            var (drawerX, w) = SafeLayout.BarSpan(area.xMin - root.rect.xMin, area.width, area.width - 40, 12);
            drawer.At(drawerX, SafeLayout.DrawerY(rootHeight, h), w, h);
            LayoutTuning.Report("prompts.drawerMaxHeight", h);
            drawerTitle.rectTransform.At(18, 10, w - 560, 36);
            drawerTitle.text = Decider() + prompt.Text;
            drawerCount.rectTransform.At(w - 530, 10, 110, 36);
            ((RectTransform)drawerCancel.transform).At(w - 410, 7, 104, 42);
            ((RectTransform)drawerConfirm.transform).At(w - 296, 7, 112, 42);
            ((RectTransform)drawer.Find("PeekButton")).At(w - 174, 7, 84, 42);
            drawerCancel.gameObject.SetActive(prompt.CanCancel);
            ((RectTransform)drawerContent.parent).At(16, 58, w - 32, h - 66);

            for (int i = drawerContent.childCount - 1; i >= 0; i--)   // backwards: detaching a child changes the list
            {
                var old = drawerContent.GetChild(i);
                old.SetParent(null, false);
                Ui.Discard(old.gameObject);
            }

            // One row, left to right: each group (whose cards, where) under its header in the colour of its side. Yours first.
            pickViews = new CardView[prompt.Cards.Count];
            float scale = Mathf.Min(0.5f, (h - 66 - 34) / 436f);
            var groups = Enumerable.Range(0, prompt.Cards.Count)
                .GroupBy(i => (yours: prompt.Cards[i].Seat.Team == prompt.Seat.Team, zone: prompt.Cards[i].Zone))
                .OrderBy(group => group.Key.yours ? 0 : 1).ThenBy(group => (int)group.Key.zone);
            foreach (var group in groups)
            {
                var block = Ui.Rect(drawerContent, "Group");
                var blockLayout = block.gameObject.AddComponent<VerticalLayoutGroup>();
                blockLayout.spacing = 4;
                blockLayout.childControlWidth = blockLayout.childControlHeight = true;
                blockLayout.childForceExpandWidth = blockLayout.childForceExpandHeight = false;
                var blockFit = block.gameObject.AddComponent<ContentSizeFitter>();
                blockFit.horizontalFit = blockFit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
                var header = Ui.Text(block, "GroupHeader", GroupName(group.Key.yours, group.Key.zone), 20, group.Key.yours ? Theme.you : Theme.foe, Theme.bodyBold);
                header.textWrappingMode = TextWrappingModes.NoWrap;
                header.gameObject.AddComponent<LayoutElement>().minHeight = 28;
                var row = Ui.Rect(block, "Row");
                var rowLayout = row.gameObject.AddComponent<HorizontalLayoutGroup>();
                rowLayout.spacing = 12;
                rowLayout.childControlWidth = rowLayout.childControlHeight = true;
                rowLayout.childForceExpandWidth = rowLayout.childForceExpandHeight = false;
                row.gameObject.AddComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
                pickRow = row;
                foreach (int i in group)
                {
                    int index = i;
                    pickViews[i] = MiniCard(row, prompt.Cards[i], scale, () => Toggle(index), "Pick" + i);
                }
            }
            drawerContent.anchoredPosition = Vector2.zero;
            RefreshPicks();
        }

        private void Toggle(int index)
        {
            if (picked.Contains(index)) picked.Remove(index);
            else if (picked.Count < prompt.Max) picked.Add(index);
            else if (prompt.Max == 1) { picked.Clear(); picked.Add(index); }   // single pick: tapping another swaps
            RefreshPicks();
        }

        public Action PicksChanged;   // the board redraws its highlights

        private void RefreshPicks()
        {
            if (pickRow == null) return;
            bool ready = picked.Count >= prompt.Min && picked.Count <= prompt.Max;
            bool inBar = bar.gameObject.activeSelf;
            var count = inBar ? barCount : drawerCount;
            count.text = $"{picked.Count} / {prompt.Max}";
            Ui.Restyle(inBar ? barConfirm : drawerConfirm, ready ? ButtonStyle.Primary : ButtonStyle.Disabled);   // still clickable: the engine explains why not
            for (int i = 0; i < pickViews.Length; i++)
                pickViews[i].SetState(picked.Contains(i) ? CardState.Selected : SideState(prompt.Cards[i]));
            PicksChanged?.Invoke();   // the board redraws its highlights (the cards on the board are the choice)
        }

        // The cards of the open question by name, for "Can respond: ..." (the first three, then "+ N more").
        private string CardNames()
        {
            var names = prompt.Cards.Select(card => card.Name).Distinct().ToList();
            return string.Join(", ", names.Take(3)) + (names.Count > 3 ? $" + {names.Count - 3} more" : "");
        }

        private void BuildChainWindow(IDuelState engine)
        {
            Title("Chain: respond?");
            Subtitle(Decider() + "Newest link resolves first. Can respond: " + CardNames() + ".");
            var list = Ui.Rect(content, "ChainList");
            Ui.Column(list, 8);
            // Newest link first, because it resolves first.
            foreach (var link in engine.Chain.Reverse())
            {
                bool mine = link.Card.Seat.Team == prompt.Seat.Team;
                var colour = mine ? Theme.you : Theme.foe;
                var row = Ui.Box(list, "Link" + link.Number, Theme.bg, colour).Height(70);
                var badge = Ui.Image(row.transform, "Badge", colour);
                badge.rectTransform.At(14, 17, 36, 36);
                Ui.Text(badge.transform, "N", link.Number.ToString(), 22, Theme.bg, Theme.displayFont, TextAlignmentOptions.Center).rectTransform.Fill();
                var name = Ui.Text(row.transform, "Name", link.Card.Name, 20, Theme.text, Theme.bodyBold);
                name.rectTransform.At(66, 10, DockedWidth - 110, 26);
                string owner = !mine ? "Foe" : link.Card.Seat == prompt.Seat ? "You" : "Teammate";   // (1v1: "You" and "Foe" only)
                var who = Ui.Text(row.transform, "Who", $"{owner} · {CardText.TypeLine(link.Card).ToLower()}", 17, Theme.muted, Theme.bodyFont);
                who.rectTransform.At(66, 36, DockedWidth - 110, 24);
            }

            for (int i = 0; i < prompt.Cards.Count; i++)
            {
                int index = i;
                Ui.Button(content, "Respond" + i, "Respond: " + prompt.Cards[i].Name, ButtonStyle.Primary, () => send(e => e.AnswerCards(index)), 18).Height(OptionRow);
            }
            Ui.Button(content, "Pass", "Pass", ButtonStyle.Secondary, () => send(e => e.Pass())).AsCancel().Height(OptionRow);
            var mute = Row(44);   // the way to stop being asked: for these cards, or for all of them
            RowButton(mute, "Don't ask for these", ButtonStyle.Flat, MuteTheseCards);
            RowButton(mute, "Never ask", ButtonStyle.Flat, MuteAll);
        }

        // "Don't ask for these cards" / "Never ask": remembered (ResponseSettings), and this window is answered with a pass.
        public Action<string> Notice;   // a short message for the player (the screen shows it as a toast)

        private void MuteTheseCards()
        {
            if (prompt == null) return;
            var names = prompt.Cards.Select(card => card.Name).Distinct().ToList();
            ResponseSettings.Mute(names);
            Notice?.Invoke($"Won't ask about {string.Join(", ", names)} again. Turn it back on: gear menu > Muted cards.");
            send(e => e.Pass());
        }

        private void MuteAll()
        {
            ResponseSettings.AskAlways = false;
            Notice?.Invoke("Won't ask to respond any more. Turn it back on: gear menu > Ask me to respond.");
            send(e => e.Pass());
        }

        private void BuildPosition()
        {
            var card = prompt.Cards[0];
            Title("Choose a position");
            Subtitle(card.Name);
            var row = Row(200);
            row.GetComponent<HorizontalLayoutGroup>().childAlignment = TextAnchor.MiddleCenter;
            row.GetComponent<HorizontalLayoutGroup>().childForceExpandWidth = true;
            MiniCard(row, card, 0.42f, () => send(e => e.AnswerPosition(Position.FaceUpAttack)), "AttackCard");
            var defense = MiniCard(row, card, 0.34f, () => send(e => e.AnswerPosition(Position.FaceUpDefense)), "DefenseCard");
            defense.transform.localRotation = Quaternion.Euler(0, 0, 90);
            var buttons = Row(64);
            RowButton(buttons, "Attack", ButtonStyle.Primary, () => send(e => e.AnswerPosition(Position.FaceUpAttack)));
            RowButton(buttons, "Defense", ButtonStyle.Secondary, () => send(e => e.AnswerPosition(Position.FaceUpDefense)));
        }

        // ---------------- End screen ----------------

        private (string title, string reason)? shownEnd;

        // A rebuilt screen shows the end screen of the one it replaces.
        public void RestoreFrom(PromptView old)
        {
            if (old.shownEnd is var e && e.HasValue && old.endScreen.gameObject.activeSelf) ShowEnd(e.Value.title, e.Value.reason);
        }

        public void ShowEnd(string title, string reason)
        {
            shownEnd = (title, reason);
            Hide();
            if (!endScreen.gameObject.activeSelf) ScreenTransition.In(endPanel);
            endScreen.gameObject.SetActive(true);
            endTitle.text = title;
            endNote = "";
            endReason.text = reason;
        }

        private string endNote = "";

        // A second line under the reason (the card of a won 2v2). The end screen's reason box holds two lines.
        public void SetEndNote(string note)
        {
            endNote = note ?? "";
            if (shownEnd.HasValue) endReason.text = endNote.Length == 0 ? shownEnd.Value.reason : shownEnd.Value.reason + "\n" + endNote;
        }

        // ---------------- Small builders ----------------

        // A long title (a long card text) shrinks to fit a taller box instead of spilling over the lines below it.
        private void Title(string text)
        {
            bool longText = text.Length > 36;
            var title = Ui.Text(content, "Title", text, 32, Theme.text, Theme.headingFont);
            Ui.AutoSize(title, 18, 32);
            title.Height(longText ? 104 : 44);
            if (longText) title.margin = new Vector4(PeekClearance, 0, PeekClearance, 0);   // a title that wraps keeps clear of the Peek button in the corner (same margin both sides: it stays centred)
        }

        private void Subtitle(string text) =>
            Ui.Text(content, "Subtitle", text, 19, Theme.muted, Theme.bodyFont).Height(50);

        private RectTransform Row(float height)
        {
            var row = Ui.Rect(content, "Row").Height(height);
            var layout = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = 14;
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = layout.childForceExpandHeight = true;
            return row;
        }

        private static Button RowButton(RectTransform row, string label, ButtonStyle style, UnityEngine.Events.UnityAction onClick) =>
            Ui.Button(row, label + "Button", label, style, onClick);

        // A card inside the dialog: a fixed-size holder (for the layout group) with a scaled CardView in it.
        private CardView MiniCard(RectTransform row, Card card, float scale, Action onClick, string name, bool revealed = false)
        {
            var holder = Ui.Rect(row, name);
            var element = holder.gameObject.AddComponent<LayoutElement>();
            element.preferredWidth = 300 * scale + 8;
            element.preferredHeight = 436 * scale;
            var view = UnityEngine.Object.Instantiate(cardPrefab, holder);
            var rt = (RectTransform)view.transform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            rt.localScale = Vector3.one * scale;
            bool visible = revealed || canSee == null || canSee(card);   // revealed: a look shows the card to the one who looks
            view.Show(card, visible);
            view.SetState(prompt != null && prompt.Type == PromptType.ChooseCards ? SideState(card) : CardState.Selectable);
            var clicker = view.gameObject.AddComponent<Clickable>();
            clicker.Clicked = onClick;
            clicker.Inspect = true;
            clicker.HoverStart = () => { if (visible) CardHovered?.Invoke(card); };
            return view;
        }

        private static int IndexOf(IReadOnlyList<Card> list, Card card)
        {
            for (int i = 0; i < list.Count; i++)
                if (list[i] == card) return i;
            return -1;
        }
    }
}

using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DuelChaos.View
{
    // The Play page: a full screen like Settings, ONE layout for phone and desktop; the content takes the whole safe width, with the same margin left and right. Top row: Back, the title, the
    // LAN | Online switch, "Your name" and its field. Under it two compact cards that are only as tall as their content: HOST (orange edge: game 1v1 / 2v2 and
    // the host button; on the LAN tab the port to host on sits under a collapsed "Advanced") and JOIN (teal edge: the host IP, its Port and Join | the room code
    // with Join, then the games found). The Port of a join is always shown: a host whose port 27777 was taken listens on another one, and the joiner must see where to type it.
    // Both tabs are built once: a tab switch shows the rows of its tab and hides the other's and resizes the two cards to what they hold; nothing is built again.
    // Side by side when each card gets enough width, one above the other on a narrow screen (then the name row wraps under the top row too).
    public partial class LanLobbyView
    {
        // From LayoutTuning.play; read when the page is built (these two are also used by the static card helpers).
        private static float RowGap => LayoutTuning.Current.play.rowGap;
        private static float CardPad => LayoutTuning.Current.play.cardPad;

        private Button tabLan, tabOnline, advancedButton;
        private readonly List<GameObject> lanRows = new List<GameObject>(), onlineRows = new List<GameObject>();
        private RectTransform hostCard, joinCard;
        private GameObject portRow;
        private TextMeshProUGUI foundHint;
        private bool advancedOpen, sameHeight;
        private float hostHLan, hostHLanOpen, hostHOnline, joinHLan, joinHOnline;   // what each card holds on each tab

        private int foundShown = FoundSlots;   // copied from the tuning when the page is built, so the found-games callback never reads the asset

        private void ShowMenu()
        {
            var theme = Ui.Theme;
            var size = MenuLayout.Current;
            var t = LayoutTuning.Current.play;
            foundShown = Mathf.Clamp(t.foundShown, 1, FoundSlots);
            float topGap = t.topGap, switchWidth = t.switchWidth, nameFieldWidth = t.nameFieldWidth;
            // Two cards side by side need this much width each (a screen of 1280 x 720 or wider does; a portrait phone stacks them).
            float cardMinWidth = t.cardMinWidth;
            var rect = MenuLayout.Screen(screen, "LanMenu");
            root = rect.gameObject;

            float pad = size.Padding, bar = t.barHeight, rowH = bar;
            float width = rect.rect.width - 2 * pad, x0 = pad;   // the two cards share the whole width (Jad's phone test, 2026-11-17: a wide phone was half empty)
            float lineH = size.LineHeight(size.Body), statusH = 2 * lineH;

            // Top row: Back, PLAY, the switch, then "Your name" and its field at the right end. Too narrow for one row: the name wraps under it.
            float backW = t.backWidth, titleW = t.titleWidth, labelW = t.labelWidth;
            bool oneRow = width >= backW + titleW + switchWidth + labelW + nameFieldWidth + 4 * topGap;
            ((RectTransform)Ui.Button(rect, "BackButton", "Back", ButtonStyle.Neutral, Back, size.ButtonLabel).AsCancel().transform).At(x0, pad, backW, bar);
            var title = Ui.Text(rect, "Title", "PLAY", size.Title, theme.text, theme.headingFont, TextAlignmentOptions.MidlineLeft);
            title.textWrappingMode = TextWrappingModes.NoWrap;
            title.rectTransform.At(x0 + backW + topGap, pad, titleW, bar);
            float switchX = x0 + backW + topGap + titleW + topGap, half = switchWidth / 2;
            tabLan = Ui.Button(rect, "TabLan", "LAN", ButtonStyle.Neutral, () => SwitchTab(false), size.ButtonLabel);
            ((RectTransform)tabLan.transform).At(switchX, pad, half - 4, bar);
            tabOnline = Ui.Button(rect, "TabOnline", "Online", ButtonStyle.Neutral, () => SwitchTab(true), size.ButtonLabel);
            ((RectTransform)tabOnline.transform).At(switchX + half + 4, pad, half - 4, bar);
            float nameY = oneRow ? pad : pad + bar + topGap, nameLabelX = oneRow ? x0 + width - nameFieldWidth - topGap - labelW : x0;
            float fieldX = oneRow ? x0 + width - nameFieldWidth : x0 + labelW + topGap, fieldW = oneRow ? nameFieldWidth : width - labelW - topGap;
            var nameLabel = Ui.Text(rect, "L_Your name", "Your name", size.Body, theme.muted, theme.bodyFont, TextAlignmentOptions.MidlineRight);
            nameLabel.textWrappingMode = TextWrappingModes.NoWrap;
            nameLabel.rectTransform.At(nameLabelX, nameY, labelW, bar);
            nameInput = Field(rect, size, "NameInput", "Your name", PlayerPrefs.GetString(NameKey, Environment.UserName), fieldX, nameY, fieldW, bar);
            float topBottom = nameY + bar;

            // Bottom: the status line, pinned (a message is never scrolled out of sight).
            status = Ui.Text(rect, "Status", NetSession.MenuMessage ?? "", size.Body, theme.danger, theme.bodyFont, TextAlignmentOptions.Center);
            var s = status.rectTransform;
            s.anchorMin = new Vector2(0, 0); s.anchorMax = new Vector2(1, 0); s.pivot = new Vector2(0.5f, 0);
            s.sizeDelta = new Vector2(-2 * pad, statusH); s.anchoredPosition = new Vector2(0, pad);
            NetSession.MenuMessage = null;

            var viewport = Ui.Rect(rect, "Scroll");
            viewport.anchorMin = Vector2.zero; viewport.anchorMax = Vector2.one;
            viewport.offsetMin = new Vector2(pad, pad + statusH + size.Gap);
            viewport.offsetMax = new Vector2(-pad, -(topBottom + size.Gap));
            viewport.gameObject.AddComponent<RectMask2D>();
            viewport.gameObject.AddComponent<Image>().color = Color.clear;   // a drag on a gap or the empty sides scrolls too
            var content = Ui.Rect(viewport, "Content");
            content.anchorMin = new Vector2(0.5f, 1); content.anchorMax = new Vector2(0.5f, 1); content.pivot = new Vector2(0.5f, 1);
            var scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.content = content; scroll.viewport = viewport; scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped; scroll.scrollSensitivity = rowH;

            // The cards: side by side when each gets enough width, otherwise stacked. Each is as tall as its rows, per tab (ApplyTab sets the height).
            float step = rowH + RowGap, gap = size.Gap, y = 4;   // (the card's depth plate hangs below it; the top needs nothing)
            bool wide = width >= 2 * cardMinWidth + gap;
            float headH = size.LineHeight(size.Section);
            float joinW = t.joinWidth;
            float rowsTop = CardPad + headH + 4;
            hostHLan = CardHeight(rowsTop, 3, step); hostHLanOpen = CardHeight(rowsTop, 4, step); hostHOnline = CardHeight(rowsTop, 2, step);
            joinHOnline = CardHeight(rowsTop, 1, step);
            joinHLan = rowsTop + step + lineH + RowGap + foundShown * step - RowGap + CardPad;
            sameHeight = wide;   // side by side, the two cards are as tall as the taller one (Host and Join balanced)
            float joinY = wide ? y : y + hostHLanOpen + gap + 4;
            float settingsY = (wide ? y + Mathf.Max(hostHOnline, joinHOnline) : joinY + joinHOnline) + gap;
            float cardsBottom = Mathf.Max(wide ? y + Mathf.Max(hostHLanOpen, joinHLan) : joinY + joinHLan, settingsY + rowH);

            // A page with room is scaled up as a whole (rows, gaps, text, buttons), laid out on a design width of width / scale; it never leaves the viewport.
            float viewportH = rect.rect.height - (pad + statusH + size.Gap) - (topBottom + size.Gap);
            float scale = PageScale.Fit(width, viewportH, wide ? 2 * cardMinWidth + gap : cardMinWidth, cardsBottom + 4, t.pageScaleMax);
            width /= scale;
            float cardW = wide ? (width - gap) / 2 : width;
            float inner = cardW - 2 * CardPad;
            float joinX = wide ? cardW + gap : 0;
            content.localScale = new Vector3(scale, scale, 1);

            hostCard = Card(content, "HostCard", "HOST", theme.you, size, 0, y, cardW, hostHLan, headH);
            joinCard = Card(content, "JoinCard", "JOIN", theme.foe, size, joinX, joinY, cardW, joinHLan, headH);

            var lan = Group(content, "LanRows", lanRows);
            var online = Group(content, "OnlineRows", onlineRows);

            // HOST card: Game 1v1 | 2v2, the host button; the LAN's Advanced (the port) under them.
            float hx = CardPad, hy = y + rowsTop, gameW = t.gameLabelWidth, gameX = hx + gameW + RowGap, halfCtrl = (inner - gameW - 2 * RowGap) / 2;
            Cell(content, size, "Game", hx, gameW, hy, rowH);
            mode1v1 = Ui.Button(content, "Mode1v1", "1v1", ButtonStyle.Neutral, () => ChooseChairs(2), size.ButtonLabel);
            ((RectTransform)mode1v1.transform).At(gameX, hy, halfCtrl, rowH);
            mode2v2 = Ui.Button(content, "Mode2v2", "2v2", ButtonStyle.Neutral, () => ChooseChairs(LobbyState.Seats), size.ButtonLabel);
            ((RectTransform)mode2v2.transform).At(gameX + halfCtrl + RowGap, hy, halfCtrl, rowH);
            hy += step;
            ((RectTransform)Ui.Button(lan, "HostButton", "Host", ButtonStyle.Primary, Host, size.ButtonLabel).transform).At(hx, hy, inner, rowH);
            ((RectTransform)Ui.Button(online, "HostButton", "Create room", ButtonStyle.Primary, HostOnline, size.ButtonLabel).transform).At(hx, hy, inner, rowH);
            hy += step;
            advancedButton = Ui.Button(lan, "AdvancedButton", "Advanced", ButtonStyle.Neutral, ToggleAdvanced, size.Body);
            ((RectTransform)advancedButton.transform).At(hx, hy, t.advancedWidth, rowH);
            hy += step;
            var port = Ui.Rect(lan, "PortRow").Fill();
            portRow = port.gameObject;
            Cell(port, size, "Port", hx, gameW, hy, rowH);
            portInput = Field(port, size, "PortInput", "Port", PlayerPrefs.GetInt(PortKey, NetSession.DefaultPort).ToString(), gameX, hy, inner - gameW - RowGap, rowH);
            portInput.contentType = TMP_InputField.ContentType.IntegerNumber;

            // JOIN card: the field and Join, then the games found (LAN).
            float jx = joinX + CardPad, jy = joinY + rowsTop, codeW = inner - joinW - RowGap;
            float portLabelW = t.portLabelWidth, portW = t.portFieldWidth, ipW = codeW - portLabelW - portW - 2 * RowGap;
            ipInput = Field(lan, size, "IpInput", "Host IP", PlayerPrefs.GetString(IpKey, ""), jx, jy, ipW, rowH);
            ipInput.keyboardType = TouchScreenKeyboardType.NumbersAndPunctuation;
            Cell(lan, size, "Port", jx + ipW + RowGap - 8, portLabelW + 8, jy, rowH);
            joinPortInput = Field(lan, size, "JoinPortInput", "Port", PlayerPrefs.GetInt(JoinPortKey, NetSession.DefaultPort).ToString(), jx + ipW + portLabelW + 2 * RowGap, jy, portW, rowH);
            joinPortInput.contentType = TMP_InputField.ContentType.IntegerNumber;
            ((RectTransform)Ui.Button(lan, "JoinButton", "Join", ButtonStyle.Primary, Join, size.ButtonLabel).transform).At(jx + codeW + RowGap, jy, joinW, rowH);
            codeInput = Field(online, size, "CodeInput", "Room code, e.g. K7Q2M", "", jx, jy, codeW, rowH);
            codeInput.characterLimit = 0;   // a pasted invitation is longer than the code: CleanCode takes the code out of it (the field never holds more than 5)
            codeInput.keyboardType = TouchScreenKeyboardType.ASCIICapable;
            codeInput.onValueChanged.AddListener(text =>
            {
                string clean = OnlineShare.CleanCode(text);
                if (clean != text) codeInput.SetTextWithoutNotify(clean);
            });
            ((RectTransform)Ui.Button(online, "JoinButton", "Join", ButtonStyle.Primary, JoinOnline, size.ButtonLabel).transform).At(jx + codeW + RowGap, jy, joinW, rowH);

            jy += step;
            Ui.Text(lan, "FoundTitle", "Games found", size.Body, theme.text, theme.bodyBold).rectTransform.At(jx + 8, jy, inner - 8, lineH);
            foundHint = Ui.Text(lan, "FoundHint", LanDiscovery.NoGameFoundText, size.Body, theme.muted, theme.bodyFont);
            foundHint.rectTransform.At(jx + 8, jy + lineH + RowGap, inner - 16, 2 * lineH);
            for (int i = 0; i < foundShown; i++)
            {
                int slot = i;
                foundButtons[i] = Ui.Button(lan, "Found" + i, "", ButtonStyle.Neutral, () => PickFound(slot), size.Body);
                ((RectTransform)foundButtons[i].transform).At(jx, jy + lineH + RowGap + i * step, inner, rowH);
                foundButtons[i].gameObject.SetActive(false);
            }

            // Under the cards on the Online tab: the small "Online settings" button with the relay and the key beside it.
            float settingsW = t.settingsWidth;
            var settingsButton = Ui.Button(online, "OnlineSettingsButton", "Online settings", ButtonStyle.Neutral, OpenOnlineSettings, size.ButtonLabel);
            ((RectTransform)settingsButton.transform).At(0, settingsY, settingsW, rowH);
            relayInfo = Ui.Text(online, "RelayInfo", RelayLine(), size.Body, theme.muted, theme.bodyFont, TextAlignmentOptions.MidlineLeft);
            relayInfo.rectTransform.At(settingsW + gap, settingsY, width - settingsW - gap, rowH / 2);
            relayInfo.textWrappingMode = TextWrappingModes.NoWrap;
            relayInfo.overflowMode = TextOverflowModes.Ellipsis;
            keyInfo = Ui.Text(online, "KeyInfo", KeyLine(), size.Body, theme.muted, theme.bodyFont, TextAlignmentOptions.MidlineLeft);
            keyInfo.rectTransform.At(settingsW + gap, settingsY + rowH / 2, width - settingsW - gap, rowH / 2);
            content.sizeDelta = new Vector2(width, cardsBottom + 4);   // as high on both tabs: the rows never move

            ChooseChairs(chosenChairs);
            ApplyTab();
            rect.SetAsLastSibling();
        }

        private static float CardHeight(float rowsTop, int rows, float step) => rowsTop + rows * step - RowGap + CardPad;

        private void ToggleAdvanced()
        {
            advancedOpen = !advancedOpen;
            ApplyTab();
        }

        // A card of the menu: the chamfered panel with its heading, edged in its colour (no seam or divider line anywhere).
        private static RectTransform Card(RectTransform content, string name, string heading, Color accent, MenuLayout size, float x, float y, float width, float height, float headH)
        {
            var card = Ui.Card(content, name);
            card.Root.At(x, y, width, height);
            // The team colour is a stripe along the top (e1 card, an ordinary edge), not the whole ring.
            var stripe = Ui.Image(card.Fill.transform, "DecorAccent", accent);
            stripe.raycastTarget = false;
            var s = stripe.rectTransform;
            s.anchorMin = new Vector2(0, 1); s.anchorMax = Vector2.one; s.pivot = new Vector2(0.5f, 1);
            s.offsetMin = new Vector2(12, -3); s.offsetMax = new Vector2(-12, 0);
            var text = Ui.Text(card.Root, "Heading", heading, size.Section, accent, Ui.Theme.headingFont, TextAlignmentOptions.MidlineLeft);
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.rectTransform.At(CardPad + 8, CardPad, width - 2 * CardPad, headH);
            return card.Root;
        }

        private static RectTransform Group(RectTransform parent, string name, List<GameObject> list)
        {
            var group = Ui.Rect(parent, name).Fill();
            list.Add(group.gameObject);
            return group;
        }

        private static void Cell(RectTransform parent, MenuLayout size, string text, float x, float width, float y, float rowH)
        {
            var label = Ui.Text(parent, "L_" + text, text, size.Body, Ui.Theme.muted, Ui.Theme.bodyFont, TextAlignmentOptions.MidlineLeft);
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.rectTransform.At(x + 8, y, width - 8, rowH);
        }

        private static TMP_InputField Field(RectTransform parent, MenuLayout size, string name, string placeholder, string text, float x, float y, float width, float height)
        {
            var field = Ui.Input(parent, name, placeholder, size.Field);
            ((RectTransform)field.transform).At(x, y, width, height);
            field.text = text;
            return field;
        }

        // A tab switch changes what the rows show, nothing else: no new screen, no fade. The listener for hosts on the network runs on the LAN tab only.
        private void SwitchTab(bool online)
        {
            if (online == OnlineTabOpen) return;
            OnlineTabOpen = online;
            ShowStatus("");
            ApplyTab();
        }

        private void ApplyTab()
        {
            foreach (var row in lanRows) row.SetActive(!OnlineTabOpen);
            foreach (var row in onlineRows) row.SetActive(OnlineTabOpen);
            portRow.SetActive(!OnlineTabOpen && advancedOpen);
            Ui.SetLabel(advancedButton, advancedOpen ? "Hide advanced" : "Advanced");
            Ui.Restyle(tabLan, OnlineTabOpen ? ButtonStyle.Neutral : ButtonStyle.Primary);
            Ui.Restyle(tabOnline, OnlineTabOpen ? ButtonStyle.Primary : ButtonStyle.Neutral);
            float hostH = OnlineTabOpen ? hostHOnline : advancedOpen ? hostHLanOpen : hostHLan, joinH = OnlineTabOpen ? joinHOnline : joinHLan;
            if (sameHeight) hostH = joinH = Mathf.Max(hostH, joinH);
            SetHeight(hostCard, hostH);
            SetHeight(joinCard, joinH);
            if (OnlineTabOpen)
            {
                StopDiscovery();
                return;
            }
            if (discovery != null) return;
            discovery = LanDiscovery.StartListener();
            discovery.Changed += ShowFound;
            ShowFound();
        }

        private static void SetHeight(RectTransform card, float height) => card.sizeDelta = new Vector2(card.sizeDelta.x, height);

        private void ShowFound()
        {
            if (discovery == null) return;
            foundHint.gameObject.SetActive(discovery.Games.Count == 0);
            foundHint.text = LanDiscovery.NoGameFoundText + (discovery.ListenError != null ? "\nDetails: " + discovery.ListenError : "");
            for (int i = 0; i < foundShown; i++)
            {
                bool has = i < discovery.Games.Count;
                foundButtons[i].gameObject.SetActive(has);
                if (!has) continue;
                var game = discovery.Games[i];
                Ui.SetLabel(foundButtons[i], $"{game.name}  ·  {game.ip}  ·  {game.seats} seated");
            }
        }

        // The game choice (1v1 or 2v2) is for both tabs: a LAN or an online host opens a lobby with that many chairs.
        private void ChooseChairs(int chairs)
        {
            chosenChairs = chairs;
            PlayerPrefs.SetInt(ChairsKey, chairs);
            Ui.Restyle(mode1v1, chairs == 2 ? ButtonStyle.Primary : ButtonStyle.Neutral);
            Ui.Restyle(mode2v2, chairs == 2 ? ButtonStyle.Neutral : ButtonStyle.Primary);
        }
    }
}

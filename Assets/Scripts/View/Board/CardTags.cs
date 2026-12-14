using TMPro;
using UnityEngine;

namespace DuelChaos.View
{
    // The small upright tags over a card on the board. Each returns what it made, for the board to remove with the card.
    internal static class CardTags
    {
        private static UiTheme Theme => Ui.Theme;

        // A card that someone else controls carries a small "ON LOAN" tag in its owner's colour ("YOURS" when it is yours).
        public static GameObject Loan(RectTransform zone, float zoneWidth, float zoneHeight, bool yours)
        {
            var ownerColour = yours ? Theme.you : Theme.foe;
            var loanTag = Ui.Box(zone, "LoanTag", Theme.bg, ownerColour);
            loanTag.raycastTarget = false;
            var loanText = Ui.Text(loanTag.transform, "Text", yours ? "YOURS" : "ON LOAN", 12, ownerColour, Theme.bodyBold, TextAlignmentOptions.Center);
            loanText.rectTransform.Fill();
            loanText.textWrappingMode = TextWrappingModes.NoWrap;
            loanTag.rectTransform.At((zoneWidth - 70) / 2, zoneHeight - 10, 70, 20);   // on the bottom edge of the zone
            return loanTag.gameObject;
        }

        // A small "muted speaker" tag in the top-right corner: this card will not be asked about in a response window.
        public static GameObject Muted(RectTransform zone, float zoneWidth)
        {
            var mutedTag = Ui.Box(zone, "MutedTag", Theme.bg, Theme.muted);
            mutedTag.raycastTarget = false;
            var mutedText = Ui.Text(mutedTag.transform, "Text", "MUTED", 11, Theme.muted, Theme.bodyBold, TextAlignmentOptions.Center);
            mutedText.rectTransform.Fill();
            mutedText.textWrappingMode = TextWrappingModes.NoWrap;
            mutedTag.rectTransform.At(zoneWidth - 52, 4, 54, 18);
            return mutedTag.gameObject;
        }

        // A card you may pick: a small upright tag says whose it is (the glow already wears the colour of its side).
        public static GameObject Side(RectTransform zone, float zoneWidth, bool yours)
        {
            var sideColour = yours ? Theme.you : Theme.foe;
            var tag = Ui.Box(zone, "SideTag", Theme.bg, sideColour);
            tag.raycastTarget = false;
            var tagText = Ui.Text(tag.transform, "Text", yours ? "YOU" : "OPP", 14, sideColour, Theme.bodyBold, TextAlignmentOptions.Center);
            tagText.rectTransform.Fill();
            tag.rectTransform.At((zoneWidth - 52) / 2, -12, 52, 22);
            return tag.gameObject;
        }

        // A monster that wears Equip Cards: a small rift light upright badge in its top-left corner ("EQUIP", "EQUIP ×2").
        public static GameObject Equip(RectTransform zone, int equipCount)
        {
            var rift = Theme.critical;
            var equipBadge = Ui.Box(zone, "EquipBadge", Theme.bg, rift);
            equipBadge.raycastTarget = false;
            var equipText = Ui.Text(equipBadge.transform, "Text", equipCount == 1 ? "EQUIP" : $"EQUIP ×{equipCount}", 13, rift, Theme.bodyBold, TextAlignmentOptions.Center);
            equipText.rectTransform.Fill();
            equipText.textWrappingMode = TextWrappingModes.NoWrap;
            float badgeWidth = equipText.preferredWidth + 12;
            equipBadge.rectTransform.At(-6, 6, badgeWidth, 20);
            return equipBadge.gameObject;
        }

        // An attack target: an upright tag over it says what the battle would do, in the colour of its border.
        public static GameObject Battle(RectTransform zone, float zoneWidth, string text, Color tagColour)
        {
            tagColour.a = 1;
            var box = Ui.Box(zone, "BattleTag", Theme.bg, tagColour);
            box.raycastTarget = false;
            var label = Ui.Text(box.transform, "Text", text, 16, tagColour, Theme.bodyBold, TextAlignmentOptions.Center);
            label.rectTransform.Fill();
            label.textWrappingMode = TextWrappingModes.NoWrap;
            float width = Mathf.Max(40, label.preferredWidth + 16);
            box.rectTransform.At((zoneWidth - width) / 2, -28, width, 24);
            return box.gameObject;
        }
    }
}

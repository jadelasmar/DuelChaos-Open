using PrimeTween;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DuelChaos.View
{
    // The LP number as an airport split-flap board: six cells "xx,xxx"; a cell that must show another digit
    // flips through the digits in between (7 -> 8 -> 9 -> 0 ...), the top half folds down, the new bottom half folds open. Cells start one after
    // the other (stagger) and each flip ticks quietly. The cells are made once (no objects are made while playing). One flip is one PrimeTween tween
    // on its cell; when it lands it starts the next one if the cell is not at its digit yet. Nothing runs when the number does not change: no per-frame
    // call, and the text of a cell is a cached string (Glyphs), so an unchanged number makes no garbage.
    public class SplitFlapNumber
    {
        public const int Cells = 6;                       // "16,000"; the comma sits in cell 2
        public const float StepSeconds = 0.09f;           // one flip at 1x
        public const float StaggerSeconds = 0.05f;        // cell n waits n x this before it starts
        public const float TickVolume = 0.25f;            // the Cursor sound, quiet
        private const float TickGap = 0.04f;              // never more than one tick in this time, whatever the number of cells

        // 1 = normal, 2 = twice as fast; 100 or more = Instant: the cells show the end state at once. Set from HudView.LifeRollSpeed.
        public static float Speed = 1;

        // The text of every character a cell can show, made once: no string is made for a digit that flips.
        private static readonly string[] Glyphs = { " ", ",", "0", "1", "2", "3", "4", "5", "6", "7", "8", "9" };
        private static string Glyph(char c) => c == ' ' ? Glyphs[0] : c == ',' ? Glyphs[1] : Glyphs[2 + (c - '0')];
        private static readonly int[] DigitCells = { 5, 4, 3, 1, 0 };   // the cell of the ones, tens, hundreds, thousands, ten thousands

        private sealed class Cell
        {
            public SplitFlapNumber Owner;
            public RectTransform Root;
            public TextMeshProUGUI TopBase, BottomBase, FlapTop, FlapBottom;
            public RectTransform FlapTopRect, FlapBottomRect;
            public char Shown = ' ', Target = ' ', FlipTo;
            public Tween Flip;
            public bool BottomFolding;   // the second half of the flip: the lower flap is the one that shows

            public void Apply(float t)
            {
                if (Root == null) return;   // (the screen was torn down under the tween)
                // First half: the old top folds down (scale 1 -> 0), uncovering the new top. Second half: the new bottom folds open (0 -> 1).
                bool first = t < 0.5f;
                if (first == BottomFolding)
                {
                    BottomFolding = !first;
                    FlapTopRect.gameObject.SetActive(first);
                    FlapBottomRect.gameObject.SetActive(!first);
                }
                if (first) FlapTopRect.localScale = new Vector3(1, 1 - t * 2, 1);
                else FlapBottomRect.localScale = new Vector3(1, (t - 0.5f) * 2, 1);
            }

            // One flip is done: the cell shows the digit it flipped to (its Target may still be further on, then the next flip starts at once).
            public void Land()
            {
                if (Root == null) return;
                Shown = FlipTo;
                SetTexts(Glyph(Shown));
                FlapTopRect.gameObject.SetActive(false);
                FlapBottomRect.gameObject.SetActive(false);
                BottomFolding = false;
                if (Shown != Target) Owner.StartFlip(this, 0);
            }

            public void SetTexts(string s) => TopBase.text = BottomBase.text = FlapTop.text = FlapBottom.text = s;
        }

        private readonly Cell[] cells = new Cell[Cells];
        private readonly RectTransform root;
        private readonly char[] wanted = new char[Cells];
        private Color colour = Color.white;
        private static float lastTick;

        public RectTransform Root => root;

        // The characters the cells show now ("16,000", " 8,000"). Made for the tests and the tools: not used while playing.
        public string Shown
        {
            get
            {
                var text = new char[Cells];
                for (int i = 0; i < Cells; i++) text[i] = cells[i].Shown;
                return new string(text);
            }
        }

        public SplitFlapNumber(RectTransform parent, TMP_FontAsset font, float fontSize, Color plate, Color text)
        {
            float cellW = fontSize * 0.74f, commaW = fontSize * 0.4f, cellH = fontSize * 1.2f, gap = 3;
            root = Ui.Rect(parent, "SplitFlap");
            var row = root.gameObject.AddComponent<HorizontalLayoutGroup>();
            row.spacing = gap;
            row.childAlignment = TextAnchor.MiddleLeft;
            row.childControlWidth = row.childControlHeight = false;
            row.childForceExpandWidth = row.childForceExpandHeight = false;
            colour = text;
            for (int i = 0; i < Cells; i++)
            {
                float w = i == 2 ? commaW : cellW;
                var cell = new Cell { Owner = this, Root = Ui.Rect(root, "Cell" + i) };
                cell.Root.sizeDelta = new Vector2(w, cellH);
                // No box round a digit (the binder restyle): the number lies bare on the plate; only a folding flap carries a patch of `plate` colour so it hides what
                // is under it for the 0.09 s it takes to turn.
                cell.TopBase = MakeHalf(cell.Root, "Top", true, font, fontSize, cellH, text, out _);
                cell.BottomBase = MakeHalf(cell.Root, "Bottom", false, font, fontSize, cellH, text, out _);
                cell.FlapTop = MakeHalf(cell.Root, "FlapTop", true, font, fontSize, cellH, text, out cell.FlapTopRect, plate);
                cell.FlapBottom = MakeHalf(cell.Root, "FlapBottom", false, font, fontSize, cellH, text, out cell.FlapBottomRect, plate);
                cell.FlapTopRect.gameObject.SetActive(false);
                cell.FlapBottomRect.gameObject.SetActive(false);
                cells[i] = cell;
                wanted[i] = ' ';
            }
        }

        // One half of a cell: a clipped box showing the upper or lower half of a full-height character. A "flap" half also has a plate of its
        // own colour behind the glyph, so it hides what is under it while it folds.
        private static TextMeshProUGUI MakeHalf(RectTransform cell, string name, bool upper, TMP_FontAsset font, float fontSize, float cellH, Color text,
                                                out RectTransform clip, Color? plate = null)
        {
            clip = Ui.Rect(cell, name);
            clip.anchorMin = new Vector2(0, upper ? 0.5f : 0);
            clip.anchorMax = new Vector2(1, upper ? 1 : 0.5f);
            clip.offsetMin = clip.offsetMax = Vector2.zero;
            clip.pivot = new Vector2(0.5f, upper ? 0 : 1);   // a flap folds around the middle line of the cell
            clip.gameObject.AddComponent<RectMask2D>();
            if (plate.HasValue)
            {
                var fill = Ui.Image(clip, "Plate", plate.Value);
                fill.raycastTarget = false;
                fill.rectTransform.Fill();
            }
            var label = Ui.Text(clip, "Digit", "", fontSize, text, font, TextAlignmentOptions.Center);
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.raycastTarget = false;
            var rt = label.rectTransform;
            rt.anchorMin = new Vector2(0, upper ? 0 : 1);   // centred on the middle line of the cell, so each clip shows its half
            rt.anchorMax = new Vector2(1, upper ? 0 : 1);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(0, cellH);
            rt.anchoredPosition = Vector2.zero;
            return label;
        }

        // The five digits and the comma of a number: " 8,000", "16,000", "   999" (no comma under 1,000). No string is made.
        private void Layout(int value)
        {
            for (int i = 0; i < Cells; i++) wanted[i] = ' ';
            int rest = Mathf.Max(0, value);
            int digit = 0;
            do
            {
                wanted[DigitCells[digit++]] = (char)('0' + rest % 10);
                rest /= 10;
            } while (rest > 0 && digit < DigitCells.Length);
            if (value >= 1000) wanted[2] = ',';
        }

        // The number changed (or must be shown for the first time): the cells flip to it, staggered. snap = no flipping, show it now.
        public void Show(int value, bool snap)
        {
            Layout(value);
            bool instant = snap || Speed >= 100;
            for (int i = 0; i < Cells; i++)
            {
                var cell = cells[i];
                if (instant) { SetCell(cell, wanted[i]); continue; }
                if (cell.Target == wanted[i]) continue;
                cell.Target = wanted[i];
                if (!cell.Flip.isAlive) StartFlip(cell, i * StaggerSeconds / Speed);   // (a flip that runs picks the new target up when it lands)
            }
        }

        public void SetColour(Color value)
        {
            if (value == colour) return;
            colour = value;
            foreach (var cell in cells)
                cell.TopBase.color = cell.BottomBase.color = cell.FlapTop.color = cell.FlapBottom.color = value;
        }

        // Every flip jumps to its end (and the ones it starts on landing too) until every cell shows its number.
        public void Finish()
        {
            for (int safety = 400; safety > 0; safety--)
            {
                bool any = false;
                foreach (var cell in cells)
                    if (cell.Flip.isAlive) { cell.Flip.Complete(); any = true; }
                if (!any) return;
            }
        }

        private static bool IsDigit(char c) => c >= '0' && c <= '9';

        private void StartFlip(Cell cell, float delay)
        {
            // A digit cell that must show another digit goes through the digits in between (7, 8, 9, 0...); anything else changes in one flip.
            cell.FlipTo = IsDigit(cell.Shown) && IsDigit(cell.Target) ? (char)('0' + (cell.Shown - '0' + 1) % 10) : cell.Target;
            cell.TopBase.text = Glyph(cell.FlipTo);       // under the folding flap: the new top
            cell.BottomBase.text = Glyph(cell.Shown);     // the old bottom stays until the new one folds over it
            cell.FlapTop.text = Glyph(cell.Shown);
            cell.FlapBottom.text = Glyph(cell.FlipTo);
            cell.FlapTopRect.localScale = Vector3.one;
            cell.FlapTopRect.gameObject.SetActive(true);
            cell.FlapBottomRect.gameObject.SetActive(false);
            cell.BottomFolding = false;
            if (Time.unscaledTime - lastTick > TickGap)
            {
                lastTick = Time.unscaledTime;
                AudioLibrary.Play(AudioEvents.Cursor, TickVolume);
            }
            cell.Flip = Tween.Custom(cell, 0f, 1f, StepSeconds / Mathf.Max(0.01f, Speed), static (c, t) => c.Apply(t), Ease.Linear, startDelay: delay, useUnscaledTime: true)
                             .OnComplete(cell, static c => c.Land());
        }

        // Shows a character at once, no flip.
        private static void SetCell(Cell cell, char c)
        {
            if (cell.Flip.isAlive) cell.Flip.Stop();
            cell.Shown = cell.Target = c;
            cell.BottomFolding = false;
            cell.SetTexts(Glyph(c));
            cell.FlapTopRect.gameObject.SetActive(false);
            cell.FlapBottomRect.gameObject.SetActive(false);
        }
    }
}

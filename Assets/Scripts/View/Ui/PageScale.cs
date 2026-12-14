using UnityEngine;

namespace DuelChaos.View
{
    // How much a menu page may grow when its screen has room (the 2026-11-17 phone test: a wide screen left the bottom 40% empty). One factor for the whole page, so rows, gaps,
    // text and buttons grow together and nothing falls below its minimum size. Pure maths.
    public static class PageScale
    {
        // The largest factor, at most `max`, with which a page of w x h still fits in availW x availH. `floor` is the lowest answer: 1 for a page that scrolls anyway (it
        // never shrinks), 0 for a page that must fit (a column, which then shrinks as well).
        public static float Fit(float availW, float availH, float w, float h, float max, float floor = 1)
        {
            if (w <= 0 || h <= 0) return Mathf.Max(floor, 1);
            return Mathf.Max(floor, Mathf.Min(max, availW / w, availH / h));
        }
    }
}

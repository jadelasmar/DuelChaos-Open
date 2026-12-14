using System;
using System.Collections.Generic;
using System.Linq;
using DuelChaos.Engine;
using UnityEngine;
using UnityEngine.UI;

namespace DuelChaos.View
{
    // The hands: where each fan lies, how its cards are drawn and where a hand card is on screen.
    public partial class BoardView
    {
        // One hand on the board: where it lies (the plan), what holds its cards, and how its drawings are named in `drawn`.
        private class HandFan
        {
            public BoardLayout.HandPlan Plan;
            public RectTransform Container;
            public string KeyPrefix;     // ViewOf and HandViewOf tell the hands from the field, and one hand from another, by it
            public bool OnViewerSide;    // the viewer's and the teammate's hands fan upwards and show faces, an opponent's hangs from the top edge with backs
        }

        // Where a card is drawn into a seat's hand: a point on the edge side of its fan.
        public Vector3 HandCentre(Seat seat)
        {
            var fan = HandFanOf(seat);
            return fan.Container.TransformPoint(new Vector3(fan.Plan.CentreX, -fan.Plan.FlyY, 0));
        }

        // Where card number index of a hand of count cards lies (the same fan the hand is drawn with): a drawn card flies to its own place.
        public (Vector3 position, float angle, float scale) HandSlot(Seat seat, int index, int count)
        {
            var fan = HandFanOf(seat);
            var place = HandPlace(fan.Plan, index, count, fan.OnViewerSide ? 1 : -1);
            return (fan.Container.TransformPoint(new Vector3(place.x, -place.y, 0)), place.angle, HandCardScale(seat));
        }

        // The hand of a seat: the viewer's (big), the viewer's teammate's (small, 2v2 only) or an opponent's (backs). The one place that decides it, so
        // the drawing, HandSlot, HandCentre and HandViewOf always agree. Before the first Refresh every seat counts as the viewer.
        private HandFan HandFanOf(Seat seat)
        {
            if (!IsBottom(seat)) return foeFans[seat.Index];
            bool teammate = viewerSeat != null && seat != viewerSeat && mateFan != null;
            return teammate ? mateFan : viewerFan;
        }

        // ---------------- Hands ----------------

        // Distance from one hand card's centre to the next. Normally the hand's Pitch; with a big hand the cards overlap more (later cards on top)
        // so the fan stays within MaxWidth.
        private static float FanSpacing(float pitch, float maxWidth, float cardWidth, int cardCount) =>
            cardCount <= 1 ? 0 : Mathf.Min(pitch, (maxWidth - cardWidth) / (cardCount - 1));

        // Where card number index of a hand lies: the centre in board pixels (y pointing down) and the tilt in degrees. The cards sit on a circle
        // around a point far behind the hand, each turned to its tangent, so neighbours always tilt by the same step (the plan's FanStep, the same for every
        // hand, small or big) and their edges line up whatever the overlap (Jad, 2026-10-26: a little angle, but aligned one after another). A wide
        // hand gets a larger radius, so the end cards never tilt past the plan's FanMax or sink off the screen. The drawing and HandSlot both ask here, so a
        // drawn card flies to its own place.

        // edgeSign: +1 for a hand that rises from the bottom edge (the end cards sink), -1 for one that hangs from the top edge (they rise).
        private static (float x, float y, float angle) HandPlace(BoardLayout.HandPlan plan, int index, int count, float edgeSign)
        {
            float spacing = FanSpacing(plan.Pitch, plan.MaxWidth, plan.CardWidth, count);
            if (spacing <= 0) return (plan.CentreX, plan.RestCentreY, 0);   // one card, or a hand squeezed into a single card's width
            float along = (index - (count - 1) / 2f) * spacing;   // 0 for the middle card, negative to its left
            float radius = Mathf.Max(spacing / (plan.FanStep * Mathf.Deg2Rad), (count - 1) / 2f * spacing / Mathf.Sin(plan.FanMax * Mathf.Deg2Rad));
            float drop = radius - Mathf.Sqrt(radius * radius - along * along);
            return (plan.CentreX + along, plan.RestCentreY + edgeSign * drop, -edgeSign * Mathf.Asin(along / radius) * Mathf.Rad2Deg);
        }

        // The viewer's hand, the teammate's (when the layout has one) and a hand of backs for every opponent (face-up while a card makes it shown to the viewer:
        // DuelEngine.HandShownTo). hidden(seat) = how many cards of that hand are not dealt yet on screen.
        private void DrawHands(IDuelState engine, Seat viewer, Func<Card, CardState> stateOf, Func<Seat, int> hidden)
        {
            DrawFaceUpHand(viewerFan, CardsOnScreen(viewer, hidden(viewer)), stateOf);
            var mate = viewer.Teammate;
            if (mateFan != null && mate != null)
                DrawFaceUpHand(mateFan, CardsOnScreen(mate, hidden(mate)), stateOf);
            foreach (var block in blocks)
            {
                if (block.Plan.Bottom) continue;
                var fan = foeFans[block.Plan.SeatIndex];
                if (ShowAllHands || engine.HandShownTo(block.Seat, viewer)) DrawShownFoeHand(fan, CardsOnScreen(block.Seat, hidden(block.Seat)), stateOf);
                else DrawBackHand(fan, block.Seat, block.Seat.Hand.Count - hidden(block.Seat));
            }
            // A zone card drawn after the hands was made later, so it lay over a raised hand card: keep the hands the last children (the viewer's on top).
            mateFan?.Container.SetAsLastSibling();
            viewerFan.Container.SetAsLastSibling();
        }

        // The cards of a hand that are on screen: while the opening deal is going on, the last ones are still "in the deck".
        private static List<Card> CardsOnScreen(Seat seat, int notDealt) => seat.Hand.Take(seat.Hand.Count - notDealt).ToList();

        // A face-up hand (yours, big, along the bottom edge about half below the screen; or your teammate's, small): fanned along its plan.
        // Each card has a fixed "hit" rectangle at its resting place; the card picture inside it rises when the pointer is over the hit rectangle.
        // The hit area never moves, so the card does not flicker when it grows under the pointer.
        private void DrawFaceUpHand(HandFan fan, IList<Card> handCards, Func<Card, CardState> stateOf)
        {
            var plan = fan.Plan;
            float cardScale = plan.CardWidth / 300f;
            float raisedScale = layout.RaisedScale, raisedBottomGap = layout.RaisedBottomGap, tilt = layout.PointerTilt;   // copies: the hover code never asks the tuning
            int n = handCards.Count;
            bool rebuilt = false;
            for (int i = 0; i < n; i++)
            {
                var card = handCards[i];
                string key = fan.KeyPrefix + i, signature = $"{n}|{Id(card)}|{stateOf(card)}|{(int)plan.CentreX}";
                if (Keep(key, signature, stateOf)) continue;
                Begin(key, signature);
                rebuilt = true;

                var place = HandPlace(plan, i, n, 1);
                var hit = MakeHandSlot(fan.Container, place.x, place.y, place.angle, plan.CardWidth, plan.CardHeight);
                current.Objects.Add(hit.gameObject);
                var view = MakeCard(hit, card, true, cardScale, stateOf, inHand: true);
                var visual = (RectTransform)view.transform;
                var clicker = hit.GetComponent<Clickable>();
                clicker.Clicked = () => CardClicked?.Invoke(card, visual);
                clicker.HoverStart = () =>
                {
                    // Rises fully into view, grows, comes to the front and stands upright.
                    hit.SetAsLastSibling();
                    visual.localRotation = Quaternion.Inverse(hit.localRotation);
                    visual.localScale = Vector3.one * (cardScale * raisedScale);
                    view.Feel.SetLift(true, false);   // the hand raises the card itself: only the shadow is added
                    // Up to the bottom edge of the screen, but never lower than it rests: the teammate's small hand lies higher up and only grows.
                    float raisedCentreY = Mathf.Min(plan.RestCentreY, boardHeight - plan.CardHeight * raisedScale / 2 - raisedBottomGap);
                    visual.position = root.TransformPoint(new Vector3(place.x, -raisedCentreY, 0));
                    CardHovered?.Invoke(card);
                };
                // The raised card tilts a little towards the pointer, like a card held in the hand.
                clicker.PointerMoved = screenPoint =>
                {
                    if (!CardView.IdleMotion) return;
                    RectTransformUtility.ScreenPointToLocalPointInRectangle(visual, screenPoint, Ui.PointerCamera, out var local);
                    float nx = Mathf.Clamp(local.x / CardHalfWidth, -1f, 1f), ny = Mathf.Clamp(local.y / CardHalfHeight, -1f, 1f);   // (local = in the card's own units)
                    visual.localRotation = Quaternion.Inverse(hit.localRotation) * Quaternion.Euler(-ny * tilt, nx * tilt, 0);
                };
                clicker.HoverEnd = () =>
                {
                    RestoreFanOrder(fan);   // (the old index may be stale: cards of the fan are redrawn one by one)
                    view.Feel.SetLift(false, false);
                    visual.localPosition = Vector3.zero;
                    visual.localRotation = Quaternion.identity;
                    visual.localScale = Vector3.one * cardScale;
                };
            }
            if (rebuilt) RestoreFanOrder(fan);
        }

        // The cards of a fan lie in order, the last one on top. After a hover (the raised card was brought to the front) or after some cards were
        // redrawn, put them back in that order.
        private void RestoreFanOrder(HandFan fan)
        {
            int next = 0;
            for (int i = 0; drawn.TryGetValue(fan.KeyPrefix + i, out var entry); i++)
                if (entry.Objects.Count > 0 && entry.Objects[0] != null) entry.Objects[0].transform.SetSiblingIndex(next++);
        }

        // An opponent's hand: only card backs, along the top edge, rotated 180 degrees, about 40% visible. seat = whose hand it is.
        private void DrawBackHand(HandFan fan, Seat seat, int count)
        {
            var plan = fan.Plan;
            int teamIndex = seat.Team.Index;   // the card back to show; also in the signature, because the hover below remembers this seat
            for (int i = 0; i < count; i++)
            {
                string key = fan.KeyPrefix + i, signature = $"{count}|{teamIndex}|{seat.Index}";
                if (Keep(key, signature, null)) continue;
                Begin(key, signature);

                var place = HandPlace(plan, i, count, -1);
                var hit = MakeHandSlot(fan.Container, place.x, place.y, place.angle, plan.CardWidth, plan.CardHeight);
                current.Objects.Add(hit.gameObject);
                var view = MakeCard(hit, null, false, plan.CardWidth / 300f, null);
                view.SetBack(Theme.BackFor(teamIndex));
                var visual = (RectTransform)view.transform;
                var clicker = hit.GetComponent<Clickable>();
                clicker.HoverStart = () =>
                {
                    visual.localPosition = new Vector3(0, -14, 0);   // lifts a little (towards the player's side after the 180 rotation: down on screen)
                    FoeHandHovered?.Invoke(seat, count);
                };
                clicker.HoverEnd = () => visual.localPosition = Vector3.zero;
            }
        }

        // An opponent's hand that a card makes shown to the viewer (Night Warden, Ivory Totem, Umber Keeper): the same fan along the top edge, the faces up and
        // upright. Only the lower part of each card shows (the hand hangs from the edge); a card under the pointer fills the card viewer with its whole face.
        private void DrawShownFoeHand(HandFan fan, IList<Card> cards, Func<Card, CardState> stateOf)
        {
            var plan = fan.Plan;
            int count = cards.Count;
            for (int i = 0; i < count; i++)
            {
                var card = cards[i];
                string key = fan.KeyPrefix + i, signature = $"shown|{count}|{Id(card)}|{stateOf(card)}|{(int)plan.CentreX}";
                if (Keep(key, signature, stateOf)) continue;
                Begin(key, signature);

                var place = HandPlace(plan, i, count, -1);
                var hit = MakeHandSlot(fan.Container, place.x, place.y, place.angle, plan.CardWidth, plan.CardHeight);
                current.Objects.Add(hit.gameObject);
                var view = MakeCard(hit, card, true, plan.CardWidth / 300f, stateOf, inHand: true);
                var visual = (RectTransform)view.transform;
                visual.localRotation = Quaternion.Euler(0, 0, 180);   // the fan hangs turned round: this turns the face the right way up again
                var clicker = hit.GetComponent<Clickable>();
                clicker.HoverStart = () =>
                {
                    visual.localPosition = new Vector3(0, 14, 0);
                    CardHovered?.Invoke(card);
                };
                clicker.HoverEnd = () => visual.localPosition = Vector3.zero;
            }
        }

        // An invisible rectangle (the hit area) centred on cx, cy, tilted by angle, with the pointer callbacks.
        private static RectTransform MakeHandSlot(RectTransform parent, float cx, float cy, float angle, float w, float h)
        {
            var rect = Ui.Rect(parent, "HandCard");
            rect.anchorMin = rect.anchorMax = new Vector2(0, 1);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = new Vector2(cx, -cy);
            rect.sizeDelta = new Vector2(w, h);
            rect.localRotation = Quaternion.Euler(0, 0, angle);
            rect.gameObject.AddComponent<Image>().color = Color.clear;
            rect.gameObject.AddComponent<Clickable>().Inspect = true;
            return rect;
        }
    }
}

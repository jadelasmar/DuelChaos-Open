using System;
using System.Collections.Generic;
using System.Linq;
using DuelChaos.Engine;
using UnityEngine;

namespace DuelChaos.View
{
    // What the player can point at and pick: highlights, hover, clicks, the card menu and the phase buttons.
    public partial class DuelController
    {
        // While one of your hand cards is selected and could be played, the empty zones it could go to glow.
        private ZoneKind? LegalZoneKind()
        {
            if (selected == null || choosingTarget || selected.Zone != Zone.Hand || prompts.IsOpen) return null;
            if (!ActionsFor(selected).Any(action => action.WhyNot == null)) return null;
            return selected.Kind == CardKind.Monster ? ZoneKind.Monster : ZoneKind.SpellTrap;
        }

        // The highlight of each card (Docs/mockups/card-states.png).
        private CardState StateOf(Card card)
        {
            // A pick-cards or chain prompt: the cards you may pick glow, picked ones show as targeted.
            var promptCards = prompts.IsOpen ? prompts.PromptCards : null;
            if (promptCards != null)
                return prompts.IsPicked(card) ? CardState.Targeted
                     : promptCards.Contains(card) ? (prompts.IsSidePick ? (card.Seat.Team == Viewer.Team ? CardState.SelectableYou : CardState.SelectableFoe) : CardState.Selectable)
                     : prompts.IsBarPick ? CardState.DimmedSoft   // choosing on the board: what can not be picked is dimmed a little
                     : CardState.Normal;

            if (choosingTarget)
            {
                if (card == selected) return CardState.Attacker;
                if (card.Zone == Zone.Hand && card.Seat == Viewer) return CardState.Dimmed;   // only targets matter now
                var forecast = ForecastFor(card);
                if (forecast == null) return CardState.Normal;
                switch (forecast.Value.Outcome)
                {
                    case BattleOutcome.Win: return CardState.AttackWin;
                    case BattleOutcome.Draw: return CardState.AttackDraw;
                    case BattleOutcome.Lose: return CardState.AttackLose;
                    default: return CardState.AttackUnknown;
                }
            }

            if (IsEquipPartnerOfHovered(card)) return CardState.EquipLinked;
            if (card.Seat != Viewer) return CardState.Normal;
            if (card == selected) return CardState.Selected;
            bool anyLegal = ActionsFor(card).Any(action => action.WhyNot == null);
            if (card.Zone == Zone.Hand) return anyLegal ? CardState.Normal : CardState.Dimmed;
            return anyLegal ? CardState.Selectable : CardState.Normal;
        }

        // While your attacker chooses a target: what attacking this monster would do (null = it is not a monster the attacker can hit).
        private BattleForecast? ForecastFor(Card card)
        {
            if (!choosingTarget || selected == null || card == null) return null;
            bool foeMonster = card.Seat.Team != Viewer.Team && card.Zone == Zone.MonsterZone;
            if (!foeMonster || Engine.CheckAttack(selected, card) != null) return null;
            return BattleForecast.Of(selected, card);
        }

        // Hidden information: what the viewer is allowed to look at. The rule itself is the engine's (DuelEngine.CanSee): the one place
        // the screen, a server's filter and the tests all ask. A replay shows everything.
        private bool CanSee(Card card) => IsReplay || Engine.CanSee(card, Viewer);

        private void Hover(Card card)
        {
            if (!CanSee(card)) return;
            hud.ShowInViewer(hoverInfo.Hand(card));
        }

        private void FoeHandHover(Seat seat, int count)
        {
            hud.ShowInViewer(hoverInfo.FoeHand(seat, count));
        }

        // The card under the pointer on the board (null = none): its Equip partner glows rift light.
        private Card hoveredCard;

        private void SetHoveredCard(Card card)
        {
            if (hoveredCard == card) return;
            hoveredCard = card;
            dirty = true;
        }

        private bool IsEquipPartnerOfHovered(Card card) =>
            hoveredCard != null && card != hoveredCard && (hoveredCard.EquippedMonster == card || card.EquippedMonster == hoveredCard);

        private void ZoneHover(ZoneKind kind, Seat seat, int index)
        {
            var zone = hoverInfo.OfZone(kind, seat, index);
            SetHoveredCard(zone.hovered);
            hud.ShowInViewer(zone.info);
        }

        internal static ViewerInfo CardInfo(Card card, string chip, Color chipColour, string extra) => HoverInfo.CardInfo(card, chip, chipColour, extra);

        // ---------------- Input ----------------

        private void OnCardClicked(Card card, RectTransform view)
        {
            if (Engine.IsOver || openingDeal || IsReplay) return;

            if (prompts.IsOpen)
            {
                prompts.BoardCardClicked(card);
                return;
            }

            if (choosingTarget)
            {
                var attacker = selected;
                ClearSelection();
                if (card.Seat.Team != Viewer.Team && card.Zone == Zone.MonsterZone)
                    Send(e => e.Attack(attacker, card));
                return;
            }

            // Out of turn nothing can be done with a card, so a tap on your own card just shows it, with the reason.
            if (card.Seat == Viewer && Engine.ActiveSeat != Viewer && !IsTestLab)
            {
                if (card == selected) { ClearSelection(); return; }
                ClearSelection();
                hud.ShowInViewer(hoverInfo.NotYourTurn(card));
                var muteOnly = new List<CardAction>();   // muting responses is a screen setting, allowed on any turn
                AddMuteToggle(card, muteOnly);
                if (muteOnly.Count == 0) return;
                selected = card;
                dirty = true;
                menu.Show(view, muteOnly, onCard: card.Zone == Zone.Hand);
                return;
            }

            var actions = cardActions.ForViewer(card, Viewer);   // (the opponent's cards only get the test tools; a teammate's Mossy Crane its Fusion Summon)
            if (card == selected || (actions.Count == 0 && card.Seat != Viewer && !IsTestLab))
            {
                ClearSelection();
                return;
            }

            if (IsTestLab) actions.AddRange(cardActions.TestTools(card));
            if (actions.Count == 0) { ClearSelection(); return; }

            // A greyed hand card: tapping it just explains why (mockup: "tap -> why-not toast").
            if (card.Zone == Zone.Hand && actions.All(action => action.WhyNot != null))
            {
                ClearSelection();
                WhyNot(actions[0].WhyNot);
                return;
            }

            // Battle Phase: a monster whose only legal action is an attack needs no menu. Attack asks for the target next (tap it), a direct attack
            // (the foe has no monsters) goes at once. Any other legal action (an effect) keeps the menu.
            if (!IsTestLab && card.Seat == Viewer && card.Zone == Zone.MonsterZone)
            {
                var legal = actions.Where(action => action.WhyNot == null).ToList();
                if (legal.Count == 1 && (legal[0].Label == "Attack" || legal[0].Label == "Direct attack")) { legal[0].Run(); return; }
            }

            if (card.Seat == Viewer) AddMuteToggle(card, actions);
            selected = card;
            dirty = true;
            AudioLibrary.Play(AudioEvents.CardPick);
            menu.Show(view, actions, onCard: card.Zone == Zone.Hand);
        }

        // A click on a zone. Graveyards, the banished zone and your own Fusion Deck open the pile browser (newest card first; the Fusion Deck in its own order).
        private void OnZoneClicked(ZoneKind kind, Seat seat, int index)
        {
            if (prompts.IsZonePick)   // a zone question is open: a Monster Zone is picked or dropped, nothing else reacts
            {
                if (kind == ZoneKind.Monster) prompts.ZoneClicked(seat, index);
                return;
            }
            // The test lab: an empty zone of any player, or a player's Deck, opens the Card Lab's picker next to it.
            var lab = Lab;
            if (lab != null && lab.Active && IsTestLab && !choosingTarget && !prompts.IsOpen && LabCanAddAt(kind, seat, index))
            {
                ClearSelection();
                lab.OpenPicker(kind, seat, index, board.ZoneCentre(seat, kind, index));
                return;
            }
            if ((kind != ZoneKind.Grave && kind != ZoneKind.Banished && kind != ZoneKind.Fusion) || prompts.IsOpen) return;
            if (kind == ZoneKind.Fusion && seat != Viewer) return;   // a Fusion Deck is secret: only its owner looks through it, the others see how many cards it holds
            ClearSelection();
            AudioLibrary.Play(AudioEvents.Cursor);   // going into a pile: the cursor sound on the click (no sound on any hover)
            var side = seat.Team == Viewer.Team ? theme.you : theme.foe;   // the heading wears the colour of the side the pile belongs to
            string owner = hoverInfo.OwnerName(seat);   // "Your", "Teammate's" or "Opponent's", like ZoneHover
            // One browser with the tabs Graveyard and Banished (and your own Fusion Deck); the Banished and EXTRA counters open it on their tab.
            pile.ShowTabs(owner, seat.Graveyard.AsEnumerable().Reverse().ToList(), seat.Banished.AsEnumerable().Reverse().ToList(),
                          kind == ZoneKind.Banished ? PileTab.Banished : kind == ZoneKind.Fusion ? PileTab.Fusion : PileTab.Graveyard, side,
                          seat == Viewer ? seat.ExtraDeck.ToList() : null);
        }

        // The places where the Card Lab adds a card: an empty Monster / Spell & Trap / Field Zone, or a Deck (for the hand, the Graveyard or the Deck).
        private static bool LabCanAddAt(ZoneKind kind, Seat seat, int index)
        {
            switch (kind)
            {
                case ZoneKind.Monster: return seat.MonsterZones[index] == null;
                case ZoneKind.SpellTrap: return seat.SpellTrapZones[index] == null;
                case ZoneKind.Field: return seat.Team.FieldSpell == null;
                case ZoneKind.Deck: return true;
                default: return false;
            }
        }

        public List<CardAction> ActionsFor(Card card) => cardActions.For(card);

        // Under Activate / Set: "Mute responses" (the game stops asking whether to respond with this card) or, when it is muted, "Unmute responses".
        // Only Spells and Traps can respond, so only they get it. It is a screen setting, not a game action: nothing goes to the engine or the network.
        private void AddMuteToggle(Card card, List<CardAction> actions)
        {
            if (card.Kind == CardKind.Monster || (card.Zone != Zone.Hand && card.Zone != Zone.SpellTrapZone && card.Zone != Zone.FieldZone)) return;
            bool muted = ResponseSettings.IsMuted(card.Name);
            actions.Add(new CardAction(muted ? "Unmute responses" : "Mute responses", null, () =>
            {
                ClearSelection();
                if (muted) ResponseSettings.Unmute(card.Name); else ResponseSettings.Mute(new[] { card.Name });
                hud.Toast(muted ? $"{card.Name}: you will be asked to respond again." : $"{card.Name}: you won't be asked to respond with it. Open its menu to unmute.");
                dirty = true;
            }));
        }

        private void StartChoosingTarget(Card attacker)
        {
            menu.Hide();
            AudioLibrary.Play(AudioEvents.Target);
            selected = attacker;
            choosingTarget = true;
            dirty = true;
            hud.Log("Choose a monster to attack (or click the opponent's LP to attack directly).", theme.muted);
        }

        private void ClearSelection()
        {
            selected = null;
            choosingTarget = false;
            menu?.Hide();
            hud?.CloseMenu();
            dirty = true;
        }

        // A phase button: ask the engine if the move is legal; if not, its reason becomes the why-not toast.
        private void PhaseButton(Phase target)
        {
            ClearSelection();
            if (Engine.IsOver || Engine.ActiveSeat != Viewer || !ScreenInSync) return;   // opponent's turn, or the screen is still catching up
            if (!Engine.CanGoToPhase(target, out var why)) WhyNot(why);
            else Send(e => e.GoToPhase(target));
        }
    }
}

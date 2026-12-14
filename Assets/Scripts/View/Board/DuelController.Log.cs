using System.Collections.Generic;
using DuelChaos.Engine;
using UnityEngine;

namespace DuelChaos.View
{
    // The engine's messages turned into log lines, banners and toasts, and the players' names.
    public partial class DuelController
    {
        // ---------------- Messages -> log ----------------

        private void Handle(DuelMessage message)
        {
            var line = LogText.Describe(message, Engine, SeatName, AffectLabel);   // every line that names a card: hidden cards are named only to the teams that may see them
            if (line.HasValue) Log(line.Value.line, line.Value.about);
            switch (message)
            {
                case NewPhaseMessage phaseChange:
                    shownPhase = phaseChange.Phase;
                    inBattle = false;
                    battleAttacker = null;
                    if (phaseChange.Phase == Phase.Battle) AudioLibrary.Play(AudioEvents.BattlePhase);
                    PhaseBanner(phaseChange.Phase);
                    hud.Log(DuelEngine.PhaseName(phaseChange.Phase) + ".", theme.muted);
                    break;
                case NewTurnMessage turn:
                    if (turn.TurnNumber > 1)
                    {
                        AudioLibrary.Play(AudioEvents.TurnChange);
                        lastTurnChange = Time.unscaledTime;
                    }
                    CheckMusicMood();
                    yourTurnPending = true;   // one screen: the Viewer only follows the new seat in Refresh, so Update decides later
                    Log($"Turn {turn.TurnNumber}: {SeatName(turn.Seat)} begins.", turn.Seat);
                    break;
                case CardMovedMessage _:
                    break;
                case LifeChangedMessage life:
                    int delta = life.NewLifePoints - lastLife[life.Team];
                    lastLife[life.Team] = life.NewLifePoints;
                    lastLifeDelta = delta;
                    hud.SetLife(life.Team, life.NewLifePoints);
                    CheckMusicMood();
                    string who = TeamName(life.Team);
                    if (delta < 0) hud.Log($"{who} loses {Ui.Format(-delta)} LP.", theme.danger);
                    else hud.Log($"{who} gains {Ui.Format(delta)} LP.", life.Team);
                    break;
                case PositionChangedMessage _:
                    break;
                case AttackMessage attack:
                    inBattle = true;
                    if (attack.Target == null) CentreBanner("DIRECT ATTACK", BannerSize.Medium);
                    break;
                case DeckShuffledMessage shuffled:
                    Log($"{SeatName(shuffled.Seat)}'s Deck is shuffled.", shuffled.Seat);
                    break;
                case DeckSearchedMessage search:
                    Log(search.Found > 0 ? $"{SeatName(search.Seat)} looks through their Deck: {search.Found} found." : $"{SeatName(search.Seat)} looks through their Deck: no copies found.", search.Seat);
                    break;
                case CardLookedAtMessage look:   // Inspection, Copper Keeper: that a look happened, never which card
                    Log(look.FromHand ? $"{SeatName(look.Looker)} looked at a card in {SeatName(look.Owner)}'s hand." : $"{SeatName(look.Looker)} looked at a face-down card of {SeatName(look.Owner)}.", look.Looker);
                    break;
                case TurnSkippedMessage skippedTurn:   // Gamble: a turn with no phase at all
                    CentreBanner("TURN SKIPPED", BannerSize.Medium);
                    Log($"{SeatName(skippedTurn.Seat)} skips turn {skippedTurn.TurnNumber}.", skippedTurn.Seat);
                    break;
                case DrawSkippedMessage skipped:
                    Log($"{skipped.Seat.Label} skips the Draw Phase.", skipped.Seat);
                    break;
                case CardDeclaredMessage _:
                    break;
                case EffectNegatedMessage negated:
                    // Slate Keeper stopped a FLIP effect, Hollow Sprite or Crimson Golem a Trap or Spell: say so, with the cancel sound (the toast also writes the log line).
                    hud.Toast($"{negated.Negated}: {(negated.Negated.Kind == CardKind.Monster ? "FLIP effect" : "effect")} negated by {negated.Source}.", "Negated:", AudioEvents.Cancel);
                    break;
                case CardAffectedMessage _:
                    break;
                case CardNotUsableMessage notUsable:
                    NotUsableToast(notUsable);
                    break;
                case ChainStartMessage _:
                    chainResolving = false;
                    break;
                case ChainLinkMessage link:
                    if (link.Link.Number >= 2) CentreBanner("CHAIN " + link.Link.Number, BannerSize.Medium);
                    break;
                case ChainSolvingMessage solving:
                    chainResolving = true;
                    break;
                case ChainEndMessage _:
                    chainResolving = false;
                    break;
                case DuelEndMessage end:
                    // Name the loser: in hot-seat both players read this, so "the opponent" would be unclear. (2v2: "Team 2 wins".)
                    string loser = TeamName(Engine.OpposingTeam(end.WinningTeam));
                    string reason = end.Reason == EndReason.DeckOut ? $"{loser} could not draw."
                                  : end.Reason == EndReason.Surrender ? $"{loser} surrendered."
                                  : $"{loser}'s LP reached 0.";
                    hud.Log($"{TeamName(end.WinningTeam)} wins! {reason}", theme.focus);
                    if (IsReplay) break;   // a replay ends on the board: the bar shows it is over and Play starts it again
                    MusicDirector.EndDuel(!NetworkDuel || end.WinningTeam == Viewer.Team);   // one screen shared by both teams (the Card Lab, a test): the winner's jingle
                    string endTitle = $"{TeamName(end.WinningTeam)} wins";
                    if (EffectsOn)
                    {
                        CentreBanner(end.WinningTeam == Viewer.Team ? "VICTORY" : "DEFEAT", BannerSize.Large);
                        StartCoroutine(ShowEndAfterBanner(endTitle, reason));
                    }
                    else prompts.ShowEnd(endTitle, reason);
                    recorder?.Finish(LiveEngine);   // the replay of this duel is saved (LAN and online only)
                    break;
            }
        }

        private void Log(string line, Seat about) => hud.Log(line, about.Team);
        private void Log(LogLine line, Seat about) => hud.Log(IsTestLab ? LogLine.Plain(line.Full) : line, about.Team);   // the test lab is one person's tool: everything is shown

        // A Set card that waited for this window could not be used (Hollow Mantle...): its controller's team is told why, by name. Nobody else is: the text would
        // name a face-down card (the reason alone gives it away). Hot-seat: the screen may face the other team right now, so the toast waits for the owner's team.
        private readonly List<(Team team, string text)> pendingToasts = new List<(Team, string)>();

        private void NotUsableToast(CardNotUsableMessage notUsable)
        {
            var line = LogText.NotUsable(notUsable);
            var team = notUsable.Card.Seat.Team;
            Log(line, notUsable.Card.Seat);
            switch (LogText.NotUsableRoute(team, Viewer.Team, IsTestLab, LocalTurnIndex < 0))
            {
                case LogText.ToastRoute.Now: hud.Toast(line.Full, log: false); break;
                case LogText.ToastRoute.WhenOwnerLooks: pendingToasts.Add((team, line.Full)); break;
            }
        }

        private void ShowPendingToasts()
        {
            if (pendingToasts.Count == 0) return;
            int shown = pendingToasts.FindLastIndex(toast => toast.team == Viewer.Team);
            if (shown >= 0) hud.Toast(pendingToasts[shown].text, log: false);
            pendingToasts.RemoveAll(toast => toast.team == Viewer.Team);
        }

        // ---------------- Names of the players ----------------

        private string TeamName(Team team) => names.OfTeam(team);

        public string SeatName(Seat seat) => names.OfSeat(seat);
    }
}

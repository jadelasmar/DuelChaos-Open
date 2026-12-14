using System;
using System.Collections;
using System.Collections.Generic;
using DuelChaos.Engine;
using UnityEngine;
using UnityEngine.UI;

namespace DuelChaos.View
{
    // The Card Lab of the test lab (every build): a sandbox to put any card of the pool on the table and try it.
    //   - click an empty zone of any player, or a player's Deck (for the hand, the Graveyard or the top of the Deck): the small picker opens there (LabPicker);
    //   - CLEAR takes every card off the table for the next try;
    //   - PLAY EFFECT: one button for each moment (summon, attack, damage, draw, flip, chain). It sets the table up quietly, then does the action through
    //     the engine, so the real animation plays and can be watched again and again.
    // It only calls DuelEngine.Debug... methods (through DuelController.SendQuiet), so the view still never changes the duel itself.
    public class CardLab
    {
        private readonly DuelController duel;
        private readonly LabPicker picker;
        private readonly Button clearButton, drawButton;
        private List<LabCards.Entry> cards = new List<LabCards.Entry>();

        public bool Active { get; private set; }   // the test lab runs: CLEAR is shown and empty zones open the picker

        private readonly List<GameObject> playControls = new List<GameObject>();   // the rows of PLAY EFFECT buttons
        private Button playToggle;                                                 // one button folds them away: they would cover the board on a phone
        private bool rowsOpen;
        private const string RowsKey = "DuelChaos.LabRowsOpen";
        private const string WeakMonster = "N01", StrongMonster = "N16", TargetSpell = "S03";   // 300 ATK; 2700 ATK, two Tributes; destroys 1 face-up monster
        public const string OpenLabKey = "DuelChaos.OpenLab";   // set by the Editor menu DuelChaos > Card Lab: the next start goes straight into the test lab

        // tools: the list of the button on the YOU plate; CLEAR and DRAW 5 are its entries `first` and `first + 1`, greyed out until the test lab runs.
        public CardLab(RectTransform screen, ToolMenu tools, int first, DuelController controller)
        {
            duel = controller;
            clearButton = tools.AddRow("LabClear", "CLEAR", first, Clear);
            drawButton = tools.AddRow("LabDraw5", "DRAW 5", first + 1, DrawFive);
            Ui.Restyle(clearButton, ButtonStyle.Disabled);
            Ui.Restyle(drawButton, ButtonStyle.Disabled);
            picker = new LabPicker(screen, controller);
            BuildPlayRow(screen);
        }

        // The test lab starts: CLEAR and DRAW 5 work and empty zones open the picker.
        public void Enter()
        {
            Active = true;
            cards = LabCards.Build();
            Ui.Restyle(clearButton, ButtonStyle.Secondary);
            Ui.Restyle(drawButton, ButtonStyle.Secondary);
            playToggle.gameObject.SetActive(true);
            ApplyRows();
        }

        // PLAY EFFECT folds the rows away or opens them; the choice is saved. A phone starts folded, a desktop open.
        private void ToggleRows()
        {
            rowsOpen = !rowsOpen;
            PlayerPrefs.SetInt(RowsKey, rowsOpen ? 1 : 0);
            ApplyRows();
        }

        private void ApplyRows()
        {
            Ui.SetLabel(playToggle, rowsOpen ? "PLAY EFFECT -" : "PLAY EFFECT +");
            foreach (var control in playControls) control.SetActive(Active && rowsOpen);
        }

        // A click on an empty zone (or a Deck) of a player: the picker opens next to it.
        public void OpenPicker(ZoneKind kind, Seat seat, int index, Vector3 zoneCentre)
        {
            if (!Active) return;
            if (!duel.CanUseLab) { duel.LabProblem("Wait: the duel is busy (an effect or a question)."); return; }
            picker.Open(kind, seat, index, zoneCentre, cards);
        }

        // CLEAR: every card leaves the table, for every player.
        private const string OnlyInTheLab = "Only in the Card Lab (main menu, CARD LAB).";

        private void Clear()
        {
            if (!Active) { duel.LabProblem(OnlyInTheLab); return; }
            if (!duel.CanUseLab) { duel.LabProblem("Wait: the duel is busy (an effect or a question)."); return; }
            picker.Close();
            duel.CloseCardMenus();
            duel.SendQuiet(e => e.DebugClearTable());
            duel.LabNote("The table is empty.");
        }

        // DRAW 5: the player at the screen draws five cards at once (no effects: the cards are simply in the hand).
        private void DrawFive()
        {
            if (!Active) { duel.LabProblem(OnlyInTheLab); return; }
            if (!duel.CanUseLab) { duel.LabProblem("Wait: the duel is busy (an effect or a question)."); return; }
            var seat = duel.Viewer;
            duel.SendQuiet(e => e.DebugDrawCards(seat, 5));
            duel.LabNote($"{duel.SeatName(seat)} draws 5 cards.");
        }

        // ---- Play effect ----

        // The PLAY EFFECT buttons, five rows of 4 to 5 (34 units apart) at the top right of the screen: each row ends 170 units from the right edge and a
        // toggle to the left of the first row folds them all away (a phone keeps them folded: they would cover the board).
        private void BuildPlayRow(RectTransform screen)
        {
            var rows = new[]
            {
                new (string label, Action play)[] { ("SUMMON", PlaySummon), ("ATTACK", PlayAttack), ("DAMAGE", PlayDamage), ("DRAW", PlayDraw), ("CHAIN", PlayChain) },
                new (string label, Action play)[] { ("DESTROY", PlayDestroy), ("BANISH", PlayBanish), ("FLIP", PlayFlip), ("POSITION", PlayPosition) },
                new (string label, Action play)[] { ("DISCARD", PlayDiscard), ("RETURN", PlayReturn), ("DECK", PlayToDeck), ("TRIBUTE", PlayTribute) },
                new (string label, Action play)[] { ("TRAP", PlayTrap), ("NEGATE", PlayNegate), ("EQUIP", PlayEquip) },
            };
            const float step = 104, first = 170;   // (a button is 96 wide: DESTROY and CONTROL in 18-unit text need about 90)
            rowsOpen = PlayerPrefs.GetInt(RowsKey, HudView.Compact ? 0 : 1) == 1;
            playToggle = Ui.Button(screen, "LabPlayToggle", "", ButtonStyle.Secondary, ToggleRows, 14);
            ((RectTransform)playToggle.transform).At(HudView.CanvasWidth - first - (rows[0].Length - 1) * step - 150, 64, 140, 30);
            playToggle.gameObject.SetActive(false);
            for (int row = 0; row < rows.Length; row++)
            {
                var moments = rows[row];
                for (int i = 0; i < moments.Length; i++)
                {
                    var play = moments[i].play;
                    var button = Ui.Button(screen, "LabPlay_" + moments[i].label, moments[i].label, ButtonStyle.Secondary, () => Play(play), 14);
                    ((RectTransform)button.transform).At(HudView.CanvasWidth - first - (moments.Length - 1 - i) * step, 64 + row * 34, 96, 30);
                    playControls.Add(button.gameObject);
                }
            }
            foreach (var control in playControls) control.SetActive(false);
        }

        // The benchmark (PerfRun, duel-fx): the PLAY EFFECT moments one after the other for `seconds`, each when the screen has caught up with the last. A moment that
        // leaves a question open is answered with a pass; one that stays blocked for 8 s ends the script and says where (reported in the result).
        public IEnumerator PerfScript(float seconds, Action<string> note)
        {
            var script = new (string name, Action play)[]
            {
                ("SUMMON", PlaySummon), ("ATTACK", PlayAttack), ("DAMAGE", PlayDamage), ("DRAW", PlayDraw), ("DESTROY", PlayDestroy), ("BANISH", PlayBanish), ("FLIP", PlayFlip),
                ("POSITION", PlayPosition), ("DISCARD", PlayDiscard), ("RETURN", PlayReturn), ("DECK", PlayToDeck), ("TRIBUTE", PlayTribute), ("TRAP", PlayTrap),
                ("EQUIP", PlayEquip),
            };
            float end = Time.unscaledTime + seconds;
            int next = 0, played = 0;
            while (Time.unscaledTime < end)
            {
                float giveUp = Time.unscaledTime + 8f;
                while (!duel.CanUseLab && Time.unscaledTime < giveUp)
                {
                    if (Engine.PendingPrompt != null) duel.Send(e => e.Pass());
                    yield return null;
                }
                if (!duel.CanUseLab) { note($"stalled at {script[(next + script.Length - 1) % script.Length].name} after {played} effects"); yield break; }
                Play(script[next % script.Length].play);
                next++; played++;
                yield return null;
                yield return null;
            }
            note($"{played} effects played");
        }

        private void Play(Action play)
        {
            if (!duel.CanUseLab) { duel.LabProblem("Wait: the duel is busy (an effect or a question)."); return; }
            picker.Close();
            duel.CloseCardMenus();
            play();
        }

        private DuelEngine Engine => duel.LiveEngine;
        private Seat Foe(Seat seat) => Engine.Opponents(seat)[0];

        // After a battle the turn is in its Battle Phase, where nothing can be summoned or activated: go on to Main 2.
        private static void BackToMain(DuelEngine e)
        {
            if (e.CurrentPhase == Phase.Battle) e.DebugSkipToPhase(Phase.Main2);
        }

        private void PlaySummon()
        {
            var seat = Engine.ActiveSeat;
            var card = CardFactory.FromCode(WeakMonster);
            duel.LabPlay(e => { BackToMain(e); e.DebugAddToHand(seat, card); }, e => e.NormalSummon(card));
        }

        private void PlayAttack()
        {
            if (Engine.TurnNumber < Engine.FirstBattleTurn) { duel.LabProblem($"No attacks before turn {Engine.FirstBattleTurn}: end the turn first."); return; }
            if (Engine.CurrentPhase > Phase.Battle) { duel.LabProblem("It is too late in this turn to attack: end the turn first."); return; }
            var seat = Engine.ActiveSeat;
            var attacker = CardFactory.FromCode(StrongMonster);
            var target = CardFactory.FromCode(WeakMonster);
            duel.LabPlay(e =>
            {
                e.DebugPlace(attacker, seat, Zone.MonsterZone);
                e.DebugPlace(target, Foe(seat), Zone.MonsterZone);
                e.DebugSkipToPhase(Phase.Battle);
            }, e => e.Attack(attacker, target));
        }

        private void PlayDamage()
        {
            var team = Engine.ActiveSeat.Team;
            duel.LabPlay(e => { }, e => e.DebugSetLifePoints(team, Math.Max(1, team.LifePoints - 1000)));
        }

        private void PlayDraw()
        {
            var seat = Engine.ActiveSeat;
            var card = CardFactory.FromCode(WeakMonster);
            duel.LabPlay(e => { }, e => e.DebugAddToHand(seat, card));
        }

        private void PlayFlip()
        {
            var seat = Engine.ActiveSeat;
            var card = CardFactory.FromCode(WeakMonster);
            duel.LabPlay(e => { BackToMain(e); e.DebugPlace(card, seat, Zone.MonsterZone, Position.FaceDownDefense); }, e => e.DebugTurnCard(card, Position.FaceUpAttack));
        }

        private void PlayChain()
        {
            var seat = Engine.ActiveSeat;
            var spell = CardFactory.FromCode(TargetSpell);
            var target = CardFactory.FromCode(WeakMonster);
            duel.LabPlay(e => { BackToMain(e); e.DebugPlace(target, Foe(seat), Zone.MonsterZone); e.DebugAddToHand(seat, spell); }, e => e.Activate(spell));
        }

        // A monster of the weak kind on your field, quietly; then the action does what an effect would do to it.
        private void OnYourMonster(Action<DuelEngine, Card> prepare, Action<DuelEngine, Card> show)
        {
            var seat = Engine.ActiveSeat;
            var card = CardFactory.FromCode(WeakMonster);
            duel.LabPlay(e => { BackToMain(e); e.DebugPlace(card, seat, Zone.MonsterZone); prepare?.Invoke(e, card); }, e => show(e, card));
        }

        private void PlayDestroy() => OnYourMonster(null, (e, card) => e.DebugDestroy(card));

        private void PlayBanish() => OnYourMonster(null, (e, card) => e.DebugMove(card, Zone.Banished));

        private void PlayPosition() => OnYourMonster(null, (e, card) => e.DebugTurnCard(card, Position.FaceUpDefense));

        private void PlayReturn() => OnYourMonster(null, (e, card) => e.DebugMove(card, Zone.Hand));

        private void PlayToDeck() => OnYourMonster(null, (e, card) => e.DebugMove(card, Zone.Deck));

        private void PlayDiscard()
        {
            var seat = Engine.ActiveSeat;
            var card = CardFactory.FromCode(WeakMonster);
            duel.LabPlay(e => e.DebugAddToHand(seat, card), e => e.DebugMove(card, Zone.Graveyard));
        }

        // A Tribute Summon: two weak monsters are offered for the strong one.
        private void PlayTribute()
        {
            var seat = Engine.ActiveSeat;
            var strong = CardFactory.FromCode(StrongMonster);
            var offered = new List<Card> { CardFactory.FromCode(WeakMonster), CardFactory.FromCode(WeakMonster) };
            duel.LabPlay(e =>
            {
                BackToMain(e);
                foreach (var tribute in offered) e.DebugPlace(tribute, seat, Zone.MonsterZone);
                e.DebugAddToHand(seat, strong);
            }, e => e.NormalSummon(strong, offered));
        }

        // ---- chains, targets, the table ----

        // Cards of the pool, so the real effects play: a Continuous Trap that brings a monster back, a Counter Trap that negates, an Equip Card with
        // its beam and the reaction of its target.
        private const string TrapCard = "T06", CounterTrapCard = "T04", EquipSpell = "S06";

        // Your weak monster on your field and a spell from the hand: the spell is activated.
        private void CastOnYourMonster(string spellCode)
        {
            var seat = Engine.ActiveSeat;
            var spell = CardFactory.FromCode(spellCode);
            var monster = CardFactory.FromCode(WeakMonster);
            duel.LabPlay(e => { BackToMain(e); e.DebugPlace(monster, seat, Zone.MonsterZone); e.DebugAddToHand(seat, spell); }, e => e.Activate(spell));
        }

        // A Trap Set face-down on your side is activated: it snaps face-up and brings the monster of your Graveyard back.
        private void PlayTrap()
        {
            var seat = Engine.ActiveSeat;
            var trap = CardFactory.FromCode(TrapCard);
            var fallen = CardFactory.FromCode(WeakMonster);
            duel.LabPlay(e => { BackToMain(e); e.DebugPlace(trap, seat, Zone.SpellTrapZone, Position.FaceDownDefense); e.DebugPlace(fallen, seat, Zone.Graveyard); }, e => e.Activate(trap));
        }

        // Your spell is answered by a Counter Trap Set on the foe's side. The foe is asked: click Activate to negate.
        private void PlayNegate()
        {
            var seat = Engine.ActiveSeat;
            var foe = Foe(seat);
            var spell = CardFactory.FromCode(TargetSpell);
            var jammer = CardFactory.FromCode(CounterTrapCard);
            var target = CardFactory.FromCode(WeakMonster);
            var cost = CardFactory.FromCode(WeakMonster);   // the Counter Trap discards a card from its hand
            duel.LabPlay(e =>
            {
                BackToMain(e);
                e.DebugPlace(target, foe, Zone.MonsterZone);
                e.DebugPlace(jammer, foe, Zone.SpellTrapZone, Position.FaceDownDefense);
                e.DebugAddToHand(foe, cost);
                e.DebugAddToHand(seat, spell);
            }, e => e.Activate(spell));
            duel.LabNote("Answer the question for the foe: activate the Counter Trap to negate.");
        }

        // An Equip Card (+500 ATK): you pick the monster, light wraps around it and it swells.
        private void PlayEquip() => CastOnYourMonster(EquipSpell);
    }
}

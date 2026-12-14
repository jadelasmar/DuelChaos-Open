using System;
using System.Collections.Generic;
using System.Linq;

namespace DuelChaos.Engine
{
    // The rules engine. Plain C#, no UnityEngine, so tests can run it directly.
    //
    // How to use it:
    //   var engine = new DuelEngine(decks, 8000);
    //   engine.MessageSent += msg => ...;   // the UI listens here
    //   engine.Start();
    //   engine.GoToPhase(Phase.Battle);      // the active seat moves on (CanGoToPhase says if it is allowed)
    //   engine.EndTurn();                    // = GoToPhase(Phase.End), then the next seat's turn begins
    //
    // "partial" splits the class over several files: this file is the duel flow,
    // DuelEngine.Actions.cs holds summon / position / attack rules.
    public partial class DuelEngine : IDuelState, IDuelActions
    {
        public const int OpeningHandSize = 5;
        public const int MinDeckSize = 40;
        public const int HandLimit = 6;   // End Phase: discard down to this many cards

        public List<Team> Teams { get; } = new List<Team>();

        // Seats in the order they take turns, e.g. 2v2: Team1_A, Team2_A, Team1_B, Team2_B.
        public List<Seat> TurnOrder { get; } = new List<Seat>();

        public Seat ActiveSeat => TurnOrder[turnOrderIndex];

        // 2v2: two players per team (Docs/rules.md). Every 2v2 rule below reduces to the 1v1 rule when a team has one seat.
        public bool IsTagDuel => Teams[0].Seats.Count > 1;

        // The first turn with a Battle Phase: 2 in 1v1 (not the first turn), 4 in 2v2 (the first three players cannot attack).
        public int FirstBattleTurn => TurnOrder.Count;

        // The players of the other team, in turn order after this seat: the opponent who plays next comes first.
        public List<Seat> Opponents(Seat seat) => SeatsAfter(seat).Where(other => other.Team != seat.Team).ToList();

        // Every seat in turn order, the turn player first ("the turn player chooses first", RB p.50).
        public List<Seat> SeatsFromActive()
        {
            var order = new List<Seat> { ActiveSeat };
            order.AddRange(SeatsAfter(ActiveSeat));
            return order;
        }

        // Who may act first: the turn player, their teammate, then the opponents.
        public List<Seat> PriorityOrder()
        {
            var order = new List<Seat> { ActiveSeat };
            if (ActiveSeat.Teammate != null) order.Add(ActiveSeat.Teammate);
            order.AddRange(Opponents(ActiveSeat));
            return order;
        }
        public Phase CurrentPhase { get; private set; }
        public int TurnNumber { get; private set; }
        public bool IsOver { get; private set; }
        public Team Winner { get; private set; }

        // The test lab (Docs/project-status.md, "Test lab"): the duel starts with no cards at all, nobody draws, an empty deck does not lose, and there is
        // no hand limit. Every other rule stays the same, so a card behaves exactly as in a normal duel. The cards are added with the Debug... methods.
        public bool TestMode { get; }

        // The 2v2 test lab has full Decks (a card may draw, search or mill), so its turns draw as usual: each Draw Phase takes one card from the Deck.
        // The 1v1 test lab has empty Decks and leaves this off. An empty Deck still does nothing in the test lab.
        public bool DrawsInTestMode { get; set; }

        // Every message ever sent. Replaying this list = replaying the duel.
        public List<DuelMessage> Log { get; } = new List<DuelMessage>();
        public event Action<DuelMessage> MessageSent;

        private int turnOrderIndex;
        // LAN play: when set, every player action (summon, attack, answer ...) is first offered to this function with the method name and its
        // arguments. If it returns true the engine does NOT run the action itself: the network layer sends it to the host, and every machine
        // runs it later in the same order. Null (the default) = the action runs at once, as in hot-seat play and in all tests.
        public Func<string, object[], bool> Intercept;

        private readonly Random random;   // System.Random with a seed: same seed = same shuffle, useful for tests and replays

        // decksByTeam[team][seat] is the deck of that seat.
        // 1v1: two teams with one deck each. 2v2: two teams with two decks each.
        // minDeckSize: the rules say 40; a smaller number is for testing a deck that is still being built (Jad's deck).
        // testMode: see TestMode (use empty decks and minDeckSize 0 with it).
        public DuelEngine(List<Card>[][] decksByTeam, int startingLifePoints, int seed = 0, int firstTeam = 0, int minDeckSize = MinDeckSize, bool testMode = false, List<Card>[][] extraDecksByTeam = null)
        {
            if (decksByTeam.Length != 2)
                throw new ArgumentException("A duel needs exactly 2 teams.");

            TestMode = testMode;

            random = new Random(seed);

            for (int t = 0; t < decksByTeam.Length; t++)
            {
                var team = new Team(t, startingLifePoints);
                for (int s = 0; s < decksByTeam[t].Length; s++)
                {
                    var deck = decksByTeam[t][s];
                    if (deck.Count < minDeckSize)
                        throw new ArgumentException($"Deck of {team}_{(char)('A' + s)} has {deck.Count} cards, minimum is {minDeckSize}.");
                    // Copy the list so the engine never changes the caller's deck.
                    var seat = new Seat(team, s, new List<Card>(deck));
                    foreach (var card in seat.Deck) card.Engine = this;
                    if (extraDecksByTeam != null && t < extraDecksByTeam.Length && s < extraDecksByTeam[t].Length && extraDecksByTeam[t][s] != null)
                        foreach (var fusion in extraDecksByTeam[t][s])   // the Fusion Deck: its cards belong to this seat from the start
                        {
                            fusion.Seat = seat;
                            fusion.Zone = Zone.ExtraDeck;
                            fusion.Engine = this;
                            seat.ExtraDeck.Add(fusion);
                        }
                    team.Seats.Add(seat);
                }
                Teams.Add(team);
            }

            // Build the turn order: seat A of each team, then seat B of each team.
            // Starting from firstTeam gives Team1_A -> Team2_A -> Team1_B -> Team2_B.
            int seatsPerTeam = Teams[0].Seats.Count;
            for (int s = 0; s < seatsPerTeam; s++)
                for (int i = 0; i < Teams.Count; i++)
                    TurnOrder.Add(Teams[(firstTeam + i) % Teams.Count].Seats[s]);
        }

        // Shuffle, deal opening hands, and begin the first turn.
        public void Start()
        {
            foreach (var seat in TurnOrder)
                Shuffle(seat.Deck);

            if (!TestMode)   // the test lab starts with empty hands
                foreach (var seat in TurnOrder)
                    for (int i = 0; i < OpeningHandSize; i++)
                        Draw(seat, false);   // the opening hand is not a "draw" for cards like Cobalt Harrier

            turnOrderIndex = 0;
            Run(TurnStart());
        }

        // Phase flow (Docs/rules.md). Draw and Standby run by themselves when a turn begins, so the
        // player starts in Main 1. From Main 1: Battle or End. Main 2 only after Battle. First turn: no Battle, no Main 2.
        // Can the active seat go to this phase now? If not, reason says why (the UI shows it as the why-not toast).
        public bool CanGoToPhase(Phase target, out string reason)
        {
            reason = CheckGoToPhase(target);
            return reason == null;
        }

        private string CheckGoToPhase(Phase target)
        {
            string why = CheckCanAct();
            if (why != null) return why;
            if (target == Phase.Draw || target == Phase.Standby)
                return $"The {PhaseName(target)} runs automatically.";
            if (target == CurrentPhase)
                return $"You are already in the {PhaseName(target)}.";
            if (target < CurrentPhase)
                return $"The {PhaseName(target)} is already over.";
            if (target == Phase.Battle && TurnNumber < FirstBattleTurn)
                return IsTagDuel ? $"No Battle Phase before turn {FirstBattleTurn}: the first three players cannot attack." : "No Battle Phase on the first turn.";
            if (target == Phase.Main2 && TurnNumber < FirstBattleTurn)
                return IsTagDuel ? $"No Main Phase 2 before turn {FirstBattleTurn} (there is no Battle Phase)." : "No Main Phase 2 on the first turn (there is no Battle Phase).";
            if (target == Phase.Main2 && CurrentPhase != Phase.Battle)
                return "Main Phase 2 comes after the Battle Phase.";
            return null;
        }

        public static string PhaseName(Phase phase)
        {
            switch (phase)
            {
                case Phase.Main1: return "Main Phase 1";
                case Phase.Main2: return "Main Phase 2";
                case Phase.Battle: return "Battle Phase";
                case Phase.Standby: return "Standby Phase";
                case Phase.End: return "End Phase";
                default: return "Draw Phase";
            }
        }

        // Move on to a later phase. Going to the End Phase ends the turn: the next seat's turn begins at once.
        public void GoToPhase(Phase target)
        {
            if (Intercept != null && Intercept("GoToPhase", new object[] { target })) return;
            Require(CheckGoToPhase(target));
            Run(ChangePhase(target));
        }

        // Done with this turn (= GoToPhase(Phase.End)).
        public void EndTurn() => GoToPhase(Phase.End);

        // Leaving Main Phase 1, the Battle Phase or Main Phase 2: first a last chance to answer before the phase ends, then the new phase.
        // Entering the Battle Phase opens its Start Step window. Both wait only when someone could activate a card (Docs/rules.md 12.18).
        // A prompt process like the End Phase: with no window and no question it runs straight through.
        private IEnumerator<Prompt> ChangePhase(Phase target)
        {
            var leaving = PhaseWindow($"End of the {PhaseName(CurrentPhase)}. Activate a card?");
            while (leaving.MoveNext())
                yield return leaving.Current;
            if (IsOver) yield break;

            if (target == Phase.End)
            {
                // The End Phase: the turn seat discards down to the hand limit [Docs/rules.md], then the next turn begins.
                var end = EndPhase();
                while (end.MoveNext())
                    yield return end.Current;
                yield break;
            }

            if (CurrentPhase != target) EnterPhase(target);   // a card in the window may already have moved the turn on
            var after = DrainTriggers();   // what the end of the Battle Phase queued (Silver Keeper)
            while (after.MoveNext())
                yield return after.Current;
            if (target == Phase.Battle)
            {
                var start = PhaseWindow("Battle Phase (Start Step). Activate a card?");
                while (start.MoveNext())
                    yield return start.Current;
            }
        }

        private IEnumerator<Prompt> EndPhase()
        {
            EnterPhase(Phase.End);
            ReturnBorrowedMonsters();   // "until the end of the turn" (Opal Warden)
            // A monster destroyed in the End Phase (Jade Totem, Slate Golem) opens its windows now (Brass Beacon), still in this turn.
            var drain = DrainTriggers();
            while (drain.MoveNext())
                yield return drain.Current;
            var window = PhaseWindow("End Phase. Activate a card?");   // the last chance in this turn (Docs/rules.md 12.13)
            while (window.MoveNext())
                yield return window.Current;
            var seat = ActiveSeat;
            int excess = seat.Hand.Count - HandLimit;
            if (excess > 0 && !IsOver && !TestMode && RuleCard(RuleNames.NoHandLimit) == null)   // no hand limit in the test lab, nor while Ivory Golem is face-up
            {
                var prompt = Prompt.ChooseCards(seat, $"Hand limit {HandLimit}: discard {excess} card(s).", seat.Hand.ToList(), excess, excess);
                yield return prompt;
                foreach (var discarded in prompt.ChosenCards)
                    MoveCard(discarded, Zone.Graveyard);
            }
            if (IsOver) yield break;
            turnOrderIndex = (turnOrderIndex + 1) % TurnOrder.Count;
            var start = TurnStart();
            while (start.MoveNext())
                yield return start.Current;
        }

        // Add (positive) or remove (negative) life points from a team.
        public void ChangeLifePoints(Team team, int amount)
        {
            if (IsOver) return;

            team.LifePoints = Math.Max(0, team.LifePoints + amount);
            Send(new LifeChangedMessage(team, team.LifePoints));
            if (amount > 0 && !IsOver) FireTriggers(TriggerEvent.LifeGained, null, team.Seats[0]);   // Gilded Crane

            if (team.LifePoints == 0)
                EndDuel(OpposingTeam(team), EndReason.LifePointsZero);
        }

        // A team gives up. Allowed at any time, even while a prompt is waiting.
        public void Surrender(Team team)
        {
            if (Intercept != null && Intercept("Surrender", new object[] { team })) return;
            if (IsOver) return;
            EndDuel(OpposingTeam(team), EndReason.Surrender);
        }

        public Team OpposingTeam(Team team) => Teams[1 - team.Index];   // only two teams, so the other index is 1 - index

        // The start of a turn as a process: Draw, Standby, then Main Phase 1. After the draw and after the Standby effects a phase window may
        // ask the players (with a timer) whether they activate a card; with no usable card it runs straight through (Docs/rules.md 12.13).
        private IEnumerator<Prompt> TurnStart()
        {
            TurnNumber++;
            if (TurnIsSkipped())   // Gamble: this turn passes without a phase
            {
                turnOrderIndex = (turnOrderIndex + 1) % TurnOrder.Count;
                var next = TurnStart();
                while (next.MoveNext()) yield return next.Current;
                yield break;
            }
            Send(new NewTurnMessage(ActiveSeat, TurnNumber));
            EnterPhase(Phase.Draw);
            if (IsOver) yield break;   // drawing from an empty deck ends the duel
            var steps = DrainTriggers();   // "when you draw" (Cobalt Harrier) resolves in the Draw Phase
            while (steps.MoveNext()) yield return steps.Current;
            steps = PhaseWindow("Draw Phase. Activate a card?");
            while (steps.MoveNext()) yield return steps.Current;
            if (IsOver) yield break;

            EnterPhase(Phase.Standby);
            steps = DrainTriggers();   // the Standby effects (Willow Warden, Mossy Totem) resolve in the Standby Phase
            while (steps.MoveNext()) yield return steps.Current;
            steps = PhaseWindow("Standby Phase. Activate a card?");
            while (steps.MoveNext()) yield return steps.Current;
            if (IsOver) yield break;

            EnterPhase(Phase.Main1);
        }

        private void EnterPhase(Phase phase)
        {
            if (CurrentPhase == Phase.Battle && phase != Phase.Battle) LeaveBattlePhase();   // Azure Crane
            CurrentPhase = phase;
            RefreshBlockedZones();   // a lasting negation (Gilded Badger) ends with its turn
            Send(new NewPhaseMessage(phase));

            // The very first turn of the duel skips its draw. The test lab only draws when DrawsInTestMode is on (2v2), but a skipped draw is
            // still used up and shown there, so Mossy Wisp and Slate Beacon can be tested in it.
            if (phase == Phase.Draw && TurnNumber > 1)
            {
                if (ActiveSeat.SkipNextDraw || ActiveSeat.Team.SkipNextDraw)   // Mossy Wisp (one player), Slate Beacon (the team)
                {
                    if (ActiveSeat.SkipNextDraw) ActiveSeat.SkipNextDraw = false;
                    else ActiveSeat.Team.SkipNextDraw = false;
                    Send(new DrawSkippedMessage(ActiveSeat));
                }
                else if (!TestMode || DrawsInTestMode) Draw(ActiveSeat);
            }
            if (phase == Phase.Standby && ActiveSeat.SkipStandby)   // Crimson Harrier: this Standby Phase is skipped
            {
                ActiveSeat.SkipStandby = false;
            }
            else if (phase == Phase.Standby)
            {
                CountDownStayingCards();
                FireTriggers(TriggerEvent.AnyStandby, null, ActiveSeat);              // Cinder Warden
                FireTriggers(TriggerEvent.EquipOwnerStandby, null, ActiveSeat);       // Willow Mantle
                foreach (var dead in ActiveSeat.Graveyard.ToList())   // Rust Mantle, Quiet Harrier: effects that work while the card lies in the Graveyard
                    foreach (var trigger in dead.Triggers.Where(t => t.When == TriggerEvent.GraveyardStandby))
                        triggerQueue.Enqueue(RunTrigger(dead, trigger, 0, null));
                FireTriggers(TriggerEvent.YourStandby, null, ActiveSeat);
                FireTriggers(TriggerEvent.TeamStandby, null, ActiveSeat);
                FireTriggers(TriggerEvent.OwnStandby, null, ActiveSeat);
                FireTriggers(TriggerEvent.VictimStandby, null, ActiveSeat);
                FireTriggers(TriggerEvent.FoeStandby, null, ActiveSeat);   // Willow Harrier, Copper Beacon: the cards of the OTHER team
            }
            if (phase == Phase.End)
            {
                FireTriggers(TriggerEvent.FoeEndPhase, null, ActiveSeat);   // Pale Crane
                FireTriggers(TriggerEvent.OwnEndPhase, null, ActiveSeat);   // Jade Beacon
                EndOfTurnUpkeep();
                EndPhaseDestructions();   // Jade Totem, Slate Golem
            }
        }

        // Move the top card of the deck to the hand.
        // Having to draw from an empty deck loses the duel (deck-out).
        // announce: "you draw" triggers (Cobalt Harrier) fire after it; DrawMany announces once for all the cards.
        internal void Draw(Seat seat, bool announce = true)
        {
            if (IsOver) return;

            if (seat.Deck.Count == 0)
            {
                if (!TestMode) EndDuel(OpposingTeam(seat.Team), EndReason.DeckOut);   // the test lab has empty decks: drawing just does nothing
                return;
            }

            var drawn = seat.Deck[seat.Deck.Count - 1];
            MoveCard(drawn, Zone.Hand, MoveCause.Other, -1, seat);
            if (announce) FireTriggers(TriggerEvent.YouDraw, null, seat);
            if (announce) DrawnOutsideDrawPhase(seat);
        }

        // Several cards drawn by one effect count as ONE draw for "when you draw" cards (Cobalt Harrier).
        internal void DrawMany(Seat seat, int count)
        {
            int drawn = 0;
            for (int i = 0; i < count && !IsOver; i++)
            {
                Draw(seat, false);
                if (!IsOver) drawn++;
            }
            if (drawn > 0) FireTriggers(TriggerEvent.YouDraw, null, seat);
            if (drawn > 0) DrawnOutsideDrawPhase(seat);
        }

        // The one place where cards change zone, so every move sends a CardMoved message.
        // "internal" so tests can use it to set up a board.
        // controller: a card put on a field (a Special Summon "under your control") takes this seat; without it the card stays with its controller.
        // A card that goes anywhere else goes to its OWNER's hand, Graveyard, Deck or removed-from-play pile.
        internal void MoveCard(Card card, Zone to, MoveCause cause = MoveCause.Other, int preferredSlot = -1, Seat controller = null)
        {
            if (cause != MoveCause.Tribute && card.Zone == Zone.MonsterZone && IsUnaffectedBy(card, EffectSource)) return;   // a Spell Card does nothing to Hollow Herald
            var fromSeat = card.Seat;
            Zone from = card.Zone;
            if (to == Zone.Graveyard && card.Zone != Zone.Graveyard && GraveyardToBanishedOnField()) to = Zone.Banished;   // Pale Lantern: cards that would go to the Graveyard are banished instead
            if (card.IsFusionMonster && (to == Zone.Hand || to == Zone.Deck)) to = Zone.ExtraDeck;   // "A Fusion Monster that would go to the hand or Main Deck goes back to the Extra Deck instead"

            // Take the card out of where it is now...
            var fromSlots = SlotsFor(fromSeat, from);
            int fromSlot = -1, toSlot = -1;
            if (fromSlots != null)
            {
                fromSlot = Array.IndexOf(fromSlots, card);
                fromSlots[fromSlot] = null;
            }
            else
                ListFor(fromSeat, from).Remove(card);

            bool toField = IsFieldZone(to);
            if (toField && !IsFieldZone(from)) card.WasFlipped = false;   // a monster that comes onto the field has not been flipped yet (Brass Wisp)
            if (!toField) card.Seat = (to == Zone.Hand || to == Zone.Deck) && controller != null ? controller : card.Owner;   // "controller" for a hand: Night Lantern takes a teammate's card into YOUR hand; for a Deck: Cinder Keeper goes into the opponent's
            else if (controller != null) card.Seat = controller;
            var seat = card.Seat;

            // Crimson Sprite: no MONSTER is put on the field face-down; it arrives face-up in Defense Position (Spells and Traps are Set as usual, Jad 2026-11-22).
            if (toField && card.Kind == CardKind.Monster && !card.IsFaceUp && FaceDownBlocked)
                card.Position = Position.FaceUpDefense;

            // A new Field Spell sends the old one to the Graveyard first: by game rule, so it is not destroyed (Docs/rules.md).
            // One Field Spell per TEAM: in 2v2 the teammate's goes too (it goes to its owner's Graveyard).
            var oldFieldSpell = seat.Team.FieldSpell;
            if (to == Zone.FieldZone && oldFieldSpell != null && oldFieldSpell != card)
                MoveCard(oldFieldSpell, Zone.Graveyard);

            // ...and put it where it goes. Field zones take the first empty slot.
            var toSlots = SlotsFor(seat, to);
            if (toSlots != null)
            {
                bool monsterZone = to == Zone.MonsterZone;
                bool preferredFits = preferredSlot >= 0 && preferredSlot < toSlots.Length && toSlots[preferredSlot] == null && !(monsterZone && seat.BlockedMonsterZones[preferredSlot]);
                toSlot = preferredFits ? preferredSlot : monsterZone ? seat.FirstFreeMonsterZone() : Array.IndexOf(toSlots, null);
                toSlots[toSlot] = card;
            }
            else if (!(card.IsToken && IsFieldZone(from)))   // a token that leaves the field just disappears: no pile or hand gets it
                ListFor(seat, to).Add(card);

            // A token that left the field is in no list; it counts as removed from play, so nothing (Lunar Wisp...) can fetch it back from a Graveyard.
            // The message below still says where it was SENT, so the screen plays the usual move.
            card.Zone = card.IsToken && IsFieldZone(from) && !toField ? Zone.Banished : to;
            bool fromField = IsFieldZone(from);
            if (fromField && !toField && card.RevealMode != null) card.ChosenSeat = null;   // the opponent who shows their hand is picked again the next time it applies
            if (toField && !fromField) StampFieldArrival(card);   // Name declaration: which cards were on the field first
            Send(new CardMovedMessage(card, seat, from == Zone.ExtraDeck ? Zone.Deck : from, to == Zone.ExtraDeck ? Zone.Deck : to, fromSlot, toSlot, cause, fromSeat));   // (the screen draws the Fusion Deck as the Deck)
            AfterMove(card, from, to, fromSeat, cause);
            if (to == Zone.MonsterZone && card.IsFaceUp && card.Triggers.Count > 0) FireTriggers(TriggerEvent.FaceUp, card, card.Seat);
            AnnounceStatChanges();   // a card that left a hand or the field can change a monster's ATK / DEF (Iron Beacon, an Equip Card)
        }

        private static bool IsFieldZone(Zone zone) => zone == Zone.MonsterZone || zone == Zone.SpellTrapZone || zone == Zone.FieldZone;

        // Crimson Sprite is face-up on the field: no card can be Set or turned face-down.
        internal bool FaceDownBlocked => TurnOrder.Any(seat => seat.SpellTrapZones.Any(c => c != null && c.IsFaceUp && c.ForcesFaceUp && !EffectNegated(c)));

        // Velvet Mantle is face-up on the field: no monster can be offered as a Tribute (a Tribute Summon, a cost, an effect).
        internal bool TributesBlocked => TurnOrder.Any(seat => seat.SpellTrapZones.Any(c => c != null && c.IsFaceUp && c.BlocksTributes && !EffectNegated(c)));
        internal const string TributesBlockedReason = "No monster can be offered as a Tribute while a card that forbids Tributes is face-up.";

        // The ATK / DEF change that the face-up Field Spells (both sides) give to this monster: Crimson Wisp and the type-limited field aura.
        internal int AuraChange(Card monster, bool attack)
        {
            int total = 0;
            foreach (var seat in TurnOrder)
            {
                total += AuraOf(seat.FieldSpell, monster, attack);
                foreach (var card in seat.SpellTrapZones)   // Quiet Warden, Gilded Lantern: Continuous cards with an aura
                    if (card != null && card.Auras.Count > 0) total += AuraOf(card, monster, attack);
                foreach (var card in seat.MonsterZones)     // Velvet Golem, Iron Totem...: a face-up monster whose aura works on the whole field
                    if (card != null && card.Auras.Count > 0) total += AuraOf(card, monster, attack);
            }
            return total;
        }

        // What the auras of one face-up card (a Field Spell or a Continuous card) give to this monster.
        private int AuraOf(Card source, Card monster, bool attack)
        {
            if (source == null || !source.IsFaceUp || EffectNegated(source)) return 0;   // (a monster used as an Equip Card is only an Equip Card)
            if (IsUnaffectedBy(monster, source)) return 0;
            int total = 0;
            foreach (var aura in source.Auras)
            {
                if (!string.IsNullOrEmpty(aura.Attribute) && !string.Equals(monster.Attribute, aura.Attribute, StringComparison.OrdinalIgnoreCase)) continue;
                if (aura.Types != null && !HasType(aura.Types, monster.MonsterType)) continue;
                if (aura.OnlyIfFlipped && !source.WasFlipped) continue;
                if (aura.Side == "self" && monster != source) continue;
                if (aura.Side == "opponent" && monster.Seat.Team == source.Seat.Team) continue;
                if (aura.Condition == "ownBattle" && !(CurrentPhase == Phase.Battle && ActiveSeat.Team == source.Seat.Team)) continue;
                if (aura.Condition == "foeBattle" && !(CurrentPhase == Phase.Battle && ActiveSeat.Team != source.Seat.Team)) continue;
                if (aura.Position == "defense" && monster.Position == Position.FaceUpAttack) continue;
                if (aura.Position == "attack" && monster.Position != Position.FaceUpAttack) continue;
                if (aura.SameName && !HasTwin(monster)) continue;
                total += attack ? aura.Bonus.Atk(source) : aura.Bonus.Def(source);
            }
            return total;
        }

        // Is there another face-up monster with the same name on the field? (a plain loop: AuraChange runs every frame)
        private bool HasTwin(Card monster)
        {
            foreach (var seat in TurnOrder)
                foreach (var other in seat.MonsterZones)
                    if (other != null && other != monster && other.IsFaceUp && other.Name == monster.Name) return true;
            return false;
        }

        // One of the aura's types (a loop, not LINQ: AuraChange runs every frame).
        private static bool HasType(string[] types, string monsterType)
        {
            foreach (var type in types)
                if (string.Equals(type, monsterType, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        // Field zones are fixed slots (arrays); the other zones are lists.
        private static Card[] SlotsFor(Seat seat, Zone zone)
        {
            switch (zone)
            {
                case Zone.MonsterZone: return seat.MonsterZones;
                case Zone.SpellTrapZone: return seat.SpellTrapZones;
                case Zone.FieldZone: return seat.FieldZones;
                default: return null;
            }
        }

        private static List<Card> ListFor(Seat seat, Zone zone)
        {
            switch (zone)
            {
                case Zone.Deck: return seat.Deck;
                case Zone.Hand: return seat.Hand;
                case Zone.Graveyard: return seat.Graveyard;
                case Zone.Banished: return seat.Banished;
                case Zone.ExtraDeck: return seat.ExtraDeck;
                default: throw new ArgumentException(zone + " is not a list zone.");
            }
        }

        private void EndDuel(Team winner, EndReason reason)
        {
            IsOver = true;
            Winner = winner;
            Send(new DuelEndMessage(winner, reason));
        }

        internal void ShuffleDeck(Seat seat)
        {
            Shuffle(seat.Deck);
            Send(new DeckShuffledMessage(seat));
        }

        // A random number below max (the same seeded generator as the shuffle, so a duel can be replayed).
        internal int RandomNext(int max) => random.Next(max);

        private void Shuffle(List<Card> deck)
        {
            for (int i = deck.Count - 1; i > 0; i--)
            {
                int j = random.Next(i + 1);
                (deck[i], deck[j]) = (deck[j], deck[i]);
            }
        }

        // An effect tells the screen what it did to a card (CardAffectedMessage): a beam from the source to the target and a label.
        internal void Affected(Card source, Card target, AffectKind kind, int amount = 0)
        {
            if (source != null && target != null) Send(new CardAffectedMessage(source, target, kind, amount));
        }

        private void Send(DuelMessage message)
        {
            Log.Add(message);
            MessageSent?.Invoke(message);   // "?." = only call if someone is listening
        }
    }
}

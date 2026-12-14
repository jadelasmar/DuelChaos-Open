using System;
using System.Collections.Generic;
using System.Linq;

namespace DuelChaos.Engine
{
    // The duel as a player's machine sees it when it does not run the rules: real Team, Seat and Card objects filled from a Mirror,
    // so the screen that reads an IDuelState draws it as it draws a live engine. It holds no rule. A card this seat may not see is a placeholder with no code ("?"); the checks
    // behind the card menu answer from the list of legal actions the server sent (SetLegalActions), with the server's own reasons.
    //
    // Apply(event) is the one way in: the mirror takes the event, the containers are filled again from the mirror, and the DuelMessages the screen plays for that event come back
    // (the same kinds the engine sends, so the screen has one path). State first, message second, like the engine.
    //
    // Known limits: NegatorOf is always null (the note "negated by X" is left out); a card that is hidden and shown again is a new object with the same handle; a card that
    // changed controller keeps the owner it was first seen with.
    public sealed class ShadowDuel : IDuelState
    {
        private readonly Mirror mirror;
        private readonly Func<string, Card> make;
        private readonly Dictionary<int, Card> cards = new Dictionary<int, Card>();
        private readonly Dictionary<Card, int> handles = new Dictionary<Card, int>();
        private readonly List<ChainLink> chain = new List<ChainLink>();
        private readonly List<List<Card>> placeholdersDeck = new List<List<Card>>(), placeholdersExtra = new List<List<Card>>();
        private List<LegalAction> legal = new List<LegalAction>();
        private ViewEvent promptEvent;

        public List<Team> Teams { get; } = new List<Team>();
        public List<Seat> TurnOrder { get; } = new List<Seat>();
        public Seat Me => TurnOrder[mirror.Me];
        public Seat ActiveSeat => TurnOrder[mirror.ActiveSeat];
        public bool IsTagDuel => Teams[0].Seats.Count > 1;
        public int FirstBattleTurn => TurnOrder.Count;
        public Phase CurrentPhase => (Phase)mirror.Phase;
        public int TurnNumber => mirror.Turn;
        public bool IsOver => mirror.IsOver;
        public Prompt PendingPrompt { get; private set; }
        public IReadOnlyList<ChainLink> Chain => chain;

        // me: the turn-order index of this seat. seats: for each seat in turn order, its team and its place in the team. make: a fresh card for a card code.
        public ShadowDuel(int me, (int team, int index)[] seats, int lifePoints, Func<string, Card> make)
        {
            this.make = make;
            mirror = new Mirror(me);
            int teamCount = seats.Max(s => s.team) + 1;
            for (int t = 0; t < teamCount; t++) Teams.Add(new Team(t, lifePoints));
            foreach (var (team, index) in seats)
            {
                var seat = new Seat(Teams[team], index, new List<Card>());
                Teams[team].Seats.Add(seat);
                TurnOrder.Add(seat);
                placeholdersDeck.Add(new List<Card>()); placeholdersExtra.Add(new List<Card>());
            }
            foreach (var team in Teams) team.Seats.Sort((a, b) => a.Index.CompareTo(b.Index));
        }

        public int HandleOf(Card card) => card != null && handles.TryGetValue(card, out int handle) ? handle : -1;
        public Card CardOfHandle(int handle) => cards.TryGetValue(handle, out var card) ? card : null;
        public int Index(Seat seat) => TurnOrder.IndexOf(seat);

        // ---- the state ----

        // The start, or coming back: the duel as the server's snapshot says.
        public void Load(ViewSnapshot snapshot)
        {
            mirror.Load(snapshot);
            Sync();
            chain.Clear();
            foreach (var e in mirror.Chain) AddLink(e);
            promptEvent = null; PendingPrompt = null;
            SyncPrompt();
        }

        // One event of the server: the DuelMessages the screen plays for it (state is already changed).
        public List<DuelMessage> Apply(ViewEvent e)
        {
            mirror.Apply(e);
            Sync();
            var messages = new List<DuelMessage>();
            Translate(e, messages);
            return messages;
        }

        // What the server says this seat may try now (after every action); the checks below read it.
        public void SetLegalActions(IEnumerable<LegalAction> actions) => legal = actions.ToList();

        private Card CardFor(ViewCard v)
        {
            if (v == null) return null;
            if (!cards.TryGetValue(v.Handle, out var card) || (card.Code == null) != (v.Code == null) || (v.Code != null && card.Code != v.Code))
            {
                card = v.Code == null ? new Card("?") : make(v.Code);
                card.Code = v.Code;
                cards[v.Handle] = card;
                handles[card] = v.Handle;
            }
            if (v.Seat >= 0) card.Seat = TurnOrder[v.Seat];
            card.Zone = (Zone)Enum.Parse(typeof(Zone), v.Zone);
            card.Position = (Position)Enum.Parse(typeof(Position), v.Position);
            card.IsToken = v.Token;
            card.FactAttack = v.Attack; card.FactDefense = v.Defense;
            card.FactNegated = v.Code == null ? (bool?)null : v.Negated;
            card.TurnsLeft = v.TurnsLeft;
            card.EquippedTo = v.EquippedTo >= 0 && cards.TryGetValue(v.EquippedTo, out var host) ? host : null;
            return card;
        }

        private void Sync()
        {
            for (int t = 0; t < Teams.Count && t < mirror.Life.Length; t++) Teams[t].LifePoints = mirror.Life[t];
            foreach (var seat in TurnOrder)
                foreach (var monster in seat.MonsterZones) monster?.Equips.Clear();
            for (int i = 0; i < TurnOrder.Count && i < mirror.Seats.Count; i++)
            {
                var seat = TurnOrder[i]; var from = mirror.Seats[i];
                Fill(seat.Hand, from.Hand);
                Fill(seat.Graveyard, from.Graveyard);
                Fill(seat.Banished, from.Banished);
                for (int s = 0; s < 5; s++)
                {
                    seat.MonsterZones[s] = CardFor(from.Monsters[s]);
                    seat.SpellTrapZones[s] = CardFor(from.SpellTraps[s]);
                }
                seat.FieldZones[0] = CardFor(from.Field);
                Pad(seat, seat.Deck, placeholdersDeck[i], from.DeckCount, Zone.Deck);
                if (i == mirror.Me) Fill(seat.ExtraDeck, from.Extra);
                else Pad(seat, seat.ExtraDeck, placeholdersExtra[i], from.ExtraCount, Zone.ExtraDeck);
            }
            foreach (var seat in TurnOrder)
                foreach (var card in seat.SpellTrapZones.Concat(seat.FieldZones).Concat(seat.MonsterZones))
                    if (card?.EquippedTo != null) card.EquippedTo.Equips.Add(card);
            SyncPrompt();
        }

        private void Fill(List<Card> list, List<ViewCard> source)
        {
            list.Clear();
            foreach (var v in source) list.Add(CardFor(v));
        }

        // A pile whose cards this seat cannot see: only how many there are.
        private static void Pad(Seat seat, List<Card> pile, List<Card> pool, int count, Zone zone)
        {
            while (pool.Count < count) pool.Add(new Card("?"));
            pile.Clear();
            for (int i = 0; i < count; i++) { var card = pool[i]; card.Seat = seat; card.Zone = zone; pile.Add(card); }
        }

        private void SyncPrompt()
        {
            if (ReferenceEquals(promptEvent, mirror.Prompt)) return;
            promptEvent = mirror.Prompt;
            PendingPrompt = promptEvent == null ? null : BuildPrompt(promptEvent);
        }

        private Prompt BuildPrompt(ViewEvent e)
        {
            var seat = TurnOrder[e.Seat];
            if (e.Type == "PromptOther") return Prompt.YesNo(seat, "");   // somebody else is deciding: no text, no cards
            var flags = e.Flags.Split(',');
            int type = e.Ints[0], min = e.Ints[1], max = e.Ints[2], at = 3;
            int zoneCount = e.Ints[at++];
            var zones = new List<ZoneRef>();
            for (int i = 0; i < zoneCount; i++) { zones.Add(new ZoneRef(TurnOrder[e.Ints[at]], e.Ints[at + 1])); at += 2; }
            int seatCount = e.Ints[at++];
            var seats = new List<Seat>();
            for (int i = 0; i < seatCount; i++) seats.Add(TurnOrder[e.Ints[at++]]);
            var pickCards = e.Cards.Select(CardFor).ToList();
            Prompt prompt;
            switch ((PromptType)type)
            {
                case PromptType.YesNo: prompt = Prompt.YesNo(seat, e.Text); break;
                case PromptType.ChooseCards: prompt = Prompt.ChooseCards(seat, e.Text, pickCards, min, max); break;
                case PromptType.ChoosePosition: prompt = Prompt.ChoosePosition(seat, e.Text, pickCards[0]); break;
                case PromptType.ChooseZones: prompt = Prompt.ChooseZones(seat, e.Text, zones, min, max); break;
                default:
                    if (seats.Count > 0) prompt = Prompt.ChooseSeat(seat, e.Text, seats);
                    else if (flags.Contains("look")) prompt = Prompt.Look(seat, e.Text, pickCards[0]);
                    else prompt = Prompt.ChooseOption(seat, e.Text, e.Options.ToArray());
                    break;
            }
            prompt.IsResponse = flags.Contains("response");
            prompt.CanCancel = flags.Contains("cancel");
            prompt.Source = CardFor(e.Other);
            return prompt;
        }

        private ChainLink AddLink(ViewEvent e)
        {
            var link = new ChainLink(e.Ints[0], CardFor(e.Card)) { Target = CardFor(e.Other), Fizzled = e.Ints[1] == 1 };
            link.Negated = e.Flag;
            chain.Add(link);
            return link;
        }

        // ---- the messages ----

        private void Translate(ViewEvent e, List<DuelMessage> messages)
        {
            Seat S(int index) => index < 0 ? null : TurnOrder[index];
            switch (e.Type)
            {
                case "NewTurn": messages.Add(new NewTurnMessage(S(e.Seat), e.Ints[0])); break;
                case "NewPhase": messages.Add(new NewPhaseMessage((Phase)e.Ints[0])); break;
                case "TurnSkipped": messages.Add(new TurnSkippedMessage(S(e.Seat), e.Ints[0])); break;
                case "DeckShuffled": messages.Add(new DeckShuffledMessage(S(e.Seat))); break;
                case "DeckSearched": messages.Add(new DeckSearchedMessage(S(e.Seat), e.Ints[0])); break;
                case "DrawSkipped": messages.Add(new DrawSkippedMessage(S(e.Seat))); break;
                case "LifeChanged": messages.Add(new LifeChangedMessage(Teams[e.Team], e.Ints[0])); break;
                case "DuelEnd": messages.Add(new DuelEndMessage(e.Team < 0 ? null : Teams[e.Team], (EndReason)e.Ints[0])); break;
                case "CardMoved":
                    messages.Add(new CardMovedMessage(CardFor(e.Card), S(e.Seat), ParseZone(e.Zone), ParseZone(e.OtherZone), e.Ints[0], e.Ints[1], (MoveCause)e.Ints[2], S(e.OtherSeat)));
                    break;
                case "PositionChanged": messages.Add(new PositionChangedMessage(CardFor(e.Card), (Position)e.Ints[0])); break;
                case "Attack": messages.Add(new AttackMessage(CardFor(e.Card), CardFor(e.Other))); break;
                case "StatsChanged": messages.Add(new StatsChangedMessage(CardFor(e.Card), e.Ints[0], e.Ints[1], e.Ints[2], e.Ints[3])); break;
                case "ChainStart": chain.Clear(); messages.Add(new ChainStartMessage()); break;
                case "ChainEnd": chain.Clear(); messages.Add(new ChainEndMessage()); break;
                case "ChainLink": messages.Add(new ChainLinkMessage(AddLink(e))); break;
                case "ChainSolving":
                {
                    var link = chain.FirstOrDefault(l => l.Number == e.Ints[0]) ?? AddLink(e);   // (a link this machine never saw added: told here)
                    link.Negated = e.Flag; link.Fizzled = e.Ints[1] == 1; link.Target = CardFor(e.Other);
                    messages.Add(new ChainSolvingMessage(link));
                    break;
                }
                case "Prompt": case "PromptOther": messages.Add(new PromptMessage(PendingPrompt)); break;
                case "CardLookedAt": messages.Add(new CardLookedAtMessage(S(e.Seat), S(e.OtherSeat), e.Flag)); break;
                case "CardDeclared": messages.Add(new CardDeclaredMessage(CardFor(e.Card), e.Text)); break;
                case "EffectNegated": messages.Add(new EffectNegatedMessage(CardFor(e.Card), CardFor(e.Other))); break;
                case "CardAffected": messages.Add(new CardAffectedMessage(CardFor(e.Card), CardFor(e.Other), (AffectKind)e.Ints[0], e.Ints[1])); break;
                case "CardNotUsable": messages.Add(new CardNotUsableMessage(CardFor(e.Card), e.Text)); break;
                case "PromptClosed": break;
                default: throw new NotSupportedException("A shadow does not know the event " + e.Type);
            }
        }

        private static Zone ParseZone(string zone) => (Zone)Enum.Parse(typeof(Zone), zone);

        // ---- what the screen asks ----

        public List<Seat> Opponents(Seat seat)
        {
            var list = new List<Seat>();
            int start = TurnOrder.IndexOf(seat);
            for (int k = 1; k < TurnOrder.Count; k++)
            {
                var other = TurnOrder[(start + k) % TurnOrder.Count];
                if (other.Team != seat.Team) list.Add(other);
            }
            return list;
        }

        public Team OpposingTeam(Team team) => Teams[1 - team.Index];

        // This seat sees what it was told: a card that has a code. (A placeholder is a card it may not see.)
        public bool CanSee(Card card, Seat viewer) => card.Code != null;

        public bool HandShownTo(Seat owner, Seat viewer) => owner.Team == viewer.Team || owner.Hand.Any(card => card.Code != null);

        public Card NegatorOf(Card card) => null;

        public bool CanGoToPhase(Phase target, out string reason)
        {
            var entry = legal.FirstOrDefault(a => a.Op == "GoToPhase" && a.N == (int)target);
            reason = entry == null ? NotNow : entry.Reason;
            return entry != null && entry.Allowed;
        }

        public bool EquipTributeCandidatesFor(Card equip) => Find("EquipTributeSummon", equip) != null;

        public string CheckNormalSummon(Card card, IList<Card> tributes = null, bool setting = false) => Check(setting ? "Set" : "NormalSummon", card);
        public string CheckSet(Card card, IList<Card> tributes = null) => Check("Set", card);
        public string CheckFlipSummon(Card card) => Check("FlipSummon", card);
        public string CheckChangePosition(Card card) => Check("ChangePosition", card);
        public string CheckAttack(Card attacker, Card target) => Check("Attack", attacker, target);
        public string CheckDirectAttack(Card attacker) => Check("DirectAttack", attacker);
        public string CheckActivate(Card card) => Check("Activate", card);
        public string CheckSpecialSummonProcedure(Card card) => Check("SpecialSummonProcedure", card);
        public string CheckEquipTributeSummon(Card equip) => Check("EquipTributeSummon", equip);

        private const string NotNow = "Not now.";

        private LegalAction Find(string op, Card card, Card target = null)
        {
            int handle = HandleOf(card), targetHandle = target == null ? -1 : HandleOf(target);
            return legal.FirstOrDefault(a => a.Op == op && a.Card == handle && a.Target == targetHandle);
        }

        // null = the server says it is allowed; otherwise its reason (an action the server did not list is "not now").
        private string Check(string op, Card card, Card target = null)
        {
            var entry = Find(op, card, target);
            return entry == null ? NotNow : entry.Reason;
        }
    }
}

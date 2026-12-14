using System;
using System.Linq;
using DuelChaos.Engine;

namespace DuelChaos.View
{
    // Hidden information, stop 4: a duel whose screen is drawn from a mirror, with the server in the same process so it can be played and tested
    // with no network. The server is a plain DuelEngine with handles and a ViewFilter for the player's seat; everything the screen learns comes as ViewEvent text through that
    // filter, and everything the player does goes back as a DuelCommand line. The other seats are played by a random bot. It proves the screen needs nothing of the engine; the
    // network (stop 5) replaces this class by a connection and nothing else.
    public sealed class MirrorDuelSession
    {
        private const int BotSteps = 400;

        public readonly DuelEngine Server;
        public readonly ShadowDuel Shadow;
        public readonly ShadowActions Actions;
        private readonly CardHandles handles;
        private readonly ViewFilter filter;
        private readonly Seat me;
        private readonly Random bot;

        // The DuelMessages for the screen, in order, as the shadow makes them.
        public event Action<DuelMessage> Message;

        public int MeIndex { get; }

        public MirrorDuelSession(DuelMode mode, DuelSetup setup, int seed, int meIndex = 0)
        {
            Server = DuelBuilder.MakeEngine(mode, setup, seed);
            Server.PhaseWindows = DuelController.PhaseWindowsEnabled;
            handles = new CardHandles(Server, seed * 31 + 7);
            MeIndex = meIndex;
            me = Server.TurnOrder[meIndex];
            filter = new ViewFilter(Server, handles, me);
            bot = new Random(seed * 7919 + 3);
            var layout = Server.TurnOrder.Select(seat => (seat.Team.Index, seat.Index)).ToArray();
            Shadow = new ShadowDuel(meIndex, layout, Server.Teams[0].LifePoints, CardFactory.FromCode);
            Actions = new ShadowActions(Shadow, Execute);
            Shadow.Load(ViewSnapshot.Parse(filter.Snapshot().ToText()));
            Server.MessageSent += OnServerMessage;
        }

        // The cards are dealt and the duel begins; then the bots play until it is the player's turn to decide.
        public void Start()
        {
            Server.Start();
            Settle();
        }

        private void OnServerMessage(DuelMessage message)
        {
            foreach (var e in filter.Filter(message))
                Deliver(ViewEvent.Parse(e.ToText()));   // text only: the shadow never sees an object of the engine
        }

        private void Deliver(ViewEvent e)
        {
            foreach (var message in Shadow.Apply(e)) Message?.Invoke(message);
        }

        // The player's command, as the server receives it. A refusal is the engine's InvalidOperationException, which the screen turns into its toast.
        private void Execute(string line)
        {
            var command = DuelCommand.Parse(line) ?? throw new InvalidOperationException("That is not a command.");
            command.Apply(Server, handles.CardOf);
            Settle();
        }

        // After every action: the question that was answered is closed, the player is told what it may try now, and the bots play on.
        private void Settle()
        {
            Tell();
            for (int i = 0; i < BotSteps && !Server.IsOver && BotToAct(); i++)
            {
                try { MirrorDuelBot.Act(Server, bot); } catch (InvalidOperationException) { }
                Tell();
            }
        }

        private bool BotToAct() => Server.PendingPrompt != null ? Server.PendingPrompt.Seat != me : Server.ActiveSeat != me;

        private void Tell()
        {
            var closed = filter.AfterAction();
            if (closed != null) Deliver(ViewEvent.Parse(closed.ToText()));
            Shadow.SetLegalActions(LegalActions.ForSeat(Server, me, handles).Select(a => LegalAction.Parse(a.ToText())));
        }
    }

    // The other players of a mirror duel: seeded random play, enough to give the screen a real duel to draw (the computer opponent is a separate job).
    public static class MirrorDuelBot
    {
        public static void Act(DuelEngine engine, Random rng)
        {
            var prompt = engine.PendingPrompt;
            if (prompt != null)
            {
                switch (prompt.Type)
                {
                    case PromptType.YesNo: engine.AnswerYesNo(rng.Next(2) == 0); return;
                    case PromptType.ChooseOption: engine.AnswerOption(rng.Next(Math.Max(1, prompt.Options.Count))); return;
                    case PromptType.ChoosePosition: engine.AnswerPosition(Position.FaceUpAttack); return;
                    default:
                        int available = prompt.Type == PromptType.ChooseZones ? prompt.Zones.Count : prompt.Cards.Count;
                        engine.AnswerCards(Enumerable.Range(0, available).OrderBy(_ => rng.Next()).Take(Math.Min(prompt.Min, available)).ToArray());
                        return;
                }
            }
            var seat = engine.ActiveSeat;
            var monsters = seat.Monsters.ToList();
            switch (rng.Next(8))
            {
                case 0: case 1: case 2:
                    var summonable = seat.Hand.Where(c => c.Kind == CardKind.Monster).ToList();
                    if (summonable.Count > 0) engine.NormalSummon(summonable[rng.Next(summonable.Count)], null);
                    break;
                case 3: if (seat.Hand.Count > 0) engine.Set(seat.Hand[rng.Next(seat.Hand.Count)]); break;
                case 4: if (seat.Hand.Count > 0) engine.Activate(seat.Hand[rng.Next(seat.Hand.Count)]); break;
                case 5:
                    if (engine.CurrentPhase != Phase.Battle) engine.GoToPhase(Phase.Battle);
                    else if (monsters.Count > 0)
                    {
                        var foes = engine.Opponents(seat).SelectMany(o => o.Monsters).ToList();
                        if (foes.Count > 0) engine.Attack(monsters[rng.Next(monsters.Count)], foes[rng.Next(foes.Count)]);
                        else engine.DirectAttack(monsters[rng.Next(monsters.Count)]);
                    }
                    break;
                default: engine.EndTurn(); break;
            }
        }
    }
}

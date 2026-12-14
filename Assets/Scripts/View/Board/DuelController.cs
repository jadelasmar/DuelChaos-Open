using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using DuelChaos.Engine;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DuelChaos.View
{
    // Runs a duel (1v1 or 2v2) and connects the engine to the views.
    //
    // Flow:  engine --MessageSent--> inbox queue --Update()--> log / flags --Refresh()--> views redraw
    //        player click --> CardAction / button --> engine.Xxx() or engine.AnswerXxx()
    // The view never changes game state itself. It asks the engine's CheckXxx() methods what is legal
    // (to grey things out and to show the why-not reason) and calls the engine to act.
    // Milestone 5b will play animations from the same inbox queue, one message at a time.
    public partial class DuelController : MonoBehaviour
    {
        public const int StartingLifePoints = 8000;
        public const int StartingLifePointsTag = 16000;   // 2v2: one pool of 16,000 for each TEAM (rulebook section 1)

        // Tests set this before loading the scene to get the same shuffle every run.
        public static int? SeedOverride;

        // Tests set this to start straight in a mode. When it is null (and SeedOverride too) a person chooses on the ModePicker screen.
        public static DuelMode? StartMode;

        // The decks of the duel that starts next: the LAN or online lobby's start message (or a test). The Card Labs need none. Begin takes it once.
        public static DuelSetup PendingSetup;
        public static MatchSetup PendingMatch;   // a LAN or online match: who sat where (collection ids) and the seed, for the reward of a won 2v2

        // The decks the running (or last) duel was built from, so the end screen and a new duel can say which decks played.
        public static DuelSetup LastSetup { get; private set; }

        // LAN game: the turn-order place (0..3) of the player at this screen; the board stays on that seat. -1 = one screen: the Card Lab and the tests (the screen follows the acting seat).
        public static int LocalTurnIndex = -1;

        // How long the screen shows the Standby Phase before Main Phase 1 (the engine itself runs through it at once).
        // Tests set it to 0 so they do not wait. The "Animation speed" setting shortens it.
        public static float StandbySeconds = 0.5f;

        // The game-feel effects (flying cards, flashes, floating numbers) and the sounds. Tests switch them off so they do not wait.
        public static bool EffectsEnabled = true;

        // Tests only: the opening hands simply appear instead of being dealt one card at a time (the deal takes about 3 s).
        // A test that is about something else does not have to wait for it; the deal itself has its own test.
        public static bool SkipOpeningDeal;

        // The phase windows (after the draw, Standby, End Phase: Docs/rules.md 12.13). Screen tests that are about something else switch them off,
        // like the effects, so a set Trap does not add a question after every draw.
        public static bool PhaseWindowsEnabled = true;

        // Domain reload is off for Play mode (fast start), so these statics would keep the values a test run left behind
        // (for example SeedOverride = 1 skips the mode picker). This puts every one back to its default each time Play starts.
        // Tests set what they need after this, in their own SetUp.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            SeedOverride = null;
            StartMode = null;
            MirrorFactory = null;
            PendingSetup = null;
            PendingMatch = null;
            LastSetup = null;
            LocalTurnIndex = -1;
            StandbySeconds = 0.5f;
            EffectsEnabled = true;
            SkipOpeningDeal = false;
            PhaseWindowsEnabled = true;
            LogEffects = false;
        }

        [SerializeField] private UiTheme theme;
        [SerializeField] private CardView cardPrefab;
        [SerializeField] private RectTransform screen;   // 1280x720 root under the canvas

        private DuelSync sync;   // LAN game only: keeps the duels of all players identical
        private ReplayRecorder recorder;   // LAN game only: the duel as a replay, saved when it ends

        // What the screen reads and asks (a live engine here; a shadow of a mirror when the duel is online). LiveEngine is the engine
        // itself, for the code that makes and runs one: the setup, the replay, the sync, the Card Lab.
        public DuelEngine LiveEngine { get; private set; }
        public IDuelState Engine => (IDuelState)mirrorSession?.Shadow ?? LiveEngine;
        private IDuelActions Actions => (IDuelActions)mirrorSession?.Actions ?? LiveEngine;

        // A duel drawn from a mirror (a server that is not this machine, here in the same process: MirrorDuelSession). Set by MirrorFactory when the duel begins; no LiveEngine then.
        public static Func<DuelMode, DuelSetup, int, MirrorDuelSession> MirrorFactory;
        public const string MirrorDuelKey = "DuelChaos.MirrorDuel";   // set by the menu DuelChaos > Mirror Duel
        private MirrorDuelSession mirrorSession;
        public Seat Viewer { get; private set; }   // the seat whose side is at the bottom
        public DuelMode Mode { get; private set; }
        public bool IsTestLab => Mode == DuelMode.Test || Mode == DuelMode.TagTest;
        public bool IsTag => Mode == DuelMode.Tag || Mode == DuelMode.TagTest;   // 2v2: two players per team, 16,000 life points, the 2v2 board
        private int StartingLife => IsTag ? StartingLifePointsTag : StartingLifePoints;

        private readonly Queue<DuelMessage> inbox = new Queue<DuelMessage>();
        private SeatNames names;
        private readonly Dictionary<Team, int> lastLife = new Dictionary<Team, int>();
        private HoverInfo hoverInfo;
        private CardActions cardActions;
        private BoardView board;
        private HudView hud;
        private PromptView prompts;
        private ActionMenu menu;
        private PileView pile;           // the graveyard browser

        private Card selected;           // own card whose action menu is open (or the attacker while choosing a target)
        private bool choosingTarget;     // after "Attack": the next foe monster clicked is the target
        private bool chainResolving;     // between the first ChainSolving and ChainEnd: prompts are effect prompts, not responses
        private Seat lastActing;         // one screen: the seat that acted last; the screen follows it when it changes
        private bool dirty = true;
        private bool showLog = true;
        private bool sound = true;

        // Effects (milestone 5b): messages are played one at a time. While one plays, the board is not redrawn,
        // so it still shows the state before it (the effect then moves copies of the cards, "ghosts").
        private FxView fx;
        private float lastTurnChange = -10;   // when turn_change last played: the first draw of the turn waits a moment after it
        private float lastImpact = -10;       // when the last attack hit: card_destroyed_by_battle follows a moment later
        private bool inBattle;           // an attack happened this phase: a card that dies now died in battle (sound only)
        private bool duelStarted;        // messages are played only after the duel has started

        // The opening deal: the engine dealt every hand at once, but the screen deals the cards one by one (a card flies from the deck to the hand).
        // openingShown = how many hand cards of each seat are on screen so far. The board hides the rest (see OpeningHidden).
        private bool openingDeal;
        private readonly Dictionary<Seat, int> openingShown = new Dictionary<Seat, int>();
        private int OpeningHidden(Seat seat) => openingDeal ? Mathf.Max(0, seat.Hand.Count - openingShown[seat]) : DrawsNotShown(seat);

        // A drawn card that is still to fly (waiting in the inbox) or is flying right now is not in the hand on screen yet. The engine has already put all of
        // them in the hand. drawsInFlight: how many cards of each seat are flying now (one, or a whole batch: see DuelController.Batch.cs).
        private readonly Dictionary<Seat, int> drawsInFlight = new Dictionary<Seat, int>();
        private int DrawsNotShown(Seat seat) =>
            inbox.Count(m => m is CardMovedMessage move && IsDraw(m) && move.Seat == seat) + (drawsInFlight.TryGetValue(seat, out int flying) ? flying : 0);

        private static bool IsDraw(DuelMessage message) => message is CardMovedMessage move && move.From == Zone.Deck && move.To == Zone.Hand;

        private void OpeningCardDealt(Seat seat)
        {
            openingShown[seat]++;
            if (Engine.TurnOrder.All(s => OpeningHidden(s) == 0)) openingDeal = false;
        }
        private bool animating;
        private float animatingSince;
        private int lastLifeDelta;       // the change of the LifeChanged message that was handled last

        // The phase the screen shows. It follows the NewPhase messages, so it can lag the engine for a moment.
        private Phase shownPhase = Phase.Main1;
        private bool standbyHold;        // a Standby Phase message was shown; pausing before the rest
        private float pauseUntil;
        private bool wasWaiting;

        // Phone lifecycle: the duel lives in memory, so going to the background and back loses nothing; on the way back the board is simply redrawn,
        // and the settings are saved when the app is paused (the system may close it while it is away).
        // The scene goes (a reload for a new shape, the end of a duel): every tween that still runs belongs to views that go with it, and PrimeTween
        // cannot see that for a tween whose payload is not a Unity object (the fx movers, the toast, the split-flap digits, the spell links).
        private void OnDestroy()
        {
            PrimeTween.Tween.StopAll();
            if (NetSession.Current != null) NetSession.Current.RoundReset -= ReturnToRoom;
        }

        private void OnApplicationPause(bool paused)
        {
            if (paused) PlayerPrefs.Save();
            else dirty = true;
        }

        private void OnApplicationFocus(bool focused)
        {
            if (focused) dirty = true;
        }

        private MenuScreen menuScreen;   // the menu state (null in a duel)

        // The duel screen does not exist until a duel begins: a start with a mode (tests, the Card Lab menu) builds it at once, a person starts in the
        // menu state, which has no board, HUD, effects, prompts, tilt camera, bloom or per-frame work of this controller (it stays disabled).
        private void Start()
        {
            Ui.Theme = theme;
            names = new SeatNames(() => IsTag);
            hoverInfo = new HoverInfo(theme, () => Viewer, () => Engine, CanSee, ForecastFor);
            cardActions = new CardActions(() => Engine, StartChoosingTarget, ClearSelection, Send);
#if DEVTOOLS || UNITY_EDITOR
            bool labRequested = PlayerPrefs.GetInt(CardLab.OpenLabKey, 0) == 1;   // the menu DuelChaos > Card Lab: straight into the test lab
            PlayerPrefs.DeleteKey(CardLab.OpenLabKey);
            if (PlayerPrefs.GetInt(MirrorDuelKey, 0) == 1)   // the menu DuelChaos > Mirror Duel: a duel drawn from a mirror
            {
                PlayerPrefs.DeleteKey(MirrorDuelKey);
                MirrorFactory = (mode, setup, seed) => new MirrorDuelSession(mode, setup, seed);
                StartMode = DuelMode.Normal;
            }
#else
            const bool labRequested = false;
#endif

            var resume = StartScreens.TakeResume();   // taken on every start, so a reload that went straight into a duel leaves nothing behind
            GameSettings.ApplyAtStartup();   // the saved window mode and frame rate, once per run
            PrepareScreen();

            // A person chooses the mode first (1v1 duel, 2v2 duel, test lab). Tests (they set SeedOverride or StartMode) and the menu DuelChaos > Card Lab skip the question.
            if (labRequested) Begin(DuelMode.Test);
            else if (StartMode != null) Begin(StartMode.Value);
            else if (SeedOverride != null) Begin(DuelMode.Normal);   // (tests); every build shows the mode picker, the test labs only in dev builds
            else
            {
#if DEVTOOLS || UNITY_EDITOR
                if (System.Linq.Enumerable.Contains(Environment.GetCommandLineArgs(), "-opendecks") || PerfRun.Scenario == "builder-scroll") resume = StartScreen.DeckBuilder;   // measuring: start in the deck builder
#endif
                BuiltInDecks.InstallMissing(DeckStore.DefaultFolder);   // a missing starter deck becomes one of the player's decks
                EnterMenu(resume);   // the mode picker, or the screen a reload for a new shape interrupted
#if DEVTOOLS || UNITY_EDITOR
                MenuTiming.Report(this);
                if (System.Linq.Enumerable.Contains(Environment.GetCommandLineArgs(), "-clickdecks")) StartCoroutine(MenuTiming.ClickBuilder(screen, () => StartScreens.Show(StartScreen.DeckBuilder, screen, Begin)));   // measuring: a tap on DECK BUILDER after a few idle seconds
#endif
            }
        }

        // The menu state: the start screens on an opaque backdrop. This controller does no per-frame work until a duel begins.
        private void EnterMenu(StartScreen resume)
        {
            EnterMenuState();
            StartScreens.Show(resume, screen, Begin);
            CardLibrary.Preload();   // behind the menu: the deck builder and a duel need it next
        }

        private void EnterMenuState()
        {
            enabled = false;
            Ui.PointerCamera = null;   // (a duel's tilt camera is gone with its scene)
            CardFeel.MotionScale = AnimationSpeed.Delay * DevSlowMotion.Factor;
            AudioLibrary.SetEnabled(GameSettings.Sound && EffectsEnabled);   // the saved Sound setting applies to the menu's clicks too
            PowerPolicy.Enter(false);
            if (menuScreen == null) menuScreen = MenuScreen.Create(screen, builtMetrics);
        }

        // The one way into a duel (the menus call it when a duel is chosen). The decks are checked before anything is built, so a refused duel never
        // creates the duel screen.
        private void Begin(DuelMode mode)
        {
            // The gate: no duel starts from a deck that cannot be played, whatever way in (a LAN or online game).
            var pending = PendingSetup;
            PendingSetup = null;
            if (!DuelBuilder.TryResolve(mode, pending, out var setup, out string refusal))
            {
                RefuseStart(refusal);
                return;
            }
            if (menuScreen != null) { menuScreen.Close(); menuScreen = null; }
            replay = PendingReplay;   // a replay plays the recorded duel (DuelController.Replay.cs); the screen is built for it (a control bar, nothing to play)
            PendingReplay = null;
            HudView.ReplayBar = replay != null;
            Mode = mode;   // (the screen is laid out for 1v1 or 2v2: the card viewer takes the width the board leaves)
            BuildScreen();
            enabled = true;
            PowerPolicy.Enter(true);
            BeginDuel(mode, setup);
        }

        // Creates the engine and starts the duel in the chosen mode (the screen is built).
        private void BeginDuel(DuelMode mode, DuelSetup setup)
        {
            LastSetup = setup;
            Mode = mode;
            StartScreens.Open = StartScreen.None;
            ResponseSettings.StartNewDuel();   // asking to respond is ON at the start of every duel
            int seed = replay != null ? replay.Seed : SeedOverride ?? Environment.TickCount;
            if (replay != null) StartMode = null;   // (a replay that restarts goes through StartMode once)
            bool test = IsTestLab;
            if (MirrorFactory != null)
            {
                mirrorSession = MirrorFactory(mode, setup, seed);
                MirrorFactory = null;
                LocalTurnIndex = mirrorSession.MeIndex;   // one seat's screen, like a LAN or online duel
            }
            else LiveEngine = DuelBuilder.MakeEngine(mode, setup, seed);
            if (replay != null) PrepareReplay();
            if (NetworkDuel)
            {
                sync = new DuelSync(NetSession.Current, this, LiveEngine, LocalTurnIndex);   // LAN: numbers the cards before the shuffle
                recorder = new ReplayRecorder(mode, setup, seed);
                sync.Executed += recorder.Add;
                NetSession.Current.RoundReset += ReturnToRoom;
            }
            hud.PlacePhaseBar(board.Width);   // top centre, with the Field slots either side
            if (IsTag) board.SetLayout(BoardLayout.TwoVsTwo(board.Width, board.Height));   // four blocks and four hands; before the first Refresh draws anything
            names.Assign(Engine, LastSetup, mode);
            StartMusic();
            if (mirrorSession != null) mirrorSession.Message += message => inbox.Enqueue(message);
            else
            {
                LiveEngine.MessageSent += message => inbox.Enqueue(message);
            }
            foreach (var team in Engine.Teams)
                lastLife[team] = team.LifePoints;
            if (mirrorSession != null) mirrorSession.Start();
            else
            {
                LiveEngine.PhaseWindows = replay != null ? replay.PhaseWindows : PhaseWindowsEnabled;
                LiveEngine.Start();
            }
            sync?.Attach();   // LAN: from now on every action goes through the host
            Viewer = LocalTurnIndex >= 0 ? Engine.TurnOrder[LocalTurnIndex] : replay != null ? Engine.TurnOrder[0] : Engine.ActiveSeat;   // LAN: your own seat; a replay: the first seat
            lastActing = Viewer;
            foreach (var seat in Engine.TurnOrder) openingShown[seat] = 0;   // nothing is in a hand on screen yet: the cards are dealt one by one

            if (test)
            {
                // The test lab: nothing is dealt. The Card Lab switches on (empty zones open its picker).
                openingDeal = false;
                duelStarted = true;
                AudioLibrary.Play(AudioEvents.DuelStart);
                Lab?.Enter();
                hud.Log("Test lab: click an empty zone (or a player's Deck) to add a card; click a card for Destroy, Remove, To hand ...", theme.muted);
                dirty = true;
                return;
            }

            openingDeal = !SkipOpeningDeal;
            quiet = SkipOpeningDeal;   // the opening draws are then shown without effects (quiet ends once they are all played)

            duelStarted = true;
            AudioLibrary.Play(AudioEvents.DuelStart);
            AudioLibrary.Play(AudioEvents.CardShuffle);
            dirty = true;
        }

        // A duel that cannot start (a deck is gone or broke the deck rules): back to the start screen with the reason in place of the tagline. A LAN game
        // leaves the lobby with it.
        private void RefuseStart(string message)
        {
            if (LocalTurnIndex >= 0 && NetSession.Current != null) { NetSession.Current.Leave(message); return; }
            NetSession.MenuMessage = message;
            EnterMenu(StartScreen.None);
        }

        // Advantage / disadvantage music is judged from TEAM 1's side, not from whoever the screen faces right now.
        // MusicDirector compares the two pools as a RATIO (1.5x / 1.25x), so the 16,000 points of a 2v2 duel need no change there.
        private void CheckMusicMood() => MusicDirector.UpdateLife(Engine.Teams[0].LifePoints, Engine.Teams[1].LifePoints);

        // Duel music (MusicDirector picks duel_1 / 2 / 3 and switches for high or low life points). It follows the Sound setting.
        private void StartMusic()
        {
            if (EffectsEnabled && sound) MusicDirector.StartDuel();
        }

        private void Update()
        {
            ApplyTilt();
            FollowScreenSize();
            if (standbyHold)
            {
                standbyHold = false;
                pauseUntil = Time.time + StandbySeconds * AnimationSpeed.Delay;
            }
            if (yourTurnPending)
            {
                yourTurnPending = false;
                if (Engine.ActiveSeat.Team == Viewer.Team) CentreBanner("YOUR TURN", BannerSize.Large);
            }
            if (animating && Time.unscaledTime - animatingSince > 6f * DevSlowMotion.Factor) animating = false;   // never stay stuck on an effect
            // A tap or click while an effect plays makes it run faster for a moment (Jad, 2026-10-21); the game itself is not skipped.
            if (animating && Pointer.current != null && Pointer.current.press.wasPressedThisFrame) rushUntil = Time.unscaledTime + 0.7f;
            fx.TimeScale = AnimationSpeed.Delay * DevSlowMotion.Factor * (Time.unscaledTime < rushUntil ? 0.35f : 1f);
            // The question that was answered closes first (a quick fade); nothing of the effect plays while it is still on screen.
            if (prompts.IsOpen && !prompts.IsClosing && prompts.Current != Engine.PendingPrompt) prompts.CloseFast();
            bool closingAtStart = prompts.IsClosing;   // the board is not redrawn in the frame the fade ends either: the effects of the answer come first
            bool waiting = standbyHold || Time.time < pauseUntil || prompts.IsClosing;
            while (inbox.Count > 0 && !waiting && !animating && duelStarted)
            {
                var message = inbox.Dequeue();
                Handle(message);
                dirty = true;
                // Two monsters that swap sides (Dusk Sprite) arrive as two messages: they cross together, so neither card is ever missing.
                CardMovedMessage swapPartner = null;
                if (message is CardMovedMessage controlFirst && IsControlMove(controlFirst) && inbox.Count > 0
                    && inbox.Peek() is CardMovedMessage controlSecond && IsControlMove(controlSecond)
                    && controlSecond.FromSeat == controlFirst.Seat && controlFirst.FromSeat == controlSecond.Seat)
                {
                    swapPartner = controlSecond;
                    Handle(inbox.Dequeue());
                }
                if (message is NewPhaseMessage phaseMessage && phaseMessage.Phase == Phase.Standby && StandbySeconds * AnimationSpeed.Delay > 0)
                    waiting = standbyHold = true;   // show Standby for a moment before the rest
                else if (EffectsOn && HasEffect(message))
                {
                    animating = true;
                    animatingSince = Time.unscaledTime;
                    if (TakeBatch(message)) StartCoroutine(RunBatch());   // several discards or draws in a row: they fly together
                    else if (TakeParallel(message)) StartCoroutine(RunParallel());   // one card boosting several monsters: all at once
                    else StartCoroutine(RunEffect(message, swapPartner));
                }
                else if (openingDeal && IsDraw(message))
                    OpeningCardDealt(((CardMovedMessage)message).Seat);   // no effect: the card is simply there
            }
            if (replay != null && !waiting) ReplayTick();   // a replay: the next recorded action once the screen has caught up
            if (quiet && inbox.Count == 0 && !animating) quiet = false;   // the Card Lab's messages are all played
            // A window the player does not want to be asked about is answered with "pass" before it is ever shown (Jad, 2026-10-22): when asking is off,
            // or every card it offers is muted. Only when the screen has caught up with the engine.
            if (Engine != null && duelStarted && inbox.Count == 0 && !animating && !waiting && !prompts.IsClosing && PromptIsMine && ResponseSettings.Skips(Engine.PendingPrompt))
                Send(e => e.Pass());
            if (wasWaiting && !waiting) dirty = true;
            wasWaiting = waiting;

            spell.Tick(Time.unscaledDeltaTime);
            hud.Tick(Time.unscaledDeltaTime);
            bool idleMotion = EffectsEnabled && !AnimationSpeed.IsInstant;
            CardView.IdleMotion = idleMotion;
            if (DevSlowMotion.Factor != shownSlow) { shownSlow = DevSlowMotion.Factor; ApplyMenuSettings(); }   // the editor menu changed it
            CardFeel.MotionScale = AnimationSpeed.Delay * DevSlowMotion.Factor;
            board.Tick(Time.unscaledDeltaTime, idleMotion);
            prompts.Tick();
            int stats = StatsFingerprint();
            if (stats != lastStats) { lastStats = stats; dirty = true; }
            if (dirty && !animating && !closingAtStart && !prompts.IsClosing && Engine != null) Refresh();   // (not while a question fades out: the board must not jump ahead of the effects that wait for it)
        }

        private float shownSlow = 1;
        private int lastStats;

        // A number that changes whenever the ATK / DEF of any monster on the field changes (the board colours them, see Ui.StatColour).
        private int StatsFingerprint()
        {
            if (Engine == null) return 0;
            int sum = 17;
            foreach (var seat in Engine.TurnOrder)
                foreach (var monster in seat.MonsterZones)
                    if (monster != null) sum = sum * 31 + monster.Attack * 7 + monster.Defense;
            return sum;
        }

        // True while effects or queued messages are still being played (tests wait for this to become false).
        public bool EffectsBusy => animating || inbox.Count > 0 || (prompts != null && prompts.IsClosing);

        // Is the screen up to date with the engine? (Nothing is clicked while it catches up.)
        private bool ScreenInSync => inbox.Count == 0 && !openingDeal && !standbyHold && !animating && Time.time >= pauseUntil && shownPhase == Engine.CurrentPhase;

        // Sets the labels of the menu rows and applies the settings.
        private void ApplyMenuSettings()
        {
            boardBackdrop.SetAmbient(BackdropView.AmbientAllowed(HudView.Compact, ResponseSettings.ReduceFx, AnimationSpeed.Delay * DevSlowMotion.Factor));
            ApplyBloom();
            Ui.SetLabel(hud.Settings.LogItem, "Show log: " + (showLog ? "on" : "off"));
            Ui.SetLabel(hud.Settings.SoundItem, "Sound: " + (sound ? "on" : "off"));
            hud.Settings.Refresh();
            hud.SetLogVisible(showLog);
            fx.TimeScale = AnimationSpeed.Delay * DevSlowMotion.Factor;
            HudView.LifeRollSpeed = AnimationSpeed.LifeRoll / DevSlowMotion.Factor;
            AudioLibrary.SetEnabled(sound && EffectsEnabled);
        }

        // ---------------- Effects ----------------

        private bool EffectsOn => EffectsEnabled && AnimationSpeed.Delay > 0 && !quiet;

        // The Card Lab changes the board without effects: while its messages are played, nothing flies or flashes.
        private bool quiet;
        public void SendQuiet(Action<DuelEngine> call)
        {
            quiet = true;
            SendLive(call);
        }

        // The Card Lab's "Play effect": the table is prepared without effects, then, once the screen has caught up, the action is sent as a normal
        // engine call, so the real effect plays on the real animation path.
        public void LabPlay(Action<DuelEngine> prepare, Action<DuelEngine> show) => StartCoroutine(LabPlayRoutine(prepare, show));

        private IEnumerator LabPlayRoutine(Action<DuelEngine> prepare, Action<DuelEngine> show)
        {
            SendQuiet(prepare);
            while (quiet || inbox.Count > 0 || animating) yield return null;
            SendLive(show);
        }

        // The Card Lab may change the duel now: the opening deal is over, no effect is playing and no prompt waits.
        public bool CanUseLab => !openingDeal && !EffectsBusy && Engine.PendingPrompt == null && !Engine.IsOver;

        // Shows a card in the card viewer (the Card Lab: the card that is picked from the list).
        // A development build adds the effect status line (REAL EFFECT / NOT BUILT) to the card's text; a release shows the card alone.
        public void ShowCardInViewer(Card card) => hud.ShowInViewer(CardInfo(card, "CARD LAB", theme.focus, StatusLine(card)));
#if DEVTOOLS || UNITY_EDITOR
        private static string StatusLine(Card card) => CardText.EffectLine(card);
#else
        private static string StatusLine(Card card) => null;
#endif

        // The Card Lab of this screen: the DEV list's in a development build, else its own (made by BuildScreen for the test lab only).
        private CardLab releaseLab;
        public CardLab Lab
        {
            get
            {
#if DEVTOOLS || UNITY_EDITOR
                var debug = GetComponent<DebugPanel>();
                if (debug != null) return debug.Lab;
#endif
                return releaseLab;
            }
        }

        // The Card Lab took cards off the table: a card's menu or the pile browser may still name one of them, so both close.
        public void CloseCardMenus()
        {
            ClearSelection();
            pile.HideSilently();
        }

        // The Card Lab tells the player something: a problem as the why-not toast, a plain note in the log.
        public void LabProblem(string text) => WhyNot(text);
        public void LabNote(string text)
        {
            hud.Log(text, theme.muted);
            dirty = true;
        }

        // LAN: only the player who must answer sends the answer (the others' screens would all send the same "pass").
        private bool PromptIsMine => LocalTurnIndex < 0 || Engine.PendingPrompt?.Seat == Viewer;

        // Runs an engine call. If the engine refuses (InvalidOperationException), its reason becomes the toast.
        public void Send(Action<IDuelActions> call) => Run(() => call(Actions));

        // The same for a call that only the live engine has (the Card Lab's Debug... methods, the sync's commands).
        public void SendLive(Action<DuelEngine> call) => Run(() => call(LiveEngine));

        private void Run(Action call)
        {
            if (IsReplay) return;   // nobody plays a replay
            try { call(); }
            catch (InvalidOperationException refused) { WhyNot(refused.Message); }
            dirty = true;
        }

        // The why-not toast (also copied to the log). Messages still waiting in the inbox are logged
        // first, so the log stays in the order things happened.
        private void WhyNot(string reason)
        {
            while (inbox.Count > 0)
                Handle(inbox.Dequeue());
            hud.Toast(reason);
            dirty = true;
        }

        // ---------------- Drawing ----------------

        private void Refresh()
        {
            dirty = false;
            // A response window the player does not want to be asked about is answered with "pass" before anything is drawn for it (no question).
            if (Engine != null && !Engine.IsOver && duelStarted && inbox.Count == 0 && PromptIsMine && ResponseSettings.Skips(Engine.PendingPrompt))
            {
                Send(e => e.Pass());
                return;
            }
            ReleaseResolvingGhosts();   // the real cards are drawn again now

            // One screen (the Card Lab, tests): it simply follows whoever acts next (also a question for another seat), with a short fade so the change of
            // side is easy to follow (Jad, 2026-10-18: he tests alone, no button to switch). A LAN or online screen never follows: it is one seat's.
            var acting = Engine.IsOver ? Viewer : Engine.PendingPrompt?.Seat ?? Engine.ActiveSeat;
            if (LocalTurnIndex < 0 && !IsReplay)
            {
                bool questionElsewhere = Engine.PendingPrompt != null && Engine.PendingPrompt.Seat != Viewer;
                if (acting != Viewer && (acting != lastActing || questionElsewhere))
                {
                    ClearSelection();
                    pile.HideSilently();
                    Viewer = acting;
                    PlayViewFade();
                }
                lastActing = acting;
            }

            var prompt = Engine.PendingPrompt;
            if (!Engine.IsOver && prompt != null && prompt.Seat == Viewer && !IsReplay)   // (a replay answers its questions by itself)
            {
                // A window the player turned off is not shown; Update answers it with "pass" as soon as the screen has caught up with the engine.
                if (ResponseSettings.Skips(prompt)) prompts.Hide();
                else prompts.Show(prompt, Engine, prompt.IsResponse && Engine.Chain.Count > 0 && !chainResolving, CanSee);   // a cost or target pick during a chain is a plain pick, not "respond?"
            }
            else
                prompts.Hide();

            ShowPendingToasts();
            board.Refresh(Engine, Viewer, StateOf, OpeningHidden);
            spell.Reconcile();   // cards of Spells that still charge are drawn hidden: their copy stands in
            board.SetLegalZones(LegalZoneKind());
            board.SetZonePick(prompts.PromptZones, prompts.IsZonePicked);   // the zone question (Gilded Golem)
            hud.Refresh(Engine, Viewer, StartingLife, shownPhase, ScreenInSync);
        }

        // The test lab: when the screen turns to another player it fades in from the background colour. A plain image over the screen that lets every
        // click through; the camera and the board stay as they are. Not in the screen tests (they switch effects off).
        private UnityEngine.UI.Image viewFade;
        private Coroutine viewFadeRun;

        private void PlayViewFade()
        {
            if (!EffectsEnabled) return;
            if (viewFade == null)
            {
                viewFade = Ui.Image(screen, "ViewFade", theme.bg);
                viewFade.rectTransform.Fill();
                viewFade.raycastTarget = false;
            }
            viewFade.transform.SetAsLastSibling();
            if (viewFadeRun != null) StopCoroutine(viewFadeRun);
            viewFadeRun = StartCoroutine(FadeViewIn());
        }

        private IEnumerator FadeViewIn()
        {
            const float seconds = 0.35f;
            viewFade.gameObject.SetActive(true);
            var colour = viewFade.color;
            for (float t = 0; t < seconds; t += Time.unscaledDeltaTime)
            {
                colour.a = 1 - t / seconds;
                viewFade.color = colour;
                yield return null;
            }
            viewFade.gameObject.SetActive(false);
            viewFadeRun = null;
        }

        // ---------------- Banners ----------------

        private BannerView banner;
        private bool yourTurnPending;
        private static readonly string[] PhaseBannerText = { null, null, "MAIN PHASE 1", "BATTLE PHASE", "MAIN PHASE 2", "END PHASE" };   // Draw and Standby run by themselves: no banner

        // A banner in the middle of the board (YOUR TURN, CHAIN 2, DIRECT ATTACK, VICTORY). Nothing when effects are off (tests, Instant speed).
        private void CentreBanner(string text, BannerSize size)
        {
            if (EffectsOn) banner.Show(text, size, fx.Local(board.BoardCentre()));
        }

        // A small banner under the phase bar: the phase that just began.
        private void PhaseBanner(Phase phase)
        {
            string text = PhaseBannerText[(int)phase];
            if (text == null || !EffectsOn || hud.PhaseButtons[(int)phase] == null) return;
            AudioLibrary.Play(AudioEvents.Cursor);
            banner.Show(text, BannerSize.Small, banner.PhaseBannerCentre(text, PhaseBarRect()));
        }

        // The rectangle of the whole phase bar (every button) in the layer the banners live in.
        private Rect PhaseBarRect()
        {
            var corners = new Vector3[4];
            float left = float.MaxValue, bottom = float.MaxValue, right = float.MinValue, top = float.MinValue;
            foreach (var button in hud.PhaseButtons)
            {
                ((RectTransform)button.transform).GetWorldCorners(corners);
                foreach (var corner in corners)
                {
                    var local = fx.Local(corner);
                    left = Mathf.Min(left, local.x); right = Mathf.Max(right, local.x);
                    bottom = Mathf.Min(bottom, local.y); top = Mathf.Max(top, local.y);
                }
            }
            return Rect.MinMaxRect(left, bottom, right, top);
        }

        // The end screen waits for the VICTORY / DEFEAT banner (it would cover it).
        private (string title, string reason)? pendingEnd;   // the end screen waits for the result banner; a rebuilt screen shows it at once

        private IEnumerator ShowEndAfterBanner(string title, string reason)
        {
            pendingEnd = (title, reason);
            yield return fx.Wait(BannerView.TotalTime);
            pendingEnd = null;
            prompts.ShowEnd(title, reason);
        }
    }
}

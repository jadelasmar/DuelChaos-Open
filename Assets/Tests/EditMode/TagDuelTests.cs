using System.Linq;
using NUnit.Framework;
using static DuelChaos.Engine.Tests.TestUtil;

namespace DuelChaos.Engine.Tests
{
    // 2v2: Docs/rules.md (rules G1-G14) and section 3 (the cards). Turn order 1A, 2A, 1B, 2B.
    public class TagDuelTests
    {
        // A Spell / Trap built the way CardFactory does (a Field Spell's aura is a trait; a card that waits for a window gets it).
        private static Card Make(string name, CardKind kind, params EffectSpec[] specs)
        {
            var activation = specs.Where(s => !EffectRegistry.IsTrigger(s) && !EffectRegistry.IsTrait(s)).ToList();
            IEffect effect = activation.Count > 0 ? EffectRegistry.Create(activation) : new ContinuousOnly();
            var card = new Card(name, effect, kind);
            Assert.IsTrue(EffectRegistry.ApplyTraits(card, specs.Where(s => EffectRegistry.IsTrigger(s) || EffectRegistry.IsTrait(s))), name + " does not build.");
            card.ActivationWindow = CardTrigger.ParseWindow(specs.Select(s => s.window).FirstOrDefault(w => !string.IsNullOrEmpty(w)));
            card.WindowSeat = specs.Select(s => s.windowSeat).FirstOrDefault(w => !string.IsNullOrEmpty(w));
            card.Continuous = card.IsFieldSpell;
            return card;
        }

        // The settings of cards.json.
        private static readonly EffectSpec Burn = new EffectSpec { block = "ChangeLife", side = "opponent", mode = "damage", amount = 100 };
        private static readonly EffectSpec NegateAttack = new EffectSpec { block = "NegateAttack", window = "attackDeclared", windowSeat = "foe" };
        private static readonly EffectSpec JadeHarrier = new EffectSpec { block = "ChangeMonsterPosition", side = "opponent", count = 1, mode = "attack", window = "monsterSet", windowSeat = "foe" };
        private static readonly EffectSpec BrassBeacon = new EffectSpec { block = "DestroyMonsters", side = "all", count = 1, window = "monsterLeftField", windowSeat = "own" };

        private static Card FieldSpell(string name) => Make(name, CardKind.Spell, new EffectSpec { block = "FieldAura", atk = 500, def = -400, attribute = "WATER" });

        private static Card Monster(string name, int attack = 1000) => new Card(name, 4, attack, 1000) { MonsterType = "Warrior" };

        private static DuelEngine EmptyTagDuel() => TwoVsTwo(new Card[0], new Card[0], new Card[0], new Card[0]);

        private static Seat Player(DuelEngine engine, string label) => engine.TurnOrder.First(s => s.Label == label);

        private static string[] Labels(System.Collections.Generic.IEnumerable<Seat> seats) => seats.Select(s => s.Label).ToArray();

        private static void ToFieldZone(DuelEngine engine, Card card)
        {
            card.Position = Position.FaceUpAttack;
            engine.MoveCard(card, Zone.FieldZone);
        }

        // ---------- Seats (G1, G3) ----------

        [Test]
        public void Seats_KnowTheirTeammateAndLabel()
        {
            var engine = EmptyTagDuel();

            CollectionAssert.AreEqual(new[] { "1A", "2A", "1B", "2B" }, Labels(engine.TurnOrder));
            Assert.AreSame(Player(engine, "1B"), Player(engine, "1A").Teammate);
            Assert.AreSame(Player(engine, "2A"), Player(engine, "2B").Teammate);
            Assert.IsTrue(engine.IsTagDuel);

            var duel = OneVsOne(new Card[0], new Card[0]);
            Assert.IsNull(duel.TurnOrder[0].Teammate, "1v1: no teammate.");
            Assert.IsFalse(duel.IsTagDuel);
        }

        [Test]
        public void Opponents_AreTheOtherTeam_TheOneWhoPlaysNextFirst()
        {
            var engine = EmptyTagDuel();

            CollectionAssert.AreEqual(new[] { "2A", "2B" }, Labels(engine.Opponents(Player(engine, "1A"))));
            CollectionAssert.AreEqual(new[] { "1B", "1A" }, Labels(engine.Opponents(Player(engine, "2A"))));
            CollectionAssert.AreEqual(new[] { "2B", "2A" }, Labels(engine.Opponents(Player(engine, "1B"))));
        }

        [Test]
        public void PriorityOrder_IsTheTurnPlayerThenTheTeammateThenTheOpponents()
        {
            var engine = EmptyTagDuel();   // turn 1: 1A

            CollectionAssert.AreEqual(new[] { "1A", "1B", "2A", "2B" }, Labels(engine.PriorityOrder()));
        }

        // ---------- First attacks (G3) ----------

        [Test]
        public void NoBattlePhase_OnTurns1To3_ButOnTurn4()
        {
            var engine = EmptyTagDuel();
            for (int turn = 1; turn <= 3; turn++)
            {
                Assert.AreEqual(turn, engine.TurnNumber);
                Assert.IsFalse(engine.CanGoToPhase(Phase.Battle, out string why), "turn " + turn);
                StringAssert.Contains("turn 4", why);
                NextTurn(engine);
            }

            Assert.AreEqual("2B", engine.ActiveSeat.Label);
            Assert.IsTrue(engine.CanGoToPhase(Phase.Battle, out _), "2B, the fourth player, is the first who may attack.");
        }

        // G5: a direct attack needs BOTH opponents without a monster; the damage then goes to the opposing team.
        [Test]
        public void DirectAttack_IsRefusedWhileEitherOpponentHasAMonster_AndHitsTheOpposingTeamWhenBothAreEmpty()
        {
            var attacker = Monster("Attacker", 1500);
            var guard2B = Monster("Guard 2B");
            var engine = TwoVsTwo(new[] { attacker }, new Card[0], new Card[0], new[] { guard2B });
            ToMonsterZone(engine, attacker);
            ToMonsterZone(engine, guard2B);
            for (int i = 0; i < 4; i++) NextTurn(engine);   // turn 5: 1A may attack
            GoTo(engine, Phase.Battle);

            Assert.IsNotNull(engine.CheckDirectAttack(attacker), "2B has a monster, so 2A can not be attacked directly either.");

            engine.DebugDestroy(guard2B);
            Assert.IsNull(engine.CheckDirectAttack(attacker));
            engine.DirectAttack(attacker);
            Assert.AreEqual(16000 - 1500, engine.Teams[1].LifePoints, "The one pool of the opposing team takes it.");
        }

        [Test]
        public void NoAttacks_BeforeTurn4()
        {
            var attacker = Monster("Attacker", 1500);
            var engine = TwoVsTwo(new Card[0], new[] { attacker }, new Card[0], new Card[0]);
            NextTurn(engine);              // turn 2: 2A
            NextTurn(engine, Phase.Battle);   // turn 3: 1B (a debug jump into the Battle Phase)
            ToMonsterZone(engine, attacker);

            StringAssert.Contains("turn 4", engine.CheckDirectAttack(attacker));
        }

        [Test]
        public void OneVsOne_StillOnlyTurn1HasNoBattlePhase()
        {
            var engine = OneVsOne(new Card[0], new Card[0]);
            Assert.IsFalse(engine.CanGoToPhase(Phase.Battle, out string why));
            Assert.AreEqual("No Battle Phase on the first turn.", why);

            NextTurn(engine);
            Assert.IsTrue(engine.CanGoToPhase(Phase.Battle, out _));
        }

        // ---------- One Field Spell per team (G2) ----------

        [Test]
        public void FieldSpell_TeammatesNewOneSendsTheOldOneToItsOwnersGraveyard()
        {
            var old = FieldSpell("Old Field");
            var newer = FieldSpell("New Field");
            var engine = TwoVsTwo(new[] { old }, new[] { newer }, new Card[0], new Card[0]);
            ToFieldZone(engine, old);   // 1A's
            Assert.AreSame(old, Player(engine, "1A").Team.FieldSpell);

            ToFieldZone(engine, newer);   // 1B's

            Assert.AreEqual(Zone.Graveyard, old.Zone, "One Field Spell per team.");
            CollectionAssert.Contains(Player(engine, "1A").Graveyard, old, "It goes to its owner's Graveyard.");
            Assert.AreSame(newer, Player(engine, "1B").Team.FieldSpell);
        }

        [Test]
        public void FieldSpell_EachTeamKeepsItsOwn()
        {
            var ours = FieldSpell("Ours");
            var theirs = FieldSpell("Theirs");
            var engine = TwoVsTwo(new[] { ours }, new Card[0], new[] { theirs }, new Card[0]);

            ToFieldZone(engine, ours);
            ToFieldZone(engine, theirs);

            Assert.AreEqual(Zone.FieldZone, ours.Zone);
            Assert.AreEqual(Zone.FieldZone, theirs.Zone);
        }

        // ---------- Winning (G4) and summoning (Review Focus) ----------

        [Test]
        public void DeckOut_OfEitherPlayer_LosesTheDuelForTheTeam()
        {
            var engine = EmptyTagDuel();
            var player1B = Player(engine, "1B");
            foreach (var card in player1B.Deck.ToList()) engine.DebugRemove(card);

            NextTurn(engine);   // 2A
            EndTurn(engine);    // 1B must draw from an empty Deck

            Assert.IsTrue(engine.IsOver);
            Assert.AreSame(engine.Teams[1], engine.Winner);
        }

        [Test]
        public void Summon_RefusedWhenYourZonesAreFull_EvenIfTheTeammateHasRoom()
        {
            var summon = Monster("New");
            var engine = TwoVsTwo(new[] { summon }, new Card[0], new Card[0], new Card[0]);
            var player1A = Player(engine, "1A");
            foreach (var filler in player1A.Deck.Where(c => c != summon).Take(5).ToList())
                ToMonsterZone(engine, filler);
            ToHand(engine, summon);

            Assert.AreEqual("Your monster zones are full.", engine.CheckNormalSummon(summon), "A monster always goes to YOUR zones.");
        }

        // ---------- Answering (G8, G9) ----------

        [Test]
        public void Chain_EachTeamAnswersWithOneQuestionListingBothPlayersCards()
        {
            var spell = Make("Spell", CardKind.Spell, Burn);
            var trapA = Make("Trap 2A", CardKind.Trap, Burn);
            var trapB = Make("Trap 2B", CardKind.Trap, Burn);
            var engine = TwoVsTwo(new[] { spell }, new Card[0], new[] { trapA }, new[] { trapB });
            ToSpellTrapZone(engine, trapA, faceUp: false);
            ToSpellTrapZone(engine, trapB, faceUp: false);
            ToHand(engine, spell);

            engine.Activate(spell);   // 1A

            var question = engine.PendingPrompt;
            Assert.IsTrue(question.IsResponse);
            Assert.AreSame(engine.Teams[1], question.Seat.Team, "The other team answers first.");
            CollectionAssert.AreEquivalent(new[] { trapA, trapB }, question.Cards, "One question lists both players' cards.");
            engine.AnswerCards(question.Cards.ToList().IndexOf(trapB));

            // 2B added a link: team 1 has nothing, then 2B's teammate may add one (2B itself is not asked again).
            Assert.AreEqual("2A", engine.PendingPrompt.Seat.Label);
            CollectionAssert.AreEqual(new[] { trapA }, engine.PendingPrompt.Cards);
        }

        [Test]
        public void Chain_TheTeammateMayAnswerAfterTheOpponentsPass()
        {
            var spell = Make("Spell", CardKind.Spell, Burn);
            var trap1B = Make("Trap 1B", CardKind.Trap, Burn);
            var engine = TwoVsTwo(new[] { spell }, new[] { trap1B }, new Card[0], new Card[0]);
            ToSpellTrapZone(engine, trap1B, faceUp: false);
            ToHand(engine, spell);

            engine.Activate(spell);

            Assert.AreEqual("1B", engine.PendingPrompt.Seat.Label, "The opponents have nothing: the teammate may answer.");
        }

        [Test]
        public void Chain_ThePlayerWhoAddedTheLastLinkIsNotAskedAgain()
        {
            var spell = Make("Spell", CardKind.Spell, Burn);
            var ownTrap = Make("1A's Trap", CardKind.Trap, Burn);
            var engine = TwoVsTwo(new[] { spell, ownTrap }, new Card[0], new Card[0], new Card[0]);
            ToSpellTrapZone(engine, ownTrap, faceUp: false);
            ToHand(engine, spell);

            engine.Activate(spell);

            Assert.IsNull(engine.PendingPrompt, "Nobody else can answer, and 1A is not asked to chain to its own card (as in 1v1).");
            Assert.AreEqual(16000 - 100, engine.Teams[1].LifePoints);
        }

        // Turn 5 (1A again: attacks are allowed), with 1A's attacker and 2A's monster on the field.
        private static DuelEngine AttackSetUp(Card attacker, Card target, Card[] cards1B, Card[] cards2B)
        {
            var engine = TwoVsTwo(new[] { attacker }, cards1B, new[] { target }, cards2B);
            ToMonsterZone(engine, attacker);
            ToMonsterZone(engine, target);
            foreach (var trap in cards1B.Concat(cards2B)) ToSpellTrapZone(engine, trap, faceUp: false);
            for (int i = 0; i < 4; i++) NextTurn(engine);
            Assert.AreEqual("1A", engine.ActiveSeat.Label);
            GoTo(engine, Phase.Battle);
            return engine;
        }

        [Test]
        public void NegateAttack_CannotAnswerTheTeammatesAttack()
        {
            var attacker = Monster("Attacker", 2000);
            var target = Monster("Target", 1000);
            var negate = Make("Thorn Beacon", CardKind.CounterTrap, NegateAttack);
            var engine = AttackSetUp(attacker, target, new[] { negate }, new Card[0]);

            engine.Attack(attacker, target);

            Assert.IsNull(engine.PendingPrompt, "Thorn Beacon answers only an opponent's attack.");
            Assert.AreEqual(Zone.Graveyard, target.Zone, "The attack went through.");
        }

        [Test]
        public void NegateAttack_AnswersAnOpponentsAttack_FromEitherOpponent()
        {
            var attacker = Monster("Attacker", 2000);
            var target = Monster("Target", 1000);
            var negate = Make("Thorn Beacon", CardKind.CounterTrap, NegateAttack);
            var engine = AttackSetUp(attacker, target, new Card[0], new[] { negate });   // 2B's, while 2A's monster is attacked

            engine.Attack(attacker, target);

            Assert.AreEqual("2B", engine.PendingPrompt.Seat.Label);
            CollectionAssert.Contains(engine.PendingPrompt.Cards.ToList(), negate);
        }

        [Test]
        public void TheMonsterSetWindow_IgnoresTheTeammatesSet()
        {
            var monster = Monster("Set Me");
            var shadow = Make("Set Watcher", CardKind.Trap, JadeHarrier);
            var engine = TwoVsTwo(new[] { monster }, new[] { shadow }, new Card[0], new Card[0]);
            ToSpellTrapZone(engine, shadow, faceUp: false);
            ToHand(engine, monster);

            engine.Set(monster);   // 1A

            Assert.IsNull(engine.PendingPrompt, "The window opens only for an opponent's Set.");
            Assert.IsFalse(monster.IsFaceUp);
        }

        [Test]
        public void BrassBeacon_AnswersTheTeammatesMonsterSentToTheGraveyard()
        {
            var victim = Monster("Victim");
            var foe = Monster("Foe");
            var brassBeacon = Make("Brass Beacon", CardKind.Trap, BrassBeacon);
            var engine = TwoVsTwo(new[] { victim }, new[] { brassBeacon }, new[] { foe }, new Card[0]);
            ToMonsterZone(engine, victim);
            ToMonsterZone(engine, foe);
            ToSpellTrapZone(engine, brassBeacon, faceUp: false);

            engine.DebugDestroy(victim);   // 1A's monster

            Assert.IsNotNull(engine.PendingPrompt, "'Your monster' includes your teammate's.");
            Assert.AreEqual("1B", engine.PendingPrompt.Seat.Label);
            CollectionAssert.Contains(engine.PendingPrompt.Cards.ToList(), brassBeacon);
        }

        [Test]
        public void PhaseWindow_AsksTheTurnPlayersTeamFirst()
        {
            var trap1B = Make("Trap 1B", CardKind.Trap, Burn);
            var trap2A = Make("Trap 2A", CardKind.Trap, Burn);
            var engine = TwoVsTwo(new Card[0], new[] { trap1B }, new[] { trap2A }, new Card[0]);
            ToSpellTrapZone(engine, trap1B, faceUp: false);
            ToSpellTrapZone(engine, trap2A, faceUp: false);
            engine.PhaseWindows = true;

            engine.GoToPhase(Phase.End);   // leaving Main Phase 1 opens a phase window

            Assert.AreEqual("1B", engine.PendingPrompt.Seat.Label, "The turn player's team first, then the opponents.");
        }

        // ---------- Turns and phases that count (G12) ----------

        // A monster built the way CardFactory does: its settings are traits and triggers.
        private static Card MonsterWith(string name, params EffectSpec[] specs)
        {
            var card = new Card(name, 4, 1000, 1000) { MonsterType = "Warrior" };
            Assert.IsTrue(EffectRegistry.ApplyTraits(card, specs), name + " does not build.");
            return card;
        }

        private static void Choose(DuelEngine engine, params Card[] cards)
        {
            var offered = engine.PendingPrompt.Cards.ToList();
            engine.AnswerCards(cards.Select(c => offered.IndexOf(c)).ToArray());
        }

        [Test]
        public void WillowWarden_GainsOnlyOnItsControllersOwnStandby()
        {
            var mermaid = MonsterWith("Willow Warden", new EffectSpec { block = "ChangeLife", side = "you", mode = "gain", amount = 800, trigger = "yourStandby" });
            var engine = TwoVsTwo(new[] { mermaid }, new Card[0], new Card[0], new Card[0]);
            ToMonsterZone(engine, mermaid);   // 1A's, in turn 1

            NextTurn(engine);   // turn 2: 2A's Standby Phase
            Assert.AreEqual(16000, engine.Teams[0].LifePoints, "The opponent's Standby Phase is not yours.");
            NextTurn(engine);   // turn 3: 1B's Standby Phase: my card, my Standby Phase only (Jad, 2026-10-25)
            Assert.AreEqual(16000, engine.Teams[0].LifePoints, "The teammate's Standby Phase gives nothing.");
            NextTurn(engine);   // turn 4: 2B
            NextTurn(engine);   // turn 5: 1A's own Standby Phase

            Assert.AreEqual(16800, engine.Teams[0].LifePoints);
        }

        [Test]
        public void SlateMantle_PaysOnlyOnItsControllersOwnStandby()
        {
            var messenger = Make("Slate Mantle", CardKind.Spell, new EffectSpec { block = "BlocksStrongAttackers", amount = 1500 },
                new EffectSpec { block = "PayOrDestroy", amount = 100, trigger = "yourStandby" });
            messenger.Continuous = true;
            var engine = TwoVsTwo(new[] { messenger }, new Card[0], new Card[0], new Card[0]);
            ToSpellTrapZone(engine, messenger, faceUp: true);

            NextTurn(engine);   // 2A
            NextTurn(engine);   // 1B: the teammate's Standby Phase costs nothing
            Assert.AreEqual(16000, engine.Teams[0].LifePoints);
            NextTurn(engine);   // 2B
            NextTurn(engine);   // 1A: its controller's own Standby Phase
            Assert.AreEqual(15900, engine.Teams[0].LifePoints);
        }

        [Test]
        public void PayOrDestroy_OnTheTeamStandby_PaysOnBothTeammatesStandby()
        {
            var box = Make("Upkeep Trap", CardKind.Trap, new EffectSpec { block = "PayOrDestroy", amount = 500, trigger = "teamStandby" });
            box.Continuous = true;
            var engine = TwoVsTwo(new[] { box }, new Card[0], new Card[0], new Card[0]);
            ToSpellTrapZone(engine, box, faceUp: true);

            NextTurn(engine);   // 2A
            Assert.AreEqual(16000, engine.Teams[0].LifePoints);
            NextTurn(engine);   // 1B: "teamStandby" covers both fields, so the teammate's Standby Phase is paid too (Jad, 2026-10-25)
            Assert.AreEqual(15500, engine.Teams[0].LifePoints);
            NextTurn(engine);   // 2B
            NextTurn(engine);   // 1A
            Assert.AreEqual(15000, engine.Teams[0].LifePoints);
        }

        [Test]
        public void Swords_CountsThreeFullOpposingRounds_BothOpposingPlayersAreOneTurn()
        {
            var swords = Make("Thorn Totem", CardKind.Spell, new EffectSpec { block = "BlocksAttacks" }, new EffectSpec { block = "RevealOpponentMonsters", turns = 3 });
            swords.Continuous = true;   // it stays for its turns (CardFactory: any setting with turns)
            var engine = TwoVsTwo(new[] { swords }, new Card[0], new Card[0], new Card[0]);
            ToHand(engine, swords);
            engine.Activate(swords);   // turn 1, by 1A
            Assert.AreEqual(3, swords.TurnsLeft);

            // One opposing turn = 2A's turn AND 2B's turn (Jad, 2026-10-25): 6 player turns of the opposing team in all.
            for (int round = 1; round <= 3; round++)
            {
                NextTurn(engine);   // 1A / 1B (not the opponents')
                NextTurn(engine);   // 2A ends: half a round
                Assert.AreEqual(4 - round, swords.TurnsLeft, "2A alone is not a full opposing turn.");
                NextTurn(engine);   // 1B
                NextTurn(engine);   // 2B ends: the round is full
                Assert.AreEqual(3 - round, swords.TurnsLeft);
            }
            Assert.AreEqual(Zone.Graveyard, swords.Zone, "Destroyed after the third full opposing turn.");
        }

        [Test]
        public void ChooseOpponent_IsNeverAskedInOneVsOne()
        {
            var look = Make("Hand Picker", CardKind.Spell, new EffectSpec { block = "LookAtHand" });
            var engine = OneVsOne(new[] { look }, new Card[0]);
            ToHand(engine, look);

            engine.Activate(look);
            while (engine.PendingPrompt != null && engine.PendingPrompt.IsResponse) engine.Pass();

            Assert.AreEqual(PromptType.ChooseCards, engine.PendingPrompt.Type, "Only one opponent: nobody is asked which one; the hand is offered at once.");
            Assert.IsNull(engine.PendingPrompt.Seats);
            CollectionAssert.AreEquivalent(engine.Teams[1].Seats[0].Hand, engine.PendingPrompt.Cards);
        }

        [Test]
        public void GildedWarden_InTag_RefreshesAllFourPlayers()
        {
            var destruction = Make("Gilded Warden", CardKind.Spell, new EffectSpec { block = "RefreshHands", side = "all" });
            var engine = TwoVsTwo(new[] { destruction }, new Card[0], new Card[0], new Card[0]);
            ToHand(engine, destruction);
            var before = new[] { "1A", "2A", "1B", "2B" }.ToDictionary(label => label, label => Player(engine, label).Hand.Where(c => c != destruction).ToList());

            engine.Activate(destruction);

            Assert.IsNull(engine.PendingPrompt, "\"Both players\" = everyone: nobody is asked (Jad, 2026-10-21).");
            foreach (var label in before.Keys)
            {
                Assert.IsTrue(before[label].All(c => c.Zone == Zone.Graveyard), label + " discarded its whole hand...");
                Assert.AreEqual(before[label].Count, Player(engine, label).Hand.Count, "..." + label + " drew as many.");
            }
        }

        [Test]
        public void GildedWisp_InTag_EveryPlayerWithAMonsterSummons()
        {
            var grave = Make("Gilded Wisp", CardKind.Spell, new EffectSpec { block = "SummonFromGraveyard", side = "all" });
            Card mine = Monster("Mine"), foe2A = Monster("Foe 2A"), foe2B = Monster("Foe 2B");
            var engine = TwoVsTwo(new[] { grave, mine }, new Card[0], new[] { foe2A }, new[] { foe2B });
            foreach (var monster in new[] { mine, foe2A, foe2B }) engine.MoveCard(monster, Zone.Graveyard);
            ToHand(engine, grave);

            engine.Activate(grave);
            Assert.AreEqual("1A", engine.PendingPrompt.Seat.Label, "Nobody is asked who: the turn player picks first.");
            Choose(engine, mine);
            Assert.AreEqual("2A", engine.PendingPrompt.Seat.Label);
            Choose(engine, foe2A);
            Assert.AreEqual("2B", engine.PendingPrompt.Seat.Label, "1B has no monster in its Graveyard and is skipped.");
            Choose(engine, foe2B);

            Assert.AreEqual(Zone.MonsterZone, mine.Zone);
            Assert.IsFalse(mine.IsFaceUp, "Special Summoned face-down in Defense Position.");
            Assert.AreEqual(Zone.MonsterZone, foe2A.Zone);
            Assert.AreEqual(Zone.MonsterZone, foe2B.Zone);
        }

        [Test]
        public void DuskMantle_InTag_CountsTheTeamsSpellTraps()
        {
            var target = Monster("Target", 1000);
            var power = Make("Dusk Mantle", CardKind.Spell, new EffectSpec { block = "Equip", atk = 500, def = 500, per = "spellTrapOnYourSide" });
            // Set Spells, not Traps: a Set Trap could answer the activation and the test would be asked about it.
            var teammateCard = Make("1B's Set Spell", CardKind.Spell, Burn);
            var teamField = FieldSpell("Crimson Wisp");
            var foeCard = Make("Foe's Set Spell", CardKind.Spell, Burn);
            var engine = TwoVsTwo(new[] { target, power }, new[] { teammateCard, teamField }, new[] { foeCard }, new Card[0]);
            ToMonsterZone(engine, target);
            ToSpellTrapZone(engine, teammateCard, faceUp: false);
            ToFieldZone(engine, teamField);   // 1B's Field Zone: the team's one Field Spell
            ToSpellTrapZone(engine, foeCard, faceUp: false);
            ToHand(engine, power);

            engine.Activate(power);
            Choose(engine, target);

            Assert.AreEqual(1000 + 1500, target.Attack, "Dusk Mantle, the teammate's Set card and the team's Field Spell (Jad, 2026-11-21: \"you control\" = the team); not the opponent's card.");
        }

        [Test]
        public void LunarHarrier_InTag_YouPickWhichOpponentOffersAMonster()
        {
            var pain = Make("Lunar Harrier", CardKind.Spell, new EffectSpec { block = "ForceTribute", side = "opponent", costTribute = 1 });
            Card mine = Monster("Mine"), foe2A = Monster("Foe 2A"), foe2B = Monster("Foe 2B");
            var engine = TwoVsTwo(new[] { pain, mine }, new Card[0], new[] { foe2A }, new[] { foe2B });
            ToMonsterZone(engine, mine);
            ToMonsterZone(engine, foe2A);
            ToMonsterZone(engine, foe2B);
            ToHand(engine, pain);

            engine.Activate(pain);
            Choose(engine, mine);   // the cost: your own Tribute

            Assert.AreEqual("1A", engine.PendingPrompt.Seat.Label, "You pick which opponent offers a monster (Jad, 2026-10-25).");
            engine.AnswerOption(engine.PendingPrompt.Seats.ToList().IndexOf(engine.TurnOrder[3]));   // 2B
            Assert.AreEqual("2B", engine.PendingPrompt.Seat.Label);
            CollectionAssert.AreEquivalent(new[] { foe2B }, engine.PendingPrompt.Cards, "From that opponent's own field only.");
            Choose(engine, foe2B);

            Assert.AreEqual(Zone.Graveyard, foe2B.Zone);
            Assert.AreEqual(Zone.MonsterZone, foe2A.Zone);
        }

        [Test]
        public void IronHerald_InTag_YouPickOneOpponent_AndBothDiscardsHitHim()
        {
            var duo = Make("Iron Herald", CardKind.Spell, new EffectSpec { block = "ChooseOpponentSeat" },
                new EffectSpec { block = "DiscardFromOpponent", mode = "random", costLife = 1000 }, new EffectSpec { block = "DiscardFromOpponent", mode = "chosen" });
            Card a1 = Monster("A1"), a2 = Monster("A2"), a3 = Monster("A3"), b1 = Monster("B1"), b2 = Monster("B2");
            var engine = TwoVsTwo(new[] { duo }, new Card[0], new[] { a1, a2, a3 }, new[] { b1, b2 });
            foreach (var card in new[] { a1, a2, a3, b1, b2 }) engine.MoveCard(card, Zone.Hand);
            ToHand(engine, duo);
            var target = engine.TurnOrder[3];   // 2B
            int other = engine.TurnOrder[1].Hand.Count;
            int before = target.Hand.Count;

            engine.Activate(duo);
            engine.AnswerOption(engine.PendingPrompt.Seats.ToList().IndexOf(target));
            Assert.AreSame(target, engine.PendingPrompt.Seat, "He chooses the second discard himself.");
            engine.AnswerCards(new[] { 0 });

            Assert.AreEqual(before - 2, target.Hand.Count, "Two of 2B's cards are gone: one random, one of his choice.");
            Assert.AreEqual(other, engine.TurnOrder[1].Hand.Count, "The other opponent loses nothing.");
        }

        [Test]
        public void OpalWarden_InTag_GoesBackToItsOwner()
        {
            var heart = Make("Opal Warden", CardKind.Spell, new EffectSpec { block = "TakeControl", mode = "turn" });
            var foe = Monster("Foe 2B");
            var engine = TwoVsTwo(new[] { heart }, new Card[0], new Card[0], new[] { foe });
            ToMonsterZone(engine, foe);
            ToHand(engine, heart);

            engine.Activate(heart);
            Choose(engine, foe);
            Assert.AreSame(Player(engine, "1A"), foe.Seat, "It stands on YOUR field while you control it.");
            Assert.AreSame(Player(engine, "2B"), foe.Owner);

            EndTurn(engine);

            Assert.AreSame(Player(engine, "2B"), foe.Seat, "Back to its owner, not to the owner's teammate.");
            Assert.AreEqual(Zone.MonsterZone, foe.Zone);
        }

        // ---------- Tribute Summon with full zones (G7; found by RandomPlayTests, 2v2 seed 64) ----------

        private static Card Level5(string name) => new Card(name, 5, 2000, 1000) { MonsterType = "Warrior" };

        // The summoned monster goes into YOUR zones, so a Tribute that stands on your teammate's field frees no zone of yours.
        [Test]
        public void TributeSummon_WithFullZones_AsksAgain_WhenTheTributeIsOnlyTheTeammatesMonster()
        {
            var own = Enumerable.Range(0, 5).Select(i => Monster("Own " + i)).ToList();
            var big = Level5("Big");
            var mate = Monster("Mate");
            var engine = TwoVsTwo(own.Concat(new[] { big }).ToArray(), new[] { mate }, new Card[0], new Card[0]);
            foreach (var monster in own) ToMonsterZone(engine, monster);
            ToMonsterZone(engine, mate);
            ToHand(engine, big);
            Assert.IsNull(engine.CheckNormalSummon(big), "Allowed in principle: one of your own monsters as the Tribute frees a zone.");

            engine.NormalSummon(big);
            Assert.DoesNotThrow(() => Choose(engine, mate), "A wrong choice is not a crash: the engine asks again.");

            Assert.IsNotNull(engine.PendingPrompt, "Asked again.");
            StringAssert.Contains("zones are full", engine.PendingPrompt.Text);
            Assert.AreEqual(Zone.MonsterZone, mate.Zone, "Nothing was paid yet.");
            Assert.AreEqual(Zone.Hand, big.Zone);

            Choose(engine, own[0]);

            Assert.IsNull(engine.PendingPrompt);
            Assert.AreEqual(Zone.MonsterZone, big.Zone);
            Assert.AreSame(Player(engine, "1A"), big.Seat, "It stands on the summoner's field.");
            Assert.AreEqual(Zone.Graveyard, own[0].Zone);
            Assert.AreEqual(Zone.MonsterZone, mate.Zone, "The teammate's monster stays.");
        }

        [Test]
        public void TributeSummon_WithFullZones_TheTeammatesMonsterIsFine_AsLongAsOneTributeIsYours()
        {
            var own = Enumerable.Range(0, 5).Select(i => Monster("Own " + i)).ToList();
            var big = new Card("Big", 7, 2400, 2000) { MonsterType = "Dragon" };   // Level 7: two Tributes
            var mate = Monster("Mate");
            var engine = TwoVsTwo(own.Concat(new[] { big }).ToArray(), new[] { mate }, new Card[0], new Card[0]);
            foreach (var monster in own) ToMonsterZone(engine, monster);
            ToMonsterZone(engine, mate);
            ToHand(engine, big);

            engine.NormalSummon(big);
            Choose(engine, own[0], mate);   // one of yours frees a zone, the teammate's is the second Tribute
            engine.AnswerYesNo(true);       // the teammate allows it (Jad, 2026-11-22)

            Assert.IsNull(engine.PendingPrompt);
            Assert.AreEqual(Zone.MonsterZone, big.Zone);
            Assert.AreEqual(Zone.Graveyard, own[0].Zone);
            Assert.AreEqual(Zone.Graveyard, mate.Zone);
        }

        // ---------- More rules the whole-branch review asked to see tested (2026-10-18) ----------

        // "When your Monster Card inflicts direct damage": your teammate's monster counts (G9, G11). A Spell is only played from the hand in its
        // owner's own turn, so on the teammate's turn a SET Frost Harrier answers; the gain goes to the team's shared pool.
        [Test]
        public void FrostHarrier_SetByThePlayer_AnswersTheTeammatesDirectDamage()
        {
            var sebek = Make("Frost Harrier", CardKind.Spell, new EffectSpec { block = "ChangeLife", side = "you", mode = "gain", per = "triggerAmount", window = "directDamage", windowSeat = "own" });
            var attacker = Monster("Attacker", 1200);
            var engine = TwoVsTwo(new[] { sebek }, new[] { attacker }, new Card[0], new Card[0]);
            ToSpellTrapZone(engine, sebek, faceUp: false);   // 1A's, Set
            ToMonsterZone(engine, attacker);                 // 1B's
            for (int i = 0; i < 5; i++) NextTurn(engine);    // turn 6: 2A
            NextTurn(engine, Phase.Battle);                  // turn 7: 1B, who may attack now
            Assert.AreEqual("1B", engine.ActiveSeat.Label);

            engine.DirectAttack(attacker);

            Assert.AreEqual(14800, engine.Teams[1].LifePoints);
            Assert.AreEqual("1A", engine.PendingPrompt.Seat.Label, "The teammate's Set card answers.");
            CollectionAssert.Contains(engine.PendingPrompt.Cards.ToList(), sebek);
            Choose(engine, sebek);
            Assert.AreEqual(17200, engine.Teams[0].LifePoints, "As much as the damage, into the one pool of the team.");
        }

        // G8: after a link is added, the OTHER team is asked first; a link added by the teammate is answered by the other team again.
        [Test]
        public void ChainAnswers_TheOtherTeamIsAskedAgain_AfterALinkTheTeammateAdded()
        {
            var spell = Make("Burn Spell", CardKind.Spell, Burn);
            var trap1B = Make("Trap 1B", CardKind.Trap, Burn);
            var trap2A = Make("Trap 2A", CardKind.Trap, Burn);
            var engine = TwoVsTwo(new[] { spell }, new[] { trap1B }, new[] { trap2A }, new Card[0]);
            ToSpellTrapZone(engine, trap1B, faceUp: false);
            ToSpellTrapZone(engine, trap2A, faceUp: false);
            ToHand(engine, spell);

            engine.Activate(spell);   // 1A, link 1
            Assert.AreEqual("2A", engine.PendingPrompt.Seat.Label, "The other team is asked first.");
            engine.Pass();
            Assert.AreEqual("1B", engine.PendingPrompt.Seat.Label, "Then the teammate of the player who added the link (1A is not asked again).");
            Choose(engine, trap1B);   // link 2, added by 1B

            Assert.AreEqual("2A", engine.PendingPrompt.Seat.Label, "The other team may answer the new link too.");
            StringAssert.Contains("Trap 1B", engine.PendingPrompt.Text);
            while (engine.PendingPrompt != null) engine.Pass();
            Assert.AreEqual(Zone.Graveyard, trap1B.Zone, "Everyone passed: the chain resolved.");
        }

        [Test]
        public void TributeSummon_WithAFreeZone_MayUseOnlyTheTeammatesMonster()
        {
            var big = Level5("Big");
            var mate = Monster("Mate");
            var engine = TwoVsTwo(new[] { big }, new[] { mate }, new Card[0], new Card[0]);
            ToMonsterZone(engine, mate);
            ToHand(engine, big);

            engine.NormalSummon(big);
            Choose(engine, mate);
            engine.AnswerYesNo(true);   // the teammate allows it (Jad, 2026-11-22)

            Assert.IsNull(engine.PendingPrompt);
            Assert.AreEqual(Zone.MonsterZone, big.Zone);
            Assert.AreEqual(Zone.Graveyard, mate.Zone);
        }
    }
}

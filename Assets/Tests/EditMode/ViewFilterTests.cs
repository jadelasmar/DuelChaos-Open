using System;
using System.Collections.Generic;
using System.Linq;
using DuelChaos.Engine;
using NUnit.Framework;
using DuelChaos.Tests.Support;

namespace DuelChaos.Tests
{
    // Hidden information, stop 2: what the filter tells a seat. The contract is the leak test: after seeded random duels of
    // cards with canary names and codes, no seat ever received the name or the code of a card it may not see at that moment. It has a negative control (a filter that leaks on purpose must fail),
    // and a reflection test that every kind of message of the engine has a rule.
    public class ViewFilterTests
    {
        // ---- the decks: every card a unique canary, some with real effects so chains, questions and Set cards happen ----

        private static string NameOf(int chair, int i) => $"CANARY_{chair}_{i:00}";
        private static string CodeOf(int chair, int i) => $"CC{chair}X{i:00}";

        private static Card Make(string name, CardKind kind, params EffectSpec[] specs)
        {
            var activation = specs.Where(s => !EffectRegistry.IsTrigger(s) && !EffectRegistry.IsTrait(s)).ToList();
            IEffect effect = activation.Count > 0 ? EffectRegistry.Create(activation) : new ContinuousOnly();
            var card = new Card(name, effect, kind);
            EffectRegistry.ApplyTraits(card, specs.Where(s => EffectRegistry.IsTrigger(s) || EffectRegistry.IsTrait(s)));
            card.ActivationWindow = CardTrigger.ParseWindow(specs.Select(s => s.window).FirstOrDefault(w => !string.IsNullOrEmpty(w)));
            card.WindowSeat = specs.Select(s => s.windowSeat).FirstOrDefault(w => !string.IsNullOrEmpty(w));
            return card;
        }

        private static List<Card> Deck(int chair, bool shownHands)
        {
            var deck = new List<Card>();
            for (int i = 0; i < 40; i++) deck.Add(CardAt(chair, i, shownHands));
            return deck;
        }

        // The card number i of a chair's deck (i = 90: its Fusion Monster), made new each time. shownHands: two of the cards make a hand shown (RevealHand); only the leak
        // test uses them, because online play does not yet tell the other machines that a hand became shown (Docs/project-status.md, known issues).
        internal static Card CardAt(int chair, int i, bool shownHands = false)
        {
            string name = NameOf(chair, i);
            Card card;
            if (i == 90) card = new Card(name, 6, 2500, 2000);
            else if (i == 21 && shownHands) card = HiddenInfoCards.MutualReveal(name);
            else if (i < 22) card = new Card(name, 1 + i % 7, 800 + 100 * ((i * 7) % 14), 600 + 100 * ((i * 5) % 12));
            else if (i < 28) card = Make(name, CardKind.Spell, new EffectSpec { block = "DrawCards", side = "you", amount = 1 });
            else if (i < 32) card = Make(name, CardKind.Spell, new EffectSpec { block = "ChangeLife", side = "opponent", mode = "damage", amount = 300 });
            else if (i < 35) card = Make(name, CardKind.Spell, new EffectSpec { block = "DestroyMonsters", side = "all", count = 1 });
            else if (i < 37) card = Make(name, CardKind.Trap, new EffectSpec { block = "NegateAttack", window = "attackDeclared", windowSeat = "foe" });
            else if (i == 37) card = HiddenInfoCards.FaceDownLook(name);
            else if (i == 38) card = HiddenInfoCards.HandLook(name);
            else if (shownHands) card = chair % 2 == 0 ? HiddenInfoCards.OneWayReveal(name) : HiddenInfoCards.TurnPlayerReveal(name);
            else card = Make(name, CardKind.Spell, new EffectSpec { block = "ReturnToHand", side = "all", count = 1, optional = true });
            card.Code = CodeOf(chair, i);
            return card;
        }

        // A card of these decks by its code ("CC1X07"): what a client with no engine makes when it learns a code.
        internal static Card FromCode(string code) => CardAt(code[2] - '0', int.Parse(code.Substring(4)));

        // The authority, one filter and one wire for each seat. Every event is serialised to text the moment it is made and the leak check reads only that text.
        internal sealed class Harness
        {
            public readonly DuelEngine Engine;
            public readonly CardHandles Handles;
            public readonly ViewFilter[] Filters;
            public readonly List<string>[] Wire;
            public readonly List<string> Violations = new List<string>();
            public readonly Mirror[] Mirrors;
            public readonly List<string> Mismatches = new List<string>();
            public bool CheckMirrors;
            public ShadowDuel[] Shadows;                       // after AttachShadows: what each seat's screen would be drawn from
            public List<DuelMessage> EngineMessages = new List<DuelMessage>();
            public List<DuelMessage>[] ShadowMessages;
            private readonly List<Card> everyCard;

            public Harness(bool tag, int seed, bool leaky = false, bool shownHands = false)
            {
                var decks = tag ? new[] { new[] { Deck(0, shownHands), Deck(2, shownHands) }, new[] { Deck(1, shownHands), Deck(3, shownHands) } }
                                : new[] { new[] { Deck(0, shownHands) }, new[] { Deck(1, shownHands) } };
                var extras = tag
                    ? new[] { new[] { new List<Card> { Fusion(0) }, new List<Card>() }, new[] { new List<Card> { Fusion(1) }, new List<Card>() } }
                    : new[] { new[] { new List<Card> { Fusion(0) } }, new[] { new List<Card> { Fusion(1) } } };
                Engine = new DuelEngine(decks, tag ? 16000 : 8000, seed, 0, 40, false, extras);
                Handles = new CardHandles(Engine, seed * 31 + 7);
                everyCard = Engine.TurnOrder.SelectMany(s => s.Deck.Concat(s.ExtraDeck)).ToList();
                Filters = Engine.TurnOrder.Select(seat => new ViewFilter(Engine, Handles, seat) { RevealEverything = leaky }).ToArray();
                Wire = Engine.TurnOrder.Select(_ => new List<string>()).ToArray();
                Mirrors = Engine.TurnOrder.Select((_, i) => new Mirror(i)).ToArray();
                for (int i = 0; i < Mirrors.Length; i++) Mirrors[i].Load(ViewSnapshot.Parse(Filters[i].Snapshot().ToText()));   // the start: the snapshot as text
                Engine.MessageSent += OnMessage;
                Engine.PhaseWindows = seed % 2 == 1;
            }

            private static Card Fusion(int chair) => CardAt(chair, 90);

            private void OnMessage(DuelMessage message)
            {
                EngineMessages.Add(message);
                for (int i = 0; i < Filters.Length; i++)
                {
                    var seat = Engine.TurnOrder[i];
                    foreach (var ev in Filters[i].Filter(message))
                    {
                        string text = ev.ToText();
                        Wire[i].Add(text);
                        Scan(i, seat, ev.Type, text, message);
                        Mirrors[i].Apply(ViewEvent.Parse(text));   // a mirror reads text only, never an object of the engine
                        if (Shadows != null) ShadowMessages[i].AddRange(Shadows[i].Apply(ViewEvent.Parse(text)));
                    }
                }
            }

            // Every card this seat may not see right now must be nowhere in what it was just told, except a card that this very message reveals (the card being activated).
            private void Scan(int index, Seat seat, string type, string text, DuelMessage message)
            {
                foreach (var card in everyCard.Concat(Engine.TurnOrder.SelectMany(s => s.Hand.Concat(s.Graveyard))).Distinct())
                {
                    if (card.Code == null || Engine.CanSee(card, seat)) continue;
                    if ((type == "ChainLink" || type == "ChainSolving") && ((message as ChainLinkMessage)?.Link.Card ?? (message as ChainSolvingMessage)?.Link.Card) == card) continue;
                    if (type == "Prompt" && text.Contains("|look|") && (message as PromptMessage)?.Prompt.Seat == seat) continue;   // a private look shows its card to the looker only
                    if (text.Contains(card.Name) || text.Contains(card.Code)) Violations.Add($"seat {index} was told {card.Name} / {card.Code} in {type}: {text}");
                }
            }

            // Call before Start(): a shadow of the duel for each seat, loaded from that seat's snapshot as text.
            public void AttachShadows()
            {
                var layout = Engine.TurnOrder.Select(seat => (seat.Team.Index, seat.Index)).ToArray();
                Shadows = Engine.TurnOrder.Select((_, i) => new ShadowDuel(i, layout, Engine.Teams[0].LifePoints, FromCode)).ToArray();
                ShadowMessages = Engine.TurnOrder.Select(_ => new List<DuelMessage>()).ToArray();
                for (int i = 0; i < Shadows.Length; i++) Shadows[i].Load(ViewSnapshot.Parse(Filters[i].Snapshot().ToText()));
            }

            public void Play(int seed, int steps)
            {
                var rng = new Random(seed * 7919 + 3);
                Engine.Start();
                for (int i = 0; i < steps && !Engine.IsOver; i++)
                {
                    try { RandomBot.Act(Engine, rng); } catch (InvalidOperationException) { }
                    if (CheckMirrors) Settle();
                    if (i % 25 == 0) ScanSnapshots();
                }
                ScanSnapshots();
            }

            // After a whole action: the question that was answered is closed, and every mirror must now equal the server's snapshot of its seat, as text.
            public void Settle()
            {
                for (int i = 0; i < Filters.Length; i++)
                {
                    var closed = Filters[i].AfterAction();
                    if (closed != null) { Mirrors[i].Apply(ViewEvent.Parse(closed.ToText())); Shadows?[i].Apply(ViewEvent.Parse(closed.ToText())); }
                    string server = Filters[i].Snapshot().ToText(), mirror = Mirrors[i].ToSnapshot().ToText();
                    if (server != mirror && Mismatches.Count < 6) Mismatches.Add($"seat {i}, turn {Engine.TurnNumber}: " + FirstDifference(server, mirror));
                }
            }

            private static string FirstDifference(string server, string mirror)
            {
                var a = server.Split(new[] { (char)10 }); var b = mirror.Split(new[] { (char)10 });
                for (int i = 0; i < Math.Max(a.Length, b.Length); i++)
                {
                    string x = i < a.Length ? a[i] : "<none>", y = i < b.Length ? b[i] : "<none>";
                    if (x != y) return "line " + i + " server: " + x + "  ||  mirror: " + y;
                }
                return "no difference";
            }

            private void ScanSnapshots()
            {
                for (int i = 0; i < Filters.Length; i++)
                {
                    string text = Filters[i].Snapshot().ToText();
                    Wire[i].Add(text);
                    // The open question of this seat is in its snapshot: a private look shows its card to the looker (the same rule as Scan).
                    text = string.Join(((char)10).ToString(), text.Split((char)10).Where(line => !(line.StartsWith("prompt ") && line.Contains("|look|"))));
                    foreach (var card in everyCard)
                        if (card.Code != null && !Engine.CanSee(card, Engine.TurnOrder[i]) && (text.Contains(card.Name) || text.Contains(card.Code)) && card.Zone != Zone.Hand)
                            Violations.Add($"seat {i}'s snapshot names {card.Name} / {card.Code}");
                }
            }

            // The events each seat gets while `act` runs.
            public List<ViewEvent>[] Capture(Action act)
            {
                var got = Engine.TurnOrder.Select(_ => new List<ViewEvent>()).ToArray();
                void Collect(DuelMessage m) { for (int i = 0; i < Filters.Length; i++) got[i].AddRange(Filters[i].Filter(m)); }
                Engine.MessageSent += Collect;
                try { act(); } finally { Engine.MessageSent -= Collect; }
                return got;
            }
        }

        // ---- the contract ----

        [TestCase(false, 1)] [TestCase(false, 2)] [TestCase(false, 3)] [TestCase(false, 4)] [TestCase(false, 5)] [TestCase(false, 6)]
        [TestCase(true, 1)] [TestCase(true, 2)] [TestCase(true, 3)] [TestCase(true, 4)]
        public void No_seat_is_ever_told_a_card_it_may_not_see(bool tag, int seed)
        {
            var h = new Harness(tag, seed, shownHands: true);
            h.Play(seed, 500);
            Assert.Greater(h.Wire[0].Count, 100, "something happened");
            Assert.IsEmpty(h.Violations, string.Join("\n", h.Violations.Take(5)));
        }

        // A leak test over duels in which nothing hard happens proves nothing: the random play must reach the chain, the questions, the Set cards and the flips.
        [Test]
        public void The_random_duels_reach_the_paths_that_could_leak()
        {
            var counts = new Dictionary<string, int>();
            foreach (var (tag, seed) in new[] { (false, 1), (false, 2), (false, 3), (false, 5), (true, 1), (true, 2), (true, 3) })
            {
                var h = new Harness(tag, seed, shownHands: true);
                h.Play(seed, 500);
                foreach (var line in h.Wire.SelectMany(w => w).Where(l => !l.StartsWith("turn ") && l.Contains('|')))
                {
                    string type = line.Substring(0, line.IndexOf('|'));
                    counts[type] = counts.TryGetValue(type, out int n) ? n + 1 : 1;
                    if (type == "CardMoved" && line.Contains(":?:")) counts["CardMoved (masked)"] = counts.TryGetValue("CardMoved (masked)", out int m) ? m + 1 : 1;
                    if (type == "Prompt" && line.Contains("|look|")) counts["Prompt (look)"] = counts.TryGetValue("Prompt (look)", out int k) ? k + 1 : 1;
                }
            }
            foreach (var type in new[] { "CardMoved", "CardMoved (masked)", "ChainLink", "Prompt", "PromptOther", "PositionChanged", "Attack", "LifeChanged", "NewTurn", "CardLookedAt", "Prompt (look)" })
                Assert.Greater(counts.TryGetValue(type, out int count) ? count : 0, 0, $"no {type} event in any duel: " + string.Join(", ", counts.Select(p => p.Key + "=" + p.Value)));
        }

        [TestCase(false, 1)] [TestCase(true, 2)]
        public void The_negative_control_a_filter_that_tells_everything_is_caught_by_the_same_test(bool tag, int seed)
        {
            var h = new Harness(tag, seed, leaky: true, shownHands: true);
            h.Play(seed, 300);
            Assert.Greater(h.Violations.Count, 20, "the leak test must see the old behaviour: otherwise it proves nothing");
        }

        [Test]
        public void Every_kind_of_message_of_the_engine_has_a_view_rule()
        {
            var all = typeof(DuelMessage).Assembly.GetTypes().Where(t => typeof(DuelMessage).IsAssignableFrom(t) && !t.IsAbstract && t.Namespace == "DuelChaos.Engine").ToList();
            CollectionAssert.AreEquivalent(all, ViewFilter.HandledMessages, "a new DuelMessage needs a case in ViewFilter.Filter and an entry in HandledMessages");
            Assert.AreEqual(22, all.Count);
        }

        [Test]
        public void A_message_with_no_rule_throws_instead_of_going_out_unfiltered()
        {
            var h = new Harness(false, 1);
            Assert.Throws<NotSupportedException>(() => h.Filters[0].Filter(new UnknownMessage()));
        }

        private sealed class UnknownMessage : DuelMessage { }

        // ---- the paths from hidden to public ----

        private static Card Canary(string name, int level = 4) => new Card(name, level, 1500, 1000) { Code = "CODE_" + name };

        [Test]
        public void A_drawn_card_is_told_to_its_owner_and_masked_for_everybody_else()
        {
            var h = new Harness(true, 3);
            h.Engine.Start();
            var seat = h.Engine.TurnOrder[0];
            var card = Canary("DRAWN");
            var got = h.Capture(() => h.Engine.DebugAddToHand(seat, card));
            var move = got[0].Single(e => e.Type == "CardMoved");
            Assert.AreEqual("CODE_DRAWN", move.Card.Code, "the owner sees what they drew");
            Assert.AreEqual("CODE_DRAWN", got[2].Single(e => e.Type == "CardMoved").Card.Code, "and so does the teammate (2v2 rule)");
            foreach (int foe in new[] { 1, 3 })
            {
                var seen = got[foe].Single(e => e.Type == "CardMoved");
                Assert.IsNull(seen.Card.Code, "the opponent only sees that a card moved");
                Assert.AreEqual("Hand", seen.Card.Zone);
                Assert.AreEqual(0, seen.Card.Seat);
            }
        }

        [Test]
        public void A_monster_that_is_set_stays_masked_for_the_foe_until_it_is_flipped_and_then_everybody_reads_it()
        {
            var h = new Harness(false, 2);
            h.Engine.Start();
            var me = h.Engine.TurnOrder[0];
            var monster = Canary("SETMON");
            h.Engine.DebugAddToHand(me, monster);
            var set = h.Capture(() => h.Engine.Set(monster));
            Assert.AreEqual("CODE_SETMON", set[0].Single(e => e.Type == "CardMoved").Card.Code, "the controller knows");
            var foeSaw = set[1].Single(e => e.Type == "CardMoved");
            Assert.IsNull(foeSaw.Card.Code, "the foe does not");
            Assert.AreEqual("MonsterZone", foeSaw.OtherZone);
            Assert.IsFalse(foeSaw.Card.FaceUp);
            Assert.IsFalse(string.Join("", set[1].Select(e => e.ToText())).Contains("SETMON"));

            // next turn of the same seat: flip summon
            for (int guard = 0; guard < 6 && (h.Engine.ActiveSeat != me || h.Engine.TurnNumber < 3); guard++)
            {
                h.Engine.EndTurn();
                while (h.Engine.PendingPrompt != null) h.Engine.AnswerCards(Enumerable.Range(0, h.Engine.PendingPrompt.Min).ToArray());
            }
            Assert.AreSame(me, h.Engine.ActiveSeat);
            var flip = h.Capture(() => h.Engine.FlipSummon(monster));
            Assert.AreEqual("CODE_SETMON", flip[1].First(e => e.Type == "PositionChanged").Card.Code, "a flip tells everybody");
        }

        [Test]
        public void A_card_discarded_from_the_hand_becomes_public_and_one_that_goes_back_to_the_Deck_does_not()
        {
            var h = new Harness(false, 4);
            h.Engine.Start();
            var me = h.Engine.TurnOrder[0];
            var discarded = Canary("DISCARDED"); var returned = Canary("RETURNED");
            h.Engine.DebugAddToHand(me, discarded); h.Engine.DebugAddToHand(me, returned);
            var gone = h.Capture(() => h.Engine.DebugMove(discarded, Zone.Graveyard));
            Assert.AreEqual("CODE_DISCARDED", gone[1].Single(e => e.Type == "CardMoved").Card.Code, "a Graveyard is public");
            var back = h.Capture(() => h.Engine.DebugMove(returned, Zone.Deck));
            Assert.IsNull(back[1].Single(e => e.Type == "CardMoved").Card.Code, "a card put back into a Deck is not told to the foe");
            Assert.IsFalse(string.Join("", back[1].Select(e => e.ToText())).Contains("RETURNED"));
        }

        [Test]
        public void A_private_look_goes_to_the_looker_only_and_everybody_else_is_told_only_who_is_deciding()
        {
            var h = new Harness(true, 5);
            h.Engine.Start();
            var looker = h.Engine.TurnOrder[0];
            var target = Canary("LOOKED");
            h.Engine.DebugPlace(target, h.Engine.TurnOrder[1], Zone.MonsterZone, Position.FaceDownDefense);
            var prompt = Prompt.Look(looker, "Look at the card.", target);
            var events = h.Filters.Select(f => f.Filter(new PromptMessage(prompt))).ToArray();
            var mine = events[0].Single();
            Assert.AreEqual("Prompt", mine.Type);
            Assert.AreEqual("CODE_LOOKED", mine.Cards.Single().Code, "the looker reads it");
            StringAssert.Contains("look", mine.Flags);
            foreach (int other in new[] { 1, 2, 3 })
            {
                var told = events[other].Single();
                Assert.AreEqual("PromptOther", told.Type);
                Assert.AreEqual(0, told.Seat);
                Assert.IsEmpty(told.Cards); Assert.AreEqual("", told.Text);
                Assert.IsFalse(told.ToText().Contains("LOOKED"));
            }
        }

        [Test]
        public void A_question_lists_its_cards_in_order_and_masks_the_ones_the_seat_may_not_see()
        {
            var h = new Harness(false, 6);
            h.Engine.Start();
            var me = h.Engine.TurnOrder[0]; var foe = h.Engine.TurnOrder[1];
            var open = Canary("OPENFOE"); var hidden = Canary("HIDDENFOE"); var own = Canary("OWN");
            h.Engine.DebugPlace(open, foe, Zone.MonsterZone);
            h.Engine.DebugPlace(hidden, foe, Zone.MonsterZone, Position.FaceDownDefense);
            h.Engine.DebugPlace(own, me, Zone.MonsterZone);
            var prompt = Prompt.ChooseCards(me, "Choose a monster.", new[] { open, hidden, own }, 1, 1);
            var told = h.Filters[0].Filter(new PromptMessage(prompt)).Single();
            Assert.AreEqual(3, told.Cards.Count);
            CollectionAssert.AreEqual(new[] { "CODE_OPENFOE", null, "CODE_OWN" }, told.Cards.Select(c => c.Code).ToArray(), "same order and length: the answers are indices");
            CollectionAssert.AreEqual(new[] { open, hidden, own }.Select(h.Handles.HandleOf), told.Cards.Select(c => c.Handle));
        }

        [Test]
        public void A_Set_card_that_could_not_be_used_is_told_to_its_owners_team_only()
        {
            var h = new Harness(true, 7);
            h.Engine.Start();
            var trap = Canary("TRAPPED");
            h.Engine.DebugPlace(trap, h.Engine.TurnOrder[0], Zone.SpellTrapZone, Position.FaceDownDefense);
            var message = new CardNotUsableMessage(trap, "No monster to aim at.");
            var told = h.Filters.Select(f => f.Filter(message)).ToArray();
            Assert.AreEqual("CODE_TRAPPED", told[0].Single().Card.Code);
            Assert.AreEqual("No monster to aim at.", told[0].Single().Text);
            Assert.AreEqual(1, told[2].Count, "the teammate too");
            Assert.IsEmpty(told[1]); Assert.IsEmpty(told[3]);
        }

        [Test]
        public void Activating_a_Set_card_tells_everybody_what_it_is_but_not_its_hidden_target()
        {
            var h = new Harness(false, 8);
            h.Engine.Start();
            var me = h.Engine.TurnOrder[0]; var foe = h.Engine.TurnOrder[1];
            var trap = Canary("ACTIVATED");
            h.Engine.DebugPlace(trap, me, Zone.SpellTrapZone, Position.FaceDownDefense);
            var target = Canary("FACEDOWNTARGET");
            h.Engine.DebugPlace(target, me, Zone.MonsterZone, Position.FaceDownDefense);
            var link = new ChainLink(1, trap) { Target = target };
            var told = h.Filters[1].Filter(new ChainLinkMessage(link)).Single();
            Assert.AreEqual("CODE_ACTIVATED", told.Card.Code, "activation reveals the card to the foe");
            Assert.IsNull(told.Other.Code, "the face-down target stays a handle");
            Assert.AreEqual(1, told.Ints[0]);
        }

        [Test]
        public void The_snapshot_of_a_seat_masks_what_it_may_not_see_and_lists_only_its_own_Fusion_Deck()
        {
            var h = new Harness(true, 9);
            h.Engine.Start();
            var text0 = h.Filters[0].Snapshot();
            var text1 = h.Filters[1].Snapshot();
            Assert.AreEqual(4, text0.Seats.Count);
            Assert.IsTrue(text0.Seats[0].Hand.All(c => !c.Masked), "my hand");
            Assert.IsTrue(text0.Seats[2].Hand.All(c => !c.Masked), "my teammate's hand");
            Assert.IsTrue(text0.Seats[1].Hand.All(c => c.Masked), "the foe's hand is handles only");
            Assert.AreEqual(5, text0.Seats[1].Hand.Count, "but its size is public");
            Assert.AreEqual(35, text0.Seats[1].DeckCount);
            Assert.AreEqual(1, text0.Seats[0].Extra.Count, "my Fusion Deck");
            Assert.IsEmpty(text0.Seats[2].Extra, "not even my teammate's");
            string wire = text0.ToText();
            Assert.IsFalse(wire.Contains(NameOf(1, 90)) || wire.Contains(CodeOf(1, 90)), "the foe's Fusion Deck is nowhere");
            foreach (var card in h.Engine.TurnOrder[1].Hand) Assert.IsFalse(wire.Contains(card.Code), "no code of the foe's hand");
            Assert.IsTrue(text1.Seats[1].Hand.All(c => !c.Masked));
            Assert.AreEqual(16000, text0.Life[0]);
        }
    }
}

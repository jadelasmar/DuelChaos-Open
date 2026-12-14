using System;
using System.Linq;
using System.Text;
using DuelChaos.Engine;
using NUnit.Framework;
using Harness = DuelChaos.Tests.ViewFilterTests.Harness;

namespace DuelChaos.Tests
{
    // Hidden information, stop 4, step 2: the shadow of a duel is what a screen is drawn from when it does not run the rules. The contract is equality:
    // after every action of seeded random duels (1v1 and 2v2), each seat's ShadowDuel reads, through IDuelState, the same as the live engine does for that seat (a signature of every
    // zone, position, visible name, stat, life, phase, chain and open question), and the DuelMessages it makes are the ones the engine sent (same kinds, same order).
    public class ShadowDuelTests
    {
        // Everything a seat's screen reads from a duel, as one text. Cards this seat may not see are "?": the engine and the shadow must agree on which those are.
        // A private look shows its card to the looker (ViewFilter's rule), so the cards of the looker's own look question are named.
        internal static string Sign(IDuelState d, int me)
        {
            var viewer = d.TurnOrder[me];
            string Name(Card c) => c == null ? "-" : d.CanSee(c, viewer) ? c.Name : "?";
            string Field(Card c) => c == null ? "-" : $"{Name(c)}/{c.Position}" + (d.CanSee(c, viewer) && c.Kind == CardKind.Monster ? $"/{c.Attack}/{c.Defense}" : "") + (d.CanSee(c, viewer) && c.EffectIsNegated ? "/negated" : "") + (d.CanSee(c, viewer) && c.TurnsLeft > 0 ? "/t" + c.TurnsLeft : "");
            var b = new StringBuilder();
            b.Append($"turn {d.TurnNumber} phase {d.CurrentPhase} active {d.TurnOrder.IndexOf(d.ActiveSeat)} over {d.IsOver} tag {d.IsTagDuel} life {string.Join(",", d.Teams.Select(t => t.LifePoints))}\n");
            foreach (var seat in d.TurnOrder)
            {
                b.Append($"seat {d.TurnOrder.IndexOf(seat)} team {seat.Team.Index} index {seat.Index}\n");
                b.Append("  hand " + string.Join(",", seat.Hand.Select(Name)) + "\n");
                b.Append("  monsters " + string.Join(",", seat.MonsterZones.Select(Field)) + "\n");
                b.Append("  spells " + string.Join(",", seat.SpellTrapZones.Select(Field)) + "\n");
                b.Append("  field " + Field(seat.FieldZones[0]) + "\n");
                b.Append("  grave " + string.Join(",", seat.Graveyard.Select(Name)) + "\n");
                b.Append("  banished " + string.Join(",", seat.Banished.Select(Name)) + "\n");
                b.Append($"  deck {seat.Deck.Count} extra {seat.ExtraDeck.Count}" + (seat == viewer ? " " + string.Join(",", seat.ExtraDeck.Select(Name)) : "") + "\n");
            }
            b.Append("chain " + string.Join(",", d.Chain.Select(l => $"{l.Number}:{Name(l.Card)}:{l.Negated}:{l.Fizzled}:{Name(l.Target)}")) + "\n");
            var p = d.PendingPrompt;
            if (p == null) b.Append("prompt none\n");
            else if (p.Seat != viewer) b.Append($"prompt of seat {d.TurnOrder.IndexOf(p.Seat)}\n");
            else b.Append($"prompt {p.Type} {p.Text} {p.Min}-{p.Max} response {p.IsResponse} look {p.IsLook} cancel {p.CanCancel} options {(p.Options == null ? "" : string.Join("/", p.Options))} cards {(p.Cards == null ? "" : string.Join(",", p.Cards.Select(c => p.IsLook ? c.Name : Name(c))))} source {Name(p.Source)} zones {(p.Zones == null ? "" : string.Join(",", p.Zones.Select(z => d.TurnOrder.IndexOf(z.Seat) + ":" + z.Index)))} seats {(p.Seats == null ? "" : string.Join(",", p.Seats.Select(s => d.TurnOrder.IndexOf(s))))}\n");
            return b.ToString();
        }

        private static string FirstDifference(string live, string shadow)
        {
            var a = live.Split('\n'); var b = shadow.Split('\n');
            for (int i = 0; i < Math.Max(a.Length, b.Length); i++)
                if ((i < a.Length ? a[i] : "<none>") != (i < b.Length ? b[i] : "<none>")) return $"live:   {(i < a.Length ? a[i] : "<none>")}\nshadow: {(i < b.Length ? b[i] : "<none>")}";
            return "(equal)";
        }

        // The messages a seat is told of are not all the engine's: a stat change of a card it may not see and a "could not be used" of the other team are never sent to it.
        private static bool Told(DuelMessage m, Seat seat, IDuelState live) =>
            !(m is StatsChangedMessage s && !live.CanSee(s.Card, seat)) && !(m is CardNotUsableMessage n && n.Card.Seat.Team != seat.Team);

        private static string Describe(DuelMessage m)
        {
            // Text with no card name in it can be compared whole; a card's name is "?" on one side, so those compare by kind only.
            switch (m)
            {
                case NewTurnMessage _: case NewPhaseMessage _: case LifeChangedMessage _: case TurnSkippedMessage _: case DeckShuffledMessage _: case DeckSearchedMessage _:
                case DrawSkippedMessage _: case ChainStartMessage _: case ChainEndMessage _: case CardLookedAtMessage _: case DuelEndMessage _:
                    return m.ToString();
                default: return m.GetType().Name;
            }
        }

        private static void Compare(Harness h, int seed, bool tag, string where)
        {
            for (int i = 0; i < h.Shadows.Length; i++)
            {
                var seat = h.Engine.TurnOrder[i];
                string live = Sign(h.Engine, i), shadow = Sign(h.Shadows[i], i);
                Assert.AreEqual(live, shadow, $"tag {tag} seed {seed} {where}, seat {i}, turn {h.Engine.TurnNumber}:\n{FirstDifference(live, shadow)}");
                var told = h.EngineMessages.Where(m => Told(m, seat, h.Engine)).Select(Describe).ToList();
                var made = h.ShadowMessages[i].Select(Describe).ToList();
                CollectionAssert.AreEqual(told, made, $"tag {tag} seed {seed} {where}, seat {i}: the messages of the shadow");
                h.ShadowMessages[i].Clear();
            }
            h.EngineMessages.Clear();
        }

        // The card menu: for the seat that acts, the shadow answers the engine's checks for every card of its hand from the legal-action list the server sent.
        private static void CheckMenu(Harness h, int seed, bool tag, string where)
        {
            for (int i = 0; i < h.Shadows.Length; i++)
            {
                var seat = h.Engine.TurnOrder[i];
                var list = LegalActions.ForSeat(h.Engine, seat, h.Handles).Select(a => LegalAction.Parse(a.ToText())).ToList();
                h.Shadows[i].SetLegalActions(list);
                if (list.Count == 0) continue;
                foreach (var card in seat.Hand.ToList())
                {
                    var mine = h.Shadows[i].CardOfHandle(h.Handles.HandleOf(card));
                    Assert.IsNotNull(mine, $"{where}: the shadow has the card of the hand");
                    if (card.Kind == CardKind.Monster)
                    {
                        Assert.AreEqual(h.Engine.CheckNormalSummon(card), h.Shadows[i].CheckNormalSummon(mine), $"tag {tag} seed {seed} {where}: Summon of {card.Name}");
                        Assert.AreEqual(h.Engine.CheckSet(card), h.Shadows[i].CheckSet(mine), $"tag {tag} seed {seed} {where}: Set of {card.Name}");
                    }
                    else if (card.Kind == CardKind.Trap || card.Kind == CardKind.CounterTrap)   // (a Trap in the hand is only offered a Set)
                        Assert.AreEqual(h.Engine.CheckSet(card), h.Shadows[i].CheckSet(mine), $"tag {tag} seed {seed} {where}: Set of {card.Name}");
                    else Assert.AreEqual(h.Engine.CheckActivate(card), h.Shadows[i].CheckActivate(mine), $"tag {tag} seed {seed} {where}: Activate of {card.Name}");
                }
                foreach (var phase in new[] { Phase.Battle, Phase.Main2, Phase.End })
                {
                    bool live = h.Engine.CanGoToPhase(phase, out string liveWhy), shadow = h.Shadows[i].CanGoToPhase(phase, out string shadowWhy);
                    Assert.AreEqual(live, shadow, $"tag {tag} seed {seed} {where}: can go to {phase}");
                    if (!live) Assert.AreEqual(liveWhy ?? "Not now.", shadowWhy);
                }
            }
        }

        [TestCase(false, 1)] [TestCase(false, 2)] [TestCase(false, 3)] [TestCase(false, 4)] [TestCase(false, 5)] [TestCase(true, 1)] [TestCase(true, 2)] [TestCase(true, 3)]
        public void Each_seats_shadow_reads_the_same_as_the_live_engine_after_every_action_and_tells_the_same_messages(bool tag, int seed)
        {
            var h = new Harness(tag, seed);
            h.AttachShadows();
            h.Engine.Start();
            h.Settle();
            Compare(h, seed, tag, "after the start");
            CheckMenu(h, seed, tag, "after the start");
            var rng = new Random(seed * 7919 + 3);
            int steps = 0;
            for (; steps < 450 && !h.Engine.IsOver; steps++)
            {
                try { RandomBot.Act(h.Engine, rng); } catch (InvalidOperationException) { }
                h.Settle();
                Compare(h, seed, tag, "step " + steps);
                CheckMenu(h, seed, tag, "step " + steps);
            }
            Assert.IsEmpty(h.Mismatches, "the mirrors stay equal to the server too");
            Assert.Greater(steps, 100, "a real duel was played");
        }

        [Test]
        public void A_card_that_may_not_be_seen_is_a_placeholder_and_the_screen_may_not_be_told_its_name()
        {
            var h = new Harness(false, 9);
            h.AttachShadows();
            h.Engine.Start();
            h.Settle();
            var me = h.Shadows[0];
            foreach (var card in me.TurnOrder[1].Hand) { Assert.IsFalse(me.CanSee(card, me.Me), "the opponent's hand"); Assert.AreEqual("?", card.Name); Assert.IsNull(card.Code); }
            foreach (var card in me.Me.Hand) { Assert.IsTrue(me.CanSee(card, me.Me)); StringAssert.StartsWith("CANARY_0_", card.Name); }
            Assert.AreEqual(h.Engine.TurnOrder[1].Deck.Count, me.TurnOrder[1].Deck.Count);
            Assert.AreEqual(1, me.TurnOrder[1].ExtraDeck.Count, "the opponent's Fusion Deck is only a count");
            Assert.AreEqual("?", me.TurnOrder[1].ExtraDeck[0].Name);
            Assert.AreEqual(1, me.Me.ExtraDeck.Count);
            StringAssert.StartsWith("CANARY_0_", me.Me.ExtraDeck[0].Name, "and one's own is named");
        }

        [Test]
        public void A_shadow_loaded_from_a_snapshot_in_the_middle_of_a_duel_reads_the_same_as_the_live_engine()
        {
            var h = new Harness(true, 4);
            h.Engine.Start();
            var rng = new Random(11);
            for (int i = 0; i < 120 && !h.Engine.IsOver; i++) { try { RandomBot.Act(h.Engine, rng); } catch (InvalidOperationException) { } h.Settle(); }
            var layout = h.Engine.TurnOrder.Select(seat => (seat.Team.Index, seat.Index)).ToArray();
            for (int i = 0; i < h.Engine.TurnOrder.Count; i++)
            {
                var shadow = new ShadowDuel(i, layout, h.Engine.Teams[0].LifePoints, ViewFilterTests.FromCode);
                shadow.Load(ViewSnapshot.Parse(h.Filters[i].Snapshot().ToText()));
                Assert.AreEqual(Sign(h.Engine, i), Sign(shadow, i), $"seat {i}: " + FirstDifference(Sign(h.Engine, i), Sign(shadow, i)));
            }
        }
    }
}

using System.Linq;
using NUnit.Framework;
using static DuelChaos.Engine.Tests.TestUtil;

namespace DuelChaos.Engine.Tests
{
    // Jad's card rulings of 2026-11-18 (Docs/rules.md): Crimson Lantern, Rust Herald, Thorn Totem, Azure Beacon.
    public class CardRulings20261118Tests
    {
        private static readonly EffectSpec[] Swords = { new EffectSpec { block = "BlocksAttacks" }, new EffectSpec { block = "RevealOpponentMonsters", turns = 3 } };

        private static Card Make(string name, CardKind kind, params EffectSpec[] specs)
        {
            var activation = specs.Where(s => !EffectRegistry.IsTrigger(s) && !EffectRegistry.IsTrait(s)).ToList();
            IEffect effect = activation.Count > 0 ? EffectRegistry.Create(activation) : new ContinuousOnly();
            var card = new Card(name, effect, kind);
            Assert.IsTrue(EffectRegistry.ApplyTraits(card, specs.Where(s => EffectRegistry.IsTrigger(s) || EffectRegistry.IsTrait(s))), name + " does not build.");
            card.ActivationWindow = CardTrigger.ParseWindow(specs.Select(s => s.window).FirstOrDefault(w => !string.IsNullOrEmpty(w)));
            card.WindowSeat = specs.Select(s => s.windowSeat).FirstOrDefault(w => !string.IsNullOrEmpty(w));
            card.Continuous = card.ActivationWindow == null && (kind == CardKind.Trap || specs.Any(s => s.turns > 0)) && specs.Any(s => s.turns > 0 || s.trigger != null);
            return card;
        }

        private static void Choose(DuelEngine engine, params Card[] cards)
        {
            var offered = engine.PendingPrompt.Cards.ToList();
            engine.AnswerCards(cards.Select(c => offered.IndexOf(c)).ToArray());
        }

        [Test]
        public void Swords_CountDownOnlyInTheOwnersStandbyPhase_NotATeammatesOrAnOpponents()
        {
            var swords = Make("Thorn Totem", CardKind.Spell, Swords);
            var engine = TwoVsTwo(new[] { swords }, new Card[0], new Card[0], new Card[0]);
            var owner = engine.ActiveSeat;
            ToHand(engine, swords);
            engine.Activate(swords);
            Assert.AreEqual(3, swords.TurnsLeft);

            for (int other = 0; other < 3; other++)
            {
                EndTurn(engine);
                Assert.AreNotEqual(owner, engine.ActiveSeat);
                Assert.AreEqual(3, swords.TurnsLeft, "Teammate and opponents' Standby Phases do not count.");
            }
            EndTurn(engine);
            Assert.AreEqual(owner, engine.ActiveSeat);
            Assert.AreEqual(2, swords.TurnsLeft, "The owner's own Standby Phase counts.");
        }

        [Test]
        public void SlateMantle_ThePlayerMayRefuseToPay_AndItIsDestroyed()
        {
            var messenger = Make("Slate Mantle", CardKind.Spell, new EffectSpec { block = "BlocksStrongAttackers", amount = 1500 }, new EffectSpec { block = "PayOrDestroy", amount = 100, trigger = "yourStandby" });
            messenger.Continuous = true;
            var engine = OneVsOne(new[] { messenger }, new Card[0]);
            ToSpellTrapZone(engine, messenger, faceUp: true);

            engine.EndTurn();
            engine.EndTurn();
            StringAssert.Contains("to keep", engine.PendingPrompt.Text);
            engine.AnswerYesNo(false);

            Assert.AreEqual(Zone.Graveyard, messenger.Zone);
            Assert.AreEqual(8000, engine.Teams[0].LifePoints, "Nothing was paid.");
        }

        [Test]
        public void EmberWarden_TheCardStaysWhenTheMonsterIsBouncedButGoesWhenItIsDestroyed()
        {
            var call = Make("Ember Warden", CardKind.Trap, new EffectSpec { block = "ReviveWithLink" });
            call.Continuous = true;
            var dead = new Card("Dead", 4, 1000, 1000);
            var engine = OneVsOne(new[] { call, dead }, new Card[0]);
            engine.MoveCard(dead, Zone.Graveyard);
            ToSpellTrapZone(engine, call, faceUp: false);
            engine.Activate(call);
            Choose(engine, dead);
            while (engine.PendingPrompt != null) engine.Pass();
            Assert.AreEqual(Zone.MonsterZone, dead.Zone);

            engine.MoveCard(dead, Zone.Hand);
            Assert.AreEqual(Zone.SpellTrapZone, call.Zone, "Leaving the field is not being destroyed.");
        }

        [Test]
        public void CrimsonGolem_IsAlwaysPaid_AndOnlyDestroyedWhenThePaymentWouldKill()
        {
            var order = Make("Crimson Golem", CardKind.Trap, new EffectSpec { block = "NegatesSpells" }, new EffectSpec { block = "PayOrDestroy", amount = 700, mode = "forced", trigger = "yourStandby" });
            order.Continuous = true;
            var engine = OneVsOne(new[] { order }, new Card[0]);
            ToSpellTrapZone(engine, order, faceUp: true);

            EndTurn(engine);
            EndTurn(engine);
            Assert.IsNull(engine.PendingPrompt, "No question: the cost is always paid.");
            Assert.AreEqual(7300, engine.Teams[0].LifePoints);
            Assert.AreEqual(Zone.SpellTrapZone, order.Zone);

            engine.ChangeLifePoints(engine.Teams[0], -(7300 - 700));   // 700 left: paying would kill
            EndTurn(engine);
            EndTurn(engine);
            Assert.AreEqual(Zone.Graveyard, order.Zone);
            Assert.AreEqual(700, engine.Teams[0].LifePoints);
        }
    }
}

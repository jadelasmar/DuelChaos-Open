using System.Linq;
using NUnit.Framework;
using static DuelChaos.Engine.Tests.TestUtil;

namespace DuelChaos.Engine.Tests
{
    // The building blocks of the card effects, built the same way the cards are: from EffectSpec settings.
    // Sides in 2v2 follow Docs/rules.md: "opponent" = both opposing seats, "you" = you and your teammate.
    public class EffectBlockTests
    {
        private static Card Spell(string name, params EffectSpec[] specs) => new Card(name, EffectRegistry.Create(specs));
        private static Card Monster(string name, int attack = 1000, string type = null) => new Card(name, 4, attack, 1000) { MonsterType = type };

        // ---------- Hand limit ----------

        [Test]
        public void HandLimit_AsksForADiscard_AtTheEndPhase_ThenTheTurnPasses()
        {
            var engine = OneVsOne(new Card[0], new Card[0]);
            var seat = engine.ActiveSeat;
            for (int i = 0; i < 3; i++) engine.DebugAddToHand(seat, new Card("Extra" + i));   // 5 + 3 = 8 cards

            engine.EndTurn();

            Assert.IsNotNull(engine.PendingPrompt, "8 cards in hand: the End Phase must ask for a discard.");
            Assert.AreEqual(2, engine.PendingPrompt.Min);
            Assert.AreEqual(Phase.End, engine.CurrentPhase);
            Assert.AreEqual(1, engine.TurnNumber);

            engine.AnswerCards(0, 1);

            Assert.AreEqual(6, seat.Hand.Count);
            Assert.AreEqual(2, seat.Graveyard.Count);
            Assert.AreEqual(2, engine.TurnNumber, "After the discard the next turn begins.");
        }

        [Test]
        public void HandLimit_SixCardsOrFewer_NeverAsks()
        {
            var engine = OneVsOne(new Card[0], new Card[0]);
            engine.DebugAddToHand(engine.ActiveSeat, new Card("Extra"));   // 6 cards
            engine.EndTurn();
            Assert.IsNull(engine.PendingPrompt);
            Assert.AreEqual(2, engine.TurnNumber);
        }

        // ---------- Destroy monsters ----------

        // ---------- Life points ----------

        [Test]
        public void LifePointBlocks_Gain_Damage_BothTeams_PerMonster_AndTwoStepsOnOneCard()
        {
            var heal = Spell("Heal", new EffectSpec { block = "ChangeLife", side = "you", mode = "gain", amount = 500 });
            var rain = Spell("Rain", new EffectSpec { block = "ChangeLife", side = "all", mode = "gain", amount = 1000 });
            var fire = Spell("Fire", new EffectSpec { block = "ChangeLife", side = "opponent", mode = "damage", amount = 1000 },
                                      new EffectSpec { block = "ChangeLife", side = "you", mode = "damage", amount = 500 });
            var elf = Spell("Elf", new EffectSpec { block = "ChangeLife", side = "you", mode = "gain", amount = 300, per = "monsterOnField" });
            var a = Monster("A"); var b = Monster("B");
            var engine = OneVsOne(new[] { heal, rain, fire, elf, a }, new[] { b });
            foreach (var card in new[] { heal, rain, fire, elf }) ToHand(engine, card);
            ToMonsterZone(engine, a); ToMonsterZone(engine, b);

            engine.Activate(heal); Assert.AreEqual(8500, engine.Teams[0].LifePoints);
            engine.Activate(rain); Assert.AreEqual(9500, engine.Teams[0].LifePoints); Assert.AreEqual(9000, engine.Teams[1].LifePoints);
            engine.Activate(fire); Assert.AreEqual(9000, engine.Teams[0].LifePoints); Assert.AreEqual(8000, engine.Teams[1].LifePoints);
            engine.Activate(elf); Assert.AreEqual(9600, engine.Teams[0].LifePoints, "2 monsters on the field x 300.");
        }

        [Test]
        public void Burn_In2v2_HitsTheOpposingTeamsSharedPoolOnce()
        {
            var burn = Spell("Burn Spell", new EffectSpec { block = "ChangeLife", side = "opponent", mode = "damage", amount = 500 });
            var engine = TwoVsTwo(new[] { burn }, new Card[0], new Card[0], new Card[0]);
            ToHand(engine, burn);
            engine.Activate(burn);
            Assert.AreEqual(15500, engine.Teams[1].LifePoints);
            Assert.AreEqual(16000, engine.Teams[0].LifePoints);
        }

        // ---------- Draw, hand ----------

        // ---------- Spell / Trap cards ----------

        // ---------- Positions ----------

        // ---------- Graveyard ----------

        // ---------- Monster traits ----------

        [Test]
        public void DirectAttacker_MayAttackDirectly_EvenWhenTheOpponentHasAMonster()
        {
            var lamp = Monster("Lamp", 1000); var plain = Monster("Plain", 1000); var foe = Monster("Foe");
            Assert.IsTrue(EffectRegistry.ApplyTraits(lamp, new[] { new EffectSpec { block = "DirectAttack" } }));
            var engine = OneVsOne(new[] { lamp, plain }, new[] { foe });
            ToMonsterZone(engine, lamp); ToMonsterZone(engine, plain); ToMonsterZone(engine, foe);
            NextTurn(engine); NextTurn(engine, Phase.Battle);

            StringAssert.Contains("has a monster", engine.CheckDirectAttack(plain));
            Assert.IsNull(engine.CheckDirectAttack(lamp));
            engine.DirectAttack(lamp);
            Assert.AreEqual(7000, engine.Teams[1].LifePoints);
        }

        // ---------- Messages ----------

        [Test]
        public void CardMoved_CarriesTheZoneNumbers_EvenWhenTheCardMovesOnAtOnce()
        {
            var a = Monster("A"); var b = Monster("B");
            var engine = OneVsOne(new[] { a, b }, new Card[0]);
            var moves = new System.Collections.Generic.List<CardMovedMessage>();
            engine.MessageSent += message => { if (message is CardMovedMessage move) moves.Add(move); };

            ToMonsterZone(engine, a);
            ToMonsterZone(engine, b);
            engine.MoveCard(a, Zone.Graveyard);

            Assert.AreEqual(0, moves[0].ToSlot);
            Assert.AreEqual(1, moves[1].ToSlot);
            Assert.AreEqual(0, moves[2].FromSlot, "Leaving zone 0 is reported, although the card is in the Graveyard by the time a view plays the message.");
            Assert.AreEqual(-1, moves[2].ToSlot);
        }

        [Test]
        public void MoveCause_ResolvedSpellIsNotDestroyed_DestroyEffectsAre_TributesAreTributes()
        {
            var burn = Spell("Burn", new EffectSpec { block = "ChangeLife", side = "opponent", mode = "damage", amount = 100 });
            var destroySpell = Spell("Destroy Spell", new EffectSpec { block = "DestroyMonsters", side = "opponent" });
            var foe = Monster("Foe");
            var small = Monster("Small"); var big = new Card("Big", level: 5, attack: 2000);
            var engine = OneVsOne(new[] { burn, destroySpell, small, big }, new[] { foe });
            var moves = new System.Collections.Generic.List<CardMovedMessage>();
            engine.MessageSent += message => { if (message is CardMovedMessage move) moves.Add(move); };
            ToHand(engine, burn); ToHand(engine, destroySpell);
            ToMonsterZone(engine, foe);
            moves.Clear();

            engine.Activate(burn);
            Assert.AreEqual(MoveCause.Resolved, moves.Last(m => m.Card == burn && m.To == Zone.Graveyard).Cause, "A spell that finished its effect is not destroyed.");

            engine.Activate(destroySpell);
            Assert.AreEqual(MoveCause.Destroyed, moves.Last(m => m.Card == foe && m.To == Zone.Graveyard).Cause);
            Assert.AreEqual(MoveCause.Resolved, moves.Last(m => m.Card == destroySpell && m.To == Zone.Graveyard).Cause);

            ToMonsterZone(engine, small);
            ToHand(engine, big);
            NextTurn(engine); NextTurn(engine);
            engine.NormalSummon(big, new[] { small });
            Assert.AreEqual(MoveCause.Tribute, moves.Last(m => m.Card == small && m.To == Zone.Graveyard).Cause);
        }

        // ---------- Registry ----------

        [Test]
        public void Registry_UnknownBlock_GivesNull_SoTheCardKeepsItsStandIn()
        {
            Assert.IsNull(EffectRegistry.Create(new[] { new EffectSpec { block = "NoSuchBlock" } }));
            Assert.IsNull(EffectRegistry.Create(new EffectSpec[0]));
            Assert.IsFalse(EffectRegistry.ApplyTraits(Monster("M"), new[] { new EffectSpec { block = "NoSuchTrait" } }));
        }
    }
}

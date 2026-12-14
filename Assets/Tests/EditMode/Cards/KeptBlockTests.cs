using System.Linq;
using NUnit.Framework;
using static DuelChaos.Engine.Tests.TestUtil;

namespace DuelChaos.Engine.Tests
{
    // One test for each kept block, trait and LastingRule mode that no shipped card and no other test reaches. Cards are built in code.
    public class KeptBlockTests
    {
        private static Card Monster(string name, int attack = 1000, string type = "Warrior") => new Card(name, 4, attack, 1000) { MonsterType = type };

        private static Card Spell(string name, CardKind kind, bool continuous, EffectSpec[] effect, params EffectSpec[] traits)
        {
            IEffect built = effect.Length > 0 ? EffectRegistry.Create(effect.ToList()) : new ContinuousOnly();
            Assert.IsNotNull(built, name + " does not build.");
            var card = new Card(name, built, kind) { Continuous = continuous };
            Assert.IsTrue(EffectRegistry.ApplyTraits(card, traits), name + " does not build.");
            return card;
        }

        private static Card WithTraits(Card card, params EffectSpec[] traits)
        {
            Assert.IsTrue(EffectRegistry.ApplyTraits(card, traits), card.Name + " does not build.");
            return card;
        }

        private static EffectSpec Rule(string mode, string type = null) => new EffectSpec { block = "LastingRule", mode = mode, monsterType = type };

        private static void Choose(DuelEngine engine, params Card[] cards)
        {
            Assert.IsNotNull(engine.PendingPrompt, "a question was expected");
            var offered = engine.PendingPrompt.Cards.ToList();
            engine.AnswerCards(cards.Select(c => offered.IndexOf(c)).ToArray());
        }

        private static void PassAll(DuelEngine engine)
        {
            while (engine.PendingPrompt != null) engine.Pass();
        }

        // ---------- Effects ----------

        [Test]
        public void DoNothing_WithALifeCost_OnlyPaysTheCost()
        {
            var card = Spell("Paid Activation", CardKind.Spell, false, new[] { new EffectSpec { block = "DoNothing", costLife = 1000 } });
            var engine = OneVsOne(new[] { card }, new Card[0]);
            ToHand(engine, card);

            engine.Activate(card);
            PassAll(engine);

            Assert.AreEqual(7000, engine.Teams[0].LifePoints);
            Assert.AreEqual(8000, engine.Teams[1].LifePoints);
            Assert.AreEqual(Zone.Graveyard, card.Zone);
        }

        [Test]
        public void ForceDraw_TheOpponentDraws_AndWithDiscardSpells_TheSpellsDrawnGoToTheGraveyard()
        {
            var card = Spell("Gift", CardKind.Spell, false, new[] { new EffectSpec { block = "ForceDraw", count = 2, mode = "discardSpells" } });
            var drawnSpell = Spell("Drawn Spell", CardKind.Spell, false, new[] { new EffectSpec { block = "DrawCards", side = "you", amount = 1 } });
            var engine = OneVsOne(new[] { card }, new[] { drawnSpell });
            ToHand(engine, card);
            var foe = engine.TurnOrder[1];
            foe.Deck.Remove(drawnSpell);
            foe.Deck.Add(drawnSpell);   // the top of the Deck
            int hand = foe.Hand.Count, deck = foe.Deck.Count;

            engine.Activate(card);
            PassAll(engine);

            Assert.AreEqual(deck - 2, foe.Deck.Count, "two cards drawn");
            Assert.AreEqual(hand + 1, foe.Hand.Count, "the Spell among them is discarded");
            Assert.AreEqual(Zone.Graveyard, drawnSpell.Zone);
        }

        [Test]
        public void MillDeck_SendsTheTopCardsOfTheOpponentsDeckToTheGraveyard()
        {
            var card = Spell("Mill", CardKind.Spell, false, new[] { new EffectSpec { block = "MillDeck", count = 3 } });
            var engine = OneVsOne(new[] { card }, new Card[0]);
            ToHand(engine, card);
            var foe = engine.TurnOrder[1];
            int deck = foe.Deck.Count;

            engine.Activate(card);
            PassAll(engine);

            Assert.AreEqual(deck - 3, foe.Deck.Count);
            Assert.AreEqual(3, foe.Graveyard.Count);
            Assert.AreEqual(0, engine.TurnOrder[0].Graveyard.Count(c => c != card), "nothing of the player's own Deck");
        }

        [Test]
        public void RequireFaceUp_CanBeActivatedOnlyWhileTheNamedFieldSpellIsFaceUp()
        {
            var card = Spell("Needs Sea", CardKind.Spell, false, new[] { new EffectSpec { block = "RequireFaceUp", name = "Sea Field" } });
            var field = new Card("Sea Field", new ContinuousOnly(), CardKind.Spell) { IsFieldSpell = true };
            var engine = OneVsOne(new[] { card, field }, new Card[0]);
            ToHand(engine, card);

            Assert.IsNotNull(engine.CheckActivate(card), "no Sea Field on the field");
            field.Position = Position.FaceUpAttack;
            engine.MoveCard(field, Zone.FieldZone);
            Assert.IsNull(engine.CheckActivate(card));
        }

        // ---------- Traits ----------

        [Test]
        public void AttacksFromDefense_AMonsterInFaceUpDefenseMayAttack_AnotherMayNot()
        {
            var wall = WithTraits(Monster("Attacking Wall"), new EffectSpec { block = "AttacksFromDefense" });
            var plain = Monster("Plain Wall");
            var foe = Monster("Foe");
            var engine = OneVsOne(new[] { foe }, new[] { wall, plain });
            ToMonsterZone(engine, foe);
            ToMonsterZone(engine, wall, Position.FaceUpDefense);
            ToMonsterZone(engine, plain, Position.FaceUpDefense);
            NextTurn(engine, Phase.Battle);

            Assert.IsNull(engine.CheckAttack(wall, foe));
            Assert.IsNotNull(engine.CheckAttack(plain, foe));
        }

        [Test]
        public void Reusable_AFaceUpContinuousTrapIsActivatedAgain_AndAPlainOneIsNot()
        {
            EffectSpec[] gain = { new EffectSpec { block = "ChangeLife", side = "you", mode = "gain", amount = 500 } };
            var reusable = Spell("Again", CardKind.Trap, true, gain, new EffectSpec { block = "Reusable" });
            var once = Spell("Once", CardKind.Trap, true, gain);
            var engine = OneVsOne(new[] { reusable, once }, new Card[0]);
            ToSpellTrapZone(engine, reusable, faceUp: false);
            ToSpellTrapZone(engine, once, faceUp: false);
            NextTurn(engine);
            NextTurn(engine);

            engine.Activate(reusable);
            PassAll(engine);
            engine.Activate(once);
            PassAll(engine);
            Assert.AreEqual(9000, engine.Teams[0].LifePoints);
            Assert.IsTrue(reusable.IsFaceUp && once.IsFaceUp);

            Assert.IsNotNull(engine.CheckActivate(once), "a face-up Continuous Trap is not activated again");
            engine.Activate(reusable);
            PassAll(engine);
            Assert.AreEqual(9500, engine.Teams[0].LifePoints);
        }

        [Test]
        public void SummonOnlyBy_NoNormalSummon_AndOnlyTheNamedCardSpecialSummonsIt()
        {
            var bound = WithTraits(Monster("Bound"), new EffectSpec { block = "SummonOnlyBy", name = "Caller" });
            var caller = Spell("Caller", CardKind.Spell, false, new[] { new EffectSpec { block = "DrawCards", side = "you", amount = 1 } });
            var other = Spell("Other", CardKind.Spell, false, new[] { new EffectSpec { block = "DrawCards", side = "you", amount = 1 } });
            var engine = OneVsOne(new[] { bound, caller, other }, new Card[0]);
            ToHand(engine, bound);

            Assert.IsNotNull(engine.CheckNormalSummon(bound));
            engine.SpecialSummon(bound, Position.FaceUpAttack, null, other);
            Assert.AreEqual(Zone.Hand, bound.Zone, "another card cannot summon it");
            engine.SpecialSummon(bound, Position.FaceUpAttack, null, caller);
            Assert.AreEqual(Zone.MonsterZone, bound.Zone);
        }

        // ---------- LastingRule modes ----------

        [Test]
        public void NoSpecialSummons_AFaceUpMonsterWithTheRuleStopsEverySpecialSummon_UntilItLeaves()
        {
            var keeper = WithTraits(Monster("Keeper"), Rule("noSpecialSummons"));
            var revived = Monster("Revived");
            var engine = OneVsOne(new[] { keeper, revived }, new Card[0]);
            ToMonsterZone(engine, keeper);
            engine.MoveCard(revived, Zone.Graveyard);

            engine.SpecialSummon(revived, Position.FaceUpAttack);
            Assert.AreEqual(Zone.Graveyard, revived.Zone);

            engine.MoveCard(keeper, Zone.Graveyard);
            engine.SpecialSummon(revived, Position.FaceUpAttack);
            Assert.AreEqual(Zone.MonsterZone, revived.Zone);
        }

        [Test]
        public void NegatesEquips_WhileTheRuleCardIsFaceUp_EquipCardsGiveNothing()
        {
            var equip = Spell("Blade", CardKind.Spell, false, new[] { new EffectSpec { block = "Equip", atk = 500 } });
            var rule = Spell("No Equips", CardKind.Spell, true, new EffectSpec[0], Rule("negatesEquips"));
            var knight = Monster("Knight");
            var engine = OneVsOne(new[] { equip, rule, knight }, new Card[0]);
            ToMonsterZone(engine, knight);
            ToHand(engine, equip);
            engine.Activate(equip);
            Choose(engine, knight);
            PassAll(engine);
            Assert.AreEqual(1500, knight.Attack);

            ToSpellTrapZone(engine, rule, faceUp: true);
            Assert.AreEqual(1000, knight.Attack);
        }

        [Test]
        public void TypeCannotAttackAny_MonstersOfTheTypeOnBothSidesCannotAttack_OthersCan()
        {
            var rule = Spell("No Dragons", CardKind.Spell, true, new EffectSpec[0], Rule("typeCannotAttackAny", "Dragon"));
            var myDragon = Monster("My Dragon", type: "Dragon");
            var foeDragon = Monster("Foe Dragon", type: "Dragon");
            var foeWarrior = Monster("Foe Warrior");
            var engine = OneVsOne(new[] { rule, myDragon }, new[] { foeDragon, foeWarrior });
            ToSpellTrapZone(engine, rule, faceUp: true);
            ToMonsterZone(engine, myDragon);
            ToMonsterZone(engine, foeDragon);
            ToMonsterZone(engine, foeWarrior);
            NextTurn(engine, Phase.Battle);

            Assert.IsNotNull(engine.CheckAttack(foeDragon, myDragon), "the rule's controller's opponents too");
            Assert.IsNull(engine.CheckAttack(foeWarrior, myDragon));
            NextTurn(engine, Phase.Battle);
            Assert.IsNotNull(engine.CheckAttack(myDragon, foeWarrior), "the rule's controller's own monsters too");
        }
    }
}

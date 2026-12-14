using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using static DuelChaos.Engine.Tests.TestUtil;

namespace DuelChaos.Engine.Tests
{
    // The FusionSummon block (a Spell that fuses materials from the hand and the field), with cards built in code.
    public class FusionSummonTests
    {
        private const string Recipe = "Material A|Material B";

        private static Card Monster(string name) => new Card(name, 4, 1000, 1000) { MonsterType = "Thunder", Attribute = "WIND" };

        private static Card Fusion()
        {
            var card = new Card("Joined Monster", 5, 1900, 1400) { MonsterType = "Thunder", Attribute = "WIND" };
            Assert.IsTrue(EffectRegistry.ApplyTraits(card, new[] { new EffectSpec { block = "FusionMonster", name = Recipe } }));
            return card;
        }

        private static Card FuseSpell() => new Card("Fuse", EffectRegistry.Create(new[] { new EffectSpec { block = "FusionSummon" } }), CardKind.Spell);

        private static void Choose(DuelEngine engine, params Card[] cards)
        {
            var offered = engine.PendingPrompt.Cards.ToList();
            engine.AnswerCards(cards.Select(c => offered.IndexOf(c)).ToArray());
        }

        private static void PassAll(DuelEngine engine)
        {
            while (engine.PendingPrompt != null)
            {
                if (engine.PendingPrompt.Type == PromptType.ChooseOption) engine.AnswerOption(0);
                else engine.Pass();
            }
        }

        // 1v1: a material in my hand, a material on my field, the Fusion Monster in my Fusion Deck, the Fuse Spell in my hand.
        private static DuelEngine Table(out Card fuse, out Card inHand, out Card onField, out Card fusion)
        {
            fuse = FuseSpell();
            inHand = Monster("Material A");
            onField = Monster("Material B");
            fusion = Fusion();
            var decks = new[] { new[] { MakeDeck(fuse, inHand, onField) }, new[] { MakeDeck() } };
            var extra = new[] { new[] { new List<Card> { fusion } }, new[] { new List<Card>() } };
            var engine = new DuelEngine(decks, 8000, 0, 0, DuelEngine.MinDeckSize, false, extra);
            engine.Start();
            ToHand(engine, inHand);
            ToMonsterZone(engine, onField);
            ToHand(engine, fuse);
            return engine;
        }

        [Test]
        public void FusionSummon_SendsItsMaterialsToTheGraveyard_AndPutsTheFusionMonsterOnTheField()
        {
            var engine = Table(out var fuse, out var inHand, out var onField, out var fusion);

            engine.Activate(fuse);
            Choose(engine, fusion);
            Choose(engine, inHand);
            Choose(engine, onField);
            PassAll(engine);

            Assert.AreEqual(Zone.MonsterZone, fusion.Zone);
            Assert.AreEqual(Zone.Graveyard, inHand.Zone);
            Assert.AreEqual(Zone.Graveyard, onField.Zone);
        }

        [Test]
        public void FusionSummon_ItsQuestionsCannotBeCancelled_AfterItsActivation()
        {
            var engine = Table(out var fuse, out _, out _, out _);

            engine.Activate(fuse);
            while (engine.PendingPrompt != null && engine.PendingPrompt.Type != PromptType.ChooseCards) engine.Pass();

            Assert.IsNotNull(engine.PendingPrompt);
            Assert.IsFalse(engine.PendingPrompt.CanCancel);
        }
    }
}

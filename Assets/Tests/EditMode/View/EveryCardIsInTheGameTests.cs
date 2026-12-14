using System.Linq;
using DuelChaos.Engine;
using NUnit.Framework;

namespace DuelChaos.View.Tests
{
    // Stop 8, step C: "in the game" means "has a built effect (or is a Normal monster)"; there is no list of approved cards. Every card of cards.json is in the game, so a new card whose settings name a block
    // that is not built (or a trait that does not exist) fails here, loudly, with its name and status.
    public class EveryCardIsInTheGameTests
    {
        [Test]
        public void EveryCardOfTheDataIsInTheGame()
        {
            var out_ = CardDatabase.All.Select(data => (data, card: CardFactory.FromData(data))).Where(x => !CardFactory.IsInGame(x.card)).ToList();
            Assert.IsEmpty(out_.Select(x => $"{x.data.image_code} {x.data.name} ({x.card.EffectStatus})"), "cards whose effect is not built");
        }

        [Test]
        public void ThePoolOfTheDeckBuilderIsEveryCardOfTheData()
        {
            CollectionAssert.AreEquivalent(CardDatabase.All.Select(data => data.image_code).ToList(), DeckCatalog.Pool.Select(data => data.image_code).ToList());
        }

        [Test]
        public void ACardWhoseEffectNamesAnUnknownBlock_IsNotInTheGame()
        {
            var source = CardDatabase.All.First(d => d.stats.category == "Spell");
            var copy = UnityEngine.JsonUtility.FromJson<CardData>(UnityEngine.JsonUtility.ToJson(source));
            copy.effects = new[] { new EffectSpec { block = "NoSuchBlock" } };
            Assert.IsFalse(CardFactory.IsInGame(CardFactory.FromData(copy)), "this is how a new card with an unbuilt block is caught");
        }

        [Test]
        public void EveryLastingRuleOfTheDataIsNamedInRuleNames()
        {
            var known = typeof(RuleNames).GetFields().Select(f => (string)f.GetRawConstantValue()).ToList();
            var unknown = CardDatabase.All.SelectMany(d => d.effects ?? new EffectSpec[0]).Where(e => e.block == "LastingRule" && !known.Contains(e.mode)).Select(e => e.mode).Distinct();
            Assert.IsEmpty(unknown, "a lasting rule in cards.json that RuleNames does not list (a typo, or a new rule that needs its constant)");
        }

        [Test]
        public void ACardWithATraitThatDoesNotExist_IsNotInTheGame()
        {
            var source = CardDatabase.All.First(d => d.stats.category == "Monster" && d.stats.monster_kind != "Normal");
            var copy = UnityEngine.JsonUtility.FromJson<CardData>(UnityEngine.JsonUtility.ToJson(source));
            copy.effects = new[] { new EffectSpec { block = "NoSuchTrait", trigger = "flip" } };
            Assert.IsFalse(CardFactory.IsInGame(CardFactory.FromData(copy)));
        }
    }
}

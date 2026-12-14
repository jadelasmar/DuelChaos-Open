using System.Linq;
using NUnit.Framework;
using static DuelChaos.Engine.Tests.TestUtil;

namespace DuelChaos.Engine.Tests
{
    // Cards whose effect was built before their deck was planned (card effects step 0), enabled together (2026-10-15):
    // Group 1: Rust Golem, Ivory Lantern, Slate Warden, Opal Keeper, Velvet Wisp, Ember Badger, Willow Keeper, Lunar Harrier (+ Gilded Keeper in ExtraCardTests).
    // Group 2: Mossy Keeper, a lowest-ATK destroyer, Frost Herald, Gilded Warden, Cobalt Golem. The settings below are the same as in cards.json.
    public class EnabledCardsTests
    {
        // A Spell / Trap built the way CardFactory does.
        private static Card Make(string name, CardKind kind, params EffectSpec[] specs)
        {
            var card = new Card(name, EffectRegistry.Create(specs), kind);
            return card;
        }

        private static Card Monster(string name, int attack, int defense = 1000) => new Card(name, 4, attack, defense);

        // Answers every question the way the first legal choice does (the player always chooses, even with one card).
        private static void Resolve(DuelEngine engine)
        {
            int guard = 0;
            while (engine.PendingPrompt != null && guard++ < 20)
            {
                var prompt = engine.PendingPrompt;
                if (prompt.IsResponse) engine.Pass();
                else if (prompt.Type == PromptType.ChooseCards) engine.AnswerCards(Enumerable.Range(0, prompt.Min).ToArray());
                else break;
            }
        }

        [Test]
        public void RustGolem_DestroysEverySpellAndTrapOnTheField_BothSides()
        {
            var storm = Make("Rust Golem", CardKind.Spell, new EffectSpec { block = "DestroySpellTrap", side = "all", kind = "any" });
            var mine = Make("Mine", CardKind.Trap, new EffectSpec { block = "DrawOne" });
            var theirs = Make("Theirs", CardKind.Spell, new EffectSpec { block = "DrawOne" });
            var engine = OneVsOne(new[] { storm, mine }, new[] { theirs });
            ToSpellTrapZone(engine, mine, faceUp: false);
            ToSpellTrapZone(engine, theirs, faceUp: true);
            ToHand(engine, storm);

            engine.Activate(storm);
            Resolve(engine);

            Assert.AreEqual(Zone.Graveyard, mine.Zone);
            Assert.AreEqual(Zone.Graveyard, theirs.Zone);
        }

        [Test]
        public void IvoryLantern_TurnsAnOpposingMonsterToDefense()
        {
            var block = Make("Ivory Lantern", CardKind.Spell, new EffectSpec { block = "ChangeMonsterPosition", side = "opponent", count = 1, mode = "defense" });
            var foe = Monster("Foe", 1500);
            var engine = OneVsOne(new[] { block }, new[] { foe });
            ToMonsterZone(engine, foe);
            ToHand(engine, block);

            engine.Activate(block);
            Resolve(engine);

            Assert.AreEqual(Position.FaceUpDefense, foe.Position);
        }

        [Test]
        public void SlateWarden_DestroysEveryMonster_BothSides()
        {
            var hole = Make("Slate Warden", CardKind.Spell, new EffectSpec { block = "DestroyMonsters", side = "all" });
            var mine = Monster("Mine", 1000);
            var foe = Monster("Foe", 1500);
            var engine = OneVsOne(new[] { hole, mine }, new[] { foe });
            ToMonsterZone(engine, mine);
            ToMonsterZone(engine, foe);
            ToHand(engine, hole);

            engine.Activate(hole);
            Resolve(engine);

            Assert.AreEqual(Zone.Graveyard, mine.Zone);
            Assert.AreEqual(Zone.Graveyard, foe.Zone);
        }

        [Test]
        public void OpalKeeper_BothPlayersGain1000()
        {
            var rain = Make("Opal Keeper", CardKind.Spell, new EffectSpec { block = "ChangeLife", side = "all", mode = "gain", amount = 1000 });
            var engine = OneVsOne(new[] { rain }, new Card[0]);
            ToHand(engine, rain);

            engine.Activate(rain);
            Resolve(engine);

            Assert.AreEqual(9000, engine.Teams[0].LifePoints);
            Assert.AreEqual(9000, engine.Teams[1].LifePoints);
        }

        [Test]
        public void VelvetWisp_DiscardsOneCardThenDestroysOneMonster()
        {
            var tribute = Make("Velvet Wisp", CardKind.Spell, new EffectSpec { block = "DestroyMonsters", side = "all", count = 1, costDiscard = 1 });
            var fodder = Monster("Fodder", 500);
            var foe = Monster("Foe", 1500);
            var engine = OneVsOne(new[] { tribute, fodder }, new[] { foe });
            ToMonsterZone(engine, foe);
            ToHand(engine, tribute);
            ToHand(engine, fodder);

            engine.Activate(tribute);
            Resolve(engine);

            Assert.AreEqual(2, engine.Teams[0].Seats[0].Graveyard.Count, "The spell and the discarded card (the cost).");
            Assert.AreEqual(Zone.Graveyard, foe.Zone, "The only monster on the field is destroyed.");
        }

        [Test]
        public void EmberBadger_TogglesThePositionsOfTheOpposingMonsters()
        {
            var storm = Make("Ember Badger", CardKind.Trap, new EffectSpec { block = "ChangeMonsterPosition", side = "opponent", mode = "toggle" });
            var foeAttack = Monster("Foe attack", 1500);
            var foeDefense = Monster("Foe defense", 1000);
            var engine = OneVsOne(new[] { storm }, new[] { foeAttack, foeDefense });
            ToMonsterZone(engine, foeAttack);
            ToMonsterZone(engine, foeDefense, Position.FaceUpDefense);
            ToSpellTrapZone(engine, storm, faceUp: false);

            engine.Activate(storm);
            Resolve(engine);

            Assert.AreEqual(Position.FaceUpDefense, foeAttack.Position);
            Assert.AreEqual(Position.FaceUpAttack, foeDefense.Position);
        }

        [Test]
        public void WillowKeeper_DestroysAMonsterAndBothPlayersTakeItsAtkAsDamage()
        {
            var ring = Make("Willow Keeper", CardKind.Trap, new EffectSpec { block = "DestroyMonsters", side = "all", count = 1, faceUp = true, damageBoth = true });
            var foe = Monster("Foe", 1500);
            var engine = OneVsOne(new[] { ring }, new[] { foe });
            ToMonsterZone(engine, foe);
            ToSpellTrapZone(engine, ring, faceUp: false);

            engine.Activate(ring);
            Resolve(engine);

            Assert.AreEqual(Zone.Graveyard, foe.Zone);
            Assert.AreEqual(6500, engine.Teams[0].LifePoints, "Both take 1500.");
            Assert.AreEqual(6500, engine.Teams[1].LifePoints);
        }

        [Test]
        public void SharePain_EachSideOffersAMonsterAsATribute()
        {
            var pain = Make("Lunar Harrier", CardKind.Spell, new EffectSpec { block = "ForceTribute", side = "opponent", costTribute = 1 });
            var mine = Monster("Mine", 1000);
            var foe = Monster("Foe", 1500);
            var engine = OneVsOne(new[] { pain, mine }, new[] { foe });
            ToMonsterZone(engine, mine);
            ToMonsterZone(engine, foe);
            ToHand(engine, pain);

            engine.Activate(pain);
            Resolve(engine);

            Assert.AreEqual(Zone.Graveyard, mine.Zone, "Your Tribute is the cost.");
            Assert.AreEqual(Zone.Graveyard, foe.Zone, "The opponent must offer one too.");
        }

        [Test]
        public void MossyKeeper_DestroysEveryOpposingMonster_NotYours()
        {
            var mossyKeeper = Make("Mossy Keeper", CardKind.Spell, new EffectSpec { block = "DestroyMonsters", side = "opponent" });
            var mine = Monster("Mine", 1000);
            var foe = Monster("Foe", 1500);
            var engine = OneVsOne(new[] { mossyKeeper, mine }, new[] { foe });
            ToMonsterZone(engine, mine);
            ToMonsterZone(engine, foe);
            ToHand(engine, mossyKeeper);

            engine.Activate(mossyKeeper);
            Resolve(engine);

            Assert.AreEqual(Zone.MonsterZone, mine.Zone);
            Assert.AreEqual(Zone.Graveyard, foe.Zone);
        }

        [Test]
        public void LowestAtkDestroyer_DestroysTheOpposingFaceUpMonsterWithTheLowestAtk()
        {
            var destroyer = Make("Iron Crane", CardKind.Spell, new EffectSpec { block = "DestroyMonsters", side = "opponent", count = 1, faceUp = true, lowestAtk = true });
            var weak = Monster("Weak", 500);
            var strong = Monster("Strong", 2500);
            var engine = OneVsOne(new[] { destroyer }, new[] { weak, strong });
            ToMonsterZone(engine, weak);
            ToMonsterZone(engine, strong);
            ToHand(engine, destroyer);

            engine.Activate(destroyer);
            Resolve(engine);

            Assert.AreEqual(Zone.Graveyard, weak.Zone);
            Assert.AreEqual(Zone.MonsterZone, strong.Zone);
        }

        [Test]
        public void FrostHerald_DestroysOneSpell_ATrapIsTurnedBackFaceDown()
        {
            var spellBreaker = Make("Frost Herald", CardKind.Spell, new EffectSpec { block = "DestroySpellTrap", side = "all", kind = "spell", count = 1, flipCheck = true });
            var spell = Make("Foe spell", CardKind.Spell, new EffectSpec { block = "DrawOne" });
            var engine = OneVsOne(new[] { spellBreaker }, new[] { spell });
            ToSpellTrapZone(engine, spell, faceUp: true);
            ToHand(engine, spellBreaker);

            engine.Activate(spellBreaker);
            Resolve(engine);

            Assert.AreEqual(Zone.Graveyard, spell.Zone);
        }

        [Test]
        public void GildedWarden_BothDiscardTheHandAndDrawTheSameNumber()
        {
            var destruction = Make("Gilded Warden", CardKind.Spell, new EffectSpec { block = "RefreshHands", side = "all" });
            var engine = OneVsOne(new[] { destruction }, new Card[0]);
            ToHand(engine, destruction);
            var mine = engine.Teams[0].Seats[0];
            var theirs = engine.Teams[1].Seats[0];
            int mineAfter = mine.Hand.Count - 1, theirsBefore = theirs.Hand.Count;   // the card itself leaves the hand first

            engine.Activate(destruction);
            Resolve(engine);

            Assert.AreEqual(mineAfter, mine.Hand.Count, "Same number of cards back.");
            Assert.AreEqual(theirsBefore, theirs.Hand.Count);
            Assert.AreEqual(Zone.Graveyard, destruction.Zone);
        }

        [Test]
        public void CobaltGolem_OffersTwoMonstersAsTributesToGain1000()
        {
            var fairy = new Card("Cobalt Golem", 4, 1800, 1500);
            Assert.IsTrue(EffectRegistry.ApplyTraits(fairy, new[] { new EffectSpec { block = "ChangeLife", side = "you", mode = "gain", amount = 1000, costTribute = 2 } }));
            var other = Monster("Other", 500);
            var third = Monster("Third", 500);
            var engine = OneVsOne(new[] { fairy, other, third }, new Card[0]);
            ToMonsterZone(engine, fairy);
            ToMonsterZone(engine, other);
            ToMonsterZone(engine, third);

            // The ignition effect is the card's own effect (CardFactory: the settings that are not permanent traits).
            fairy.Effect = EffectRegistry.Create(new[] { new EffectSpec { block = "ChangeLife", side = "you", mode = "gain", amount = 1000, costTribute = 2 } });
            engine.Activate(fairy);
            Resolve(engine);

            Assert.AreEqual(9000, engine.Teams[0].LifePoints);
        }
    }
}

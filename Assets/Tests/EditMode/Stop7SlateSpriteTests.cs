using System.Linq;
using NUnit.Framework;
using static DuelChaos.Engine.Tests.TestUtil;

namespace DuelChaos.Engine.Tests
{
    // Stop 7, step 2: Slate Sprite (while it is face-up, no Dragon monster can be chosen as a target). Jad's rulings of 2026-11-05: Docs/rules.md.
    public class Stop7SlateSpriteTests
    {
        private static Card Spell(string name, params EffectSpec[] specs) => new Card(name, EffectRegistry.Create(specs), CardKind.Spell);
        private static Card Dragon(string name) => new Card(name, 4, 1500, 1000) { MonsterType = "Dragon" };
        private static Card Knight(string name) => new Card(name, 4, 1000, 1000) { MonsterType = "Warrior" };

        private static void PassAll(DuelEngine engine) { while (engine.PendingPrompt != null) engine.Pass(); }

        private static void Choose(DuelEngine engine, params Card[] cards)
        {
            var offered = engine.PendingPrompt.Cards.ToList();
            engine.AnswerCards(cards.Select(c => offered.IndexOf(c)).ToArray());
        }

        // The spells that pick ONE monster on the field, each with the settings of cards.json. Every one must not offer the Dragon while Slate Sprite is face-up.
        public static readonly EffectSpec[][] Picking =
        {
            new[] { new EffectSpec { block = "DestroyMonsters", side = "opponent", count = 1 } },                          // Iron Wisp style
            new[] { new EffectSpec { block = "TakeControl" } },                                                             // Opal Warden
            new[] { new EffectSpec { block = "Equip", atk = 500 } },                                                         // an Equip Spell
            new[] { new EffectSpec { block = "BoostAtk", amount = 500 } },                                                  // attack boost
            new[] { new EffectSpec { block = "ChangeMonsterPosition", side = "opponent", count = 1, mode = "defense" } },     // Ivory Lantern
            new[] { new EffectSpec { block = "ReturnToHand", side = "opponent", count = 1 } },                              // Lunar Golem style
            new[] { new EffectSpec { block = "BoostMonsters", atk = 300, count = 1, side = "all" } },
        };

        private static (DuelEngine engine, Card dragon, Card knight, Card spell) Duel(EffectSpec[] specs, bool lord = true)
        {
            var spell = Spell("Picker", specs);
            Card dragon = Dragon("Dragon"), knight = Knight("Knight"), lordCard = Stop7Cards.Make("TC089");
            var mine = Knight("Mine");   // a monster of the activating side (Mossy Beacon gives one away)
            var engine = OneVsOne(new[] { spell, lordCard, mine }, new[] { dragon, knight });
            ToMonsterZone(engine, dragon);
            ToMonsterZone(engine, knight);
            ToMonsterZone(engine, mine);
            if (lord) ToMonsterZone(engine, lordCard);
            ToHand(engine, spell);
            return (engine, dragon, knight, spell);
        }

        [Test]
        public void EverySpellThatPicksOneMonster_DoesNotOfferAFaceUpDragon_WhileSlateSpriteIsFaceUp([ValueSource(nameof(Picking))] EffectSpec[] specs)
        {
            var (engine, dragon, knight, spell) = Duel(specs);
            engine.Activate(spell);
            Assert.IsNotNull(engine.PendingPrompt, specs[0].block);
            CollectionAssert.DoesNotContain(engine.PendingPrompt.Cards, dragon, specs[0].block + ": the Dragon cannot be targeted");
            CollectionAssert.Contains(engine.PendingPrompt.Cards, knight, specs[0].block + ": a Warrior can");
        }

        [Test]
        public void WithoutSlateSprite_TheDragonIsOffered([ValueSource(nameof(Picking))] EffectSpec[] specs)
        {
            var (engine, dragon, knight, spell) = Duel(specs, lord: false);
            engine.Activate(spell);
            CollectionAssert.Contains(engine.PendingPrompt.Cards, dragon, specs[0].block);
        }

        [Test]
        public void ASpellWhoseOnlyTargetIsADragon_CannotBeActivated()
        {
            var spell = Spell("Bolt", new EffectSpec { block = "DestroyMonsters", side = "opponent", count = 1 });
            Card dragon = Dragon("Dragon"), lord = Stop7Cards.Make("TC089");
            var engine = OneVsOne(new[] { spell, lord }, new[] { dragon });
            ToMonsterZone(engine, dragon);
            ToMonsterZone(engine, lord);
            ToHand(engine, spell);
            Assert.IsNotNull(engine.CheckActivate(spell), "No legal target: the Spell cannot be activated.");
        }

        [Test]
        public void ASpellThatAffectsEveryMonster_StillReachesTheDragon()
        {
            var mossyKeeper = Spell("Mossy Keeper", new EffectSpec { block = "DestroyMonsters", side = "opponent" });
            Card dragon = Dragon("Dragon"), lord = Stop7Cards.Make("TC089");
            var engine = OneVsOne(new[] { mossyKeeper, lord }, new[] { dragon });
            ToMonsterZone(engine, dragon);
            ToMonsterZone(engine, lord);
            ToHand(engine, mossyKeeper);
            engine.Activate(mossyKeeper);
            PassAll(engine);
            Assert.AreEqual(Zone.Graveyard, dragon.Zone, "It is not targeted: 'destroy all' picks nothing.");
        }

        [Test]
        public void TheLowestAtkSpell_DoesNotPick_SoItReachesTheDragon()
        {
            var destroyer = Spell("Iron Crane", new EffectSpec { block = "DestroyMonsters", side = "opponent", count = 1, lowestAtk = true, faceUp = true });
            Card dragon = Dragon("Dragon"), lord = Stop7Cards.Make("TC089");
            var engine = OneVsOne(new[] { destroyer, lord }, new[] { dragon });
            ToMonsterZone(engine, dragon);
            ToMonsterZone(engine, lord);
            ToHand(engine, destroyer);
            engine.Activate(destroyer);
            PassAll(engine);
            Assert.AreEqual(Zone.Graveyard, dragon.Zone, "The lowest-ATK destroyer takes the lowest ATK: nothing is designated.");
        }

        [Test]
        public void AttacksAreNotTargeted_ADragonCanBeAttacked()
        {
            Card dragon = Dragon("Dragon"), lord = Stop7Cards.Make("TC089"), attacker = Knight("Attacker");
            var engine = OneVsOne(new[] { dragon, lord }, new[] { attacker });
            ToMonsterZone(engine, attacker);
            ToMonsterZone(engine, dragon);
            ToMonsterZone(engine, lord);
            NextTurn(engine, Phase.Battle);
            Assert.IsNull(engine.CheckAttack(attacker, dragon), "Jad 2026-11-05: an attack is not a target.");
        }

        [Test]
        public void AFaceDownDragon_CanBeTargeted()
        {
            var spell = Spell("Bolt", new EffectSpec { block = "DestroyMonsters", side = "opponent", count = 1 });
            Card dragon = Dragon("Dragon"), knight = Knight("Knight"), lord = Stop7Cards.Make("TC089");
            var engine = OneVsOne(new[] { spell, lord }, new[] { dragon, knight });
            ToMonsterZone(engine, dragon, Position.FaceDownDefense);
            ToMonsterZone(engine, knight);
            ToMonsterZone(engine, lord);
            ToHand(engine, spell);
            engine.Activate(spell);
            CollectionAssert.Contains(engine.PendingPrompt.Cards, dragon, "Jad 2026-11-05: only face-up Dragons are safe.");
        }

        [Test]
        public void AFaceDownSlateSprite_ProtectsNothing()
        {
            var spell = Spell("Bolt", new EffectSpec { block = "DestroyMonsters", side = "opponent", count = 1 });
            Card dragon = Dragon("Dragon"), lord = Stop7Cards.Make("TC089");
            var engine = OneVsOne(new[] { spell }, new[] { dragon, lord });
            ToMonsterZone(engine, dragon);
            ToMonsterZone(engine, lord, Position.FaceDownDefense);
            ToHand(engine, spell);
            engine.Activate(spell);
            CollectionAssert.Contains(engine.PendingPrompt.Cards, dragon, "A face-down Slate Sprite has no effect.");
        }

        [Test]
        public void TheLordItselfIsASpellcaster_SoItCanBeTargeted_WhileTheDragonCannot()
        {
            var spell = Spell("Bolt", new EffectSpec { block = "DestroyMonsters", side = "opponent", count = 1 });
            Card dragon = Dragon("Dragon"), lord = Stop7Cards.Make("TC089");
            var engine = OneVsOne(new[] { spell }, new[] { dragon, lord });
            ToMonsterZone(engine, dragon);
            ToMonsterZone(engine, lord);
            ToHand(engine, spell);
            engine.Activate(spell);
            CollectionAssert.Contains(engine.PendingPrompt.Cards, lord);
            CollectionAssert.DoesNotContain(engine.PendingPrompt.Cards, dragon);
        }

        [Test]
        public void SlateSpriteOnTheOpponentsSide_ProtectsDragonsOfBothSides()
        {
            var spell = Spell("Bolt", new EffectSpec { block = "DestroyMonsters", side = "opponent", count = 1 });
            Card dragon = Dragon("Dragon"), knight = Knight("Knight"), lord = Stop7Cards.Make("TC089");
            var engine = OneVsOne(new[] { spell }, new[] { dragon, knight, lord });
            ToMonsterZone(engine, dragon);
            ToMonsterZone(engine, knight);
            ToMonsterZone(engine, lord);
            ToHand(engine, spell);
            engine.Activate(spell);
            CollectionAssert.DoesNotContain(engine.PendingPrompt.Cards, dragon, "Either side's Lord shields every Dragon.");
        }

        [Test]
        public void AWarriorTurnedIntoADragonByPaleHerald_IsShielded()
        {
            var dragonic = Spell("Pale Herald", new EffectSpec { block = "Equip", atk = 500, def = 500, monsterType = "Warrior", mode = "overrideType", mode2 = "Dragon" });
            var bolt = Spell("Bolt", new EffectSpec { block = "DestroyMonsters", side = "opponent", count = 1 });
            Card warrior = Knight("Warrior"), lord = Stop7Cards.Make("TC089"), other = Knight("Other");
            var engine = OneVsOne(new[] { dragonic, bolt, lord }, new[] { warrior, other });
            ToMonsterZone(engine, warrior);
            ToMonsterZone(engine, other);
            ToHand(engine, dragonic);
            engine.Activate(dragonic);
            Choose(engine, warrior);
            PassAll(engine);
            ToMonsterZone(engine, lord);
            ToHand(engine, bolt);
            engine.Activate(bolt);
            CollectionAssert.DoesNotContain(engine.PendingPrompt.Cards, warrior, "Treated as Dragon-Type: it cannot be targeted.");
            CollectionAssert.Contains(engine.PendingPrompt.Cards, other);
        }
    }
}

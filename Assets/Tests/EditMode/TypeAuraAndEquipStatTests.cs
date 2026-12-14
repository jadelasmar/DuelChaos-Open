using System.Linq;
using NUnit.Framework;
using static DuelChaos.Engine.Tests.TestUtil;

namespace DuelChaos.Engine.Tests
{
    // Batch (2026-10-15): Gilded Totem, a type-limited field aura, Amber Mantle, Pale Mantle, Ivory Mantle, Dusk Warden,
    // Velvet Mantle, Slate Mantle. The settings below are the same as in cards.json.
    public class TypeAuraAndEquipStatTests
    {
        private static readonly EffectSpec[] GildedTotem = { new EffectSpec { block = "ChangeLife", side = "you", mode = "gain", amount = 1000, trigger = "yourStandby", onlyAttackPosition = true } };
        private static readonly EffectSpec[] TypeAura = { new EffectSpec { block = "FieldAura", atk = 200, def = 200, monsterTypes = "Dinosaur|Zombie|Rock" } };
        private static readonly EffectSpec[] AmberMantle = { new EffectSpec { block = "FieldAura", atk = 500, def = -400, attribute = "LIGHT" } };
        private static readonly EffectSpec[] PaleMantle = { new EffectSpec { block = "Equip", atk = 700 }, new EffectSpec { block = "PayToReturnToDeck", amount = 500, trigger = "sentToGraveyard" } };
        private static readonly EffectSpec[] IvoryMantle = { new EffectSpec { block = "Equip", per = "originalAtkByLife" } };
        private static readonly EffectSpec[] DuskWarden = { new EffectSpec { block = "StatPassive", atk = 500, per = "foeDragons" } };
        private static readonly EffectSpec[] VelvetMantle = { new EffectSpec { block = "BlocksTributes" } };
        private static readonly EffectSpec[] SlateMantle =
        {
            new EffectSpec { block = "BlocksStrongAttackers", amount = 1500 },
            new EffectSpec { block = "PayOrDestroy", amount = 100, trigger = "yourStandby" },
        };

        // Builds a card the way CardFactory does.
        private static Card Monster(string name, int attack, EffectSpec[] specs = null, string type = null, string attribute = null, int level = 4)
        {
            var card = new Card(name, level, attack, 1000) { MonsterType = type, Attribute = attribute };
            if (specs != null) Assert.IsTrue(EffectRegistry.ApplyTraits(card, specs), name + " does not build.");
            return card;
        }

        private static Card Spell(string name, EffectSpec[] specs, bool continuous = false)
        {
            var activation = specs.Where(spec => !EffectRegistry.IsTrigger(spec) && !EffectRegistry.IsTrait(spec)).ToList();
            var card = new Card(name, activation.Count > 0 ? EffectRegistry.Create(activation) : new ContinuousOnly()) { Continuous = continuous };
            Assert.IsTrue(EffectRegistry.ApplyTraits(card, specs.Where(spec => EffectRegistry.IsTrigger(spec) || EffectRegistry.IsTrait(spec))), name + " does not build.");
            card.Continuous = continuous || card.IsFieldSpell;
            return card;
        }

        private static void Choose(DuelEngine engine, params Card[] cards)
        {
            var offered = engine.PendingPrompt.Cards.ToList();
            engine.AnswerCards(cards.Select(c => offered.IndexOf(c)).ToArray());
        }

        // ---------- Gilded Totem ----------

        [Test]
        public void GildedTotem_Gains1000InYourStandby_OnlyInAttackPosition()
        {
            var spirit = Monster("Gilded Totem", 300, GildedTotem);
            var engine = OneVsOne(new[] { spirit }, new Card[0]);
            ToMonsterZone(engine, spirit);

            EndTurn(engine);
            Assert.AreEqual(8000, engine.Teams[0].LifePoints, "The opponent's Standby Phase gives nothing.");
            EndTurn(engine);
            Assert.AreEqual(9000, engine.Teams[0].LifePoints);

            spirit.Position = Position.FaceUpDefense;
            EndTurn(engine);
            EndTurn(engine);
            Assert.AreEqual(9000, engine.Teams[0].LifePoints, "In Defense Position it gives nothing.");
        }

        // ---------- Type field aura, Amber Mantle ----------

        [Test]
        public void TypeFieldAura_DinosaurZombieAndRockGet200_BothSides_OthersNot()
        {
            var rock = Monster("Rock", 1000, type: "Rock");
            var zombie = Monster("Foe zombie", 1000, type: "Zombie");
            var warrior = Monster("Warrior", 1000, type: "Warrior");
            var field = Spell("Copper Badger", TypeAura);
            var engine = OneVsOne(new[] { rock, warrior, field }, new[] { zombie });
            ToMonsterZone(engine, rock); ToMonsterZone(engine, warrior); ToMonsterZone(engine, zombie);
            ToHand(engine, field);

            engine.Activate(field);

            Assert.AreEqual(1200, rock.Attack);
            Assert.AreEqual(1200, rock.Defense);
            Assert.AreEqual(1200, zombie.Attack, "The opponent's monsters too.");
            Assert.AreEqual(1000, warrior.Attack);

            engine.MoveCard(field, Zone.Graveyard);
            Assert.AreEqual(1000, rock.Attack, "The bonus ends with the card.");
        }

        [Test]
        public void AmberMantle_LightMonstersGet500Atk_Minus400Def()
        {
            var light = Monster("Light", 1000, attribute: "LIGHT");
            var dark = Monster("Dark", 1000, attribute: "DARK");
            var field = Spell("Amber Mantle", AmberMantle);
            var engine = OneVsOne(new[] { light, dark, field }, new Card[0]);
            ToMonsterZone(engine, light); ToMonsterZone(engine, dark);
            ToHand(engine, field);

            engine.Activate(field);

            Assert.AreEqual(1500, light.Attack);
            Assert.AreEqual(600, light.Defense);
            Assert.AreEqual(1000, dark.Attack);
        }

        // ---------- Pale Mantle ----------

        [Test]
        public void PaleMantle_Plus700Atk_AndWhenItLeavesYouMayPay500ToPutItOnTheDeck()
        {
            var monster = Monster("Monster", 1000);
            var nuzzler = Spell("Pale Mantle", PaleMantle);
            var engine = OneVsOne(new[] { monster, nuzzler }, new Card[0]);
            ToMonsterZone(engine, monster);
            ToHand(engine, nuzzler);
            engine.Activate(nuzzler);
            Choose(engine, monster);
            Assert.AreEqual(1700, monster.Attack);

            engine.DebugDestroy(monster);   // the Equip Card goes with its monster
            Assert.AreEqual(Zone.Graveyard, nuzzler.Zone);
            Assert.IsNotNull(engine.PendingPrompt, "You are asked whether to pay 500 LP.");
            engine.AnswerYesNo(true);

            Assert.AreEqual(7500, engine.Teams[0].LifePoints);
            Assert.AreEqual(Zone.Deck, nuzzler.Zone);
            Assert.AreSame(nuzzler, engine.Teams[0].Seats[0].Deck.Last(), "On top of the Deck: the next draw.");
        }

        [Test]
        public void PaleMantle_SayingNo_LeavesItInTheGraveyard()
        {
            var monster = Monster("Monster", 1000);
            var nuzzler = Spell("Pale Mantle", PaleMantle);
            var engine = OneVsOne(new[] { monster, nuzzler }, new Card[0]);
            ToMonsterZone(engine, monster);
            ToHand(engine, nuzzler);
            engine.Activate(nuzzler);
            Choose(engine, monster);

            engine.DebugDestroy(monster);
            engine.AnswerYesNo(false);

            Assert.AreEqual(8000, engine.Teams[0].LifePoints);
            Assert.AreEqual(Zone.Graveyard, nuzzler.Zone);
        }

        // ---------- Ivory Mantle ----------

        [Test]
        public void IvoryMantle_OriginalAtkDoubledWhenYourLifeIsLower_HalvedWhenHigher_UnchangedWhenEqual()
        {
            var monster = Monster("Monster", 1800);
            var mega = Spell("Ivory Mantle", IvoryMantle);
            var engine = OneVsOne(new[] { monster, mega }, new Card[0]);
            ToMonsterZone(engine, monster);
            ToHand(engine, mega);
            engine.Activate(mega);
            Choose(engine, monster);
            Assert.AreEqual(1800, monster.Attack, "Equal life points: no change.");

            engine.ChangeLifePoints(engine.Teams[0], -1000);
            Assert.AreEqual(3600, monster.Attack, "Your life points are lower: doubled.");

            engine.ChangeLifePoints(engine.Teams[0], 2000);
            Assert.AreEqual(900, monster.Attack, "Your life points are higher: halved.");
        }

        // ---------- Dusk Warden ----------

        [Test]
        public void DuskWarden_Plus500PerDragonOnTheFoesFieldAndInTheirGraveyard()
        {
            var blader = Monster("Dusk Warden", 2600, DuskWarden, type: "Warrior");
            var dragon = Monster("Foe dragon", 1000, type: "Dragon");
            var deadDragon = Monster("Dead dragon", 1000, type: "Dragon");
            var other = Monster("Foe warrior", 1000, type: "Warrior");
            var engine = OneVsOne(new[] { blader }, new[] { dragon, deadDragon, other });
            ToMonsterZone(engine, blader);
            ToMonsterZone(engine, other);
            Assert.AreEqual(2600, blader.Attack);

            ToMonsterZone(engine, dragon);
            Assert.AreEqual(3100, blader.Attack, "A Dragon on the foe's field.");
            engine.MoveCard(deadDragon, Zone.Graveyard);
            Assert.AreEqual(3600, blader.Attack, "A Dragon in the foe's Graveyard counts too.");
        }

        // ---------- Velvet Mantle ----------

        [Test]
        public void VelvetMantle_NoTributes_ALevel5MonsterCanNotBeSummonedOrSet_ALevel4Can()
        {
            var big = Monster("Big", 2400, level: 5);
            var small = Monster("Small", 1000);
            var helper = Monster("Helper", 500);
            var mask = Spell("Velvet Mantle", VelvetMantle, continuous: true);
            var engine = OneVsOne(new[] { big, small, helper, mask }, new Card[0]);
            ToMonsterZone(engine, helper);
            ToSpellTrapZone(engine, mask, faceUp: true);
            ToHand(engine, big);
            ToHand(engine, small);

            StringAssert.Contains("forbids Tributes", engine.CheckNormalSummon(big));
            StringAssert.Contains("forbids Tributes", engine.CheckSet(big));
            Assert.IsNull(engine.CheckNormalSummon(small));
        }

        [Test]
        public void VelvetMantle_AnEffectThatNeedsATributeCanNotBeActivated()
        {
            var fairy = new Card("Cobalt Golem", 4, 1800, 1500);
            fairy.Effect = EffectRegistry.Create(new[] { new EffectSpec { block = "ChangeLife", side = "you", mode = "gain", amount = 1000, costTribute = 2 } });
            var a = Monster("A", 500);
            var b = Monster("B", 500);
            var mask = Spell("Velvet Mantle", VelvetMantle, continuous: true);
            var engine = OneVsOne(new[] { fairy, a, b, mask }, new Card[0]);
            ToMonsterZone(engine, fairy); ToMonsterZone(engine, a); ToMonsterZone(engine, b);
            Assert.IsNull(engine.CheckActivate(fairy), "Without the Mask the Fairy can be activated.");

            ToSpellTrapZone(engine, mask, faceUp: true);

            StringAssert.Contains("forbids Tributes", engine.CheckActivate(fairy));
        }

        // ---------- Slate Mantle ----------

        [Test]
        public void SlateMantle_MonstersWith1500AtkOrMoreCanNotAttack_BothSides()
        {
            var strong = Monster("Strong", 1500);
            var weak = Monster("Weak", 1400);
            var foeStrong = Monster("Foe strong", 2000);
            var messenger = Spell("Slate Mantle", SlateMantle, continuous: true);
            var engine = OneVsOne(new[] { strong, weak, messenger }, new[] { foeStrong });
            ToMonsterZone(engine, strong); ToMonsterZone(engine, weak); ToMonsterZone(engine, foeStrong);
            ToSpellTrapZone(engine, messenger, faceUp: true);

            NextTurn(engine);   // turn 2: Player 2
            NextTurn(engine, Phase.Battle);   // turn 3: Player 1, Battle Phase
            StringAssert.Contains("Slate Mantle", engine.CheckDirectAttack(strong), "1500 ATK: stopped.");
            Assert.IsNull(engine.CheckAttack(weak, foeStrong), "1400 ATK may attack.");
        }

        [Test]
        public void SlateMantle_Pays100EachOfYourStandbyPhases_AndIsDestroyedWhenYouCanNotPay()
        {
            var messenger = Spell("Slate Mantle", SlateMantle, continuous: true);
            var engine = OneVsOne(new[] { messenger }, new Card[0]);
            ToSpellTrapZone(engine, messenger, faceUp: true);

            EndTurn(engine);   // the opponent's Standby Phase
            Assert.AreEqual(8000, engine.Teams[0].LifePoints);
            EndTurn(engine);   // mine
            Assert.AreEqual(7900, engine.Teams[0].LifePoints);
            Assert.AreEqual(Zone.SpellTrapZone, messenger.Zone);

            engine.ChangeLifePoints(engine.Teams[0], -(7900 - 100));   // 100 left: not MORE than the cost
            EndTurn(engine);
            EndTurn(engine);
            Assert.AreEqual(Zone.Graveyard, messenger.Zone, "Destroyed instead of paying.");
            Assert.AreEqual(100, engine.Teams[0].LifePoints);
        }
    }
}

using System.Linq;
using NUnit.Framework;
using static DuelChaos.Engine.Tests.TestUtil;

namespace DuelChaos.Engine.Tests
{
    // Batch (2026-10-18): Opal Beacon, Cinder Crane, Stone Mantle, Night Harrier, Lunar Lantern, Mossy Wisp.
    // The settings below are the same as in cards.json.
    public class FieldAuraAndPiercingTests
    {
        private static readonly EffectSpec[] OpalBeacon = { new EffectSpec { block = "FieldAura", atk = 500, def = -400, attribute = "DARK" } };
        private static readonly EffectSpec[] CinderCrane = { new EffectSpec { block = "Equip", mode = "piercing" } };
        private static readonly EffectSpec[] StoneMantle =
        {
            new EffectSpec { block = "Equip", atk = 1000, def = -1000 },
            new EffectSpec { block = "PayOrDestroy", amount = 1000, trigger = "yourStandby" },
        };
        private static readonly EffectSpec[] ShieldAndSword = { new EffectSpec { block = "SwapAtkDef" } };
        private static readonly EffectSpec[] MossyWisp = { new EffectSpec { block = "SkipDraw", side = "opponent" } };

        private static Card Monster(string name, int attack, int defense = 1000, string attribute = null, int level = 4)
        {
            return new Card(name, level, attack, defense) { Attribute = attribute };
        }

        // A Spell / Trap built the way CardFactory does.
        private static Card Make(string name, CardKind kind, bool stays, params EffectSpec[] specs)
        {
            var activation = specs.Where(s => !EffectRegistry.IsTrigger(s) && !EffectRegistry.IsTrait(s)).ToList();
            IEffect effect = activation.Count > 0 ? EffectRegistry.Create(activation) : new ContinuousOnly();
            var card = new Card(name, effect, kind) { Continuous = stays };
            Assert.IsTrue(EffectRegistry.ApplyTraits(card, specs.Where(s => EffectRegistry.IsTrigger(s) || EffectRegistry.IsTrait(s))), name + " does not build.");
            return card;
        }

        private static void Choose(DuelEngine engine, params Card[] cards)
        {
            var offered = engine.PendingPrompt.Cards.ToList();
            engine.AnswerCards(cards.Select(c => offered.IndexOf(c)).ToArray());
        }

        // ---------- Opal Beacon ----------

        [Test]
        public void OpalBeacon_DarkMonstersOfBothSides_Get500Atk_AndLose400Def()
        {
            var zone = Make("Opal Beacon", CardKind.Spell, true, OpalBeacon);
            var mineDark = Monster("My DARK", 1500, 1000, "DARK");
            var foeDark = Monster("Foe's DARK", 1200, 800, "DARK");
            var light = Monster("A LIGHT monster", 1000, 1000, "LIGHT");
            var engine = OneVsOne(new[] { zone, mineDark, light }, new[] { foeDark });
            ToMonsterZone(engine, mineDark);
            ToMonsterZone(engine, foeDark);
            ToMonsterZone(engine, light);
            ToHand(engine, zone);

            engine.Activate(zone);

            Assert.AreEqual(2000, mineDark.Attack);
            Assert.AreEqual(600, mineDark.Defense);
            Assert.AreEqual(1700, foeDark.Attack, "Both sides.");
            Assert.AreEqual(400, foeDark.Defense);
            Assert.AreEqual(1000, light.Attack, "Only DARK monsters.");
            Assert.AreEqual(1000, light.Defense);
        }

        // ---------- Cinder Crane ----------

        [Test]
        public void CinderCrane_TheEquippedMonsterPiercesADefensePositionMonster()
        {
            var crush = Make("Cinder Crane", CardKind.Spell, false, CinderCrane);
            var attacker = Monster("Attacker", 2000);
            var wall = Monster("Defender", 100, 1200);
            var engine = OneVsOne(new[] { crush, attacker }, new[] { wall });
            ToMonsterZone(engine, attacker);
            ToMonsterZone(engine, wall, Position.FaceUpDefense);
            ToHand(engine, crush);
            engine.Activate(crush);
            Choose(engine, attacker);
            NextTurn(engine);
            NextTurn(engine, Phase.Battle);   // turn 3: Player 1's Battle Phase

            engine.Attack(attacker, wall);

            Assert.AreEqual(Zone.Graveyard, wall.Zone);
            Assert.AreEqual(8000 - (2000 - 1200), engine.Teams[1].LifePoints, "The difference between its ATK and the DEF is inflicted as battle damage.");
        }

        [Test]
        public void CinderCrane_AFaceDownMonsterIsPiercedToo_AndWithoutTheCardThereIsNoDamage()
        {
            var crush = Make("Cinder Crane", CardKind.Spell, false, CinderCrane);
            var equipped = Monster("Equipped", 2000);
            var plain = Monster("Plain", 2000);
            var wallA = Monster("Wall A", 100, 1200);
            var wallB = Monster("Wall B", 100, 1500);
            var engine = OneVsOne(new[] { crush, equipped, plain }, new[] { wallA, wallB });
            ToMonsterZone(engine, equipped);
            ToMonsterZone(engine, plain);
            ToMonsterZone(engine, wallA, Position.FaceDownDefense);
            ToMonsterZone(engine, wallB, Position.FaceUpDefense);
            ToHand(engine, crush);
            engine.Activate(crush);
            Choose(engine, equipped);
            NextTurn(engine);
            NextTurn(engine, Phase.Battle);

            engine.Attack(equipped, wallA);
            Assert.AreEqual(8000 - 800, engine.Teams[1].LifePoints, "A face-down monster turns face-up in Defense Position and is pierced.");
            engine.Attack(plain, wallB);
            Assert.AreEqual(Zone.Graveyard, wallB.Zone);
            Assert.AreEqual(8000 - 800, engine.Teams[1].LifePoints, "No Cinder Crane on this monster: no damage.");
        }

        [Test]
        public void CinderCrane_NoExtraDamageAgainstAnAttackPositionMonster()
        {
            var crush = Make("Cinder Crane", CardKind.Spell, false, CinderCrane);
            var attacker = Monster("Attacker", 2000);
            var foe = Monster("Foe", 1500);
            var engine = OneVsOne(new[] { crush, attacker }, new[] { foe });
            ToMonsterZone(engine, attacker);
            ToMonsterZone(engine, foe);
            ToHand(engine, crush);
            engine.Activate(crush);
            Choose(engine, attacker);
            NextTurn(engine);
            NextTurn(engine, Phase.Battle);

            engine.Attack(attacker, foe);

            Assert.AreEqual(8000 - 500, engine.Teams[1].LifePoints, "Only the usual 500: piercing is for Defense Position monsters.");
        }

        // ---------- Stone Mantle ----------

        [Test]
        public void StoneMantle_Gives1000Atk_Takes1000Def_AndCosts1000EachStandby_UntilYouCannotPay()
        {
            var mask = Make("Stone Mantle", CardKind.Spell, false, StoneMantle);
            var monster = Monster("Monster", 1500, 1800);
            var engine = OneVsOne(new[] { mask, monster }, new Card[0]);
            ToMonsterZone(engine, monster);
            ToHand(engine, mask);
            engine.Activate(mask);
            Choose(engine, monster);
            Assert.AreEqual(2500, monster.Attack);
            Assert.AreEqual(800, monster.Defense);

            NextTurn(engine);
            Assert.AreEqual(8000, engine.Teams[0].LifePoints, "The opponent's Standby Phase costs nothing.");
            NextTurn(engine);   // turn 3: Player 1's Standby Phase
            Assert.AreEqual(7000, engine.Teams[0].LifePoints);

            engine.DebugSetLifePoints(engine.Teams[0], 1000);
            NextTurn(engine);
            NextTurn(engine);   // turn 5
            Assert.AreEqual(Zone.Graveyard, mask.Zone, "1000 life points are not MORE than the cost (rulebook section 14): it is destroyed.");
            Assert.AreEqual(1500, monster.Attack);
        }

        [Test]
        public void StoneMantle_TheDefenseNeverGoesBelowZero()
        {
            var mask = Make("Stone Mantle", CardKind.Spell, false, StoneMantle);
            var monster = Monster("Monster", 1500, 600);
            var engine = OneVsOne(new[] { mask, monster }, new Card[0]);
            ToMonsterZone(engine, monster);
            ToHand(engine, mask);
            engine.Activate(mask);
            Choose(engine, monster);

            Assert.AreEqual(0, monster.Defense);
        }

        // ---------- Night Harrier ----------

        [Test]
        public void ShieldAndSword_EveryFaceUpMonsterSwapsItsOriginalAtkAndDef_ForOneTurn()
        {
            var spell = Make("Night Harrier", CardKind.Spell, false, ShieldAndSword);
            var mine = Monster("Mine", 2000, 500);
            var foe = Monster("Foe", 800, 1900);
            var foeSet = Monster("Face-down", 1000, 300);
            var engine = OneVsOne(new[] { spell, mine }, new[] { foe, foeSet });
            ToMonsterZone(engine, mine);
            ToMonsterZone(engine, foe);
            ToMonsterZone(engine, foeSet, Position.FaceDownDefense);
            ToHand(engine, spell);

            engine.Activate(spell);

            Assert.AreEqual(500, mine.Attack);
            Assert.AreEqual(2000, mine.Defense);
            Assert.AreEqual(1900, foe.Attack, "Both sides.");
            Assert.AreEqual(800, foe.Defense);

            EndTurn(engine);
            Assert.AreEqual(2000, mine.Attack, "The swap lasts one turn: it is over when the turn is over.");
            Assert.AreEqual(500, mine.Defense);
            Assert.AreEqual(800, foe.Attack);
        }

        [Test]
        public void ShieldAndSword_FaceDownMonstersAndMonstersSummonedLaterAreExcluded_ChangesAreAppliedToTheNewValues()
        {
            var spell = Make("Night Harrier", CardKind.Spell, false, ShieldAndSword);
            var equip = Make("Equip Spell", CardKind.Spell, false, new EffectSpec { block = "Equip", atk = 500 });
            var mine = Monster("Mine", 2000, 500);
            var setMonster = Monster("Face-down", 1000, 300);
            var later = Monster("Summoned later", 1500, 100);
            var engine = OneVsOne(new[] { spell, equip, mine, later, setMonster }, new Card[0]);
            ToMonsterZone(engine, mine);
            ToMonsterZone(engine, setMonster, Position.FaceDownDefense);
            ToHand(engine, spell);
            ToHand(engine, equip);

            engine.Activate(spell);
            ToMonsterZone(engine, later);                 // arrives after the activation
            engine.DebugTurnCard(setMonster, Position.FaceUpAttack);   // turned face-up after the activation: still excluded
            engine.Activate(equip);
            Choose(engine, mine);

            Assert.AreEqual(500 + 500, mine.Attack, "+500 from the Equip Spell is added to the NEW ATK (500).");
            Assert.AreEqual(1500, later.Attack, "A monster summoned after the activation is not swapped.");
            Assert.AreEqual(1000, setMonster.Attack, "A face-down monster at the time of the activation is not swapped.");
        }

        // ---------- Mossy Wisp ----------

        [Test]
        public void MossyWisp_TheOpponentSkipsTheDrawPhaseOfItsNextTurn_OnlyOnce()
        {
            var seal = Make("Mossy Wisp", CardKind.Trap, false, MossyWisp);
            var engine = OneVsOne(new[] { seal }, new Card[0]);
            ToSpellTrapZone(engine, seal, faceUp: false);

            engine.Activate(seal);
            int foeHand = engine.TurnOrder[1].Hand.Count;
            EndTurn(engine);   // turn 2: Player 2's Draw Phase is skipped
            Assert.AreEqual(foeHand, engine.TurnOrder[1].Hand.Count, "No draw.");
            Assert.IsTrue(engine.Log.OfType<DrawSkippedMessage>().Any(m => m.Seat == engine.TurnOrder[1]), "The screen is told.");

            EndTurn(engine);   // turn 3: Player 1 draws as usual
            EndTurn(engine);   // turn 4: Player 2 draws again
            Assert.AreEqual(foeHand + 1, engine.TurnOrder[1].Hand.Count);
        }

        [Test]
        public void MossyWisp_InTag_YouPickWhichOpponentSkips()
        {
            var seal = Make("Mossy Wisp", CardKind.Trap, false, MossyWisp);
            var engine = TwoVsTwo(new[] { seal }, new Card[0], new Card[0], new Card[0]);
            ToSpellTrapZone(engine, seal, faceUp: false);

            engine.Activate(seal);
            var picked = engine.TurnOrder[3];   // 2B
            engine.AnswerOption(engine.PendingPrompt.Seats.ToList().IndexOf(picked));   // Jad, 2026-10-25: the activator picks the opponent
            int handA = engine.TurnOrder[1].Hand.Count;
            int handB = picked.Hand.Count;
            EndTurn(engine);   // turn 2: 2A was not picked and draws
            Assert.AreEqual(handA + 1, engine.TurnOrder[1].Hand.Count);
            EndTurn(engine);   // turn 3: 1B draws
            EndTurn(engine);   // turn 4: 2B skips
            Assert.AreEqual(handB, picked.Hand.Count);
            EndTurn(engine);   // turn 5
            EndTurn(engine);   // turn 6: 2A
            EndTurn(engine);   // turn 7
            EndTurn(engine);   // turn 8: 2B draws again (only ONE Draw Phase is skipped)
            Assert.AreEqual(handB + 1, picked.Hand.Count);
        }
    }
}

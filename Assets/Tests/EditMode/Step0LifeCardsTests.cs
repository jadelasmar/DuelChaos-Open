using System.Linq;
using NUnit.Framework;
using static DuelChaos.Engine.Tests.TestUtil;

namespace DuelChaos.Engine.Tests
{
    // Group G1, part 1: life points, drawing, "may attack directly" and the Tribute-cost monsters.
    // The settings come from Step0Cards (checked against cards.json by Step0CardDataTests).
    public class Step0LifeCardsTests
    {
        private static Card Plain(string name, int attack = 1000, string type = "Warrior") => new Card(name, 4, attack, 1000) { MonsterType = type };

        private static void Choose(DuelEngine engine, params Card[] cards)
        {
            var offered = engine.PendingPrompt.Cards.ToList();
            engine.AnswerCards(cards.Select(c => offered.IndexOf(c)).ToArray());
        }

        private static void PassAll(DuelEngine engine)
        {
            while (engine.PendingPrompt != null) engine.Pass();
        }

        // ---------- Gain and lose life points ----------

        [TestCase("TC005", 500)]
        [TestCase("TC015", 600)]
        [TestCase("TC098", 400)]
        [TestCase("TC101", 800)]
        [TestCase("TC092", 1000)]
        public void LifeGainSpell_RaisesOnlyYourTeamByItsAmount(string code, int amount)
        {
            var spell = Step0Cards.Make(code);
            var engine = OneVsOne(new[] { spell }, new Card[0]);
            ToHand(engine, spell);

            engine.Activate(spell);
            PassAll(engine);

            Assert.AreEqual(8000 + amount, engine.Teams[0].LifePoints);
            Assert.AreEqual(8000, engine.Teams[1].LifePoints, "the opponent is untouched");
            Assert.AreEqual(Zone.Graveyard, spell.Zone);
        }

        [TestCase("TC006", 200)]
        [TestCase("TC007", 500)]
        [TestCase("TC016", 600)]
        public void BurnSpell_HurtsOnlyTheOpposingTeamByItsAmount(string code, int amount)
        {
            var spell = Step0Cards.Make(code);
            var engine = OneVsOne(new[] { spell }, new Card[0]);
            ToHand(engine, spell);

            engine.Activate(spell);
            PassAll(engine);

            Assert.AreEqual(8000 - amount, engine.Teams[1].LifePoints);
            Assert.AreEqual(8000, engine.Teams[0].LifePoints, "you are untouched");
        }

        [Test]
        public void LifeAndBurnSpells_In2v2_ChangeEachSharedPoolOnce()
        {
            var heal = Step0Cards.Make("TC005");
            var burn = Step0Cards.Make("TC006");
            var engine = TwoVsTwo(new[] { heal, burn }, new Card[0], new Card[0], new Card[0]);
            ToHand(engine, heal);
            ToHand(engine, burn);

            engine.Activate(heal);
            PassAll(engine);
            engine.Activate(burn);
            PassAll(engine);

            Assert.AreEqual(16500, engine.Teams[0].LifePoints, "one gain for the team, not one per teammate");
            Assert.AreEqual(15800, engine.Teams[1].LifePoints, "one hit for the opposing team, not one per opponent");
        }

        [Test]
        public void UmberWisp_HurtsTheOpponentBy1000_AndYouBy500()
        {
            var fire = Step0Cards.Make("TC050");
            var engine = OneVsOne(new[] { fire }, new Card[0]);
            ToHand(engine, fire);

            engine.Activate(fire);
            PassAll(engine);

            Assert.AreEqual(7000, engine.Teams[1].LifePoints);
            Assert.AreEqual(7500, engine.Teams[0].LifePoints);
        }

        [Test]
        public void SlateWisp_DrawsOneCard_AndTheOpponentGains1000()
        {
            var goblin = Step0Cards.Make("TC055");
            var engine = OneVsOne(new[] { goblin }, new Card[0]);
            ToHand(engine, goblin);
            var seat = engine.Teams[0].Seats[0];
            int hand = seat.Hand.Count - 1;   // without the spell, which leaves the hand

            engine.Activate(goblin);
            PassAll(engine);

            Assert.AreEqual(hand + 1, seat.Hand.Count);
            Assert.AreEqual(9000, engine.Teams[1].LifePoints, "the opponent gains");
            Assert.AreEqual(8000, engine.Teams[0].LifePoints, "you do not");
        }

        // ---------- The two Traps ----------

        [Test]
        public void GildedSprite_DrawsOneCard_ButNotInTheTurnItWasSet()
        {
            var jar = Step0Cards.Make("TC024");
            var engine = OneVsOne(new[] { jar }, new Card[0]);
            var seat = engine.Teams[0].Seats[0];
            engine.MoveCard(jar, Zone.Hand);
            engine.Set(jar);
            StringAssert.Contains("set this turn", engine.CheckActivate(jar), "a Trap cannot be used the turn it is Set");

            NextTurn(engine);
            NextTurn(engine);   // back to the same player's next turn
            int hand = seat.Hand.Count;
            Assert.IsNull(engine.CheckActivate(jar));
            engine.Activate(jar);
            PassAll(engine);

            Assert.AreEqual(hand + 1, seat.Hand.Count);
            Assert.AreEqual(Zone.Graveyard, jar.Zone);
        }

        [Test]
        public void WillowCrane_Gives300ForEveryMonsterOnTheField_EachSideAndEveryPosition()
        {
            var gift = Step0Cards.Make("TC068");
            var faceUp = Plain("Face-up");
            var faceDown = Plain("Face-down");
            var defense = Plain("Defense");
            var foe = Plain("Foe");
            var engine = OneVsOne(new[] { gift, faceUp, faceDown, defense }, new[] { foe });
            ToMonsterZone(engine, faceUp);
            ToMonsterZone(engine, faceDown, Position.FaceDownDefense);
            ToMonsterZone(engine, defense, Position.FaceUpDefense);
            engine.DebugPlace(foe, engine.TurnOrder[1], Zone.MonsterZone);
            ToSpellTrapZone(engine, gift, faceUp: false);

            engine.Activate(gift);
            PassAll(engine);

            Assert.AreEqual(8000 + 4 * 300, engine.Teams[0].LifePoints, "4 monsters on the field, whatever their side or position");
        }

        [Test]
        public void WillowCrane_WithNoMonster_GivesNothing()
        {
            var gift = Step0Cards.Make("TC068");
            var engine = OneVsOne(new[] { gift }, new Card[0]);
            ToSpellTrapZone(engine, gift, faceUp: false);

            engine.Activate(gift);
            PassAll(engine);

            Assert.AreEqual(8000, engine.Teams[0].LifePoints);
        }

        // ---------- "May attack directly" ----------

        [TestCase("TC039")]
        [TestCase("TC040")]
        [TestCase("TC041")]
        [TestCase("TC042")]
        [TestCase("TC044")]
        [TestCase("TC045")]
        public void DirectAttacker_HitsTheLifePointsForItsAtk_EvenWhileTheOpponentHasAMonster(string code)
        {
            var attacker = Step0Cards.Make(code, attack: 1300);
            var foe = Plain("Foe");
            var engine = OneVsOne(new[] { attacker }, new[] { foe });
            NextTurn(engine);   // no attacks in the first turn of a duel: this is the first player's second turn
            NextTurn(engine, Phase.Battle);
            ToMonsterZone(engine, attacker);
            engine.DebugPlace(foe, engine.TurnOrder[1], Zone.MonsterZone);

            Assert.IsNull(engine.CheckDirectAttack(attacker));
            engine.DirectAttack(attacker);
            PassAll(engine);

            Assert.AreEqual(8000 - 1300, engine.Teams[1].LifePoints);
        }

        [Test]
        public void MonsterWithoutTheText_CannotAttackDirectlyWhileTheOpponentHasAMonster()
        {
            var attacker = Plain("Attacker");
            var foe = Plain("Foe");
            var engine = OneVsOne(new[] { attacker }, new[] { foe });
            NextTurn(engine);
            NextTurn(engine, Phase.Battle);
            ToMonsterZone(engine, attacker);
            engine.DebugPlace(foe, engine.TurnOrder[1], Zone.MonsterZone);

            StringAssert.Contains("directly", engine.CheckDirectAttack(attacker));
        }

        [Test]
        public void DirectAttacker_In2v2_MayAttackDirectlyWhileBothOpponentsHaveMonsters()
        {
            var attacker = Step0Cards.Make("TC039", attack: 900);
            var engine = TwoVsTwo(new[] { attacker }, new Card[0], new Card[0], new Card[0]);
            for (int i = 0; i < 3; i++) NextTurn(engine);   // no attacks before turn 4; turn 5 is this seat's again
            NextTurn(engine, Phase.Battle);
            ToMonsterZone(engine, attacker);
            engine.DebugPlace(Plain("Foe A"), engine.Teams[1].Seats[0], Zone.MonsterZone);
            engine.DebugPlace(Plain("Foe B"), engine.Teams[1].Seats[1], Zone.MonsterZone);

            Assert.IsNull(engine.CheckDirectAttack(attacker));
        }

        // ---------- Tribute-cost monsters: Copper Lantern, Lunar Warden, Frost Warden ----------

        [Test]
        public void CopperLantern_OffersTwoMonsters_For1200Damage_AndNeedsTwo()
        {
            var archer = Step0Cards.Make("TC023", attack: 1400);
            var other = Plain("Other");
            var spare = Plain("Spare");
            var engine = OneVsOne(new[] { archer, other, spare }, new Card[0]);
            ToMonsterZone(engine, archer);
            Assert.IsNotNull(engine.CheckActivate(archer), "one monster is not enough for a Tribute of 2");

            ToMonsterZone(engine, other);
            ToMonsterZone(engine, spare);
            Assert.IsNull(engine.CheckActivate(archer));
            engine.Activate(archer);
            Choose(engine, other, spare);
            PassAll(engine);

            Assert.AreEqual(6800, engine.Teams[1].LifePoints);
            Assert.AreEqual(Zone.Graveyard, other.Zone);
            Assert.AreEqual(Zone.Graveyard, spare.Zone);
            Assert.AreEqual(Zone.MonsterZone, archer.Zone, "it stays when it is not one of the two");
        }

        [Test]
        public void CopperLantern_MayOfferItself_AsOneOfTheTwo()
        {
            var archer = Step0Cards.Make("TC023");
            var other = Plain("Other");
            var engine = OneVsOne(new[] { archer, other }, new Card[0]);
            ToMonsterZone(engine, archer);
            ToMonsterZone(engine, other);

            Assert.IsNull(engine.CheckActivate(archer), "Docs/rules.md: a monster may offer itself");
            engine.Activate(archer);
            Choose(engine, archer, other);
            PassAll(engine);

            Assert.AreEqual(Zone.Graveyard, archer.Zone);
            Assert.AreEqual(6800, engine.Teams[1].LifePoints);
        }

        [Test]
        public void CopperLantern_In2v2_MayOfferTheTeammatesMonster()
        {
            var archer = Step0Cards.Make("TC023");
            var mate = Plain("Teammate monster");
            var engine = TwoVsTwo(new[] { archer }, new Card[0], new Card[0], new Card[0]);
            ToMonsterZone(engine, archer);
            engine.DebugPlace(mate, engine.Teams[0].Seats[1], Zone.MonsterZone);

            Assert.IsNull(engine.CheckActivate(archer));
            engine.Activate(archer);
            Choose(engine, archer, mate);
            engine.AnswerYesNo(true);   // the teammate allows the offer (Jad, 2026-11-22)
            PassAll(engine);

            Assert.AreEqual(Zone.Graveyard, mate.Zone);
            Assert.AreEqual(14800, engine.Teams[1].LifePoints);
        }

        [Test]
        public void FrostWarden_OffersOneMonster_For500Damage()
        {
            var soldier = Step0Cards.Make("TC051", attack: 1400);
            var fodder = Plain("Fodder");
            var engine = OneVsOne(new[] { soldier, fodder }, new Card[0]);
            ToMonsterZone(engine, soldier);
            ToMonsterZone(engine, fodder);

            engine.Activate(soldier);
            Choose(engine, fodder);
            PassAll(engine);

            Assert.AreEqual(7500, engine.Teams[1].LifePoints);
            Assert.AreEqual(Zone.Graveyard, fodder.Zone);
        }

        [Test]
        public void FrostWarden_AloneOnTheField_MayOfferItself()
        {
            var soldier = Step0Cards.Make("TC051");
            var engine = OneVsOne(new[] { soldier }, new Card[0]);
            ToMonsterZone(engine, soldier);

            Assert.IsNull(engine.CheckActivate(soldier), "[DEFAULT] in Docs/rules.md");
            engine.Activate(soldier);
            Choose(engine, soldier);
            PassAll(engine);

            Assert.AreEqual(Zone.Graveyard, soldier.Zone);
            Assert.AreEqual(7500, engine.Teams[1].LifePoints);
        }

        [Test]
        public void FrostWarden_NeedsAFaceUpMonster_AndYourOwnMainPhase()
        {
            var soldier = Step0Cards.Make("TC051");
            var engine = OneVsOne(new[] { soldier }, new Card[0]);
            ToMonsterZone(engine, soldier, Position.FaceDownDefense);
            Assert.IsNotNull(engine.CheckActivate(soldier), "face-down");

            engine.SetPosition(soldier, Position.FaceUpAttack);
            GoTo(engine, Phase.Battle);
            StringAssert.Contains("Main Phase", engine.CheckActivate(soldier));
        }

        [Test]
        public void LunarWarden_DealsHalfTheAtkOfTheMonsterOffered()
        {
            var turtle = Step0Cards.Make("TC049", attack: 1000);
            var fodder = Plain("Fodder", attack: 1800);
            var engine = OneVsOne(new[] { turtle, fodder }, new Card[0]);
            ToMonsterZone(engine, turtle);
            ToMonsterZone(engine, fodder);

            engine.Activate(turtle);
            Choose(engine, fodder);
            PassAll(engine);

            Assert.AreEqual(8000 - 900, engine.Teams[1].LifePoints);
        }

        [Test]
        public void LunarWarden_OfferingItself_DealsHalfItsOwnAtk()
        {
            var turtle = Step0Cards.Make("TC049", attack: 1000);
            var engine = OneVsOne(new[] { turtle }, new Card[0]);
            ToMonsterZone(engine, turtle);

            engine.Activate(turtle);
            Choose(engine, turtle);
            PassAll(engine);

            Assert.AreEqual(8000 - 500, engine.Teams[1].LifePoints);
        }

        [Test]
        public void LunarWarden_UsesTheAtkTheOfferedMonsterHadOnTheField_NotItsPrintedAtk()
        {
            var turtle = Step0Cards.Make("TC049", attack: 1000);
            var boosted = Plain("Boosted", attack: 1000);
            Assert.IsTrue(EffectRegistry.ApplyTraits(boosted, new[] { new EffectSpec { block = "StatPassive", atk = 800 } }));
            var engine = OneVsOne(new[] { turtle, boosted }, new Card[0]);
            ToMonsterZone(engine, turtle);
            ToMonsterZone(engine, boosted);
            Assert.AreEqual(1800, boosted.Attack, "the fixture: 1000 + 800 on the field");

            engine.Activate(turtle);
            Choose(engine, boosted);
            PassAll(engine);

            Assert.AreEqual(8000 - 900, engine.Teams[1].LifePoints, "half of the 1800 it had when it was offered");
        }
    }
}

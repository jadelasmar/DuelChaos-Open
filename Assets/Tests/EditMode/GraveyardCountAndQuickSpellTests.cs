using System.Linq;
using NUnit.Framework;
using static DuelChaos.Engine.Tests.TestUtil;

namespace DuelChaos.Engine.Tests
{
    // Batch (2026-10-18): Iron Harrier, Ashen Harrier, Willow Lantern, Ivory Wisp, Iron Badger, Jade Warden, Ashen Badger.
    // The settings below are the same as in cards.json.
    public class GraveyardCountAndQuickSpellTests
    {
        private static readonly EffectSpec[] IronHarrier = { new EffectSpec { block = "StatPassive", atk = 100, per = "monstersInYourGraveyard" } };
        private static readonly EffectSpec[] AshenHarrier = { new EffectSpec { block = "BoostAtk", amount = 700 } };
        private static readonly EffectSpec[] WillowLantern =
        {
            new EffectSpec { block = "Equip", atk = 500 },
            new EffectSpec { block = "ChangeLife", side = "opponent", mode = "damage", amount = 500, trigger = "sentToGraveyard" },
        };
        private static readonly EffectSpec[] IvoryWisp = { new EffectSpec { block = "Equip", atk = 800, def = 800, per = "faceUpMonstersYouControl" } };
        private static readonly EffectSpec[] IronBadger =
        {
            new EffectSpec { block = "FieldAura", atk = 200, def = 200, monsterTypes = "Fiend|Spellcaster" },
            new EffectSpec { block = "FieldAura", atk = -200, def = -200, monsterTypes = "Fairy" },
        };
        private static readonly EffectSpec[] JadeWarden = { new EffectSpec { block = "BoostAtk", amount = 500, mode = "def", window = "attackDeclared" } };
        private static readonly EffectSpec[] AshenBadger = { new EffectSpec { block = "NoBattleDamage", window = "attackDeclared" } };

        private static Card Monster(string name, int attack, int defense = 1000, string type = null, EffectSpec[] specs = null)
        {
            var card = new Card(name, 4, attack, defense) { MonsterType = type };
            if (specs != null) Assert.IsTrue(EffectRegistry.ApplyTraits(card, specs), name + " does not build.");
            return card;
        }

        private static Card Spell(string name, CardKind kind, params EffectSpec[] specs)
        {
            var activation = specs.Where(spec => !EffectRegistry.IsTrigger(spec) && !EffectRegistry.IsTrait(spec)).ToList();
            var card = new Card(name, activation.Count > 0 ? EffectRegistry.Create(activation) : new ContinuousOnly(), kind);
            Assert.IsTrue(EffectRegistry.ApplyTraits(card, specs.Where(spec => EffectRegistry.IsTrigger(spec) || EffectRegistry.IsTrait(spec))), name + " does not build.");
            card.ActivationWindow = CardTrigger.ParseWindow(specs.Select(spec => spec.window).FirstOrDefault(w => !string.IsNullOrEmpty(w)));
            card.WindowSeat = specs.Select(spec => spec.windowSeat).FirstOrDefault(w => !string.IsNullOrEmpty(w));
            card.Continuous = card.IsFieldSpell;
            return card;
        }

        private static void Choose(DuelEngine engine, params Card[] cards)
        {
            var offered = engine.PendingPrompt.Cards.ToList();
            engine.AnswerCards(cards.Select(c => offered.IndexOf(c)).ToArray());
        }

        // ---------- Iron Harrier ----------

        [Test]
        public void IronHarrier_Gets100AtkForEachMonsterInYourGraveyard()
        {
            var ghoul = Monster("Iron Harrier", 1600, 1300, "Zombie", IronHarrier);
            var dead1 = Monster("Dead 1", 1000);
            var dead2 = Monster("Dead 2", 1000);
            var foeDead = Monster("Foe's dead monster", 1000);
            var spell = Spell("A spell", CardKind.Spell, new EffectSpec { block = "DrawOne" });
            var engine = OneVsOne(new[] { ghoul, dead1, dead2, spell }, new[] { foeDead });
            ToMonsterZone(engine, ghoul);
            Assert.AreEqual(1600, ghoul.Attack);

            engine.MoveCard(dead1, Zone.Graveyard);
            engine.MoveCard(dead2, Zone.Graveyard);
            engine.MoveCard(spell, Zone.Graveyard);
            engine.MoveCard(foeDead, Zone.Graveyard);

            Assert.AreEqual(1800, ghoul.Attack, "Two monsters in your own Graveyard; a Spell and the opponent's monster do not count.");
            Assert.AreEqual(1300, ghoul.Defense, "Only its ATK changes.");
        }

        [Test]
        public void IronHarrier_InTag_CountsBothTeammatesGraveyards()
        {
            var ghoul = Monster("Iron Harrier", 1600, 1300, "Zombie", IronHarrier);
            var mine = Monster("Mine", 1000);
            var mates = Monster("Teammate's", 1000);
            var engine = TwoVsTwo(new[] { ghoul, mine }, new[] { mates }, new Card[0], new Card[0]);
            ToMonsterZone(engine, ghoul);
            engine.MoveCard(mine, Zone.Graveyard);
            engine.MoveCard(mates, Zone.Graveyard);

            Assert.AreEqual(1800, ghoul.Attack, "'Your' Graveyard = the team's (Docs/rules.md D9).");
        }

        // ---------- Ashen Harrier ----------

        [Test]
        public void AshenHarrier_IsAQuickPlaySpell_700AtkUntilTheEndOfTheTurn_EvenInTheBattlePhase()
        {
            var rush = Spell("Ashen Harrier", CardKind.QuickSpell, AshenHarrier);
            var monster = Monster("Monster", 1500);
            var engine = OneVsOne(new[] { rush, monster }, new Card[0]);
            ToMonsterZone(engine, monster);
            ToHand(engine, rush);
            NextTurn(engine);
            NextTurn(engine, Phase.Battle);   // turn 3: Player 1's Battle Phase

            Assert.IsNull(engine.CheckActivate(rush), "A Quick-Play Spell may be played in the Battle Phase of your turn.");
            engine.Activate(rush);
            Choose(engine, monster);

            Assert.AreEqual(2200, monster.Attack);
            EndTurn(engine);
            Assert.AreEqual(1500, monster.Attack);
        }

        // ---------- Willow Lantern ----------

        [Test]
        public void WillowLantern_Gives500Atk_AndWhenItLeavesTheFieldTheOpponentTakes500()
        {
            var pendant = Spell("Willow Lantern", CardKind.Spell, WillowLantern);
            var monster = Monster("Monster", 1500);
            var engine = OneVsOne(new[] { pendant, monster }, new Card[0]);
            ToMonsterZone(engine, monster);
            ToHand(engine, pendant);
            engine.Activate(pendant);
            Choose(engine, monster);
            Assert.AreEqual(2000, monster.Attack);

            engine.DebugDestroy(monster);   // the monster goes: the Equip Card is destroyed with it

            Assert.AreEqual(Zone.Graveyard, pendant.Zone);
            Assert.AreEqual(8000 - 500, engine.Teams[1].LifePoints, "'When this card is sent from the field to the Graveyard': 500 to the opponent.");
            Assert.AreEqual(8000, engine.Teams[0].LifePoints);
        }

        // ---------- Ivory Wisp ----------

        [Test]
        public void IvoryWisp_Gives800PerFaceUpMonsterYouControl_ItselfIncluded()
        {
            var united = Spell("Ivory Wisp", CardKind.Spell, IvoryWisp);
            var equipped = Monster("Equipped", 1000, 1000);
            var other = Monster("Other", 1000);
            var faceDown = Monster("Face-down", 1000);
            var foe = Monster("Foe", 1000);
            var engine = OneVsOne(new[] { united, equipped, other, faceDown }, new[] { foe });
            ToMonsterZone(engine, equipped);
            ToMonsterZone(engine, other);
            ToMonsterZone(engine, faceDown, Position.FaceDownDefense);
            ToMonsterZone(engine, foe);
            ToHand(engine, united);

            engine.Activate(united);
            Choose(engine, equipped);

            Assert.AreEqual(1000 + 2 * 800, equipped.Attack, "Two face-up monsters of yours (the equipped one too); the face-down one and the foe's do not count.");
            Assert.AreEqual(1000 + 2 * 800, equipped.Defense);
            engine.DebugDestroy(other);
            Assert.AreEqual(1000 + 800, equipped.Attack, "It follows the number of monsters.");
        }

        [Test]
        public void IvoryWisp_InTag_CountsTheTeamsMonsters()
        {
            var united = Spell("Ivory Wisp", CardKind.Spell, IvoryWisp);
            var equipped = Monster("Equipped", 1000);
            var mate = Monster("Teammate's", 1000);
            var engine = TwoVsTwo(new[] { united, equipped }, new[] { mate }, new Card[0], new Card[0]);
            ToMonsterZone(engine, equipped);
            ToMonsterZone(engine, mate);
            ToHand(engine, united);

            engine.Activate(united);
            Choose(engine, equipped);

            Assert.AreEqual(1000 + 1600, equipped.Attack, "\"You control\" = your monsters and your teammate's (Jad, 2026-11-21).");
        }

        // ---------- Iron Badger ----------

        [Test]
        public void IronBadger_FiendsAndSpellcastersGet200_FairiesLose200_BothSides_OthersNot()
        {
            var ironBadger = Spell("Iron Badger", CardKind.Spell, IronBadger);
            var fiend = Monster("Fiend", 1000, 1000, "Fiend");
            var caster = Monster("Spellcaster", 1000, 1000, "Spellcaster");
            var fairy = Monster("Fairy", 1000, 1000, "Fairy");
            var warrior = Monster("Warrior", 1000, 1000, "Warrior");
            var foeFiend = Monster("Foe's Fiend", 1000, 1000, "Fiend");
            var engine = OneVsOne(new[] { ironBadger, fiend, caster, fairy, warrior }, new[] { foeFiend });
            foreach (var m in new[] { fiend, caster, fairy, warrior, foeFiend }) ToMonsterZone(engine, m);
            ToHand(engine, ironBadger);

            engine.Activate(ironBadger);

            Assert.AreEqual(1200, fiend.Attack);
            Assert.AreEqual(1200, fiend.Defense);
            Assert.AreEqual(1200, caster.Attack);
            Assert.AreEqual(800, fairy.Attack);
            Assert.AreEqual(800, fairy.Defense);
            Assert.AreEqual(1000, warrior.Attack, "Other types are not affected.");
            Assert.AreEqual(1200, foeFiend.Attack, "'All ... monsters': the opponent's too.");
        }

        // ---------- Jade Warden ----------

        [Test]
        public void JadeWarden_Gives500DefUntilTheEndOfTheTurn_InTheAttackWindow()
        {
            var walls = Spell("Jade Warden", CardKind.Trap, JadeWarden);
            var defender = Monster("Defender", 500, 1000);
            var attacker = Monster("Attacker", 1400);
            var engine = OneVsOne(new[] { walls, defender }, new[] { attacker });
            ToSpellTrapZone(engine, walls, faceUp: false);
            ToMonsterZone(engine, defender, Position.FaceUpDefense);
            ToMonsterZone(engine, attacker);

            NextTurn(engine, Phase.Battle);
            engine.Attack(attacker, defender);
            Choose(engine, walls);
            Choose(engine, defender);

            Assert.AreEqual(1500, defender.Defense);
            Assert.AreEqual(Zone.MonsterZone, defender.Zone, "1400 ATK does not beat 1500 DEF.");
            Assert.AreEqual(8000 - 100, engine.Teams[1].LifePoints, "The attacker's player takes the difference.");
            EndTurn(engine);
            Assert.AreEqual(1000, defender.Defense, "Only for this turn.");
        }

        // ---------- Ashen Badger ----------

        [Test]
        public void AshenBadger_NoDamageFromTheOpponentsMonstersThisTurn_AlsoForTheNextAttack()
        {
            var ashenBadger = Spell("Ashen Badger", CardKind.Trap, AshenBadger);
            var defender = Monster("Defender", 1000);
            var attacker1 = Monster("Attacker 1", 2000);
            var attacker2 = Monster("Attacker 2", 1800);
            var engine = OneVsOne(new[] { ashenBadger, defender }, new[] { attacker1, attacker2 });
            ToSpellTrapZone(engine, ashenBadger, faceUp: false);
            ToMonsterZone(engine, defender);
            ToMonsterZone(engine, attacker1);
            ToMonsterZone(engine, attacker2);

            NextTurn(engine, Phase.Battle);
            engine.Attack(attacker1, defender);
            Choose(engine, ashenBadger);

            Assert.AreEqual(8000, engine.Teams[0].LifePoints, "The 1000 damage was decreased to 0.");
            Assert.AreEqual(Zone.Graveyard, defender.Zone, "The monster is still destroyed: only the damage is stopped.");
            engine.DirectAttack(attacker2);
            Assert.IsNull(engine.PendingPrompt);
            Assert.AreEqual(8000, engine.Teams[0].LifePoints, "Also a direct attack, in the same turn.");
        }

        [Test]
        public void AshenBadger_EndsWithTheTurn()
        {
            var ashenBadger = Spell("Ashen Badger", CardKind.Trap, AshenBadger);
            var attacker = Monster("Attacker", 2000);
            var engine = OneVsOne(new[] { ashenBadger }, new[] { attacker });
            ToSpellTrapZone(engine, ashenBadger, faceUp: false);
            ToMonsterZone(engine, attacker);
            NextTurn(engine, Phase.Battle);
            engine.DirectAttack(attacker);
            Choose(engine, ashenBadger);
            Assert.AreEqual(8000, engine.Teams[0].LifePoints);

            EndTurn(engine);
            EndTurn(engine);   // turn 4: Player 2 attacks again
            GoTo(engine, Phase.Battle);
            engine.DirectAttack(attacker);

            Assert.AreEqual(6000, engine.Teams[0].LifePoints, "The next turn the damage is normal.");
        }
    }
}

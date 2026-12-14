using System;
using System.Collections.Generic;
using System.Linq;

namespace DuelChaos.Engine
{
    // Turns the "effects" settings of a card (cards.json) into engine objects. One building block (class) serves many cards;
    // the settings say which card does what. A block name that is not listed here is unknown: Create returns null and the caller
    // keeps whatever it used before (the generic stand-in effects).
    public static class EffectRegistry
    {
        // The effect of a spell or trap: its blocks run in order. null when a block is unknown or the list is empty.
        public static IEffect Create(IEnumerable<EffectSpec> specs)
        {
            var parts = new List<IEffect>();
            foreach (var spec in specs)
            {
                var part = CreateBlock(spec);
                if (part == null) return null;   // one unknown block: the whole card stays a stand-in rather than half working
                parts.Add(part);
            }
            if (parts.Count == 0) return null;
            IEffect effect = parts.Count == 1 ? parts[0] : new CompositeEffect(parts);

            // A cost written on the card's effects wraps the whole thing: it is paid once, before the activation.
            var costed = specs.FirstOrDefault(spec => spec.costLife > 0 || spec.costDiscard > 0 || spec.costTribute > 0 || spec.costHalfLife || spec.costTributeSelf);
            if (costed != null) effect = new CostedEffect(effect, costed.costLife, costed.costDiscard, costed.costTribute, costed.costHalfLife, costed.costTributeSelf);
            return specs.Any(spec => spec.oncePerTurn) ? new OncePerTurnEffect(effect) : effect;   // Jade Wisp
        }

        private static IEffect CreateBlock(EffectSpec spec)
        {
            switch (spec.block)
            {
                case "ChangeLife": return new ChangeLife(spec);
                case "DrawCards": return new DrawCards(spec);
                case "DestroyMonsters": return new DestroyMonsters(spec);
                case "DestroySpellTrap": return new DestroySpellTrap(spec);
                case "ChangeMonsterPosition": return new ChangeMonsterPosition(spec);
                case "RefreshHands": return new RefreshHands(spec);
                case "DiscardMonsters": return new DiscardMonsters(spec);
                case "SearchDeck": return new SearchDeck(spec);
                case "SummonFromGraveyard": return new SummonFromGraveyard(spec);
                case "ForceTribute": return new ForceTribute(spec);
                case "DiscardFromOpponent": return new DiscardFromOpponent(spec);
                case "SummonFromDeck": return new SummonFromDeck(spec);
                case "RevealFaceDown": return new RevealFaceDown(spec);
                case "Equip": return new Equip(spec);
                case "ReduceStats": return new ReduceStats(spec);
                case "TakeControl": return new TakeControl(spec);
                case "SwitchControl": return new SwitchControl();
                case "NegateAttack": return new NegateAttack();
                case "BoostAtk": return new BoostAtk(spec);
                case "NegateSpell": return new NegateSpell(spec);
                case "RevealOpponentMonsters": return new RevealOpponentMonsters(spec);
                case "SummonNamed": return new SummonNamed(spec);
                case "PayOrDestroy": return new PayOrDestroy(spec);
                case "PayToReturnToDeck": return new PayToReturnToDeck(spec);
                case "DestroySummoned": return new DestroySummoned(spec);
                case "ReturnToHand": return new ReturnToHand(spec);
                case "NegateAction": return new NegateAction(spec);
                case "NoBattleDamage": return new NoBattleDamage();
                case "StayForTurns": return new StayForTurns(spec);
                case "ActivateIfFoeLifeAtMost": return new ActivateIfFoeLifeAtMost(spec);
                case "ReviveWithLink": return new ReviveWithLink(spec);
                case "SwapAtkDef": return new SwapAtkDef();
                case "SkipDraw": return new SkipDraw(spec);
                case "ChooseOpponentSeat": return new ChooseOpponentSeat(spec);
                case "DiscardRandom": return new DiscardRandom();
                case "TakeFromGraveyard": return new TakeFromGraveyard(spec);
                case "SwitchTypeToDefense": return new SwitchTypeToDefense(spec);
                case "BoostMonsters": return new BoostMonsters(spec);
                case "MillDeck": return new MillDeck(spec);
                case "BoostSelf": return new BoostSelf(spec);
                case "ReduceSelf": return new ReduceSelf(spec);
                case "DoNothing": return new DoNothing();
                case "FusionSummon": return new FusionSummon();
                case "SummonFromExtraDeck": return new SummonFromExtraDeck(spec);
                case "RitualSummon": return new RitualSummon(spec);
                case "SummonToken": return new SummonToken(spec);
                case "SummonFromHand": return new SummonFromHand(spec);
                case "RequireFaceUp": return new RequireFaceUp(spec);
                case "RemoveForDamage": return new RemoveForDamage(spec);
                case "ForceDraw": return new ForceDraw(spec);
                case "SummonSameName": return new SummonSameName(spec);
                case "ReturnFromGraveyard": return new ReturnFromGraveyard(spec);
                case "DestroySelf": return new DestroySelf(spec);
                case "LookAtHand": return new LookAtHand(spec);
                case "RemoveFromGraveyards": return new RemoveFromGraveyards(spec);
                case "SummonNamedFromGraveyard": return new SummonNamedFromGraveyard(spec);   // Pale Warden
                default: return null;
            }
        }

        // Is there a building block (an effect or a trait) of this name?
        public static bool IsBlock(string block) => block != null && (Traits.ContainsKey(block) || CreateBlock(new EffectSpec { block = block, name = "" }) != null);

        public static bool IsTrigger(EffectSpec spec) => !string.IsNullOrEmpty(spec.trigger);

        // One row per trait: what the block sets on the card. IsTrait reads this table, so a block can not be a trait for the factory and an effect for ApplyTraits.
        // A new trait = one row here + its field on Card; the engine then reads that field.
        private static readonly Dictionary<string, Action<Card, EffectSpec>> Traits = new Dictionary<string, Action<Card, EffectSpec>>
        {
            ["StatPassive"] = (card, spec) => { card.SelfBonus = new StatBonus(spec); },
            ["DestroysEquips"] = (card, spec) => { card.DestroysEquips = true; },
            ["NegatesFlipEffects"] = (card, spec) => { card.NegatesFlipEffects = true; },   // Slate Keeper
            ["BlocksAttacks"] = (card, spec) => { card.BlocksOpponentAttacks = true; },   // Thorn Totem
            ["DoomsAttacker"] = (card, spec) => { card.DoomsAttackerTurns = spec.turns; card.DoomSparesType = spec.exceptType; },   // Jade Totem
            ["DismissSummoned"] = (card, spec) => { card.DismissesUpToLevel = spec.amount; },   // Slate Golem
            ["FieldAura"] = (card, spec) => { card.IsFieldSpell = true; card.Auras.Add(new Aura { Bonus = new StatBonus(spec), Attribute = spec.attribute, Position = spec.position, Types = string.IsNullOrEmpty(spec.monsterTypes) ? null : spec.monsterTypes.Split('|') }); },   // Crimson Wisp, a type-limited field aura, Iron Badger (two)
            ["ForcesFaceUp"] = (card, spec) => { card.ForcesFaceUp = true; },   // Crimson Sprite
            ["BlocksTributes"] = (card, spec) => { card.BlocksTributes = true; },   // Velvet Mantle
            ["BlocksStrongAttackers"] = (card, spec) => { card.BlocksAttackersWithAtk = spec.amount; },   // Slate Mantle
            ["DefenseAfterAttack"] = (card, spec) => { card.DefenseAfterAttack = true; },   // Azure Crane
            ["NegatesTraps"] = (card, spec) => { card.NegatesTraps = true; },   // Hollow Sprite
            ["NegatesSpells"] = (card, spec) => { card.NegatesSpells = true; },   // Crimson Golem
            ["BlocksAllAttacks"] = (card, spec) => { card.BlocksAllAttacks = true; },   // Umber Beacon
            ["FreeSummonWhenOutnumbered"] = (card, spec) => { card.FreeSummonWhenOutnumbered = true; },
            ["AttackNeedsTribute"] = (card, spec) => { card.AttackNeedsTribute = true; },
            ["AttacksFromDefense"] = (card, spec) => { card.AttacksFromDefense = true; },
            ["NoDirectAttack"] = (card, spec) => { card.NoDirectAttack = true; },   // Lunar Badger
            ["LocksAttackerNextTurn"] = (card, spec) => { card.LocksAttackerNextTurn = true; card.LocksAttackerExceptType = spec.exceptType; },   // Willow Herald
            ["ReturnsAttacker"] = (card, spec) => { card.ReturnsAttacker = true; },   // Brass Badger
            ["BanishesInBattle"] = (card, spec) => { card.BanishesInBattle = true; },   // Lunar Herald
            ["BattleBonus"] = (card, spec) => { card.BattleBonus = new BattleBonusRule(spec.atk, spec.def, spec.monsterType, spec.attribute, spec.mode == "attacking"); },
            ["FusionMonster"] = (card, spec) => { card.IsFusionMonster = true; card.FusionMaterials = spec.name.Split('|'); },
            ["RitualMonster"] = (card, spec) => { card.IsRitualMonster = true; },
            ["SpecialSummonProcedure"] = (card, spec) => { card.Procedure = new SummonProcedure(spec); },   // see DuelEngine.Procedures.cs
            ["SummonOnlyBy"] = (card, spec) => { card.SummonOnlyBy = spec.name; },   // Night Golem
            ["AttackCost"] = (card, spec) => { card.AttackCostLife = spec.amount; },   // Ivory Warden
            ["PiercingAttacker"] = (card, spec) => { card.PiercesSelf = true; },   // Copper Mantle
            ["ReturnsToHandAtEnd"] = (card, spec) => { card.ReturnsToHandAtEnd = true; },   // Hollow Wisp
            ["LastingRule"] = (card, spec) => { card.RuleName = spec.mode; card.RuleType = spec.monsterType; card.RuleAmount = spec.amount; },   // see DuelEngine.RuleCard
            ["ContinuousAura"] = (card, spec) => { card.Auras.Add(new Aura { Bonus = new StatBonus(spec), Attribute = spec.attribute, Position = spec.position, SameName = spec.sameName, Side = spec.side, Condition = spec.mode, OnlyIfFlipped = spec.mode2 == "ifFlipped", Types = string.IsNullOrEmpty(spec.monsterTypes) ? null : spec.monsterTypes.Split('|') }); },   // Quiet Warden, Gilded Lantern: like a Field Spell's aura, but the card stays in a Spell & Trap Zone
            ["BlocksHighLevelAttackers"] = (card, spec) => { card.BlocksAttackersOfLevel = spec.amount; },   // Dusk Golem
            ["RevealHand"] = (card, spec) => { card.RevealMode = spec.mode; },   // Night Warden ("bell"), Ivory Totem ("eye"), Umber Keeper ("respect")
            ["FusionSubstitute"] = (card, spec) => { card.IsFusionSubstitute = true; },   // Thorn Lantern...: it can stand for 1 Fusion Material (FusionPlan)
            ["CannotBeNegated"] = (card, spec) => { card.CannotBeNegated = true; },   // unnegatable card
            ["DestroysBattlers"] = (card, spec) => { card.BattleKillType = spec.monsterType; },   // Stone Totem
            ["UnaffectedBySpells"] = (card, spec) => { card.UnaffectedBySpellsWith = spec.name; },   // Hollow Herald, Copper Wisp: with Cobalt Wisp
            ["ShieldsFromTargets"] = (card, spec) => { card.ShieldedTypeFromTargets = spec.monsterType; },   // Slate Sprite
            ["Unattackable"] = (card, spec) => { card.UnattackableWith = spec.name; },   // Copper Wisp: with Cobalt Wisp
            ["QuickEffect"] = (card, spec) => { card.QuickEffect = true; },   // Silver Mantle: a monster effect of Spell Speed 2 that may answer a chain link
            ["DirectAttack"] = (card, spec) => { card.CanAttackDirectly = true; },
            ["Reusable"] = (card, spec) => { card.ReusableEffect = true; },   // Stone Harrier, Azure Wisp
            ["DirectAttackIfOnlyAttributes"] = (card, spec) => { card.DirectAttackAttributes = spec.attribute; },   // Cinder Lantern
            ["AttacksPerTurn"] = (card, spec) => { card.AttacksPerTurn = spec.amount; },
        };

        public static bool IsTrait(EffectSpec spec) => IsTrigger(spec) || (spec.block != null && Traits.ContainsKey(spec.block));

        // Permanent properties of a card ("may attack directly", "attacks twice", a stat bonus of its own) and its triggered effects
        // ("FLIP: ...", "in your Standby Phase..."): not effects that are activated.
        // The settings that are not traits are effects: the factory builds them with Create. Returns false for a setting that is neither.
        public static bool ApplyTraits(Card card, IEnumerable<EffectSpec> specs)
        {
            bool all = true;
            foreach (var spec in specs)
            {
                if (IsTrigger(spec))
                {
                    var when = CardTrigger.Parse(spec.trigger);
                    var effect = CreateBlock(spec);
                    if (when == null || effect == null) all = false;
                    else card.Triggers.Add(new CardTrigger(when.Value, effect) { OnlyAttackPosition = spec.onlyAttackPosition, OnlyDefensePosition = spec.onlyDefensePosition, OnlySelf = spec.onlySelf, OncePerTurn = spec.oncePerTurn });
                    continue;
                }
                if (spec.block != null && Traits.TryGetValue(spec.block, out var apply)) apply(card, spec);
                else if (CreateBlock(spec) == null) all = false;
            }
            return all;
        }
    }
}

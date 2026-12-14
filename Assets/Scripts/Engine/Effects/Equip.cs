using System.Collections.Generic;
using System.Linq;

namespace DuelChaos.Engine
{
    // An Equip Spell: attach it to a face-up monster (yours or the opponent's). The monster gets the bonus of the card (see StatBonus).
    // The Equip Card is destroyed when the monster leaves the field (DuelEngine.AfterMove) and goes to the Graveyard when it can not be attached.
    // Settings: monsterType (only monsters of this type can be chosen), attribute (only this attribute), exceptType (NOT this type: Stone Crane, Brass Keeper),
    // name (only the monster with this name: Cobalt Warden / Ashen Golem), mode "noAttack" (the equipped monster cannot attack), and the bonus settings of StatBonus
    // (atk, def, per, atkPerCounter).
    public class Equip : IEffect, ITargeting
    {
        private readonly EffectSpec spec;
        private readonly StatBonus bonus;
        public Equip(EffectSpec spec) { this.spec = spec; bonus = new StatBonus(spec); }

        public string CheckActivate(DuelEngine engine, Card card) =>
            Targets(engine, card).Count > 0 ? null : "There is no monster to equip.";

        public List<Card> TargetCandidates(DuelEngine engine, Card card) => Targets(engine, card);

        public IEnumerator<Prompt> Resolve(DuelEngine engine, Card card)
        {
            if (card.Zone != Zone.SpellTrapZone) yield break;   // it was destroyed in response (Silver Beacon) before it could be attached
            var targets = Targets(engine, card);
            if (targets.Count == 0) yield break;   // the target is gone: nothing happens (Docs/rules.md 12.5), the card goes to the Graveyard

            // The player always chooses, even when only one card fits (Docs/rules.md).
            var prompt = Prompt.ChooseCards(card.Seat, $"Choose the monster to equip with {card}.", targets, 1, 1);
            yield return prompt;
            var target = prompt.ChosenCards[0];
            if (engine.IsUnaffectedBy(target, card)) { engine.Affected(card, target, AffectKind.Stopped); yield break; }   // Hollow Herald: the Equip Card is not attached and goes to the Graveyard

            card.EquippedTo = target;
            card.EquipCandidates = () => Targets(engine, card);
            card.EquipBonus = bonus;
            if (spec.mode == "choice")   // Ashen Lantern: +700 to ATK or to DEF, chosen once and kept
            {
                var which = Prompt.ChooseOption(card.Seat, $"{card}: raise the ATK or the DEF of {target}?", "ATK", "DEF");
                yield return which;
                card.EquipBonus = new StatBonus(which.ChosenOption == 0 ? new EffectSpec { atk = spec.amount } : new EffectSpec { def = spec.amount });
            }
            if (spec.mode == "drawAttacks") { target.AttractsAttacks = true; card.AttractsFromEquip = true; }   // Azure Keeper
            if (spec.mode == "overrideType") { target.TypeOverride = spec.mode2; target.OverrideSource = card; }   // Pale Herald
            if (spec.mode == "chooseAttribute")   // Dusk Harrier
            {
                var which = Prompt.ChooseOption(card.Seat, $"{card}: choose the Attribute of {target}.", "LIGHT", "DARK", "EARTH", "WATER", "FIRE", "WIND");
                yield return which;
                target.AttributeOverride = which.Options[which.ChosenOption];
                target.OverrideSource = card;
            }
            card.EquipMonsterType = spec.monsterType;
            target.Equips.Add(card);
            engine.Affected(card, target, AffectKind.Equipped, bonus.Atk(card));
            if (spec.mode == "ekibyo") MarkWithEkibyo(engine, card, target);
            if (spec.mode == "piercing") card.GivesPiercing = true;   // Cinder Crane: see DuelEngine.Battle
            if (spec.mode == "noAttack") card.EquipPreventsAttack = true;
            if (spec.mode == "halfTargetAtk") card.AddsHalfTargetAtk = true;   // Amber Beacon
            engine.QueueEquipWindow(card);   // Iron Lantern   // Brass Keeper, Willow Mantle
            if (target.DestroysEquips)   // Silver Crane: any Equip Card is destroyed at once
                engine.MoveCard(card, Zone.Graveyard, MoveCause.Destroyed);
        }

        // Velvet Herald: the monster cannot attack and is destroyed at the end of the 2nd turn of its controller's team (the activation turn does not
        // count, Jad 2026-10-15; the whole team's turns count, Docs/rules.md D7); the Equip Card then goes back to its owner's hand.
        // It uses the countdown of Jade Totem's mark (a monster that is already marked keeps its earlier one).
        private void MarkWithEkibyo(DuelEngine engine, Card equip, Card monster)
        {
            equip.EquipPreventsAttack = true;
            equip.ReturnsToHandAtDoom = true;
            if (monster.IsDoomed) return;
            monster.Doom = new DoomMark(spec.turns, equip, monster.Seat.Team, engine.TurnNumber);
        }

        // Does the monster fit what the Equip Card is for (only a Fiend, or anything but a Machine, for example)?
        private bool Fits(Card m) =>
            (string.IsNullOrEmpty(spec.monsterType) || m.MonsterType == spec.monsterType)
            && (string.IsNullOrEmpty(spec.attribute) || string.Equals(m.Attribute, spec.attribute, System.StringComparison.OrdinalIgnoreCase))
            && (string.IsNullOrEmpty(spec.exceptType) || m.MonsterType != spec.exceptType)
            && (string.IsNullOrEmpty(spec.name) || m.Name == spec.name);

        // (side "you": only the monsters of your team, Azure Keeper goes only on a monster on your side)
        private List<Card> Targets(DuelEngine engine, Card card) =>
            engine.Targetable((spec.side == "you" ? card.Seat.Team.Monsters : engine.Teams.SelectMany(team => team.Monsters))
                .Where(m => m.IsFaceUp && Fits(m))
                .ToList());
    }
}

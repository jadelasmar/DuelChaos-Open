using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace DuelChaos.Engine
{
    // Everything that is wrong with a card file, one line each (empty = the file is good). A card that passes here plays as its settings say.
    public static class CardValidator
    {
        private static readonly string[] Attributes = { "LIGHT", "DARK", "EARTH", "WATER", "FIRE", "WIND" };
        private static readonly string[] MonsterKinds = { "Normal", "Effect", "Fusion", "Ritual" };
        private static readonly string[] SpellTypes = { "Spell (Normal)", "Spell (Quick-Play)", "Spell (Continuous)", "Spell (Equip)", "Spell (Field)", "Spell (Ritual)" };
        private static readonly string[] TrapTypes = { "Trap (Normal)", "Trap (Counter)", "Trap (Continuous)" };
        private static readonly Regex Code = new Regex("^[A-Za-z0-9_-]{1,16}$");

        public static List<string> Validate(IReadOnlyList<CardData> cards)
        {
            var problems = new List<string>();
            var codes = new HashSet<string>();
            var names = new HashSet<string>();
            var allNames = new HashSet<string>(cards.Select(c => c.name));
            foreach (var card in cards)
            {
                void Report(string what) => problems.Add($"{card.image_code}: {what}");
                if (!Code.IsMatch(card.image_code ?? "")) Report("image_code must be 1 to 16 letters, digits, - or _");
                else if (!codes.Add(card.image_code)) Report("image_code is used twice");
                if (string.IsNullOrWhiteSpace(card.name)) Report("the name is empty");
                else if (!names.Add(card.name)) Report($"the name \"{card.name}\" is used twice");
                if (string.IsNullOrWhiteSpace(card.description)) Report("the description is empty");

                var stats = card.stats;
                if (stats == null) { Report("stats are missing"); continue; }
                var effects = card.effects ?? new EffectSpec[0];
                if (stats.category == "Monster")
                {
                    if (!Attributes.Contains(stats.attribute)) Report($"attribute \"{stats.attribute}\" is not one of {string.Join(", ", Attributes)}");
                    if (stats.level < 1 || stats.level > 12) Report("level must be 1 to 12");
                    if (stats.atk < 0 || stats.def < 0) Report("atk and def must not be negative");
                    if (string.IsNullOrWhiteSpace(stats.monster_type)) Report("monster_type is empty");
                    if (!MonsterKinds.Contains(stats.monster_kind)) Report($"monster_kind \"{stats.monster_kind}\" is not one of {string.Join(", ", MonsterKinds)}");
                    if (stats.monster_kind == "Normal" && effects.Length > 0) Report("a Normal monster has no effects");
                    if (stats.monster_kind != "Normal" && effects.Length == 0) Report("it has no effect");
                }
                else if (stats.category == "Spell" || stats.category == "Trap")
                {
                    var types = stats.category == "Trap" ? TrapTypes : SpellTypes;
                    if (!types.Contains(stats.card_type)) { Report($"card_type \"{stats.card_type}\" is not one of {string.Join(", ", types)}"); continue; }
                    if (effects.Length == 0) Report("it has no effect");
                }
                else { Report($"category \"{stats.category}\" is not Monster, Spell or Trap"); continue; }

                bool wordsFine = true;
                foreach (var spec in effects)
                {
                    if (!string.IsNullOrEmpty(spec.trigger) && CardTrigger.Parse(spec.trigger) == null) { Report($"unknown trigger \"{spec.trigger}\""); wordsFine = false; }
                    if (!string.IsNullOrEmpty(spec.window) && CardTrigger.ParseWindow(spec.window) == null) { Report($"unknown window \"{spec.window}\""); wordsFine = false; }
                    if (!EffectRegistry.IsBlock(spec.block)) { Report($"unknown block \"{spec.block}\""); wordsFine = false; }
                    if (spec.block == "FusionMonster")
                        foreach (var material in (spec.name ?? "").Split('|').Where(m => !allNames.Contains(m)))
                            Report($"fusion material \"{material}\" is no card of the file");
                }
                if (stats.monster_kind == "Fusion" && effects.All(e => e.block != "FusionMonster")) Report("a Fusion monster needs the FusionMonster block");
                if (stats.card_type == "Spell (Field)" && effects.All(e => e.block != "FieldAura")) Report("a Field Spell needs the FieldAura block");
                if (stats.card_type == "Spell (Equip)" && effects.All(e => e.block != "Equip" && e.block != "ReviveWithLink")) Report("an Equip Spell needs the Equip block");
                bool nothingElseWrong = problems.All(p => !p.StartsWith(card.image_code + ":"));
                if (wordsFine && nothingElseWrong && CardBuilder.FromData(card).EffectStatus == EffectStatus.NotBuilt) Report("the effect could not be built from its settings");
            }
            return problems;
        }
    }
}

using System.Linq;

namespace DuelChaos.Engine
{
    // Builds an engine card from its data: a card is data only. The subtype comes from card_type, everything it does from its "effects" settings
    // (EffectRegistry). A card whose settings name something that is not built gets EffectStatus.NotBuilt: it is not in the game (CardValidator says why).
    public static class CardBuilder
    {
        public static Card FromData(CardData data)
        {
            var stats = data.stats;
            var all = data.effects ?? new EffectSpec[0];
            var card = stats.category == "Monster" ? Monster(data, all) : SpellOrTrap(data, all);
            card.Code = data.image_code;
            card.HasFlipEffect = all.Any(spec => spec.trigger == "flip");
            return card;
        }

        private static Card Monster(CardData data, EffectSpec[] all)
        {
            var stats = data.stats;
            var card = new Card(data.name, stats.level, stats.atk, stats.def) { MonsterType = stats.monster_type, Attribute = stats.attribute, IsEffectMonster = stats.monster_kind == "Effect" };
            bool built = all.Length > 0 && EffectRegistry.ApplyTraits(card, all);
            if (built)
            {
                // The settings that are not permanent traits are the monster's own (ignition) effect.
                var own = all.Where(spec => !EffectRegistry.IsTrait(spec)).ToList();
                if (own.Count > 0)
                {
                    card.Effect = EffectRegistry.Create(own);
                    built = card.Effect != null;
                    if (built) SetWindow(card, own.ToArray());
                }
            }
            card.EffectStatus = built ? EffectStatus.Real : stats.monster_kind == "Normal" && all.Length == 0 ? EffectStatus.None : EffectStatus.NotBuilt;
            return card;
        }

        private static Card SpellOrTrap(CardData data, EffectSpec[] all)
        {
            var stats = data.stats;
            var kind = stats.category == "Trap"
                ? stats.card_type == "Trap (Counter)" ? CardKind.CounterTrap : CardKind.Trap
                : stats.card_type == "Spell (Quick-Play)" ? CardKind.QuickSpell : CardKind.Spell;

            // Settings with a "trigger" are not part of the activation: a Continuous card may have only those.
            var activation = all.Where(spec => !EffectRegistry.IsTrigger(spec) && !EffectRegistry.IsTrait(spec)).ToList();
            IEffect effect = activation.Count > 0 ? EffectRegistry.Create(activation) : all.Length > 0 ? new ContinuousOnly() : null;
            var card = new Card(data.name, effect ?? new DoNothing(), kind);
            bool built = effect != null && EffectRegistry.ApplyTraits(card, all.Where(spec => EffectRegistry.IsTrigger(spec) || EffectRegistry.IsTrait(spec)));
            if (built) SetWindow(card, all);

            // A card with a window is a one-time card. A card that stays for a number of turns, a Field Spell and an aura stay on the field.
            bool stays = stats.card_type.Contains("Continuous") || all.Any(spec => spec.turns > 0) || card.IsFieldSpell || card.Auras.Count > 0;
            card.Continuous = built && card.ActivationWindow == null && kind != CardKind.QuickSpell && stays;
            card.EffectStatus = built ? EffectStatus.Real : EffectStatus.NotBuilt;
            return card;
        }

        private static void SetWindow(Card card, EffectSpec[] specs)
        {
            var window = CardTrigger.ParseWindow(specs.Select(spec => spec.window).FirstOrDefault(w => !string.IsNullOrEmpty(w)));
            if (window == null) return;
            card.ActivationWindow = window;
            card.WindowSeat = specs.Select(spec => spec.windowSeat).FirstOrDefault(w => !string.IsNullOrEmpty(w));
            card.AlsoInChain = specs.Any(spec => spec.alsoInChain);   // it may also answer a link of a chain
        }
    }
}

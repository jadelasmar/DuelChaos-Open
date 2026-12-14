using DuelChaos.Engine;

namespace DuelChaos.View
{
    // What would happen if the attacker hit this monster and nobody reacted: the battle rules of Docs/rules.md
    // ([RB p.42-43]) applied to the ATK / DEF shown right now (Equip and other bonuses included). View only: it changes nothing,
    // and a card the opponent still holds (a Trap) can change the real result.
    public enum BattleOutcome { Win, Draw, Lose, Unknown }

    public readonly struct BattleForecast
    {
        public readonly BattleOutcome Outcome;
        public readonly string Short;   // the tag over the card on the board ("WIN · 700")
        public readonly string Long;    // the sentence in the card viewer

        private BattleForecast(BattleOutcome outcome, string shortText, string longText)
        {
            Outcome = outcome;
            Short = shortText;
            Long = longText;
        }

        public static BattleForecast Of(Card attacker, Card target)
        {
            // A face-down monster's DEF is hidden from the attacker: showing a colour would give it away.
            if (!target.IsFaceUp)
                return new BattleForecast(BattleOutcome.Unknown, "?", "Face-down: its DEF is hidden, so the result is unknown.");

            int atk = attacker.Attack;
            if (target.Position == Position.FaceUpAttack)
            {
                int other = target.Attack;
                if (atk > other) return new BattleForecast(BattleOutcome.Win, $"WIN · {atk - other}", $"Destroys it · {atk - other} damage to your opponent.");
                if (atk < other) return new BattleForecast(BattleOutcome.Lose, $"LOSE · {other - atk}", $"Your monster is destroyed · you take {other - atk} damage.");
                return atk == 0
                    ? new BattleForecast(BattleOutcome.Draw, "DRAW", "Both have 0 ATK: nothing is destroyed, no damage.")   // [RB p.50]
                    : new BattleForecast(BattleOutcome.Draw, "BOTH DIE", "Same ATK: both monsters are destroyed, no damage.");
            }

            // Defense Position: the defender's DEF; the attacker is never destroyed and only its own side can take damage.
            int def = target.Defense;
            if (atk > def) return new BattleForecast(BattleOutcome.Win, "WIN", "Destroys it · no damage (it is in Defense Position).");
            if (atk < def) return new BattleForecast(BattleOutcome.Lose, $"LOSE · {def - atk}", $"Nothing is destroyed · you take {def - atk} damage.");
            return new BattleForecast(BattleOutcome.Draw, "DRAW", "Same as its DEF: nothing is destroyed, no damage.");
        }
    }
}

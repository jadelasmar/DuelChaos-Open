namespace DuelChaos.Engine
{
    // The names a card's "LastingRule" setting (cards.json, mode) can have: Card.RuleName and DuelEngine.RuleCard compare against these, so a typo is a compile error.
    // A new lasting rule = one constant here + the cards.json entry + the engine check (see DuelEngine.LastingRules.cs).
    public static class RuleNames
    {
        public const string GraveyardToBanished = "graveyardToBanished";
        public const string ControllerCannotSummon = "controllerCannotSummon";
        public const string KeepInDefense = "keepInDefense";
        public const string NegatesEquips = "negatesEquips";
        public const string NegatesOtherTraps = "negatesOtherTraps";
        public const string NoAttackOnSummonTurn = "noAttackOnSummonTurn";
        public const string NoGraveyardBanish = "noGraveyardBanish";
        public const string NoHandLimit = "noHandLimit";
        public const string NoSpecialSummons = "noSpecialSummons";
        public const string NoSummons = "noSummons";
        public const string OneAttacker = "oneAttacker";
        public const string OpposingTypeCannotAttack = "opposingTypeCannotAttack";
        public const string SetFirst = "setFirst";
        public const string PayPerAttack = "payPerAttack";
        public const string TypeCannotAttackAny = "typeCannotAttackAny";
    }
}

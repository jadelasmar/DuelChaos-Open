namespace DuelChaos.Engine
{
    // How a monster that "can only be Special Summoned by ..." comes to the field from the hand (Card.Procedure, built from the trait "SpecialSummonProcedure").
    //   mode "tribute":      offer one monster of each name in Names (separated by "|" in cards.json) from your side of the field (and your hand when FromHand).
    //   mode "banish":       remove Count monsters of the Attribute / Type from your Graveyards from play.
    //   mode "equipTribute": summoned from the Deck by offering Names[0] while it is equipped with Names[1] (the Equip Card offers the action).
    public class SummonProcedure
    {
        public string Mode;
        public string[] Names;
        public int Count;
        public string Attribute;
        public string MonsterType;
        public bool FromHand;

        public SummonProcedure(EffectSpec spec)
        {
            Mode = spec.mode;
            Names = string.IsNullOrEmpty(spec.name) ? new string[0] : spec.name.Split('|');
            Count = spec.count;
            Attribute = spec.attribute;
            MonsterType = spec.monsterType;
            FromHand = spec.fromHand;
        }
    }
}

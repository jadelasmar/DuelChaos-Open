namespace DuelChaos.Engine
{
    // An ATK / DEF bonus built from the settings of a card (cards.json). Used for Iron Beacon (a bonus the monster gives itself) and for the Equip Cards.
    // Settings: atk, def (the bonus; for "per" cards it is the bonus for each unit), per ("cardsInHand": every card in the controller's hand;
    // "spellTrapOnYourSide": every Spell / Trap Card in the Spell & Trap Zones and Field Zones of the controller's team, face-down ones and the card itself included;
    // "foeDragons": every face-up Dragon on the opponent's side of the field and every Dragon in their Graveyard: Dusk Warden),
    // atkPerCounter (added for every Counter on the source card: Mossy Totem loses 200 ATK in each of its Standby Phases).
    // per "originalAtkByLife" (Ivory Mantle, Equip only): the equipped monster's original ATK is doubled while its controller's team has fewer life points
    // than the opponent, halved while it has more, and unchanged when they are equal (Jad, 2026-10-15).
    public class StatBonus : IStatBonus
    {
        private readonly EffectSpec spec;
        private readonly string[] names;   // spec.name split once ("Ashen Herald|Lunar Mantle"): the bonus is read every frame, nothing may be allocated then
        public StatBonus(EffectSpec spec) { this.spec = spec; names = string.IsNullOrEmpty(spec.name) ? new string[0] : spec.name.Split('|'); }

        public int Atk(Card source) => spec.per == "originalAtkByLife" ? LifeCompareChange(source) : spec.atk * Units(source) + spec.atkPerCounter * source.Counter;
        public int Def(Card source) => spec.def * Units(source);

        private int Units(Card source)
        {
            switch (spec.per)
            {
                case "cardsInHand": return source.Seat.Hand.Count;
                case "spellTrapOnYourSide":
                    // Every Spell & Trap Card "you control" = of the team (Jad, 2026-11-21: "you control" = my cards and my teammate's; replaces 2026-11-18).
                    int count = 0;
                    foreach (var seat in source.Seat.Team.Seats)
                    {
                        foreach (var card in seat.SpellTrapZones)
                            if (card != null) count++;
                        foreach (var card in seat.FieldZones)
                            if (card != null) count++;
                    }
                    return count;
                case "foeDragons": return FoeDragons(source);
                // Pale Golem, Wodan, Cinder Mantle, Cinder Sprite: every face-up monster of that name / Type on the field, either side.
                case "faceUpNamed": return CountField(source, true, false);
                case "faceUpType": return CountField(source, false, false);
                // Quiet Totem, Azure Sprite: "on your side of the field" = your team's.
                case "ownFaceUpNamed": return CountField(source, true, true);
                // Brass Herald: the monsters of those names in either player's Graveyard.
                case "namedInGraveyards": return NamedInGraveyards(source);
                // Crimson Beacon: every monster on the opponent's side (face-down ones too).
                case "opposingMonsters": return OpposingMonsters(source);
                // Ashen Warden: -1000 as long as the opponent has 1 or more monsters (once, not per monster).
                case "opposingAny": return OpposingMonsters(source) > 0 ? 1 : 0;
                // Night Mantle: every card equipped to the monster.
                case "equipsOnSelf": return source.Equips.Count;
                // Iron Harrier: the monsters in "your own Graveyard" = both teammates' Graveyards in 2v2 (Docs/rules.md D9).
                case "monstersInYourGraveyard": return MonstersInGraveyards(source.Seat.Team, false);
                // Ivory Wisp: every face-up monster "you control" = the team's (Jad, 2026-11-21).
                case "faceUpMonstersYouControl": return FaceUpMonsters(source.Seat.Team, false);   // the team's (Jad, 2026-11-21)
                default: return 1;
            }
        }

        private int CountField(Card source, bool byName, bool ownSideOnly)
        {
            if (source.Engine == null) return 0;
            int count = 0;
            foreach (var seat in source.Engine.TurnOrder)
            {
                if (ownSideOnly && seat.Team != source.Seat.Team) continue;
                foreach (var monster in seat.MonsterZones)
                {
                    if (monster == null || !monster.IsFaceUp) continue;
                    if (byName ? NameMatches(monster.Name) : monster.MonsterType == spec.monsterType) count++;
                }
            }
            return count;
        }

        private bool NameMatches(string name)
        {
            foreach (var n in names)
                if (n == name) return true;
            return false;
        }

        private int NamedInGraveyards(Card source)
        {
            if (source.Engine == null) return 0;
            int count = 0;
            foreach (var seat in source.Engine.TurnOrder)
                foreach (var card in seat.Graveyard)
                    if (card.Kind == CardKind.Monster && NameMatches(card.Name)) count++;
            return count;
        }

        private static int OpposingMonsters(Card source)
        {
            if (source.Engine == null || source.Seat == null) return 0;
            int count = 0;
            foreach (var seat in source.Engine.OpposingTeam(source.Seat.Team).Seats)
                foreach (var monster in seat.MonsterZones)
                    if (monster != null) count++;
            return count;
        }

        // Dusk Warden: the Dragons on the opponent's field (face-up ones: a face-down card is not known) and in their Graveyard.
        private static int FoeDragons(Card source)
        {
            if (source.Engine == null || source.Seat == null) return 0;
            var foe = source.Engine.OpposingTeam(source.Seat.Team);
            return FaceUpMonsters(foe, true) + MonstersInGraveyards(foe, true);
        }

        // Plain loops, no LINQ: these bonuses are part of ATK / DEF, which the screen reads every frame (no allocations allowed there).
        private static int FaceUpMonsters(Team team, bool dragonsOnly)
        {
            int count = 0;
            foreach (var seat in team.Seats)
                foreach (var monster in seat.MonsterZones)
                    if (monster != null && monster.IsFaceUp && (!dragonsOnly || monster.MonsterType == "Dragon")) count++;
            return count;
        }


        private static int MonstersInGraveyards(Team team, bool dragonsOnly)
        {
            int count = 0;
            foreach (var seat in team.Seats)
                foreach (var card in seat.Graveyard)
                    if (card.Kind == CardKind.Monster && (!dragonsOnly || card.MonsterType == "Dragon")) count++;
            return count;
        }

        // Ivory Mantle: +original ATK (doubled), -half of it (halved), or 0. The equipped monster's printed ATK is its original ATK.
        private static int LifeCompareChange(Card equip)
        {
            var monster = equip.EquippedTo;
            if (monster == null || equip.Engine == null) return 0;
            int mine = equip.Seat.Team.LifePoints, theirs = equip.Engine.OpposingTeam(equip.Seat.Team).LifePoints;
            if (mine < theirs) return monster.PrintedAttack;
            if (mine > theirs) return -(monster.PrintedAttack / 2);
            return 0;
        }
    }
}

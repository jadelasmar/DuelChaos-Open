namespace DuelChaos.Engine
{
    // Summons and the response window that follows them (Docs/rules.md and section 11: "Responding to a summon").
    // After a Normal Summon, a Flip Summon or a Special Summon the players may answer with a card that waits for exactly that: Stone Wisp, Rust Wisp,
    // Azure Harrier. The opposing team is asked first, then the summoner's team (the same order as after an attack declaration, Jad 12.3).
    // A monster that arrives face-down was Set, not summoned: its window is the "monster Set" one (Jade Harrier).
    public partial class DuelEngine
    {
        // A Special Summon by an effect: the monster comes to the field in this position (under the control of "controller", or its own seat when
        // null) and counts as summoned this turn. Every effect that special summons uses this, so the window after the summon is never forgotten.
        internal void SpecialSummon(Card monster, Position position, Seat controller = null, Card source = null)
        {
            if (monster.SummonOnlyBy != null && (source == null || source.Name != monster.SummonOnlyBy)) return;   // Night Golem: only with Crimson Herald
            if (SummonLockReason(controller ?? monster.Seat) != null) return;   // Summon lock: nothing can be summoned this turn
            if (SpecialSummonsStopped() != null) return;                        // Lunar Sprite: no monster can be Special Summoned
            bool fromGraveyard = monster.Zone == Zone.Graveyard;
            monster.Position = position;
            monster.SpecialSummoned = true;
            monster.TurnPlaced = TurnNumber;
            MoveCard(monster, Zone.MonsterZone, MoveCause.Other, -1, controller);
            if (fromGraveyard) FireTriggers(TriggerEvent.SummonedFromGraveyard, null, monster.Owner);   // Hollow Warden
            if (monster.IsFaceUp) QueueSummonWindow(monster, SummonKind.Special);   // (Crimson Sprite may have turned a face-down arrival face-up)
            else MonsterWasSet(monster);   // Special Summoned face-down = Set (Jade Harrier may answer)
        }

        // Lunar Sprite: as long as it is face-up on the field, no monster can be Special Summoned. null = allowed.
        public string SpecialSummonsStopped()
        {
            foreach (var seat in TurnOrder)
                foreach (var monster in seat.MonsterZones)
                    if (monster != null && monster.IsFaceUp && monster.RuleName == RuleNames.NoSpecialSummons && !EffectNegated(monster)) return $"{monster} stops all Special Summons.";
            return null;
        }

        // Summon-lock card: "you cannot Summon other monsters the turn you activate this card (but you can Normal Set)" (Jad, 2026-11-19: the card's own text), so
        // forSet skips that lock. null = allowed, otherwise why not.
        public string SummonLockReason(Seat seat, bool forSet = false)
        {
            if (!forSet && seat.Team.SummonLockTurn == TurnNumber && seat.Team.SummonLockedBy != null)
                return $"{seat.Team.SummonLockedBy} stops your team from summoning any monster in this turn.";
            if (!forSet)
            {
                var warrior = MonsterRuleCard(RuleNames.NoSummons, null);   // Cinder Wisp: "Neither player can Summon monsters" (Set is allowed)
                if (warrior != null) return $"{warrior} stops all Summons.";
            }
            var jam = forSet ? null : RuleCardOf(RuleNames.ControllerCannotSummon, seat);   // Frost Sprite: its controller cannot Summon other monsters ("but you can Set"; the partner can)
            return jam != null ? $"{jam} stops you from summoning other monsters." : null;
        }

        // A face-up monster on the field whose lasting rule is this one and is not negated, other than "except" (null = none). Plain loops: attack checks run often.
        internal Card MonsterRuleCard(string rule, Card except)
        {
            foreach (var seat in TurnOrder)
                foreach (var monster in seat.MonsterZones)
                    if (monster != null && monster != except && monster.IsFaceUp && monster.RuleName == rule && !EffectNegated(monster)) return monster;
            return null;
        }

        // A token (a summon-lock card's token): a card made during the duel. It stands on the field like a monster; when it leaves the field it disappears (MoveCard).
        // It passes through the controller's Deck list first, the way the Card Lab places a new card, so the move is announced to the screen as usual.
        internal Card CreateToken(Seat controller, string name, int level, int attack, int defense, string monsterType, string attribute, Position position)
        {
            var token = new Card(name, level, attack, defense) { MonsterType = monsterType, Attribute = attribute, IsToken = true, EffectStatus = EffectStatus.None };
            token.Seat = controller;   // (and its owner)
            token.Engine = this;
            token.Zone = Zone.Deck;
            controller.Deck.Add(token);
            token.Position = position;
            token.TurnPlaced = TurnNumber;
            MoveCard(token, Zone.MonsterZone);
            return token;
        }

        // The window "a monster was summoned" waits in the same queue as the triggers: it opens as soon as the summon (and its chain) is over.
        // Every face-up summon comes through here, so it also starts the monster's own "If this card is Summoned" effect (a "when summoned" monster).
        private void QueueSummonWindow(Card monster, SummonKind kind)
        {
            FireTriggers(TriggerEvent.Summoned, monster, monster.Seat);
            QueueWindow(new WindowContext { Kind = WindowKind.Summoned, Seat = monster.Seat, Subject = monster, Summon = kind }, $"{monster} was summoned. Activate a card?");
        }
    }
}

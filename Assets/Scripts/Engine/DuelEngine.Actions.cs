using System;
using System.Collections.Generic;
using System.Linq;

namespace DuelChaos.Engine
{
    // The actions the active seat can take: summon, set, flip summon, change position, attack.
    //
    // Every action comes in a pair:
    //   CheckX(...)  returns null when the action is allowed, otherwise the reason why not.
    //                The UI calls this to grey out a button and show the reason.
    //   X(...)       does the action. It runs the same check first and throws if it fails,
    //                so the rules live in one place and can never be skipped.
    public partial class DuelEngine
    {
        // ---------- Normal summon / set ----------

        // tributes: monsters to send to the graveyard first. Own or teammate's (2v2 house rule).
        // tributes == null means "ask me later": the engine will prompt for them, so only check
        // that enough monsters are there to tribute. The UI uses this form.
        public string CheckNormalSummon(Card card, IList<Card> tributes = null, bool setting = false)
        {
            string why = CheckCanAct() ?? CheckMainPhase();
            if (why != null) return why;
            if (card.Seat != ActiveSeat || card.Zone != Zone.Hand)
                return $"{card} is not in your hand.";
            if (card.Kind != CardKind.Monster)
                return $"{card} is not a monster.";
            why = SummonLockReason(ActiveSeat, setting);
            if (why != null) return why;
            if (card.CannotBePlayedNormally) return $"{card} can only be Special Summoned" + (card.SummonOnlyBy != null ? $" with {card.SummonOnlyBy}." : " in its own way (its Special Summon button).");
            if (ActiveSeat.NormalSummonedOnTurn == TurnNumber)
                return "You already normal summoned or set a monster this turn.";
            if (card.TributesNeeded > 0 && TributesBlocked)   // Velvet Mantle: a monster that needs a Tribute can not be summoned or Set
                return TributesBlockedReason;

            if (tributes == null)
            {
                int available = TributeCandidates().Count;
                if (available < card.TributesNeeded)
                    return $"{card} needs {card.TributesNeeded} tribute(s), you have {available} monster(s).";
                if (card.TributesNeeded == 0 && !ActiveSeat.HasFreeMonsterZone)
                    return "Your monster zones are full.";
                return null;
            }

            if (tributes.Count != card.TributesNeeded)
                return $"{card} needs {card.TributesNeeded} tribute(s), {tributes.Count} chosen.";
            foreach (var tribute in tributes)
            {
                if (tribute.Zone != Zone.MonsterZone || tribute.Seat.Team != ActiveSeat.Team)
                    return $"{tribute} is not a monster on your team's field.";
                if (tribute.IsToken)
                    return $"{tribute} cannot be used as a Tribute for a Tribute Summon.";   // tokens that may not be Tributes
            }
            if (tributes.Distinct().Count() != tributes.Count)
                return "The same monster was chosen twice as a tribute.";

            if (!LeavesRoomForSummon(tributes))
                return "Your monster zones are full.";

            return null;
        }

        // Set a card face-down. Monsters follow the normal summon rules;
        // spells and traps just need your Main Phase and a free spell/trap zone.
        public string CheckSet(Card card, IList<Card> tributes = null)
        {
            if (card.Kind == CardKind.Monster)
                return CheckNormalSummon(card, tributes, setting: true);

            string why = CheckCanAct() ?? CheckMainPhase();
            if (why != null) return why;
            if (card.Seat != ActiveSeat || card.Zone != Zone.Hand)
                return $"{card} is not in your hand.";
            if (card.BorrowedOnTurn == TurnNumber)
                return $"{card} was taken from the opponent: it can only be activated from your hand, not Set.";
            if (!card.IsFieldSpell && !ActiveSeat.SpellTrapZones.Contains(null))
                return "Your spell/trap zones are full.";
            return null;
        }

        public void NormalSummon(Card card, IList<Card> tributes = null)
        {
            if (Intercept != null && Intercept("NormalSummon", new object[] { card, tributes })) return;
            RequireAction(CheckNormalSummon(card, tributes));
            SummonOrAskTributes(card, tributes, Position.FaceUpAttack);
        }

        public void Set(Card card, IList<Card> tributes = null)
        {
            if (Intercept != null && Intercept("Set", new object[] { card, tributes })) return;
            RequireAction(CheckSet(card, tributes));
            if (card.Kind == CardKind.Monster)
            {
                SummonOrAskTributes(card, tributes, Position.FaceDownDefense);
            }
            else
            {
                card.Position = Position.FaceDownDefense;
                card.TurnPlaced = TurnNumber;   // quick spells and traps can't be used the turn they're set
                MoveCard(card, card.IsFieldSpell ? Zone.FieldZone : Zone.SpellTrapZone);   // Crimson Sprite turns it face-up inside MoveCard
            }
        }

        // No tributes given but some are needed: ask the seat to pick them with a prompt.
        private void SummonOrAskTributes(Card card, IList<Card> tributes, Position position)
        {
            if (tributes == null && card.TributesNeeded > 0)
                Run(AskTributesThenPlace(card, position));
            else
            {
                PlaceMonster(card, tributes, position);
                RunTriggersIfIdle();   // a window after a Set
            }
        }

        private IEnumerator<Prompt> AskTributesThenPlace(Card card, Position position)
        {
            int count = card.TributesNeeded;
            string text = $"Select {count} tribute(s) for {card}.";
            while (true)
            {
                var prompt = Prompt.ChooseCards(ActiveSeat, text, TributeCandidates(), count, count);
                prompt.Source = card;      // the monster that is being summoned
                prompt.CanCancel = true;   // nothing has moved yet: the player may go back and summon something else
                yield return prompt;

                var tributes = prompt.ChosenCards;
                if (!LeavesRoomForSummon(tributes))
                {
                    // 2v2: your zones are full and every chosen Tribute is your teammate's, so no zone of yours would be freed. Nothing has moved, so ask again.
                    text = $"Your monster zones are full: use at least one of your own monsters as a Tribute (your teammate's monsters free no zone of yours). Select {count} tribute(s) for {card}.";
                    continue;
                }
                // 2v2: the teammate says yes or no to each of their monsters (Jad, 2026-11-22); a no ends the summon, nothing has moved.
                foreach (var tribute in tributes.Where(t => t.Seat.Team == ActiveSeat.Team && t.Seat != ActiveSeat))
                {
                    var consent = Prompt.YesNo(tribute.Seat, $"Player {ActiveSeat.Label} wants to offer {tribute} as a Tribute for {card}. Allow it?");
                    yield return consent;
                    if (!consent.Yes) yield break;
                }
                RequireAction(CheckNormalSummon(card, tributes));
                PlaceMonster(card, tributes, position);
                yield break;
            }
        }

        // Every Tribute pick that can reach a teammate's monster comes through here: the teammate answers yes or no for each of their monsters offered (Jad,
        // 2026-11-22). A no ends the whole action: result stays empty and TributeRefused is set; the caller stops (ConsumeTributeRefusal) and nothing is paid.
        internal bool TributeRefused;

        internal bool ConsumeTributeRefusal()
        {
            bool refused = TributeRefused;
            TributeRefused = false;
            return refused;
        }

        internal IEnumerator<Prompt> PickTributes(Seat asker, string text, IList<Card> candidates, int min, int max, List<Card> result, Card source = null, bool canCancel = false)
        {
            result.Clear();
            var pick = Prompt.ChooseCards(asker, text, candidates.ToList(), min, max);
            if (source != null) pick.Source = source;
            pick.CanCancel = canCancel;
            yield return pick;
            foreach (var tribute in pick.ChosenCards.Where(t => t.Seat.Team == asker.Team && t.Seat != asker))
            {
                var consent = Prompt.YesNo(tribute.Seat, $"Player {asker.Label} wants to offer {tribute} as a Tribute{(source != null ? $" for {source}" : "")}. Allow it?");
                yield return consent;
                if (!consent.Yes) { TributeRefused = true; yield break; }
            }
            result.AddRange(pick.ChosenCards);
        }

        // Monsters the active seat may tribute: its own and its teammate's.
        private List<Card> TributeCandidates() => ActiveSeat.Team.Monsters.Where(m => !m.IsToken).ToList();   // + Slate Harrier's opposing monster   // (a Mossy Harrier is no Tribute for a Tribute Summon)

        // The new monster always goes in YOUR zones, so only your own Tributes free one (a teammate's monster frees no zone of yours).
        private bool LeavesRoomForSummon(IList<Card> tributes) =>
            ActiveSeat.HasFreeMonsterZone || tributes.Any(tribute => tribute.Seat == ActiveSeat);

        private void PlaceMonster(Card card, IList<Card> tributes, Position position)
        {
            if (tributes != null)
                foreach (var tribute in tributes)
                    MoveCard(tribute, Zone.Graveyard, MoveCause.Tribute);

            card.Position = position;   // set before moving so listeners see the right position
            card.TurnPlaced = TurnNumber;
            MoveCard(card, Zone.MonsterZone);
            ActiveSeat.NormalSummonedOnTurn = TurnNumber;
            // A Normal Summon counts for Slate Golem, a Set does not. Under Crimson Sprite a Set arrives face-up and counts as summoned.
            if (card.IsFaceUp)
            {
                card.SummonedOnTurn = TurnNumber;
                QueueSummonWindow(card, SummonKind.Normal);   // Stone Wisp, Rust Wisp...
                card.SummonWasFlip = false;
                FireTriggers(TriggerEvent.NormalSummoned, card, card.Seat);   // Umber Lantern, Opal Herald...
                FireTriggers(TriggerEvent.AnyNormalSummon, null, card.Seat, 0, card);  // Lunar Beacon
            }
            else MonsterWasSet(card);
        }

        // A monster was Set: a Normal Set, turned face-down by an effect (Ember Herald) or Special Summoned face-down (Gilded Wisp).
        // All three count as Setting (Docs/rules.md, Set). The opponents may answer (Jade Harrier: "when your opponent Sets a monster").
        // The monster's controller counts as the player who Set it.
        internal void MonsterWasSet(Card card)
        {
            if (card.IsFaceUp) return;   // Crimson Sprite: it was played face-up, so it was not Set
            QueueWindow(new WindowContext { Kind = WindowKind.MonsterSet, Seat = card.Seat, Subject = card }, "A monster was Set. Activate a card?");
        }

        // ---------- Flip summon / change position ----------

        // Face-down defense -> face-up attack.
        public string CheckFlipSummon(Card card)
        {
            string why = CheckCanAct() ?? CheckMainPhase() ?? CheckOwnMonster(card);
            if (why != null) return why;
            if (card.Position != Position.FaceDownDefense)
                return $"{card} is not face-down.";
            if (card.TurnPlaced == TurnNumber)
                return $"{card} was set this turn.";
            if (card.PositionChangedOnTurn == TurnNumber)
                return $"{card} already changed position this turn.";
            return SummonLockReason(ActiveSeat);
        }

        public void FlipSummon(Card card)
        {
            if (Intercept != null && Intercept("FlipSummon", new object[] { card })) return;
            RequireAction(CheckFlipSummon(card));
            SetPosition(card, Position.FaceUpAttack);
            card.PositionChangedOnTurn = TurnNumber;
            card.SummonedOnTurn = TurnNumber;   // a Flip Summon: Slate Golem
            QueueSummonWindow(card, SummonKind.Flip);   // after its FLIP effect (the effect was queued first)
            card.SummonWasFlip = true;
            FireTriggers(TriggerEvent.NormalSummoned, card, card.Seat);
            FireTriggers(TriggerEvent.AnyNormalSummon, null, card.Seat, 0, card);
            RunTriggersIfIdle();   // its FLIP effect, then the window
        }

        // Face-up attack <-> face-up defense.
        public string CheckChangePosition(Card card)
        {
            string why = CheckCanAct() ?? CheckMainPhase() ?? CheckOwnMonster(card);
            if (why != null) return why;
            if (!card.IsFaceUp)
                return $"{card} is face-down: use a flip summon.";
            if (card.PositionLockedUntil >= TurnNumber)
                return $"{card} cannot change its battle position until the end of its controller's next turn.";   // Azure Crane
            if (card.LockedBy != null && card.LockedBy.Zone == Zone.SpellTrapZone && card.LockedBy.IsFaceUp && !EffectNegated(card.LockedBy))
                return $"{card.LockedBy} stops {card} from changing its battle position.";   // Dusk Totem
            foreach (var seatOfJar in TurnOrder)   // Mossy Herald
                foreach (var jar in seatOfJar.SpellTrapZones)
                    if (jar != null && jar.IsFaceUp && jar.RuleName == RuleNames.KeepInDefense && jar.RuleType == card.MonsterType && !EffectNegated(jar))
                        return $"{jar} keeps {card.MonsterType} monsters in Defense Position.";
            if (card.TurnPlaced == TurnNumber)
                return $"{card} was summoned this turn.";
            if (card.AttackedOnTurn == TurnNumber)
                return $"{card} already attacked this turn.";
            if (card.PositionChangedOnTurn == TurnNumber)
                return $"{card} already changed position this turn.";
            return null;
        }

        public void ChangePosition(Card card)
        {
            if (Intercept != null && Intercept("ChangePosition", new object[] { card })) return;
            RequireAction(CheckChangePosition(card));
            var newPosition = card.Position == Position.FaceUpAttack ? Position.FaceUpDefense : Position.FaceUpAttack;
            SetPosition(card, newPosition);
            card.PositionChangedOnTurn = TurnNumber;
            RunTriggersIfIdle();   // Umber Warden, Quiet Herald...
        }

        // ---------- Attacks ----------

        // Attack a monster of either opposing seat.
        public string CheckAttack(Card attacker, Card target) => CheckCanAttack(attacker) ?? AttackTargetReason(attacker, target);

        // Can this attacker attack THIS monster (it is on the field, not protected, the attack-draw rule)? Also used for the attack a card makes happen (ForcedAttackReason).
        internal string AttackTargetReason(Card attacker, Card target)
        {
            if (target.Zone != Zone.MonsterZone || target.Seat.Team == ActiveSeat.Team)
                return $"{target} is not an opposing monster.";
            if (target.UnattackableWith != null && target.IsFaceUp && FieldSpellFaceUp(target.UnattackableWith))
                return $"{target} cannot be attacked while {target.UnattackableWith} is face-up.";
            var attackDrawer = OpposingTeam(ActiveSeat.Team).Monsters.FirstOrDefault(m => m.AttractsAttacks && m.IsFaceUp);   // an equip card that draws every attack
            if (attackDrawer != null && !target.AttractsAttacks) return $"{attackDrawer} must be attacked first.";
            return null;
        }

        // Attack the opposing team's life points directly.
        public string CheckDirectAttack(Card attacker) => CheckCanAttack(attacker) ?? DirectAttackReason(attacker);

        internal string DirectAttackReason(Card attacker)
        {
            // 2v2 house rule: blocked while EITHER opposing seat has a monster (unless the card's own text says it may attack directly).
            if (attacker.NoDirectAttack) return $"{attacker} cannot attack a player directly.";
            if (!attacker.CanAttackDirectly && !AttributeDirect(attacker) && OpposingTeam(ActiveSeat.Team).Monsters.Any())
                return "You can't attack directly while an opponent has a monster.";
            if (OpposingTeam(ActiveSeat.Team).Monsters.Any(m => m.AttractsAttacks && m.IsFaceUp)) return "An equipped monster must be attacked first.";
            return null;
        }

        // Cinder Lantern: "This card can attack your opponent directly if the only face-up monsters they control are EARTH, WATER, or FIRE"
        // (they must control at least one face-up monster; face-down monsters do not matter).
        private bool AttributeDirect(Card attacker)
        {
            if (string.IsNullOrEmpty(attacker.DirectAttackAttributes) || EffectNegated(attacker)) return false;
            var faceUp = OpposingTeam(attacker.Seat.Team).Monsters.Where(m => m.IsFaceUp).ToList();
            var allowed = attacker.DirectAttackAttributes.Split('|');
            return faceUp.Count > 0 && faceUp.All(m => allowed.Any(a => string.Equals(a, m.Attribute, StringComparison.OrdinalIgnoreCase)));
        }

        public void Attack(Card attacker, Card target)
        {
            if (Intercept != null && Intercept("Attack", new object[] { attacker, target })) return;
            Require(CheckAttack(attacker, target));
            RegisterAttack(attacker);
            Send(new AttackMessage(attacker, target));
            Run(Battle(attacker, target));
        }

        // The battle as a process: first the window after the attack declaration (Thorn Beacon, Hollow Mantle, a boost trap, Opal Totem), then the damage step.
        // target == null is a direct attack. The attack replay of the rulebook is not built: if the attacker or its target is gone after the window, the attack ends.
        private IEnumerator<Prompt> Battle(Card attacker, Card target)
        {
            // A trigger on every opposing attack (Ashen Crane) resolves as soon as the attack is declared, before the answers.
            FireTriggers(TriggerEvent.FoeAttacks, attacker, attacker.Seat, 0, attacker);
            var declared = DrainTriggers();
            while (declared.MoveNext())
                yield return declared.Current;
            if (IsOver || attacker.Zone != Zone.MonsterZone) yield break;

            if (attacker.AttackNeedsTribute)   // Ashen Keeper: the Tribute is paid when the attack is declared
            {
                var others = attacker.Seat.Team.Monsters.Where(m => m != attacker).ToList();
                if (others.Count == 0) yield break;
                var offer = Prompt.ChooseCards(attacker.Seat, $"{attacker}: choose the monster to offer as a Tribute.", others, 1, 1);
                yield return offer;
                MoveCard(offer.ChosenCards[0], Zone.Graveyard, MoveCause.Tribute);
            }

            var context = new WindowContext { Kind = WindowKind.AttackDeclared, Seat = attacker.Seat, Attacker = attacker, Target = target };

            var window = OpenWindow(context, WindowGroups(attacker.Seat), context.Target == null
                ? $"{attacker} attacks directly. Activate a card?"
                : $"{attacker} attacks {context.Target}. Activate a card?");
            while (window.MoveNext())
                yield return window.Current;
            if (IsOver) yield break;
            if (context.AttackNegated) yield break;
            if (attacker.Zone != Zone.MonsterZone || (context.Target != null && context.Target.Zone != Zone.MonsterZone)) yield break;
            if (attacker.Position != Position.FaceUpAttack && !(attacker.AttacksFromDefense && attacker.Position == Position.FaceUpDefense)) yield break;   // an effect in the window turned it to Defense (Rust Sprite): it can not attack
            if (context.Target != target)
                Send(new AttackMessage(attacker, context.Target));   // the attack was redirected: the screen shows the new attack
            target = context.Target;

            if (target == null)
            {
                int damage = BattleDamage(OpposingTeam(attacker.Seat.Team), attacker.Attack, attacker);
                if (!IsOver && damage > 0)
                {
                    FireTriggers(TriggerEvent.DirectDamage, attacker, attacker.Seat, damage);
                    var after = OpenWindow(new WindowContext { Kind = WindowKind.DirectDamage, Seat = attacker.Seat, Amount = damage }, new[] { OwnTeamGroup(attacker.Seat) },
                        $"Your monster inflicted {damage} direct damage. Activate a card?");   // Frost Harrier
                    while (after.MoveNext())
                        yield return after.Current;
                }
                yield break;
            }

            // A face-down monster is turned face-up in the Damage Step BEFORE damage calculation [RB p.41]. Its FLIP effect is only queued by
            // SetPosition: it activates and resolves AFTER the damage calculation (the queue runs when this process ends), so it can not
            // target a monster that was destroyed in this battle.
            if (!target.IsFaceUp)
                SetPosition(target, Position.FaceUpDefense);
            MarkScorpionAttacker(attacker, target);   // Jade Totem: also when it is destroyed in this battle
            NoteDragonSwords(attacker, target);       // Stone Totem
            if (target.LocksAttackerNextTurn && attacker.MonsterType != target.LocksAttackerExceptType && target.IsFaceUp)
                attacker.NoAttackTurn = NextTurnOfSeat(attacker.Seat);   // Willow Herald
            if (attacker.BanishesInBattle || target.BanishesInBattle)     // Lunar Herald: both are removed from play, no damage calculation
            {
                MoveCard(attacker, Zone.Banished);
                MoveCard(target, Zone.Banished);
                yield break;
            }
            var bonuses = BattleBonuses(attacker, target);
            int amberBeacon = attacker.Equips.Any(e => e.AddsHalfTargetAtk && !EffectNegated(e)) ? target.Attack / 2 : 0;   // Amber Beacon: + half of the target's ATK for this battle
            attacker.TempAtk += amberBeacon;
            // The teams are read now: a monster that leaves the field is no longer on its controller's side (a monster taken with Opal Warden goes to its owner).
            var attackerTeam = attacker.Seat.Team;
            var targetTeam = target.Seat.Team;

            if (target.Position == Position.FaceUpAttack)
            {
                // Attack vs attack: the weaker one is destroyed, its team takes the difference.
                // The destroyed monster is only marked now (DestroyInBattle) and leaves the field after the FLIP effects (FinishBattleDeaths, below).
                int difference = attacker.Attack - target.Attack;
                if (difference > 0)
                {
                    DestroyInBattle(target, attacker);
                    BattleDamage(targetTeam, difference, attacker);
                }
                else if (difference < 0)
                {
                    DestroyInBattle(attacker, target);
                    BattleDamage(attackerTeam, -difference, target);
                }
                else if (attacker.Attack > 0)   // tie: both destroyed, no damage (two 0-attack monsters survive)
                {
                    DestroyInBattle(attacker, target);
                    DestroyInBattle(target, attacker);
                }
            }
            else
            {
                // Attack vs defense: nobody takes damage unless the defense is higher.
                if (attacker.Attack > target.Defense)
                {
                    int pierce = attacker.Attack - target.Defense;
                    bool piercing = attacker.PiercesSelf || attacker.Equips.Any(e => e.GivesPiercing && !EffectNegated(e));   // Cinder Crane
                    DestroyInBattle(target, attacker);
                    if (piercing) BattleDamage(targetTeam, pierce, attacker);
                }
                else if (attacker.Attack < target.Defense)
                    BattleDamage(attackerTeam, target.Defense - attacker.Attack, target);
            }

            attacker.TempAtk -= amberBeacon;
            foreach (var (card, atk, def) in bonuses) { card.TempAtk -= atk; card.TempDef -= def; }

            if (target.ReturnsAttacker && target.IsFaceUp && attacker.Zone == Zone.MonsterZone) MoveCard(attacker, Zone.Hand);   // Brass Badger
            // After damage calculation: FLIP effects and "damage" effects go first (a destroyed monster is still on the field, marked, and can not be
            // chosen); then the destroyed monsters leave the field (end of the Damage Step).
            var drain = DrainTriggers();
            while (drain.MoveNext())
                yield return drain.Current;
            FinishBattleDeaths();
        }

        // Pale Sprite (+2000 ATK / DEF against a Warrior) and Copper Sprite (+1000 ATK when it attacks a WIND monster): a bonus during damage calculation only.
        private List<(Card card, int atk, int def)> BattleBonuses(Card attacker, Card target)
        {
            var list = new List<(Card, int, int)>();
            void Add(Card mine, Card other, bool attacking)
            {
                var bonus = mine.BattleBonus;
                if (bonus == null || !bonus.Applies(other, attacking)) return;
                mine.TempAtk += bonus.Atk;
                mine.TempDef += bonus.Def;
                list.Add((mine, bonus.Atk, bonus.Def));
            }
            Add(attacker, target, true);
            Add(target, attacker, false);
            return list;
        }


        // Battle damage to a team, inflicted by the monster "inflicter". Returns what was really inflicted: Ashen Badger decreases it to 0 for the rest of the turn.
        // A monster that inflicts damage starts "each time one of your monsters inflicts damage" (Crimson Keeper).
        private int BattleDamage(Team team, int amount, Card inflicter = null)
        {
            if (team.NoBattleDamageTurn == TurnNumber || amount <= 0) return 0;
            ChangeLifePoints(team, -amount);
            QueueDamageWindow(team, amount);
            if (inflicter != null && !IsOver) FireTriggers(TriggerEvent.DamageInflicted, inflicter, inflicter.Seat, amount, inflicter);
            return amount;
        }

        public void DirectAttack(Card attacker)
        {
            if (Intercept != null && Intercept("DirectAttack", new object[] { attacker })) return;
            Require(CheckDirectAttack(attacker));
            RegisterAttack(attacker);
            Send(new AttackMessage(attacker, null));
            Run(Battle(attacker, null));
        }

        // Checks shared by both kinds of attack.
        private string CheckCanAttack(Card attacker) => CheckCanAct() ?? CheckOwnMonster(attacker) ?? AttackRestrictions(attacker, false);

        // Everything that stops a monster from attacking now, apart from whose turn it is and which question is open. anyPosition: a face-up Defense Position monster passes too
        // (Copper Herald turns it to Attack Position).
        internal string AttackRestrictions(Card attacker, bool anyPosition)
        {
            if (CurrentPhase != Phase.Battle)
                return "Attacks are only allowed in the Battle Phase.";
            if (TurnNumber < FirstBattleTurn)
                return IsTagDuel ? $"No attacks before turn {FirstBattleTurn}." : "No attacks on the first turn of the duel.";
            if (attacker.Position != Position.FaceUpAttack && !((attacker.AttacksFromDefense || anyPosition) && attacker.Position == Position.FaceUpDefense))
                return $"{attacker} is not in face-up attack position.";
            if (attacker.AttackedOnTurn == TurnNumber && attacker.AttacksThisTurn >= attacker.AttacksPerTurn)
                return $"{attacker} already attacked this turn.";
            if (attacker.LockedBy != null && attacker.LockedBy.Zone == Zone.SpellTrapZone && attacker.LockedBy.IsFaceUp && !EffectNegated(attacker.LockedBy))
                return $"{attacker.LockedBy} stops {attacker} from attacking.";   // Dusk Totem
            var equipped = attacker.Equips.FirstOrDefault(e => e.EquipPreventsAttack && !EffectNegated(e));
            if (equipped != null)
                return $"{attacker} cannot attack: it is equipped with {equipped}.";   // Velvet Herald
            var blocker = TurnOrder.SelectMany(seat => seat.SpellTrapZones).FirstOrDefault(c => c != null && c.IsFaceUp && c.BlocksOpponentAttacks && c.Seat.Team != attacker.Seat.Team && !EffectNegated(c));
            if (blocker != null)
                return $"{blocker} stops your monsters from attacking.";
            // Umber Beacon: no monster can attack, whoever it belongs to.
            var cage = TurnOrder.SelectMany(seat => seat.SpellTrapZones).FirstOrDefault(c => c != null && c.IsFaceUp && c.BlocksAllAttacks && !EffectNegated(c));
            if (cage != null)
                return $"{cage} stops all monsters from attacking.";
            // Dusk Golem: both sides, monsters of this Level or higher.
            var bind = TurnOrder.SelectMany(seat => seat.SpellTrapZones).FirstOrDefault(c => c != null && c.IsFaceUp && c.BlocksAttackersOfLevel > 0 && attacker.Level >= c.BlocksAttackersOfLevel && !EffectNegated(c));
            if (bind != null)
                return $"{bind} stops monsters of Level {bind.BlocksAttackersOfLevel} or higher from attacking.";
            if (attacker.AttackNeedsTribute && (TributesBlocked || !attacker.Seat.Team.Monsters.Any(m => m != attacker)))
                return $"{attacker} can attack only if you offer another monster as a Tribute.";
            if (attacker.AttackCostLife > 0 && attacker.Seat.Team.LifePoints <= attacker.AttackCostLife)
                return $"{attacker} needs {attacker.AttackCostLife} Life Points to attack and your team cannot pay them.";
            if (attacker.NoAttackTurn == TurnNumber) return $"{attacker} cannot attack in this turn (it attacked a monster that locks its attacker).";
            string ruleWhy = AttackRuleReason(attacker);
            if (ruleWhy != null) return ruleWhy;
            // Slate Mantle: both sides, monsters with this much ATK or more.
            var peace = TurnOrder.SelectMany(seat => seat.SpellTrapZones).FirstOrDefault(c => c != null && c.IsFaceUp && c.BlocksAttackersWithAtk > 0 && attacker.Attack >= c.BlocksAttackersWithAtk && !EffectNegated(c));
            if (peace != null)
                return $"{peace} stops monsters with {peace.BlocksAttackersWithAtk} ATK or more from attacking.";
            return null;
        }

        // Counts the attack. AttacksThisTurn restarts at 1 on the first attack of a new turn (so nothing has to be reset each turn).
        private void RegisterAttack(Card attacker)
        {
            if (attacker.AttackCostLife > 0) ChangeLifePoints(attacker.Seat.Team, -attacker.AttackCostLife);   // Ivory Warden
            FireTriggers(TriggerEvent.Attacks, attacker, attacker.Seat, 0, attacker);   // Jade Sprite
            var toll = RuleCard(RuleNames.PayPerAttack);   // Toll: the team pays 500 Life Points per attacking monster (CheckCanAttack made sure it can)
            if (toll != null) ChangeLifePoints(attacker.Seat.Team, -toll.RuleAmount);
            attacker.AttacksThisTurn = attacker.AttackedOnTurn == TurnNumber ? attacker.AttacksThisTurn + 1 : 1;
            attacker.AttackedOnTurn = TurnNumber;
        }

        // ---------- Small shared helpers ----------

        // Nothing else can happen while the duel is over or a prompt waits for an answer.
        private string CheckCanAct() =>
            IsOver ? "The duel is over."
            : PendingPrompt != null ? "Answer the current prompt first."
            : null;

        private string CheckMainPhase() =>
            CurrentPhase == Phase.Main1 || CurrentPhase == Phase.Main2 ? null : "Only allowed in Main Phase 1 or 2.";

        private string CheckOwnMonster(Card card) =>
            card.Seat == ActiveSeat && card.Zone == Zone.MonsterZone ? null : $"{card} is not a monster on your field.";

        // A monster that turns face-up starts its FLIP effect (a trigger), unless activateFlip is false (Ember Harrier only looks).
        internal void SetPosition(Card card, Position position, bool activateFlip = true)
        {
            if (card.Kind == CardKind.Monster && IsUnaffectedBy(card, EffectSource)) return;   // a Spell Card does nothing to Hollow Herald
            if (position == Position.FaceDownDefense && FaceDownBlocked) return;   // Crimson Sprite: nothing is turned face-down
            bool flipped = card.Kind == CardKind.Monster && card.Position == Position.FaceDownDefense && position != Position.FaceDownDefense;
            bool turnedDown = card.Kind == CardKind.Monster && card.Zone == Zone.MonsterZone && card.IsFaceUp && position == Position.FaceDownDefense;
            var before = card.Position;
            card.Position = position;
            Send(new PositionChangedMessage(card, position));
            if (flipped) card.WasFlipped = true;
            if (flipped && activateFlip) FireTriggers(TriggerEvent.Flip, card, card.Seat);
            if (flipped && activateFlip && card.Zone == Zone.MonsterZone) FireTriggers(TriggerEvent.FaceUp, card, card.Seat);
            if (card.Kind == CardKind.Monster && card.Zone == Zone.MonsterZone && before == Position.FaceUpDefense && position == Position.FaceUpAttack)
                FireTriggers(TriggerEvent.ChangedToAttack, card, card.Seat);   // Umber Warden
            if (card.Kind == CardKind.Monster && card.Zone == Zone.MonsterZone && before == Position.FaceUpAttack && position == Position.FaceUpDefense)
                FireTriggers(TriggerEvent.ChangedToDefense, card, card.Seat);  // Quiet Herald, Velvet Totem, Hollow Badger
            if (card.BlockedZones != null) RefreshBlockedZones();       // Gilded Golem
            if (turnedDown)   // a face-down monster can't be equipped: its Equip Cards are destroyed (Docs/rules.md, Positions)
                foreach (var equip in card.Equips.ToList())
                    MoveCard(equip, Zone.Graveyard, MoveCause.Destroyed);
        }

        // Turns a "why not" reason into an exception. null = allowed, do nothing.
        private static void Require(string whyNot)
        {
            if (whyNot != null)
                throw new InvalidOperationException(whyNot);
        }

        // An action of the turn player (summon, Set, activation, position change): checked like Require, and remembered when it happens in Main Phase 1,
        // because Silver Warden works only at the very start of Main Phase 1.
        private void RequireAction(string whyNot)
        {
            Require(whyNot);
            if (CurrentPhase == Phase.Main1) Main1ActionTurn = TurnNumber;
        }

        // The turn in which the turn player last did something in Main Phase 1 (Silver Warden).
        internal int Main1ActionTurn { get; private set; }
    }
}

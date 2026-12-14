using System.Collections.Generic;
using System.Linq;

namespace DuelChaos.Engine
{
    // Triggered effects ("FLIP: ...", "when this card is sent to the Graveyard by battle...", "during each of your Standby Phases...").
    //
    // The engine calls FireTriggers when something happens. Every matching effect is put in a queue (as a process that may ask prompts).
    // The queue is run as soon as nothing else is running: after a chain resolves, after an attack, at the end of any action.
    // Optional "you can" triggers never miss their timing (Docs/rules.md), so there is no timing check.
    public partial class DuelEngine
    {
        private readonly Queue<IEnumerator<Prompt>> triggerQueue = new Queue<IEnumerator<Prompt>>();

        // Set while a monster is destroyed by battle: the monster that destroyed it.
        private Card battleKiller;

        // subject: the card the event is about (flip, sent by battle). seat: whose turn / draw / damage it is (the other events).
        private void FireTriggers(TriggerEvent when, Card subject, Seat seat, int amount = 0, Card other = null)
        {
            // Slate Keeper: while it is face-up, flip monsters lose their effects: a FLIP effect does not start while it is face-up on the field.
            if (when == TriggerEvent.Flip)
            {
                var flipNegator = FlipEffectNegator();
                if (flipNegator != null)
                {
                    // Only a monster that really has a FLIP effect is told about: otherwise every flip would show a message.
                    if (subject.HasFlipEffect || subject.Triggers.Any(t => t.When == TriggerEvent.Flip))
                        Send(new EffectNegatedMessage(flipNegator, subject));
                    return;
                }
            }

            IEnumerable<Card> cards = IsAboutOneCard(when)
                ? new[] { subject }
                : TurnOrder.SelectMany(s => s.MonsterZones.Concat(s.SpellTrapZones)).Where(c => c != null && c.IsFaceUp);

            foreach (var card in cards.ToList())
            {
                var negator = NegatorOf(card);
                // Hollow Sprite / Crimson Golem: a negated Trap or Spell Card does not trigger. Crimson Totem only negates the Equip effect: a "sent to the
                // Graveyard" trigger (Pale Mantle) still asks (Jad, 2026-11-22).
                if (negator != null && !(negator.RuleName == RuleNames.NegatesEquips && when == TriggerEvent.SentToGraveyard)) continue;
                if (when == TriggerEvent.AnyNormalSummon && other == card) continue;   // Lunar Beacon: "If ANOTHER monster is Normal or Flip Summoned"
                foreach (var trigger in card.Triggers.Where(t => t.When == when))
                    if (Belongs(when, card, seat) && (!trigger.OnlySelf || other == card) && (!trigger.OnlyAttackPosition || (card.Zone == Zone.MonsterZone && card.Position == Position.FaceUpAttack))
                        && (!trigger.OnlyDefensePosition || (card.Zone == Zone.MonsterZone && card.Position == Position.FaceUpDefense)))
                        triggerQueue.Enqueue(RunTrigger(card, trigger, amount, other));
            }
        }

        // Events that belong to the one card they happened to (the others look at every face-up card on the field).
        private static bool IsAboutOneCard(TriggerEvent when) =>
            when == TriggerEvent.Flip || when == TriggerEvent.FaceUp || when == TriggerEvent.SentByBattle || when == TriggerEvent.SentToGraveyard || when == TriggerEvent.SentFromDeck
            || when == TriggerEvent.SentToGraveyardFromAnywhere || when == TriggerEvent.Summoned || when == TriggerEvent.Destroyed
            || when == TriggerEvent.KilledInBattle || when == TriggerEvent.ControlChanged || when == TriggerEvent.DiscardedByFoe || when == TriggerEvent.Attacks || when == TriggerEvent.NormalSummoned || when == TriggerEvent.ChangedToAttack || when == TriggerEvent.ChangedToDefense;

        // Does this event belong to the card's controller? (An Equip Card follows the monster it is equipped to.)
        // In 2v2 "your monster" includes your teammate's (Docs/rules.md) and so does Ashen Crane's Standby payment (TeamStandby); "your Standby Phase",
        // drawing a card and Mossy Totem's own Standby Phase stay with the player (Jad, 2026-10-25).
        private static bool Belongs(TriggerEvent when, Card card, Seat seat)
        {
            if (IsAboutOneCard(when)) return true;
            var controller = (card.EquippedTo ?? card).Seat;
            if (when == TriggerEvent.VictimStandby) return card.EquippedTo != null && card.EquippedTo.Owner == seat;   // Willow Harrier: its stolen monster's owner
            if (when == TriggerEvent.FoeAttacks) return controller.Team != seat.Team;   // a monster of the OTHER team attacks (Ashen Crane)
            if (when == TriggerEvent.FoeStandby || when == TriggerEvent.FoeDiscard || when == TriggerEvent.FoeEndPhase) return controller.Team != seat.Team;   // the Standby Phase / discard of a player of the OTHER team
            if (when == TriggerEvent.AnyToGraveyard || when == TriggerEvent.AnyNormalSummon || when == TriggerEvent.AnyStandby) return true;
            if (when == TriggerEvent.EquipOwnerStandby) return card.Seat == seat;
            if (when == TriggerEvent.EquipFoeStandby) return card.Seat.Team != seat.Team;
            if (when == TriggerEvent.FoeDrawsOutside) return controller.Team != seat.Team;   // whoever's card it is
            bool teamEvent = when == TriggerEvent.TeamStandby || when == TriggerEvent.DirectDamage || when == TriggerEvent.DamageInflicted || when == TriggerEvent.LifeGained || when == TriggerEvent.SummonedFromGraveyard;
            return teamEvent ? controller.Team == seat.Team : controller == seat;
        }

        private IEnumerator<Prompt> RunTrigger(Card card, CardTrigger trigger, int amount, Card other)
        {
            var player = card.Owner;   // a card in a Graveyard or Deck has no controller but its owner
            if (card.Zone == Zone.MonsterZone || card.Zone == Zone.SpellTrapZone || card.Zone == Zone.FieldZone) player = card.Seat;
            if (trigger.OncePerTurn)
            {
                if (player.EffectUsedOnTurn.TryGetValue(card.Name, out int used) && used == TurnNumber) yield break;
                player.EffectUsedOnTurn[card.Name] = TurnNumber;
            }
            card.TriggerAmount = amount;   // read by the effect when it resolves (Frost Harrier: the damage)
            card.TriggerOther = other;     // (Velvet Keeper: the monster that destroyed it)
            var steps = trigger.Effect.Resolve(this, card);
            var outerSource = EffectSource;
            EffectSource = card;
            while (!IsOver)
            {
                PromptSource = card;   // a question of this trigger comes from this card
                if (!steps.MoveNext()) break;
                yield return steps.Current;
            }
            EffectSource = outerSource;
        }

        // Runs every queued trigger as part of the process that calls it (inside an iterator: while (drain.MoveNext()) yield return drain.Current).
        private IEnumerator<Prompt> DrainTriggers()
        {
            while (triggerQueue.Count > 0 && !IsOver)
            {
                var steps = triggerQueue.Dequeue();
                while (!IsOver && steps.MoveNext())
                    yield return steps.Current;
            }
            if (IsOver) triggerQueue.Clear();
        }

        // At the end of a plain action (flip summon, direct attack...): run the queued triggers unless something else is running.
        internal void RunTriggersIfIdle()
        {
            if (running == null && PendingPrompt == null && triggerQueue.Count > 0)
                Run(DrainTriggers());
        }

        // An effect makes a player discard a card from the hand (a card effect: not a cost, not the hand limit). Gilded Mantle waits for these.
        internal void DiscardByEffect(Card card)
        {
            var seat = card.Seat;
            MoveCard(card, Zone.Graveyard);
            FireTriggers(TriggerEvent.FoeDiscard, null, seat, 0, card);
            if (PromptSource != null && PromptSource.Seat.Team != seat.Team && card.Kind == CardKind.Monster)
                FireTriggers(TriggerEvent.DiscardedByFoe, card, seat);   // Azure Herald, Cinder Beacon
        }

        // An effect of the card "source" sends a card from a Deck to the Graveyard. Every effect of that kind must come through here, because Dusk Keeper
        // waits for a card that an opponent's effect moves from the Deck to the Graveyard. (No card of the four decks does this yet; the Card Lab calls it with
        // source = null, which counts as an opponent's effect.)
        internal void SendFromDeckToGraveyard(Card card, Card source)
        {
            if (card.Zone != Zone.Deck) return;
            var owner = card.Seat;
            MoveCard(card, Zone.Graveyard);
            if (source == null || source.Seat.Team != owner.Team)
                FireTriggers(TriggerEvent.SentFromDeck, card, owner);
        }

        // Monsters destroyed in the battle that is running, with the monster that did it. They stay on the field, marked (Card.DestroyedByBattle), until
        // FinishBattleDeaths: the FLIP effects and "damage" effects of the battle go first (Jad, 2026-10-19; rulebook: Damage Step moments 4 and 5).
        private readonly List<(Card victim, Card killer)> battleDeaths = new List<(Card, Card)>();

        // A monster is destroyed by battle: it is only marked now; it leaves the field in FinishBattleDeaths.
        private void DestroyInBattle(Card victim, Card killer)
        {
            if (victim.Zone != Zone.MonsterZone || victim.DestroyedByBattle) return;
            victim.DestroyedByBattle = true;
            battleDeaths.Add((victim, killer));
        }

        // The end of the Damage Step: the marked monsters go to the Graveyard. The killer is remembered, so a "sent to the Graveyard by battle" trigger can find out.
        private void FinishBattleDeaths()
        {
            var deaths = battleDeaths.ToList();
            battleDeaths.Clear();
            foreach (var (victim, killer) in deaths)
            {
                victim.DestroyedByBattle = false;
                if (IsOver || victim.Zone != Zone.MonsterZone) continue;   // (a duel that is over shows no card moving after DuelEnd)
                var controller = victim.Seat;
                battleKiller = killer;
                MoveCard(victim, Zone.Graveyard, MoveCause.Destroyed);
                battleKiller = null;
                if (victim.Zone == Zone.Graveyard)   // Lunar Wisp: a monster lost a battle and went to the Graveyard
                    QueueWindow(new WindowContext { Kind = WindowKind.DestroyedInBattle, Seat = controller, Subject = victim }, $"{victim} was destroyed by battle. Activate a card?");
            }
        }

        // Called by MoveCard after every move: Equip Cards fall off, temporary changes end, battle triggers are queued.
        private void AfterMove(Card card, Zone from, Zone to, Seat fromSeat, MoveCause cause)
        {
            if (from == Zone.MonsterZone)
            {
                card.DestroyedByBattle = false;   // it has left the field some other way
                card.SpecialSummoned = false;
                card.AnnouncedAttack = card.AnnouncedDefense = -1;   // the screen is told about its numbers again when it comes back
                card.LastPosition = card.Position;   // Lunar Wisp returns it as it lay
                card.LastController = fromSeat;
                if (to == Zone.Graveyard) fromSeat.LastMonsterLossTurn = TurnNumber;   // Willow Sprite
                if (to == Zone.Graveyard)   // Brass Beacon: one of your monsters left the field for the Graveyard
                    QueueWindow(new WindowContext { Kind = WindowKind.MonsterLeftField, Seat = fromSeat, Subject = card }, $"{card} was sent to the Graveyard. Activate a card?");
                if (to == Zone.Graveyard && battleKiller != null && card != battleKiller)
                    card.DiedInBattleTurn = TurnNumber;
                if (to == Zone.Graveyard && battleKiller != null && card != battleKiller && battleKiller.Zone == Zone.MonsterZone)
                    FireTriggers(TriggerEvent.KilledInBattle, battleKiller, battleKiller.Seat, 0, card);   // Lunar Badger
                if (to == Zone.Graveyard && battleKiller != null && card != battleKiller)
                    FireTriggers(TriggerEvent.SentByBattle, card, card.Seat, 0, battleKiller);
                foreach (var equip in card.Equips.ToList())   // an Equip Card is destroyed when its monster leaves the field [RB p.53-54]
                    if (equip.Zone == Zone.SpellTrapZone)       // (not one that is leaving already: Hollow Keeper destroys its monster while it goes)
                        MoveCard(equip, Zone.Graveyard, MoveCause.Destroyed);
                card.Equips.Clear();
                card.ReturnControlAtEnd = false;
                card.ReturnControlOnTurn = 0;
                card.SummonedOnTurn = 0;   // Slate Golem only looks at the monsters that are still the summoned ones
                card.Doom = null;          // Jade Totem's mark ends when the monster leaves the field
                if (card.LinkedCard != null)   // "when that monster is destroyed, destroy this card" (Jad, 2026-11-19: only destroyed, not any way of leaving)
                {
                    var summoner = card.LinkedCard;
                    card.LinkedCard = null;
                    summoner.LinkedMonster = null;
                    if (cause == MoveCause.Destroyed && summoner.Zone == Zone.SpellTrapZone) MoveCard(summoner, Zone.Graveyard, MoveCause.Destroyed);
                }
                card.StatsSwappedOnTurn = 0;   // Night Harrier
                card.TokensOwed = 0;           // Cinder Sprite: the tokens she could still place are lost with her
                if (card.LockedBy != null)   // Dusk Totem: destroyed with the monster, but stays when the monster is offered as a Tribute
                {
                    var circle = card.LockedBy;
                    card.LockedBy = null;
                    circle.LockedMonster = null;
                    if (cause == MoveCause.Destroyed && circle.Zone == Zone.SpellTrapZone) MoveCard(circle, Zone.Graveyard, MoveCause.Destroyed);
                }
                card.AtkShift = 0;   // "loses 500 ATK" lasts only while it stays on the field
                card.DefShift = 0;
                card.TempAtk = 0;    // an "until the end of the turn" bonus (a boost card) ends too: a card that comes back is a new card
                card.TempDef = 0;
                card.LongAtk = 0;
                card.LongDef = 0;
                card.LongBonusEnds = 0;
            }
            if (from == Zone.SpellTrapZone)
            {
                // Stone Herald: an opponent's effect destroyed one or more of your Traps on the field.
                // PromptSource is the card whose effect is resolving right now.
                if (to == Zone.Graveyard && cause == MoveCause.Destroyed && card.IsSpellCard && PromptSource != null && PromptSource.Seat.Team != fromSeat.Team)
                    QueueWindow(new WindowContext { Kind = WindowKind.SpellDestroyed, Seat = fromSeat, Subject = card }, $"{card} was destroyed by {PromptSource}. Activate a card?");   // Gust
                if (to == Zone.Graveyard && cause == MoveCause.Destroyed && card.IsTrapCard && PromptSource != null && PromptSource.Seat.Team != fromSeat.Team)
                    QueueWindow(new WindowContext { Kind = WindowKind.TrapDestroyed, Seat = fromSeat, Subject = card }, $"{card} was destroyed by {PromptSource}. Activate a card?");
                if (card.HalvedMonsters != null)   // Ember Beacon: the halved monsters get their ATK back
                {
                    foreach (var (monster, lost, stamp) in card.HalvedMonsters)
                        if (monster.Zone == Zone.MonsterZone && monster.FieldStamp == stamp) monster.AtkShift += lost;   // (not one that left the field and came back)
                    card.HalvedMonsters = null;
                }
                if (card.LockedMonster != null)   // Dusk Totem: the monster is free again
                {
                    card.LockedMonster.LockedBy = null;
                    card.LockedMonster = null;
                }
                if (card.LinkedMonster != null)   // Ember Warden: if the card leaves the field, the monster it brought back goes too
                {
                    var linked = card.LinkedMonster;
                    card.LinkedMonster = null;
                    linked.LinkedCard = null;
                    if (linked.Zone == Zone.MonsterZone && !EffectNegated(card)) MoveCard(linked, Zone.Graveyard, MoveCause.Destroyed);
                }
            }
            if (to == Zone.Graveyard && IsFieldZone(from))
                FireTriggers(TriggerEvent.SentToGraveyard, card, card.Seat);   // Pale Mantle
            if (from == Zone.MonsterZone && cause == MoveCause.Destroyed)
                FireTriggers(TriggerEvent.Destroyed, card, card.Owner);   // Pale Warden
            if (to == Zone.Graveyard && from != Zone.Graveyard)
                FireTriggers(TriggerEvent.SentToGraveyardFromAnywhere, card, card.Owner);   // Archfiend of Gilfer: "When this card is sent to the GY" 
            if (from == Zone.Hand && to == Zone.Graveyard)   // a discard: Lunar Crane
            {
                QueueWindow(new WindowContext { Kind = WindowKind.HandDiscard, Seat = fromSeat, Subject = card }, $"{card} was discarded. Activate a card?");
                FireTriggers(TriggerEvent.OwnHandDiscard, null, fromSeat);
            }
            if (from == Zone.MonsterZone && to == Zone.Hand)   // Opal Mantle: one or more of your monsters went back from the field to the hand
                QueueWindow(new WindowContext { Kind = WindowKind.MonsterReturned, Seat = fromSeat, Subject = card }, $"{card} was returned to the hand. Activate a card?");
            if (card.BlockedZones != null || blockedZonesInPlay) RefreshBlockedZones();   // Gilded Golem: it moved, or a card that negates it did
            if (to == Zone.Graveyard && card.IsSpellCard && PromptSource != null && PromptSource.Seat.Team != card.Owner.Team) card.SentByFoeTurn = TurnNumber;   // Brass Crane
            if (to == Zone.Graveyard && from != Zone.Graveyard && !card.IsToken)
                FireTriggers(TriggerEvent.AnyToGraveyard, null, card.Owner, 0, card);   // Silver Harrier: from anywhere, a token is no card
            if (from == Zone.SpellTrapZone && card.EquippedTo != null)
            {
                var equipped = card.EquippedTo;
                equipped.Equips.Remove(card);
                if (equipped.OverrideSource == card) { equipped.TypeOverride = null; equipped.AttributeOverride = null; equipped.OverrideSource = null; }   // Pale Herald, Dusk Harrier
                if (card.EquipDrawsAttacks) equipped.AttractsAttacks = equipped.Equips.Any(e => e.EquipDrawsAttacks);
                card.EquippedTo = null;
                card.Counter = 0;
                if (card.ReturnsControlOnLeave && equipped.Zone == Zone.MonsterZone && equipped.Seat != equipped.Owner)   // Willow Harrier: the monster goes home
                    if (!ChangeControl(equipped, equipped.Owner)) MoveCard(equipped, Zone.Graveyard, MoveCause.Destroyed);   // (destroyed when its owner has no free zone)
                card.ReturnsControlOnLeave = false;
            }
        }
    }
}

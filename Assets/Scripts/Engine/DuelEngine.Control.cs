using System;
using System.Linq;

namespace DuelChaos.Engine
{
    // Control of monsters (Opal Warden, Dusk Sprite, Frost Beacon from the other Graveyard) and cards removed from play.
    // A card has an Owner (whose deck it came from) and a controller (card.Seat, whose field it stands on); see Card.Seat.
    public partial class DuelEngine
    {
        // The monster moves to a free Monster Zone of the new controller and keeps its position. false when it can not (no free zone).
        internal bool ChangeControl(Card card, Seat newController)
        {
            if (card.Zone != Zone.MonsterZone || card.Seat == newController || IsUnaffectedBy(card, EffectSource)) return false;   // a Spell Card does nothing to Hollow Herald
            int free = newController.FirstFreeMonsterZone();
            if (free < 0) return false;
            int from = Array.IndexOf(card.Seat.MonsterZones, card);
            card.Seat.MonsterZones[from] = null;
            newController.MonsterZones[free] = card;
            var oldController = card.Seat;
            card.PreviousController = oldController;
            card.Seat = newController;
            Send(new CardMovedMessage(card, newController, Zone.MonsterZone, Zone.MonsterZone, from, free, MoveCause.Other, oldController));
            if (card.IsFaceUp) FireTriggers(TriggerEvent.ControlChanged, card, newController, 0, card);   // Dusk Lantern, Frost Golem
            return true;
        }

        // Two monsters change places: each is now controlled by the other's controller (Dusk Sprite). They swap zones, so no free zone is needed.
        internal void SwapControl(Card a, Card b)
        {
            if (a.Zone != Zone.MonsterZone || b.Zone != Zone.MonsterZone || a.Seat == b.Seat) return;
            Seat seatA = a.Seat, seatB = b.Seat;
            int slotA = Array.IndexOf(seatA.MonsterZones, a), slotB = Array.IndexOf(seatB.MonsterZones, b);
            seatA.MonsterZones[slotA] = b;
            seatB.MonsterZones[slotB] = a;
            a.Seat = seatB;
            b.Seat = seatA;
            Send(new CardMovedMessage(a, seatB, Zone.MonsterZone, Zone.MonsterZone, slotA, slotB, MoveCause.Other, seatA));
            Send(new CardMovedMessage(b, seatA, Zone.MonsterZone, Zone.MonsterZone, slotB, slotA, MoveCause.Other, seatB));
        }

        // The End Phase: "until the end of the turn" bonuses end, and a card that stays for a number of the opponent's turns counts one more of them
        // (Thorn Totem: after the opponent's third turn it is destroyed, Docs/rules.md, Destroy).
        // 2v2: every turn of either opposing player counts, never the teammate's (2A, 2B, 2A).
        private void EndOfTurnUpkeep()
        {
            foreach (var monster in TurnOrder.SelectMany(seat => seat.Monsters))
            {
                monster.TempAtk = 0;
                monster.TempDef = 0;
                if (monster.LongBonusEnds != 0 && TurnNumber >= monster.LongBonusEnds)   // "until the end of your opponent's next turn" is over
                {
                    monster.LongAtk = 0;
                    monster.LongDef = 0;
                    monster.LongBonusEnds = 0;
                }
            }
            foreach (var worm in ActiveSeat.Team.Monsters.Where(m => m.ReturnsToHandAtEnd).ToList())   // Hollow Wisp
                MoveCard(worm, Zone.Hand);
            // Cinder Golem: a Spell Card that was not used goes back to its owner's Graveyard at the end of the turn.
            foreach (var borrowed in TurnOrder.SelectMany(seat => seat.Hand).Where(c => c.BorrowedOnTurn == TurnNumber).ToList())
            {
                borrowed.BorrowedOnTurn = 0;
                MoveCard(borrowed, Zone.Graveyard);
            }
            AnnounceStatChanges();   // the bonuses that ended now
        }

        // Tells the screen about every face-up monster whose ATK / DEF is not what the screen was last told (StatsChangedMessage). Called after every card move,
        // after every chain link and at the end of the turn, so a change that happens in steps reaches the screen in steps, in the order of the other messages.
        // A face-down monster shows nothing, so its numbers are only remembered.
        internal void AnnounceStatChanges()
        {
            foreach (var seat in TurnOrder)
                foreach (var card in seat.MonsterZones)
                {
                    if (card == null) continue;
                    int attack = card.Attack, defense = card.Defense;
                    if (!card.IsFaceUp || card.AnnouncedAttack < 0)
                    {
                        card.AnnouncedAttack = attack;
                        card.AnnouncedDefense = defense;
                        continue;
                    }
                    if (attack == card.AnnouncedAttack && defense == card.AnnouncedDefense) continue;
                    int fromAttack = card.AnnouncedAttack, fromDefense = card.AnnouncedDefense;
                    card.AnnouncedAttack = attack;
                    card.AnnouncedDefense = defense;
                    Send(new StatsChangedMessage(card, fromAttack, fromDefense, attack, defense));
                }
        }

        // End Phase: the monsters that were taken "until the end of the turn" go back to their owners. If the owner has no free zone the monster is destroyed.
        private void ReturnBorrowedMonsters()
        {
            foreach (var card in TurnOrder.SelectMany(seat => seat.Monsters).Where(c => c.ReturnControlAtEnd || c.ReturnControlOnTurn == TurnNumber).ToList())
            {
                card.ReturnControlAtEnd = false;
                card.ReturnControlOnTurn = 0;
                if (!ChangeControl(card, card.Owner))
                    MoveCard(card, Zone.Graveyard, MoveCause.Destroyed);
            }
        }

    }
}

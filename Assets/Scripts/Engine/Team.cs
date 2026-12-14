using System.Collections.Generic;
using System.Linq;

namespace DuelChaos.Engine
{
    // A team owns the life points. In 1v1 a team has one seat, in 2v2 it has two
    // seats that share the same life-point pool.
    public class Team
    {
        public int Index { get; }
        public int LifePoints { get; internal set; }   // "internal set": only engine code may change it
        public List<Seat> Seats { get; } = new List<Seat>();
        internal int NoBattleDamageTurn;    // the turn in which this team takes no battle damage (Ashen Badger)
        internal bool SkipNextDraw;         // this team skips its next Draw Phase (Mossy Wisp, Slate Beacon)
        internal int SummonLockTurn;        // the turn in which this team can not summon any monster (a summon-lock card), and the card that says so
        internal Card SummonLockedBy;

        public Team(int index, int lifePoints)
        {
            Index = index;
            LifePoints = lifePoints;
        }

        // Every monster on the field of any seat in this team.
        public IEnumerable<Card> Monsters => Seats.SelectMany(seat => seat.Monsters);

        // The team's Field Spell: in 2v2 a team has ONE between its two players (Docs/rules.md), so it is either seat's. Null = none.
        // (A plain loop, not LINQ: the screen asks for ATK / DEF every frame and Dusk Mantle gets here each time, so nothing may be allocated.)
        public Card FieldSpell
        {
            get
            {
                foreach (var seat in Seats)
                    if (seat.FieldSpell != null) return seat.FieldSpell;
                return null;
            }
        }

        public override string ToString() => "Team" + (Index + 1);
    }

    // A seat is one player at the table. It has its own deck, hand and field.
    public class Seat
    {
        public const int MonsterZoneCount = 5;
        public const int SpellTrapZoneCount = 5;

        public Team Team { get; }
        internal int LastMonsterLossTurn;   // the last turn a monster of this player was sent from the field to the Graveyard (Willow Sprite: the player's own monsters only)
        public int Index { get; }   // position inside the team: 0 = A, 1 = B
        internal bool SkipStandby;    // THIS player skips their next Standby Phase (Crimson Harrier)
        internal readonly bool[] BlockedMonsterZones = new bool[MonsterZoneCount];   // Gilded Golem: zones that cannot be used (DuelEngine.RefreshBlockedZones)
        internal int SkipTurnOn;        // Gamble: this player skips the turn with this number
        internal bool SkipNextDraw;   // THIS player skips their next Draw Phase (Mossy Wisp: the activator picks which opponent, Jad 2026-10-25)
        // Effects usable once per turn (Jade Wisp): card name -> the turn it was last used by this player.
        internal readonly Dictionary<string, int> EffectUsedOnTurn = new Dictionary<string, int>();

        // Top of the deck is the LAST element: drawing = remove from the end, which is cheap for a List.
        public List<Card> Deck { get; }
        public List<Card> Hand { get; } = new List<Card>();
        public List<Card> Graveyard { get; } = new List<Card>();
        public List<Card> Banished { get; } = new List<Card>();   // removed from play
        public List<Card> ExtraDeck { get; } = new List<Card>();  // the Fusion Deck (rulebook section 5): Fusion Monsters, not counted in the Deck

        // Fixed slots: an empty slot is null.
        public Card[] MonsterZones { get; } = new Card[MonsterZoneCount];
        public Card[] SpellTrapZones { get; } = new Card[SpellTrapZoneCount];
        public Card[] FieldZones { get; } = new Card[1];   // the Field Zone: one slot, an array so MoveCard treats it like the other fixed zones
        public Card FieldSpell => FieldZones[0];

        // The monsters on the field, skipping empty slots and a monster that is already destroyed by battle and only waits to leave (Card.DestroyedByBattle).
        public IEnumerable<Card> Monsters => MonsterZones.Where(card => card != null && !card.DestroyedByBattle);

        // A Monster Zone that is empty and not blocked by Gilded Golem: where a monster may arrive.
        public bool HasFreeMonsterZone => FirstFreeMonsterZone() >= 0;
        public bool IsMonsterZoneBlocked(int index) => BlockedMonsterZones[index];

        internal int FirstFreeMonsterZone()
        {
            for (int i = 0; i < MonsterZones.Length; i++)
                if (MonsterZones[i] == null && !BlockedMonsterZones[i]) return i;
            return -1;
        }

        // The other player of the same team (2v2), or null in 1v1. (A plain loop for the same reason as Team.FieldSpell.)
        public Seat Teammate
        {
            get
            {
                foreach (var seat in Team.Seats)
                    if (seat != this) return seat;
                return null;
            }
        }

        // "1A", "2B": the team number and the seat letter, as the screen and the log name a player.
        public string Label => $"{Team.Index + 1}{(char)('A' + Index)}";

        // Turn number of this seat's last normal summon or set (0 = never).
        internal int NormalSummonedOnTurn;

        public Seat(Team team, int index, List<Card> deck)
        {
            Team = team;
            Index = index;
            Deck = deck;
            foreach (var card in deck)
            {
                card.Seat = this;
                card.Zone = Zone.Deck;
            }
        }

        // Example: "Team1_A", "Team2_B". Matches the naming in the spec.
        public override string ToString() => Team + "_" + (char)('A' + Index);
    }
}

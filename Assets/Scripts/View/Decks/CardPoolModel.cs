using System;
using System.Collections.Generic;
using System.Linq;
using DuelChaos.Engine;

namespace DuelChaos.View
{
    // The filters of the card pool browser. Each one is made from a field cards.json really has:
    // Kind = stats.category, Attribute = stats.attribute, MonsterType = stats.monster_type, MonsterKind = stats.monster_kind, Level = stats.level,
    // Attack / Defense = stats.atk / stats.def in bands of 1,000, SpellTrapType = stats.card_type of a spell or trap. cards.json has no rarity.
    public enum PoolFilter { Kind, Attribute, MonsterType, MonsterKind, Level, Attack, Defense, SpellTrapType }

    public enum PoolSort { Name, Level, Attack, Defense }

    // The quick filter of the builder's chip row: one of five, which sets the Kind and Monster kind filters.
    public enum PoolChip { All, Monsters, Spells, Traps, Fusion }

    // One card of the pool with everything a row shows, made once (a row binds it without making a string).
    public sealed class PoolCard
    {
        public readonly CardData Data;
        public readonly string Code, Name, TypeLine, Stats, Effect;   // Stats = "" for a spell or trap
        public readonly bool IsMonster;
        public readonly int Level, Attack, Defense;
        public readonly CardFrame Frame;
        private readonly string[] values;   // the card's value for each PoolFilter, null = the filter does not apply to it

        public PoolCard(CardData data)
        {
            Data = data;
            Code = data.image_code ?? "";
            Name = data.name ?? "";
            Effect = data.description ?? "";
            var stats = data.stats ?? new CardStats();
            IsMonster = stats.category == "Monster";
            string cardType = stats.card_type ?? "";
            values = new string[Enum.GetValues(typeof(PoolFilter)).Length];
            values[(int)PoolFilter.Kind] = stats.category;
            if (IsMonster)
            {
                Level = stats.level; Attack = stats.atk; Defense = stats.def;
                string attribute = stats.attribute ?? "";
                TypeLine = attribute.Length > 0 ? $"{attribute.ToUpperInvariant()} · {cardType}" : cardType;
                Stats = $"LV {Level} · ATK {Attack} / DEF {Defense}";
                values[(int)PoolFilter.Attribute] = Nothing(attribute);
                values[(int)PoolFilter.MonsterType] = Nothing(stats.monster_type);
                values[(int)PoolFilter.MonsterKind] = Nothing(stats.monster_kind);
                values[(int)PoolFilter.Level] = Level.ToString();
                values[(int)PoolFilter.Attack] = CardPoolModel.Band(Attack);
                values[(int)PoolFilter.Defense] = CardPoolModel.Band(Defense);
                Frame = stats.monster_kind == "Effect" ? CardFrame.Effect : stats.monster_kind == "Fusion" ? CardFrame.Fusion : stats.monster_kind == "Ritual" ? CardFrame.Ritual : CardFrame.Normal;
            }
            else
            {
                TypeLine = cardType;
                Stats = "";
                values[(int)PoolFilter.SpellTrapType] = Nothing(cardType);
                Frame = stats.category == "Trap" ? CardFrame.Trap : CardFrame.Spell;
            }
        }

        public string Value(PoolFilter filter) => values[(int)filter];

        private static string Nothing(string text) => string.IsNullOrEmpty(text) ? null : text;
    }

    // What the card pool browser shows (deck builder stop 3a): the pool, a name search, the filters, a sort. AND between groups, OR inside a group.
    // Every change makes the result list again (a pool is a few hundred cards); nothing runs per frame. No Unity objects.
    // The filters are shared: the deck grid of the builder asks Matches for each of its cards, the pool drawer lists Results. Scope can narrow the pool to a subset;
    // the deck grid ignores it.
    public sealed class CardPoolModel
    {
        public static readonly string[] Bands = { "0-999", "1000-1999", "2000-2999", "3000+" };
        private static readonly string[] Kinds = { "Monster", "Spell", "Trap" };
        private static readonly string[] MonsterKinds = { "Normal", "Effect", "Fusion", "Ritual" };

        private readonly List<PoolCard> all;
        private readonly Dictionary<string, PoolCard> byCode;
        private readonly List<PoolCard> results = new List<PoolCard>();
        private readonly string[][] options;
        private readonly HashSet<string>[] on;
        private string search = "";
        private PoolSort sort;
        private PoolChip chip;

        public CardPoolModel(IEnumerable<CardData> pool)
        {
            all = pool.Select(data => new PoolCard(data)).ToList();
            byCode = new Dictionary<string, PoolCard>(StringComparer.OrdinalIgnoreCase);
            foreach (var card in all) byCode[card.Code] = card;
            int groups = Enum.GetValues(typeof(PoolFilter)).Length;
            on = new HashSet<string>[groups];
            options = new string[groups][];
            for (int i = 0; i < groups; i++) on[i] = new HashSet<string>();
            options[(int)PoolFilter.Kind] = Kinds;
            options[(int)PoolFilter.Attribute] = Distinct(PoolFilter.Attribute);
            options[(int)PoolFilter.MonsterType] = Distinct(PoolFilter.MonsterType);
            options[(int)PoolFilter.MonsterKind] = MonsterKinds.Where(k => all.Any(c => c.Value(PoolFilter.MonsterKind) == k))
                .Concat(Distinct(PoolFilter.MonsterKind).Except(MonsterKinds)).ToArray();
            options[(int)PoolFilter.Level] = all.Where(c => c.IsMonster && c.Level > 0).Select(c => c.Level).Distinct().OrderBy(l => l).Select(l => l.ToString()).ToArray();
            options[(int)PoolFilter.Attack] = options[(int)PoolFilter.Defense] = Bands;
            options[(int)PoolFilter.SpellTrapType] = Distinct(PoolFilter.SpellTrapType);
            Refresh();
        }

        public IReadOnlyList<PoolCard> Results => results;
        public int PoolSize { get; private set; }   // the cards in scope, whatever the filters say

        // Null = every card. Setting it refreshes (an object initializer sets it after the constructor's Refresh); call Refresh again whenever what it answers may
        // have changed (a new picture of the collection).
        private Func<PoolCard, bool> scope;
        public Func<PoolCard, bool> Scope
        {
            get => scope;
            set { scope = value; Refresh(); }
        }

        // The card of the pool with this code, null for any other.
        public PoolCard CardOf(string code) => code != null && byCode.TryGetValue(code, out var card) ? card : null;

        public string Search
        {
            get => search;
            set { search = (value ?? "").Trim(); Refresh(); }
        }

        public PoolSort Sort
        {
            get => sort;
            set { sort = value; Refresh(); }
        }

        public PoolChip Chip => chip;

        // One of the five chips (All clears both groups it controls).
        public void SetChip(PoolChip next)
        {
            chip = next;
            on[(int)PoolFilter.Kind].Clear();
            on[(int)PoolFilter.MonsterKind].Clear();
            if (next == PoolChip.Monsters) on[(int)PoolFilter.Kind].Add("Monster");
            else if (next == PoolChip.Spells) on[(int)PoolFilter.Kind].Add("Spell");
            else if (next == PoolChip.Traps) on[(int)PoolFilter.Kind].Add("Trap");
            else if (next == PoolChip.Fusion) on[(int)PoolFilter.MonsterKind].Add("Fusion");
            Refresh();
        }

        // A drop-down: exactly one option of the group, or none (null = any).
        public void SetOnly(PoolFilter group, string option)
        {
            var set = on[(int)group];
            set.Clear();
            if (option != null) set.Add(option);
            Refresh();
        }

        public string Only(PoolFilter group) => on[(int)group].FirstOrDefault();

        // The narrowing filters of the card fields (the search is counted by AnyActive).
        public int ActiveFilters { get { int n = 0; for (int g = 0; g < on.Length; g++) n += on[g].Count; return n; } }

        public bool AnyActive => search.Length > 0 || ActiveFilters > 0;

        public IReadOnlyList<string> Options(PoolFilter group) => options[(int)group];
        public bool IsOn(PoolFilter group, string option) => on[(int)group].Contains(option);

        public void Toggle(PoolFilter group, string option)
        {
            var set = on[(int)group];
            if (!set.Remove(option)) set.Add(option);
            Refresh();
        }

        // Every filter off, the chip too; the search and the sort stay.
        public void ClearFilters()
        {
            chip = PoolChip.All;
            ClearFields();
            Refresh();
        }

        private void ClearFields() { for (int g = 0; g < on.Length; g++) on[g].Clear(); }

        // The search and every filter off. The sort stays: it is a way to look, not a narrowing.
        public void Clear()
        {
            search = "";
            chip = PoolChip.All;
            ClearFields();
            Refresh();
        }

        // The cards of the pool for which hasPicture says no (the dev list of missing pictures).
        public List<PoolCard> WithoutPicture(Func<PoolCard, bool> hasPicture) => all.Where(c => !hasPicture(c)).OrderBy(c => c.Code, StringComparer.Ordinal).ToList();

        public static string Band(int points) => points < 1000 ? Bands[0] : points < 2000 ? Bands[1] : points < 3000 ? Bands[2] : Bands[3];

        private string[] Distinct(PoolFilter filter) =>
            all.Select(c => c.Value(filter)).Where(v => v != null).Distinct().OrderBy(v => v, StringComparer.Ordinal).ToArray();

        // The search and the filters, not the scope.
        public bool Matches(PoolCard card)
        {
            // The search reads the name and the effect text, so "destroy" finds every card that destroys something.
            if (search.Length > 0 && card.Name.IndexOf(search, StringComparison.OrdinalIgnoreCase) < 0 && card.Effect.IndexOf(search, StringComparison.OrdinalIgnoreCase) < 0) return false;
            for (int g = 0; g < on.Length; g++)
            {
                if (on[g].Count == 0) continue;
                string value = card.Value((PoolFilter)g);
                if (value == null || !on[g].Contains(value)) return false;
            }
            return true;
        }

        public void Refresh()
        {
            results.Clear();
            PoolSize = 0;
            foreach (var card in all)
            {
                if (Scope != null && !Scope(card)) continue;
                PoolSize++;
                if (Matches(card)) results.Add(card);
            }
            results.Sort(Compare);
        }

        // A total order (the code decides last), so the same pool gives the same list on every run and in any input order.
        public int Compare(PoolCard a, PoolCard b)
        {
            int c = 0;
            if (sort != PoolSort.Name)
            {
                if (a.IsMonster != b.IsMonster) return a.IsMonster ? -1 : 1;   // spells and traps after the monsters
                int x = sort == PoolSort.Level ? a.Level : sort == PoolSort.Attack ? a.Attack : a.Defense;
                int y = sort == PoolSort.Level ? b.Level : sort == PoolSort.Attack ? b.Attack : b.Defense;
                c = y.CompareTo(x);   // high first
            }
            if (c == 0) c = string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase);
            if (c == 0) c = string.CompareOrdinal(a.Code, b.Code);
            return c;
        }
    }
}

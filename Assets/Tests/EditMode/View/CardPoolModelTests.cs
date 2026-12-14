using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using DuelChaos.Engine;

namespace DuelChaos.View.Tests
{
    // The card pool browser's model (deck builder stop 3a): search, the filters made from the fields cards.json really has, the sort, clear-all.
    public class CardPoolModelTests
    {
        private static CardData Monster(string code, string name, string attribute, int level, int atk, int def, string kind, string type) => new CardData
        {
            image_code = code, name = name, description = "",
            stats = new CardStats { category = "Monster", card_type = type + " / " + kind, attribute = attribute, level = level, atk = atk, def = def, monster_kind = kind, monster_type = type },
        };

        private static CardData SpellTrap(string code, string name, string category, string cardType) => new CardData
        {
            image_code = code, name = name, description = "", stats = new CardStats { category = category, card_type = cardType },
        };

        private static List<CardData> Pool() => new List<CardData>
        {
            Monster("A1", "Alpha Dragon", "Dark", 4, 1800, 1200, "Effect", "Dragon"),
            Monster("A2", "beta warrior", "Earth", 4, 1500, 2000, "Normal", "Warrior"),
            Monster("A3", "Gamma Fiend", "Dark", 7, 2800, 2000, "Normal", "Fiend"),
            Monster("A4", "Delta Fusion", "Light", 8, 3000, 2500, "Fusion", "Dragon"),
            Monster("A5", "Épsilon Mage", "Water", 3, 900, 0, "Normal", "Spellcaster"),
            Monster("A6", "Zeta Ritual", "Fire", 6, 2300, 1900, "Ritual", "Pyro"),
            SpellTrap("S1", "Alpha Spell", "Spell", "Spell (Normal)"),
            SpellTrap("S2", "Beta Equip", "Spell", "Spell (Equip/Field)"),
            SpellTrap("T1", "Alpha Trap", "Trap", "Trap (Continuous)"),
            SpellTrap("T2", "Counter Net", "Trap", "Trap (Normal/Counter)"),
        };

        private static CardPoolModel Model() => new CardPoolModel(Pool());
        private static string[] Names(CardPoolModel m) => m.Results.Select(r => r.Name).ToArray();
        private static string[] Codes(CardPoolModel m) => m.Results.Select(r => r.Code).ToArray();

        // ---- start state ----

        [Test]
        public void ItStartsWithTheWholePoolSortedByName()
        {
            var m = Model();
            Assert.AreEqual(10, m.Results.Count);
            Assert.AreEqual(10, m.PoolSize);
            // (ordinal, case ignored: the same on every platform; a letter with an accent sorts after Z)
            Assert.AreEqual(new[] { "Alpha Dragon", "Alpha Spell", "Alpha Trap", "Beta Equip", "beta warrior", "Counter Net", "Delta Fusion", "Gamma Fiend", "Zeta Ritual", "Épsilon Mage" }, Names(m));
            Assert.IsFalse(m.AnyActive);
            Assert.AreEqual(0, m.ActiveFilters);
        }

        [Test]
        public void ARowKnowsItsTypeLineAndStatsAsReadyMadeText()
        {
            var m = Model();
            var dragon = m.Results.First(r => r.Code == "A1");
            Assert.AreEqual("DARK · Dragon / Effect", dragon.TypeLine);
            Assert.AreEqual("LV 4 · ATK 1800 / DEF 1200", dragon.Stats);
            Assert.IsTrue(dragon.IsMonster);
            var spell = m.Results.First(r => r.Code == "S1");
            Assert.AreEqual("Spell (Normal)", spell.TypeLine);
            Assert.AreEqual("", spell.Stats);
            Assert.IsFalse(spell.IsMonster);
        }

        [Test]
        public void TheFrameFollowsTheCardKind()
        {
            var m = Model();
            Assert.AreEqual(CardFrame.Effect, m.Results.First(r => r.Code == "A1").Frame);
            Assert.AreEqual(CardFrame.Normal, m.Results.First(r => r.Code == "A2").Frame);
            Assert.AreEqual(CardFrame.Fusion, m.Results.First(r => r.Code == "A4").Frame);
            Assert.AreEqual(CardFrame.Ritual, m.Results.First(r => r.Code == "A6").Frame);
            Assert.AreEqual(CardFrame.Spell, m.Results.First(r => r.Code == "S1").Frame);
            Assert.AreEqual(CardFrame.Trap, m.Results.First(r => r.Code == "T2").Frame);
        }

        // ---- search ----

        [TestCase("alpha", 3)]
        [TestCase("ALPHA", 3)]
        [TestCase("  alpha  ", 3)]
        [TestCase("ha ", 3)]          // partial, anywhere in the name, the trim drops the trailing space
        [TestCase("dragon", 1)]
        [TestCase("épsilon", 1)]
        [TestCase("ÉPSILON", 1)]
        [TestCase("zzz", 0)]
        [TestCase("", 10)]
        [TestCase("   ", 10)]
        public void SearchIsCaseInsensitiveTrimmedAndPartial(string text, int expected)
        {
            var m = Model();
            m.Search = text;
            Assert.AreEqual(expected, m.Results.Count, text);
        }

        [Test]
        public void SearchLooksAtTheNameOnlyNotTheCodeOrTheTypeLine()
        {
            var m = Model();
            m.Search = "A1";
            Assert.AreEqual(0, m.Results.Count);
            m.Search = "Fiend";
            Assert.AreEqual(new[] { "Gamma Fiend" }, Names(m));
            m.Search = "Normal";
            Assert.AreEqual(0, m.Results.Count, "'Normal' is in the type line of two cards, not in a name");
        }

        [Test]
        public void ASearchOf500CharactersFindsNothingAndHurtsNothing()
        {
            var m = Model();
            m.Search = new string('a', 500);
            Assert.AreEqual(0, m.Results.Count);
            m.Search = "Alpha" + new string(' ', 495);
            Assert.AreEqual(3, m.Results.Count, "(spaces around the text are dropped)");
            m.Search = null;
            Assert.AreEqual(10, m.Results.Count, "null is no search");
        }

        [Test]
        public void SearchAndFilterGroupsNarrowEachOther()
        {
            var m = Model();
            m.Toggle(PoolFilter.Kind, "Spell");
            m.Search = "alpha";
            Assert.AreEqual(new[] { "Alpha Spell" }, Names(m));
        }

        // ---- the filters: one test per group ----

        [Test]
        public void KindFiltersMonsterSpellTrap()
        {
            var m = Model();
            m.Toggle(PoolFilter.Kind, "Trap");
            Assert.AreEqual(new[] { "Alpha Trap", "Counter Net" }, Names(m));
            m.Toggle(PoolFilter.Kind, "Spell");
            Assert.AreEqual(4, m.Results.Count, "two options of one group are OR");
            m.Toggle(PoolFilter.Kind, "Trap"); m.Toggle(PoolFilter.Kind, "Spell");
            Assert.AreEqual(10, m.Results.Count, "all options off = no filter");
            Assert.AreEqual(new[] { "Monster", "Spell", "Trap" }, m.Options(PoolFilter.Kind));
        }

        [Test]
        public void AttributeFiltersMonstersAndDropsEveryCardWithoutOne()
        {
            var m = Model();
            m.Toggle(PoolFilter.Attribute, "Dark");
            Assert.AreEqual(new[] { "Alpha Dragon", "Gamma Fiend" }, Names(m));
            m.Toggle(PoolFilter.Attribute, "Water");
            Assert.AreEqual(3, m.Results.Count);
            Assert.AreEqual(new[] { "Dark", "Earth", "Fire", "Light", "Water" }, m.Options(PoolFilter.Attribute));
        }

        [Test]
        public void MonsterTypeFilters()
        {
            var m = Model();
            m.Toggle(PoolFilter.MonsterType, "Dragon");
            Assert.AreEqual(new[] { "Alpha Dragon", "Delta Fusion" }, Names(m));
            Assert.AreEqual(new[] { "Dragon", "Fiend", "Pyro", "Spellcaster", "Warrior" }, m.Options(PoolFilter.MonsterType));
        }

        [Test]
        public void MonsterKindFiltersNormalEffectFusionRitual()
        {
            var m = Model();
            m.Toggle(PoolFilter.MonsterKind, "Normal");
            Assert.AreEqual(new[] { "beta warrior", "Gamma Fiend", "Épsilon Mage" }, Names(m));
            m.Toggle(PoolFilter.MonsterKind, "Ritual");
            Assert.AreEqual(4, m.Results.Count);
            Assert.AreEqual(new[] { "Normal", "Effect", "Fusion", "Ritual" }, m.Options(PoolFilter.MonsterKind));
        }

        [Test]
        public void LevelFiltersExactLevelsAndIsMadeFromTheLevelsThePoolHas()
        {
            var m = Model();
            m.Toggle(PoolFilter.Level, "4");
            Assert.AreEqual(new[] { "Alpha Dragon", "beta warrior" }, Names(m));
            m.Toggle(PoolFilter.Level, "8");
            Assert.AreEqual(3, m.Results.Count);
            Assert.AreEqual(new[] { "3", "4", "6", "7", "8" }, m.Options(PoolFilter.Level), "numeric order, no spells' level 0");
        }

        [TestCase("0-999", new[] { "Épsilon Mage" })]
        [TestCase("1000-1999", new[] { "Alpha Dragon", "beta warrior" })]
        [TestCase("2000-2999", new[] { "Gamma Fiend", "Zeta Ritual" })]
        [TestCase("3000+", new[] { "Delta Fusion" })]
        public void AttackBandsCoverMonstersOnlyAndSpellsWithAttack0AreNotInTheLowBand(string band, string[] expected)
        {
            var m = Model();
            m.Toggle(PoolFilter.Attack, band);
            Assert.AreEqual(expected, Names(m));
        }

        [TestCase("0-999", new[] { "Épsilon Mage" })]
        [TestCase("1000-1999", new[] { "Alpha Dragon", "Zeta Ritual" })]
        [TestCase("2000-2999", new[] { "beta warrior", "Delta Fusion", "Gamma Fiend" })]
        [TestCase("3000+", new string[0])]
        public void DefenceBandsFilterMonsters(string band, string[] expected)
        {
            var m = Model();
            m.Toggle(PoolFilter.Defense, band);
            Assert.AreEqual(expected, Names(m));
        }

        [Test]
        public void TheBandsAreTheSameFourEverywhere()
        {
            var m = Model();
            var bands = new[] { "0-999", "1000-1999", "2000-2999", "3000+" };
            Assert.AreEqual(bands, m.Options(PoolFilter.Attack));
            Assert.AreEqual(bands, m.Options(PoolFilter.Defense));
        }

        [Test]
        public void SpellTrapTypeFiltersByTheCardTypeOfSpellsAndTraps()
        {
            var m = Model();
            m.Toggle(PoolFilter.SpellTrapType, "Spell (Continuous)");
            Assert.AreEqual(0, m.Results.Count, "an option the pool does not have is allowed and finds nothing");
            m.Toggle(PoolFilter.SpellTrapType, "Spell (Continuous)");
            m.Toggle(PoolFilter.SpellTrapType, "Trap (Continuous)");
            Assert.AreEqual(new[] { "Alpha Trap" }, Names(m));
            Assert.AreEqual(new[] { "Spell (Equip/Field)", "Spell (Normal)", "Trap (Continuous)", "Trap (Normal/Counter)" }, m.Options(PoolFilter.SpellTrapType));
        }

        // ---- combinations ----

        [Test]
        public void GroupsAreAndedAndOptionsInsideAGroupAreOred()
        {
            var m = Model();
            m.Toggle(PoolFilter.Attribute, "Dark");
            m.Toggle(PoolFilter.Attribute, "Light");     // Dark OR Light: Alpha Dragon, Gamma Fiend, Delta Fusion
            m.Toggle(PoolFilter.MonsterType, "Dragon");  // AND Dragon: Alpha Dragon, Delta Fusion
            Assert.AreEqual(new[] { "Alpha Dragon", "Delta Fusion" }, Names(m));
            m.Toggle(PoolFilter.Level, "8");              // AND level 8
            Assert.AreEqual(new[] { "Delta Fusion" }, Names(m));
            Assert.AreEqual(4, m.ActiveFilters);
        }

        [Test]
        public void AMonsterFilterNextToASpellKindFindsNothing()
        {
            var m = Model();
            m.Toggle(PoolFilter.Kind, "Spell");
            m.Toggle(PoolFilter.Attribute, "Dark");
            Assert.AreEqual(0, m.Results.Count);
        }

        [Test]
        public void EmptyResultsAreAnEmptyListNotNull()
        {
            var m = Model();
            m.Search = "nothing like this";
            Assert.IsNotNull(m.Results);
            Assert.AreEqual(0, m.Results.Count);
            Assert.IsTrue(m.AnyActive);
        }

        [Test]
        public void ClearAllDropsTheSearchAndEveryFilterButKeepsTheSort()
        {
            var m = Model();
            m.Search = "alpha";
            m.Toggle(PoolFilter.Kind, "Monster");
            m.Toggle(PoolFilter.Level, "4");
            m.Sort = PoolSort.Attack;
            Assert.IsTrue(m.AnyActive);
            m.Clear();
            Assert.AreEqual("", m.Search);
            Assert.AreEqual(0, m.ActiveFilters);
            Assert.IsFalse(m.AnyActive);
            Assert.IsFalse(m.IsOn(PoolFilter.Kind, "Monster"));
            Assert.AreEqual(10, m.Results.Count);
            Assert.AreEqual(PoolSort.Attack, m.Sort);
        }

        [Test]
        public void ToggleSwitchesAnOptionAndIsOnReportsIt()
        {
            var m = Model();
            Assert.IsFalse(m.IsOn(PoolFilter.Kind, "Trap"));
            m.Toggle(PoolFilter.Kind, "Trap");
            Assert.IsTrue(m.IsOn(PoolFilter.Kind, "Trap"));
            m.Toggle(PoolFilter.Kind, "Trap");
            Assert.IsFalse(m.IsOn(PoolFilter.Kind, "Trap"));
        }

        // ---- sort ----

        [Test]
        public void SortByLevelPutsTheHighestFirstAndSpellsAndTrapsLastByName()
        {
            var m = Model();
            m.Sort = PoolSort.Level;
            Assert.AreEqual(new[] { "Delta Fusion", "Gamma Fiend", "Zeta Ritual", "Alpha Dragon", "beta warrior", "Épsilon Mage", "Alpha Spell", "Alpha Trap", "Beta Equip", "Counter Net" }, Names(m));
        }

        [Test]
        public void SortByAttackAndByDefenceAreHighestFirstWithTiesByName()
        {
            var m = Model();
            m.Sort = PoolSort.Attack;
            Assert.AreEqual(new[] { "Delta Fusion", "Gamma Fiend", "Zeta Ritual", "Alpha Dragon", "beta warrior", "Épsilon Mage" }, Names(m).Take(6).ToArray());
            m.Sort = PoolSort.Defense;
            Assert.AreEqual(new[] { "Delta Fusion", "beta warrior", "Gamma Fiend", "Zeta Ritual", "Alpha Dragon", "Épsilon Mage" }, Names(m).Take(6).ToArray());
        }

        [Test]
        public void TheSortIsTheSameWhateverOrderThePoolComesIn()
        {
            var forward = new CardPoolModel(Pool());
            var backward = new CardPoolModel(Enumerable.Reverse(Pool()));
            foreach (PoolSort sort in System.Enum.GetValues(typeof(PoolSort)))
            {
                forward.Sort = backward.Sort = sort;
                Assert.AreEqual(Codes(forward), Codes(backward), sort.ToString());
            }
        }

        [Test]
        public void TwoCardsWithTheSameNameAndStatsKeepAFixedOrderByCode()
        {
            var pool = new List<CardData>
            {
                Monster("Z9", "Twin", "Dark", 4, 1000, 1000, "Normal", "Fiend"),
                Monster("A0", "Twin", "Dark", 4, 1000, 1000, "Normal", "Fiend"),
            };
            foreach (PoolSort sort in System.Enum.GetValues(typeof(PoolSort)))
            {
                var m = new CardPoolModel(pool) { Sort = sort };
                Assert.AreEqual(new[] { "A0", "Z9" }, Codes(m), sort.ToString());
            }
        }

        [Test]
        public void ChangingTheSortKeepsTheFilters()
        {
            var m = Model();
            m.Toggle(PoolFilter.Kind, "Trap");
            m.Sort = PoolSort.Level;
            Assert.AreEqual(2, m.Results.Count);
        }

        // ---- the real pool ----

        [Test]
        public void TheRealPoolIsSortedAndEveryFilterOptionFindsSomething()
        {
            var m = new CardPoolModel(DeckCatalog.Pool);
            Assert.AreEqual(DeckCatalog.Pool.Count, m.PoolSize);
            Assert.AreEqual(DeckCatalog.Pool.Count, m.Results.Count);
            for (int i = 1; i < m.Results.Count; i++)
                Assert.LessOrEqual(string.Compare(m.Results[i - 1].Name, m.Results[i].Name, System.StringComparison.OrdinalIgnoreCase), 0, "sorted by name at " + i);
            foreach (PoolFilter group in System.Enum.GetValues(typeof(PoolFilter)))
            {
                if (group == PoolFilter.Attack || group == PoolFilter.Defense) continue;   // (fixed bands: the top one may be empty in a small pool)
                foreach (string option in m.Options(group))
                {
                    m.Clear();
                    m.Toggle(group, option);
                    Assert.Greater(m.Results.Count, 0, group + " " + option);
                }
            }
        }

        [Test]
        public void TheRealPoolGivesTheSameOrderTwice()
        {
            var a = new CardPoolModel(DeckCatalog.Pool) { Sort = PoolSort.Attack };
            var b = new CardPoolModel(DeckCatalog.Pool) { Sort = PoolSort.Attack };
            Assert.AreEqual(Codes(a), Codes(b));
        }

        [Test]
        public void TheRealPoolCardsWithoutAPictureAreListedByCode()
        {
            var m = new CardPoolModel(DeckCatalog.Pool);
            var none = m.WithoutPicture(card => card.Code == m.Results[0].Code);
            Assert.AreEqual(DeckCatalog.Pool.Count - 1, none.Count);
            Assert.IsFalse(none.Any(c => c.Code == m.Results[0].Code));
        }
    
        // ---- the filters of the builder's bar ----

        [Test]
        public void MonsterTypeAndAttackBandNarrowTogetherWithLevelAndAttribute()
        {
            var m = Model();
            m.SetOnly(PoolFilter.Level, "4");
            m.SetOnly(PoolFilter.Attribute, "Dark");
            m.SetOnly(PoolFilter.MonsterType, "Dragon");
            m.SetOnly(PoolFilter.Attack, "1000-1999");
            Assert.AreEqual(4, m.ActiveFilters);
            Assert.AreEqual(new[] { "Alpha Dragon" }, Names(m));
        }

        // ---- the scope (the cards a player may take) and the shared filters ----

        [Test]
        public void TheScopeNarrowsTheListAndPoolSizeButNotMatches()
        {
            var m = Model();
            int all = m.PoolSize;
            var first = m.Results[0];
            m.Scope = card => card.Code == first.Code;
            m.Refresh();
            Assert.AreEqual(1, m.PoolSize);
            CollectionAssert.AreEqual(new[] { first }, m.Results);
            Assert.IsTrue(m.Matches(m.Results[0]));
            Assert.IsTrue(m.Matches(m.CardOf("A2")), "the deck grid asks Matches and ignores the scope");
            m.Search = "zzzzzzzz";
            Assert.AreEqual(1, m.PoolSize, "the filters do not change what is in scope");
            Assert.AreEqual(0, m.Results.Count);
            m.Scope = null; m.Search = "";
            Assert.AreEqual(all, m.PoolSize);
        }

        [Test]
        public void ClearFiltersTurnsEveryFilterAndTheChipOffButKeepsTheSearchAndTheSort()
        {
            var m = Model();
            m.SetChip(PoolChip.Monsters);
            m.SetOnly(PoolFilter.Defense, "2000-2999");
            m.SetOnly(PoolFilter.SpellTrapType, "Spell (Normal)");
            m.Sort = PoolSort.Attack;
            m.Search = "a";
            m.ClearFilters();
            Assert.AreEqual(0, m.ActiveFilters);
            Assert.AreEqual(PoolChip.All, m.Chip);
            Assert.AreEqual("a", m.Search);
            Assert.AreEqual(PoolSort.Attack, m.Sort);
        }
    }
}

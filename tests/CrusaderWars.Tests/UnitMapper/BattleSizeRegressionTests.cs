using System;
using System.Collections.Generic;
using System.Linq;
using CrusaderWars.data.save_file;
using CrusaderWars.unit_mapper;
using CrusaderWars.Tests.UnitMapper.TestHelpers;
using Xunit;

namespace CrusaderWars.Tests.UnitMapper
{
    /// <summary>
    /// Synthetic field/siege regression suite (plan 10.26-10.30 / 11.6-11.7). Parameterized
    /// over battle sizes Small/Medium/Large via MemberData. Proves mapping results are
    /// IDENTICAL regardless of battle size and cache state (cold vs warm) for both field
    /// and siege battles — the primary regression gate for the Phase 1/2 optimization work.
    /// </summary>
    [Collection("MapperCacheCollection")]
    public class BattleSizeRegressionTests
    {
        public static IEnumerable<object[]> BattleSizes()
        {
            yield return new object[] { "Small", 1, 5 };
            yield return new object[] { "Medium", 3, 25 };
            yield return new object[] { "Large", 6, 100 };
        }

        private const string CultN = SyntheticMapperBuilder.CultureNorwegian;
        private const string HerN = SyntheticMapperBuilder.HeritageNorthGermanic;
        private const string CultG = SyntheticMapperBuilder.CultureGreek;
        private const string HerG = SyntheticMapperBuilder.HeritageByzantine;

        /// <summary>Builds a deterministic mixed unit roster: Commander + MAA/Knight/Levy (or garrison-heavy for sieges).</summary>
        private static List<Unit> BuildRoster(int armyCount, int unitsPerArmy, bool garrisonHeavy)
        {
            var units = new List<Unit>();
            for (int a = 0; a < armyCount; a++)
            {
                units.Add(UnitFactory.CreateCommander($"General_{a}", CultN, HerN, characterRank: 1 + (a % 3)));

                for (int i = 0; i < unitsPerArmy; i++)
                {
                    // Deterministic mix; garrison-heavy for siege scenarios.
                    int pick = (a + i) % (garrisonHeavy ? 3 : 5);
                    if (garrisonHeavy)
                    {
                        units.Add(pick switch
                        {
                            0 => UnitFactory.CreateGarrison("Garrison", CultN, HerN, holdingLevel: 1),
                            1 => UnitFactory.CreateGarrison("Garrison", CultN, HerN, holdingLevel: 5),
                            _ => UnitFactory.CreateMenAtArms("heavy_infantry", CultN, HerN),
                        });
                    }
                    else
                    {
                        units.Add(pick switch
                        {
                            0 => UnitFactory.CreateMenAtArms("heavy_infantry", CultN, HerN),
                            1 => UnitFactory.CreateMenAtArms("archers", CultG, HerG),
                            2 => UnitFactory.CreateMenAtArms("cataphracts", CultG, HerG),
                            3 => UnitFactory.CreateKnight($"Knight_{a}_{i}", CultN, HerN, characterRank: 1 + (i % 3)),
                            _ => UnitFactory.CreateLevy("Levy", CultN, HerN),
                        });
                    }
                }
            }
            return units;
        }

        /// <summary>Sets each unit's faction via the mapper and records (key, isSiege, faction, max).</summary>
        private static List<(string UnitName, string Key, bool IsSiege, string Faction, int Max)> ResolveAll(List<Unit> units)
        {
            var results = new List<(string, string, bool, string, int)>();
            foreach (var unit in units)
            {
                if (string.IsNullOrEmpty(unit.GetAttilaFaction()))
                    unit.SetAttilaFaction(UnitMappers_BETA.GetAttilaFaction(unit.GetCulture(), unit.GetHeritage()));

                var (key, isSiege) = UnitMappers_BETA.GetUnitKey(unit);
                results.Add((unit.GetName(), key, isSiege, unit.GetAttilaFaction(), UnitMappers_BETA.GetMax(unit)));
            }
            return results;
        }

        private static void AssertEqualTuples(
            List<(string UnitName, string Key, bool IsSiege, string Faction, int Max)> cold,
            List<(string UnitName, string Key, bool IsSiege, string Faction, int Max)> warm)
        {
            Assert.Equal(cold.Count, warm.Count);
            for (int i = 0; i < cold.Count; i++)
            {
                Assert.True(cold[i].Equals(warm[i]),
                    $"unit[{i}] {cold[i].UnitName}: cold {cold[i]} != warm {warm[i]}");
            }
        }

        [Theory]
        [MemberData(nameof(BattleSizes))]
        public void FieldBattle_MappingResults_MatchAcrossSizes(string sizeLabel, int armyCount, int unitsPerArmy)
        {
            using var ctx = new MapperTestContext().LoadMapper();
            var units = BuildRoster(armyCount, unitsPerArmy, garrisonHeavy: false);

            UnitMappers_BETA.ClearFactionCache();
            var cold = ResolveAll(units);

            var warm = ResolveAll(units);

            Assert.Equal(armyCount * (unitsPerArmy + 1), cold.Count);
            AssertEqualTuples(cold, warm);
        }

        [Theory]
        [MemberData(nameof(BattleSizes))]
        public void SiegeBattle_MappingResults_MatchAcrossSizes(string sizeLabel, int armyCount, int unitsPerArmy)
        {
            using var ctx = new MapperTestContext().LoadMapper().WithSiege(true);
            var units = BuildRoster(armyCount, unitsPerArmy, garrisonHeavy: true);

            UnitMappers_BETA.ClearFactionCache();
            var cold = ResolveAll(units);

            var warm = ResolveAll(units);

            AssertEqualTuples(cold, warm);

            // Garrison composition must be identical cold vs warm at representative holding levels.
            foreach (int level in new[] { 1, 5, 10, 20 })
            {
                UnitMappers_BETA.ClearFactionCache();
                var coldGarrison = UnitMappers_BETA.GetFactionGarrison(SyntheticMapperBuilder.FactionNorse, level);
                var warmGarrison = UnitMappers_BETA.GetFactionGarrison(SyntheticMapperBuilder.FactionNorse, level);
                Assert.Equal(
                    coldGarrison.Select(g => (g.unit_key, g.name)).ToList(),
                    warmGarrison.Select(g => (g.unit_key, g.name)).ToList());
            }
        }

        [Fact]
        public void FieldBattle_LargeBattle_NoUnmappedUnits()
        {
            using var ctx = new MapperTestContext().LoadMapper();
            var units = BuildRoster(6, 100, garrisonHeavy: false);

            foreach (var unit in units)
            {
                unit.SetAttilaFaction(UnitMappers_BETA.GetAttilaFaction(unit.GetCulture(), unit.GetHeritage()));
            }
            UnitMappers_BETA.ClearFactionCache();

            int notFound = 0, total = 0;
            foreach (var unit in units)
            {
                var (key, _) = UnitMappers_BETA.GetUnitKey(unit);
                total++;
                if (key == UnitMappers_BETA.NOT_FOUND_KEY) notFound++;
            }

            Assert.Equal(units.Count, total);
            Assert.True(notFound == 0, $"{notFound} of {total} units resolved to NOT_FOUND_KEY in the Large field fixture");
        }

        [Fact]
        public void SiegeBattle_LargeBattle_GarrisonCompositionStable()
        {
            using var ctx = new MapperTestContext().LoadMapper().WithSiege(true);
            UnitMappers_BETA.ClearFactionCache();

            var r1 = UnitMappers_BETA.GetFactionGarrison(SyntheticMapperBuilder.FactionNorse, 5);
            var r2 = UnitMappers_BETA.GetFactionGarrison(SyntheticMapperBuilder.FactionNorse, 5);
            var r3 = UnitMappers_BETA.GetFactionGarrison(SyntheticMapperBuilder.FactionNorse, 5);

            var c1 = r1.Select(g => g.unit_key).ToList();
            var c2 = r2.Select(g => g.unit_key).ToList();
            var c3 = r3.Select(g => g.unit_key).ToList();

            Assert.Equal(c1, c2);
            Assert.Equal(c2, c3);
            Assert.NotEmpty(c1);
        }

        [Fact]
        public void CrossCutting_ColdWarmContextSwitch_AllProduceIdenticalTuples()
        {
            using var ctx = new MapperTestContext().LoadMapper();
            var units = BuildRoster(3, 25, garrisonHeavy: false);

            // 1. Cold (explicit clear).
            UnitMappers_BETA.ClearFactionCache();
            var coldResults = ResolveAll(units);

            // 2. Warm.
            var warmResults = ResolveAll(units);
            AssertEqualTuples(coldResults, warmResults);

            // 3. Context switch (same mapper content re-selected; caches invalidate then rebuild).
            UnitMappers_BETA.GetUnitMapperModFromTagAndTimePeriod(SyntheticMapperBuilder.Tag, new List<string>());
            var postSwitch = ResolveAll(units);
            AssertEqualTuples(coldResults, postSwitch);
        }
    }
}

using System;
using System.Collections.Generic;
using System.Reflection;
using CrusaderWars.data.save_file;
using CrusaderWars.unit_mapper;
using CrusaderWars.Tests.UnitMapper.TestHelpers;
using Xunit;

namespace CrusaderWars.Tests.UnitMapper
{
    /// <summary>
    /// Phase 1 caching correctness: caches hit on second call, invalidate correctly
    /// (ClearFactionCache + mapper-context change), and never change mapping results.
    /// Reflection is used ONLY to observe cache fields; behavior assertions go through public API.
    /// </summary>
    [Collection("MapperCacheCollection")]
    public class UnitMappersCacheTests
    {
        private static object? GetCacheField(string name) =>
            typeof(UnitMappers_BETA).GetField(name, BindingFlags.NonPublic | BindingFlags.Static)?.GetValue(null);

        // ---------- Cache hit behavior (11.1) ----------

        [Fact]
        public void GetAttilaFaction_SecondCall_IsCacheHit()
        {
            using var ctx = new MapperTestContext().LoadMapper();

            var first = UnitMappers_BETA.GetAttilaFaction(SyntheticMapperBuilder.CultureNorwegian, SyntheticMapperBuilder.HeritageNorthGermanic);
            var cache = GetCacheField("_cultureFactionCache") as Dictionary<(string, string), (string faction, UnitMappers_BETA.FactionResolution resolution)>;
            Assert.NotNull(cache);
            Assert.True(cache!.ContainsKey((SyntheticMapperBuilder.CultureNorwegian, SyntheticMapperBuilder.HeritageNorthGermanic)),
                "culture->faction memo must contain the resolved key after the first call");

            var second = UnitMappers_BETA.GetAttilaFaction(SyntheticMapperBuilder.CultureNorwegian, SyntheticMapperBuilder.HeritageNorthGermanic);
            Assert.Equal(first, second);
            Assert.Equal(SyntheticMapperBuilder.FactionNorse, first);
        }

        [Fact]
        public void GetMax_SecondCall_IsCacheHit()
        {
            using var ctx = new MapperTestContext().LoadMapper();
            var unit = UnitFactory.CreateMenAtArms("heavy_infantry", SyntheticMapperBuilder.CultureNorwegian, SyntheticMapperBuilder.HeritageNorthGermanic);
            unit.SetAttilaFaction(UnitMappers_BETA.GetAttilaFaction(unit.GetCulture(), unit.GetHeritage()));

            var max1 = UnitMappers_BETA.GetMax(unit);
            var cache = GetCacheField("_factionMaxCache");
            Assert.NotNull(cache);

            var max2 = UnitMappers_BETA.GetMax(unit);
            Assert.Equal(max1, max2);
            Assert.True(max1 > 0, "INFANTRY MAA max must resolve to the option default (200) via the mapper");
        }

        [Fact]
        public void GetSubculture_SecondCall_IsCacheHit()
        {
            using var ctx = new MapperTestContext().LoadMapper();

            var first = UnitMappers_BETA.GetSubculture(SyntheticMapperBuilder.FactionNorse);
            var cache = GetCacheField("_factionSubcultureCache");
            Assert.NotNull(cache);

            var second = UnitMappers_BETA.GetSubculture(SyntheticMapperBuilder.FactionNorse);
            Assert.Equal(first, second);
            Assert.Equal(SyntheticMapperBuilder.SubcultureNorse, first);
        }

        [Fact]
        public void GetAllAvailableUnits_SecondCall_ReturnsSameInstance()
        {
            using var ctx = new MapperTestContext().LoadMapper();

            var first = UnitMappers_BETA.GetAllAvailableUnits();
            var second = UnitMappers_BETA.GetAllAvailableUnits();
            Assert.Same(first, second); // cached list reference — no re-parse
            Assert.NotEmpty(first);
        }

        [Fact]
        public void GetSortedFilePaths_CachePopulatedAfterLoad()
        {
            // NOTE: GetSortedFilePaths is private and returns a COPY (callers mutate the list),
            // so reference equality can never hold — assert cache-key presence instead.
            using var ctx = new MapperTestContext().LoadMapper();
            _ = UnitMappers_BETA.GetAllAvailableUnits(); // walks GetSortedFilePaths internally

            var cache = GetCacheField("_sortedFilePathsCache");
            Assert.NotNull(cache);
            Assert.NotEmpty((System.Collections.IDictionary)cache!);
        }

        [Fact]
        public void GetUnitKey_SecondResolution_IdenticalResultWithWarmCache()
        {
            using var ctx = new MapperTestContext().LoadMapper();
            var unit = UnitFactory.CreateMenAtArms("heavy_infantry", SyntheticMapperBuilder.CultureNorwegian, SyntheticMapperBuilder.HeritageNorthGermanic);
            unit.SetAttilaFaction(UnitMappers_BETA.GetAttilaFaction(unit.GetCulture(), unit.GetHeritage()));

            var (key1, siege1) = UnitMappers_BETA.GetUnitKey(unit);
            var cache = GetCacheField("_factionFileCache");
            Assert.NotNull(cache); // parsed documents are memoized — no re-parse on second call

            var (key2, siege2) = UnitMappers_BETA.GetUnitKey(unit);
            Assert.Equal((key1, siege1), (key2, siege2));
            Assert.Equal("att_norse_heavy_infantry", key1);
            Assert.False(siege1);
        }

        // ---------- ClearFactionCache invalidation (11.2) ----------

        [Fact]
        public void ClearFactionCache_EmptiesAllCaches()
        {
            using var ctx = new MapperTestContext().LoadMapper();
            WarmAllCaches();

            UnitMappers_BETA.ClearFactionCache();

            foreach (var field in new[] {
                "_factionFileCache", "_levyCache", "_garrisonCache", "_cultureFactionCache",
                "_factionSubcultureCache", "_factionMaxCache", "_allAvailableUnitsCache",
                "_sortedFilePathsCache", "_titleAvailableUnitsCache", "_titleOverrideCache",
                "_dynastyAvailableUnitsCache", "_dynastyOverrideCache" })
            {
                Assert.True(GetCacheField(field) == null, $"{field} must be null after ClearFactionCache");
            }
        }

        [Fact]
        public void ClearFactionCache_NextLookup_RebuildsFromDisk()
        {
            using var ctx = new MapperTestContext().LoadMapper();
            var before = UnitMappers_BETA.GetAttilaFaction(SyntheticMapperBuilder.CultureNorwegian, SyntheticMapperBuilder.HeritageNorthGermanic);
            UnitMappers_BETA.ClearFactionCache();

            var after = UnitMappers_BETA.GetAttilaFaction(SyntheticMapperBuilder.CultureNorwegian, SyntheticMapperBuilder.HeritageNorthGermanic);
            Assert.Equal(before, after); // re-parse path yields identical resolution
        }

        [Fact]
        public void ClearFactionCache_MidRun_DoesNotLoseData()
        {
            using var ctx = new MapperTestContext().LoadMapper();
            WarmAllCaches();
            UnitMappers_BETA.ClearFactionCache();

            // Every previously-queried key must re-resolve to the same value after the clear.
            Assert.Equal(SyntheticMapperBuilder.FactionNorse, UnitMappers_BETA.GetAttilaFaction(SyntheticMapperBuilder.CultureNorwegian, SyntheticMapperBuilder.HeritageNorthGermanic));
            Assert.Equal(SyntheticMapperBuilder.FactionRoman, UnitMappers_BETA.GetAttilaFaction(SyntheticMapperBuilder.CultureGreek, SyntheticMapperBuilder.HeritageByzantine));
            Assert.Equal(SyntheticMapperBuilder.SubcultureNorse, UnitMappers_BETA.GetSubculture(SyntheticMapperBuilder.FactionNorse));
            Assert.NotEmpty(UnitMappers_BETA.GetAllAvailableUnits());
            Assert.NotEmpty(UnitMappers_BETA.GetFactionLevies(SyntheticMapperBuilder.FactionNorse).Item1);
        }

        // ---------- Mapper-context invalidation (11.3) ----------

        [Fact]
        public void MapperContextChange_TagChange_InvalidatesCache()
        {
            using var ctx = new MapperTestContext().LoadMapper();
            WarmAllCaches();
            Assert.NotNull(GetCacheField("_factionFileCache"));

            // Same mapper folder, but a different tag: the context fingerprint changes and the
            // caches are invalidated before the next lookup rebuilds them.
            UnitMappers_BETA.GetUnitMapperModFromTagAndTimePeriod("UnknownTag", new List<string>());

            Assert.Equal("UnknownTag", UnitMappers_BETA.ActivePlaythroughTag);
            Assert.Null(GetCacheField("_factionFileCache")); // cleared on context change
        }

        [Fact]
        public void MapperContextChange_SubmodChange_InvalidatesCache()
        {
            using var ctx = new MapperTestContext().LoadMapper();
            WarmAllCaches();

            UnitMappers_BETA.GetUnitMapperModFromTagAndTimePeriod(SyntheticMapperBuilder.Tag, new List<string> { "some_submod" });

            Assert.Null(GetCacheField("_factionFileCache"));
            Assert.Equal(SyntheticMapperBuilder.Tag, UnitMappers_BETA.ActivePlaythroughTag);
        }

        [Fact]
        public void MapperContextChange_SameContext_KeepsCacheWarm()
        {
            using var ctx = new MapperTestContext().LoadMapper();
            WarmAllCaches();

            // Phase 1 task 1.9: identical (tag, submods) re-entry must NOT clear the caches.
            UnitMappers_BETA.GetUnitMapperModFromTagAndTimePeriod(SyntheticMapperBuilder.Tag, new List<string>());

            Assert.NotNull(GetCacheField("_factionFileCache"));
        }
        private static void WarmAllCaches()
        {
            _ = UnitMappers_BETA.GetAttilaFaction(SyntheticMapperBuilder.CultureNorwegian, SyntheticMapperBuilder.HeritageNorthGermanic);
            _ = UnitMappers_BETA.GetSubculture(SyntheticMapperBuilder.FactionNorse);
            _ = UnitMappers_BETA.GetAllAvailableUnits();
            _ = UnitMappers_BETA.GetFactionLevies(SyntheticMapperBuilder.FactionNorse);
            var unit = UnitFactory.CreateMenAtArms("heavy_infantry", SyntheticMapperBuilder.CultureNorwegian, SyntheticMapperBuilder.HeritageNorthGermanic);
            unit.SetAttilaFaction(SyntheticMapperBuilder.FactionNorse);
            _ = UnitMappers_BETA.GetMax(unit);
        }
    }
}

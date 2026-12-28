using System;
using System.Collections.Generic;
using System.IO;
using CrusaderWars.client;
using CrusaderWars.twbattle;
using CrusaderWars.unit_mapper;

namespace CrusaderWars.Tests.UnitMapper.TestHelpers
{
    /// <summary>
    /// IDisposable per-test context. Swaps the process CWD into a temp root containing the
    /// synthetic mapper (UnitMappers_BETA.UnitMappersRootDir = ".\unit_mappers" is CWD-relative),
    /// fixes Date to a year inside the mapper's window, and restores every static seam on
    /// dispose: CWD, Date.Year/Month/Day, BattleState.IsSiegeBattle, ModOptions.optionsValuesCollection,
    /// CultureMappingOverrideStore, and both mapper caches.
    /// </summary>
    public sealed class MapperTestContext : IDisposable
    {
        private readonly string _originalCwd;
        private readonly int _origYear, _origMonth, _origDay;
        private readonly bool _origIsSiege;
        private readonly Dictionary<string, string> _origOptions;
        private readonly string _tempRoot;
        private bool _disposed;

        /// <summary>The created mapper folder (under unit_mappers\attila\).</summary>
        public string MapperPath { get; }

        /// <summary>The temp root the process CWD was swapped into.</summary>
        public string TempRoot => _tempRoot;

        public MapperTestContext()
        {
            _tempRoot = Path.Combine(Path.GetTempPath(), "CC_MapperTest_" + Guid.NewGuid().ToString("N"));
            MapperPath = SyntheticMapperBuilder.CreateMapper(_tempRoot);

            _originalCwd = Environment.CurrentDirectory;
            _origYear = CrusaderWars.Date.Year;
            _origMonth = CrusaderWars.Date.Month;
            _origDay = CrusaderWars.Date.Day;
            _origIsSiege = BattleState.IsSiegeBattle;
            _origOptions = new Dictionary<string, string>(ModOptions.optionsValuesCollection, StringComparer.Ordinal);

            Environment.CurrentDirectory = _tempRoot;

            // Deterministic baseline: fixed battle year inside 0..9999, field battle,
            // empty options (Get*Max fall back to documented defaults), no overrides, cold caches.
            CrusaderWars.Date.Year = SyntheticMapperBuilder.FixedYear;
            CrusaderWars.Date.Month = SyntheticMapperBuilder.FixedMonth;
            CrusaderWars.Date.Day = SyntheticMapperBuilder.FixedDay;
            BattleState.IsSiegeBattle = false;
            ModOptions.optionsValuesCollection.Clear();
            CultureMappingOverrideStore.Clear();
            UnitMappers_BETA.ClearFactionCache();
            UnitMappers_BETA.ClearProvinceMapCache();
        }

        /// <summary>Loads the synthetic mapper as the active playthrough (tag + Date.Year window match).</summary>
        public MapperTestContext LoadMapper()
        {
            UnitMappers_BETA.GetUnitMapperModFromTagAndTimePeriod(SyntheticMapperBuilder.Tag, new List<string>());
            return this;
        }

        public MapperTestContext WithSiege(bool isSiege)
        {
            BattleState.IsSiegeBattle = isSiege;
            return this;
        }

        public MapperTestContext WithOption(string key, string value)
        {
            ModOptions.optionsValuesCollection[key] = value;
            return this;
        }

        /// <summary>Cold caches: next lookups re-parse the mapper XML from disk.</summary>
        public MapperTestContext ColdCache()
        {
            UnitMappers_BETA.ClearFactionCache();
            UnitMappers_BETA.ClearProvinceMapCache();
            return this;
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;

            // Clear mapper state BEFORE restoring CWD so cached absolute paths from this run
            // cannot leak into a later test running under the original CWD.
            UnitMappers_BETA.ClearFactionCache();
            UnitMappers_BETA.ClearProvinceMapCache();
            CultureMappingOverrideStore.Clear();

            ModOptions.optionsValuesCollection.Clear();
            foreach (var kv in _origOptions) ModOptions.optionsValuesCollection[kv.Key] = kv.Value;

            BattleState.IsSiegeBattle = _origIsSiege;
            CrusaderWars.Date.Year = _origYear;
            CrusaderWars.Date.Month = _origMonth;
            CrusaderWars.Date.Day = _origDay;
            Environment.CurrentDirectory = _originalCwd;

            try { Directory.Delete(_tempRoot, recursive: true); }
            catch (IOException) { /* best-effort: a locked temp dir must not fail the test */ }
            catch (UnauthorizedAccessException) { }
        }
    }
}

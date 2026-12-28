using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using System.Xml;
using System.Runtime.Versioning;
using CrusaderWars.client;
using CrusaderWars.data.save_file;
using CrusaderWars.twbattle;

namespace CrusaderWars.unit_mapper
{
    public class ModFile
    {
        public string FileName { get; set; } = string.Empty;
        public string Sha256 { get; set; } = string.Empty;
        public string? ScreenName { get; set; }
        public string? Url { get; set; }
    }

    public class Submod
    {
        public string Tag { get; set; } = string.Empty;
        public string ScreenName { get; set; } = string.Empty;
        public List<ModFile> Mods { get; set; } = new List<ModFile>();
        public List<string> Replaces { get; set; } = new List<string>();
    }

    internal class LandBridgeMap
    {
        public string Name { get; set; } = string.Empty;
        public string ProvinceFrom { get; set; } = string.Empty;
        public string ProvinceTo { get; set; } = string.Empty;
        public string CK3Type { get; set; } = string.Empty;
        public string BattleType { get; set; } = string.Empty; // Battle type from Land_Bridge tag (e.g., land_bridge, coastal_battle, river_crossing_battle)
        public List<SettlementVariant> Variants { get; private set; } = new List<SettlementVariant>();
    }

    internal class CoastalMap
    {
        public string Name { get; set; } = string.Empty;
        public string Province { get; set; } = string.Empty;
        public string BattleType { get; set; } = string.Empty;
        public List<SettlementVariant> Variants { get; private set; } = new List<SettlementVariant>();
    }

    public static class BattleStateBridge
    {
        public static string? BesiegedDeploymentWidth { get; set; }
        public static string? BesiegedDeploymentHeight { get; set; }

        public static void Clear()
        {
            BesiegedDeploymentWidth = null;
            BesiegedDeploymentHeight = null;
        }
    }
    internal class SettlementVariant
    {
        public string Key { get; set; } = string.Empty;
        public string X { get; set; } = string.Empty;
        public string Y { get; set; } = string.Empty;
        public List<string>? BesiegerOrientations { get; set; }
        public List<string>? Orientations { get; set; }
        public string? BesiegedDeploymentZoneWidth { get; set; }
        public string? BesiegedDeploymentZoneHeight { get; set; }
    }

    internal class SettlementMap
    {
        public string Faction { get; set; } = string.Empty;
        public string BattleType { get; set; } = string.Empty;
        public List<string> ProvinceNames { get; set; } = new List<string>();
        public List<SettlementVariant> Variants { get; private set; } = new List<SettlementVariant>();
    }

    internal class UniqueSettlementMap
    {
        public string BattleType { get; set; } = string.Empty;
        public List<string> ProvinceNames { get; set; } = new List<string>();
        public List<SettlementVariant> Variants { get; private set; } = new List<SettlementVariant>();
    }

    internal class SiegeEngine
    {
        public string Key { get; set; } = string.Empty;
        public string Type { get; set; } = string.Empty;
        public int SiegeEffortCost { get; set; }
    }

    class TerrainsUM
    {
        string AttilaMap { get; set; }
        string Rome2Map { get; set; }
        List<(string building, string x, string y)> HistoricalMaps { get; set; }
        List<(string terrain, string x, string y)> NormalMaps { get; set; }
        public List<SettlementMap> SettlementMaps { get; private set; }
        public List<UniqueSettlementMap> UniqueSettlementMaps { get; private set; }
        public List<LandBridgeMap> LandBridgeMaps { get; private set; }
        public List<CoastalMap> CoastalMaps { get; private set; }

        internal TerrainsUM(string attilaMap, string rome2Map, List<(string building, string x, string y)> historicalMaps, List<(string terrain, string x, string y)> normalMaps, List<SettlementMap> settlementMaps, List<UniqueSettlementMap> uniqueSettlementMaps, List<LandBridgeMap> landBridgeMaps, List<CoastalMap> coastalMaps)
        {
            AttilaMap = attilaMap;
            Rome2Map = rome2Map;
            HistoricalMaps = historicalMaps;
            NormalMaps = normalMaps;
            SettlementMaps = settlementMaps;
            UniqueSettlementMaps = uniqueSettlementMaps;
            LandBridgeMaps = landBridgeMaps;
            CoastalMaps = coastalMaps;
        }

        public string GetAttilaMap() { return AttilaMap; }
        public string GetRome2Map() { return Rome2Map; }
        public List<(string building, string x, string y)> GetHistoricalMaps() { return HistoricalMaps; }
        public List<(string terrain, string x, string y)> GetNormalMaps() { return NormalMaps; }
        public List<SettlementMap> GetSettlementMaps() { return SettlementMaps; }
        public List<UniqueSettlementMap> GetUniqueSettlementMaps() { return UniqueSettlementMaps; }

    }

    public class AvailableUnit
    {
        public string FactionName { get; set; } = string.Empty;
        public string UnitType { get; set; } = string.Empty;
        public string AttilaUnitKey { get; set; } = string.Empty;
        public string DisplayName { get; set; } = string.Empty;
        public int? Rank { get; set; }
        public int? Level { get; set; }
        public string? MaxCategory { get; set; }
        public bool IsSiege { get; set; }
        /// <summary>CK3 title key this unit is mapped under (mapper Titles XML), or null
        /// for faction units. Mirrors the title_key attribute SearchInTitlesFile matches on.</summary>
        public string? TitleKey { get; set; }
        /// <summary>CK3 dynasty ID this unit is mapped under (mapper Dynasties XML), or null
        /// for faction/title units. Mirrors the dynasty_key attribute SearchInDynastiesFile matches on.</summary>
        public string? DynastyKey { get; set; }
    }

    /// <summary>
    /// Metadata for a single playthrough discovered from a mapper folder. One instance per
    /// playthrough tag (multiple era folders sharing a tag collapse into one entry).
    /// </summary>
    public class PlaythroughInfo
    {
        public string Tag { get; set; } = string.Empty;
        public string ScreenName { get; set; } = string.Empty;
        public string ScreenNameShort { get; set; } = string.Empty;
        public int StartYear { get; set; }
        public int EndYear { get; set; } = 9999;
        public string LoadingScreenName { get; set; } = string.Empty;
        public string Tooltip { get; set; } = string.Empty;
        public string FolderPath { get; set; } = string.Empty;
        public bool HasThumbnail { get; set; }
        public bool HasLoadingScreen { get; set; }
        public bool IsCustom { get; set; }
    }

    internal static class UnitMappers_BETA
    {
        /*----------------------------------------------------------------
         * TO DO:
         * House files reader for AGOT
         ----------------------------------------------------------------*/

        public static List<Submod> AvailableSubmods { get; private set; } = new List<Submod>();
        public static TerrainsUM? Terrains { get; private set; }
        static string? LoadedUnitMapper_FolderPath { get; set; }
        public static string? ActivePlaythroughTag { get; private set; }
        public const string NOT_FOUND_KEY = "not_found";
        private static readonly Random _random = new Random();
        private static Dictionary<string, (string X, string Y, List<string>? orientations)> _provinceMapCache = new Dictionary<string, (string X, string Y, List<string>? orientations)>();
        private static Dictionary<string, string> _playthroughScreenNames = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private static Dictionary<string, string> _playthroughScreenNamesShort = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        public static List<SiegeEngine> SiegeEngines { get; private set; } = new List<SiegeEngine>();

        /// <summary>StartDate from the active mapper's Time Period.xml (empty if not parsed).</summary>
        public static string MapperStartDate { get; private set; } = string.Empty;
        /// <summary>EndDate from the active mapper's Time Period.xml (empty if not parsed).</summary>
        public static string MapperEndDate { get; private set; } = string.Empty;
        /// <summary>loading_screen_name attribute from the active mapper's TimePeriod.xml (empty if not parsed).</summary>
        public static string MapperLoadingScreenName { get; private set; } = string.Empty;
        /// <summary>units_cards_names_folder attribute from the active mapper's Mods.xml (empty when absent → switch-based lookup).</summary>
        public static string MapperUnitsCardsNamesFolder { get; private set; } = string.Empty;

        private static Dictionary<string, XmlDocument>? _factionFileCache;
        private static Dictionary<string, (List<(int porcentage, string unit_key, string name, string max)>, string)>? _levyCache;
        private static Dictionary<string, List<(int percentage, string unit_key, string name, string max, int level)>>? _garrisonCache;
        // Phase 1 perf: memoized culture/heritage -> Attila faction (+ resolution kind) for GetAttilaFaction.
        private static Dictionary<(string culture, string heritage), (string faction, FactionResolution resolution)>? _cultureFactionCache;
        // Phase 1 perf: memoized faction -> subculture for GetSubculture.
        private static Dictionary<string, string>? _factionSubcultureCache;
        // Phase 1 perf: memoized (faction, unit name, regiment type) -> max soldiers for GetMax.
        private static Dictionary<(string faction, string unitName, RegimentType regimentType), int>? _factionMaxCache;
        // Phase 1 perf: cached GetAllAvailableUnits result (expensive full-mapper scan).
        private static List<AvailableUnit>? _allAvailableUnitsCache;
        // Phase 1 perf: parsed-document cache for the optional Titles/Dynasties mapper folders.
        private static Dictionary<string, XmlDocument>? _optionalFolderFileCache;
        // Memoizes GetSortedFilePaths results. Keyed by (directory, priority pattern, active-submod
        // fingerprint) because the ordering depends only on those. Cleared by ClearFactionCache().
        private static Dictionary<(string directoryPath, string priorityFilePattern, string submodFingerprint), List<string>>? _sortedFilePathsCache;
        // Title-specific available units parsed from the mapper's Titles folder (null until
        // first use). Invalidated by ClearFactionCache() alongside the other mapper caches.
        private static List<AvailableUnit>? _titleAvailableUnitsCache;
        // Memoizes GetTitleOverrideForUnit per (title key, unit name, regiment type, rank).
        // Invalidated by ClearFactionCache().
        private static Dictionary<(string titleKey, string unitName, RegimentType regimentType, int characterRank), string?>? _titleOverrideCache;
        // CC-325 follow-up: memoizes GetDynastyOverrideForUnit per (dynasty key, unit name,
        // regiment type, rank). Invalidated by ClearFactionCache() alongside _titleOverrideCache.
        private static Dictionary<(string dynastyKey, string unitName, RegimentType regimentType, int characterRank), string?>? _dynastyOverrideCache;
        // CC-325: Title-specific available units parsed from the mapper's Dynasties folder
        // (null until first use). Invalidated by ClearFactionCache().
        private static List<AvailableUnit>? _dynastyAvailableUnitsCache;

        // Phase 2 (task 2.4): guards all mutable mapper caches. The parallel culture->faction
        // warmup (BattleProcessor) requires synchronized check-and-set on these dictionaries;
        // concurrent Dictionary writes are not thread-safe even for distinct keys.
        private static readonly object _cacheLock = new object();

        // Phase 1 (task 1.9): mapper context the parsed-document caches were built for.
        // Mapper XML files are static during a session, so the caches persist across battles
        // and are only invalidated when the playthrough tag, active submods, or mapper folder
        // actually changes — not on every battle.
        private static string? _cacheContextTag;
        private static string? _cacheContextSubmods;
        // qa_tester (Phase 3 regression fix): initialized to string.Empty, NOT null. A null
        // default made the FIRST GetUnitMapperModFromTagAndTimePeriod call treat any real
        // mapper folder as "folder changed" and fire ClearFactionCache(), which broke the
        // task-1.9 same-context cache-warm guarantee right after a successful cache warmup.
        // Empty string never equals a real folder path, so the first load still clears
        // (correct), and genuine folder switches still clear (correct).
        private static string _cacheContextFolder = string.Empty;

        /// <summary>
        /// Phase 1 perf: returns the parsed XmlDocument for a mapper XML file, loading and
        /// memoizing it on first use. Used for the optional Titles/Dynasties folders whose
        /// files are otherwise re-parsed once per unit-key lookup. Load exceptions propagate
        /// to the caller, matching the previous per-call Load behaviour. A null cache
        /// degenerates to a plain load (original behaviour).
        /// </summary>
        private static XmlDocument GetOrLoadCachedDocument(Dictionary<string, XmlDocument>? cache, string xmlFile)
        {
            if (cache != null && cache.TryGetValue(xmlFile, out var cached)) return cached;
            var loaded = new XmlDocument();
            loaded.Load(xmlFile);
            if (cache != null) cache[xmlFile] = loaded;
            return loaded;
        }

        public static void ClearFactionCache()
        {
            // Phase 2 (task 2.4): clear under the cache lock so it can never interleave with a
            // concurrent cache population or store.
            lock (_cacheLock)
            {
                _factionFileCache = null;
                _levyCache = null;
                _garrisonCache = null;
                _cultureFactionCache = null;
                _factionSubcultureCache = null;
                _factionMaxCache = null;
                _allAvailableUnitsCache = null;
                _optionalFolderFileCache = null;
                _sortedFilePathsCache = null;
                _titleAvailableUnitsCache = null;
                _titleOverrideCache = null;
                _dynastyAvailableUnitsCache = null;
                _dynastyOverrideCache = null;
                _cacheContextTag = null;
                _cacheContextSubmods = null;
                _cacheContextFolder = string.Empty;
            }
        }

        /// <summary>
        /// qa_tester (Phase 3 regression fix, task 1.9): clears only the caches DERIVED from
        /// the active mapper folder's XML content (parsed documents and their derived maps),
        /// while PRESERVING the playthrough-context fingerprint (_cacheContextTag /
        /// _cacheContextSubmods). ProcessMapper's folder-change branch must use this instead
        /// of ClearFactionCache(): a full clear nulls the context fingerprint the caller just
        /// recorded, so the NEXT GetUnitMapperModFromTagAndTimePeriod call always mismatches
        /// on "context change" and re-clears — silently defeating the same-context cache-warm
        /// guarantee and re-parsing every mapper XML on every battle.
        /// </summary>
        private static void ClearFolderDerivedCaches()
        {
            lock (_cacheLock)
            {
                _factionFileCache = null;
                _levyCache = null;
                _garrisonCache = null;
                _cultureFactionCache = null;
                _factionSubcultureCache = null;
                _factionMaxCache = null;
                _allAvailableUnitsCache = null;
                _optionalFolderFileCache = null;
                _sortedFilePathsCache = null;
                _titleAvailableUnitsCache = null;
                _titleOverrideCache = null;
                _dynastyAvailableUnitsCache = null;
                _dynastyOverrideCache = null;
                // _cacheContextTag / _cacheContextSubmods are intentionally NOT touched here:
                // they describe the caller's playthrough context and must survive a folder switch.
            }
        }

        /// <summary>
        /// Phase 2 (task 2.4): double-checked lock around cache population. Population loads
        /// XML files and writes several caches; concurrent callers wait for the populating
        /// thread and reuse the completed cache instead of racing it.
        /// </summary>
        private static void EnsureFactionCacheLoaded()
        {
            if (_factionFileCache != null) return; // Fast path

            lock (_cacheLock)
            {
                if (_factionFileCache != null) return; // Re-check under lock

                _factionFileCache = new Dictionary<string, XmlDocument>();
                _levyCache = new Dictionary<string, (List<(int porcentage, string unit_key, string name, string max)>, string)>();
                _garrisonCache = new Dictionary<string, List<(int percentage, string unit_key, string name, string max, int level)>>();
                _cultureFactionCache = new Dictionary<(string culture, string heritage), (string faction, FactionResolution resolution)>();
                _factionSubcultureCache = new Dictionary<string, string>();
                _factionMaxCache = new Dictionary<(string faction, string unitName, RegimentType regimentType), int>();
                _allAvailableUnitsCache = null;
                _optionalFolderFileCache = new Dictionary<string, XmlDocument>();

                if (LoadedUnitMapper_FolderPath == null) return;

                string factions_folder_path = LoadedUnitMapper_FolderPath + @"\Factions";
                string priorityFilePattern = !string.IsNullOrEmpty(ActivePlaythroughTag) ? $"OfficialCC_{ActivePlaythroughTag}_*" : string.Empty;
                var files_paths = GetSortedFilePaths(factions_folder_path, priorityFilePattern);

                foreach (var file in files_paths)
                {
                    XmlDocument doc = new XmlDocument();
                    try
                    {
                        doc.Load(file);
                    }
                    catch (Exception ex)
                    {
                        // Skip unreadable files instead of aborting the whole cache load; the
                        // per-key accessors (IsUnitKeySiege, GetMenAtArmMaxCategory) historically
                        // tolerated bad files, so the cache must too.
                        Program.Logger.Debug($"Error loading faction file '{Path.GetFileName(file)}' into cache: {ex.Message}");
                        continue;
                    }
                    if (doc.DocumentElement == null) continue;
                    _factionFileCache[file] = doc;

                    foreach (XmlNode factionNode in doc.SelectNodes("/Factions/Faction"))
                    {
                        string factionName = factionNode.Attributes?["name"]?.Value ?? string.Empty;
                        if (string.IsNullOrEmpty(factionName)) continue;

                        var levies = Levies(doc, factionName);
                        if (levies.Any())
                        {
                            _levyCache[factionName] = (levies, factionName);
                        }
                        var garrisons = Garrison(doc, factionName);
                        if (garrisons.Any())
                        {
                            _garrisonCache[factionName] = garrisons;
                        }
                    }
                }
            } // end lock (task 2.4 thread-safety)
        }

        [SupportedOSPlatform("windows")]
        private static (List<ModFile> requiredMods, List<Submod> submods, List<(string fileName, string? displayName)> ck3ModFileNames) ParseModsFileFromMapperPath(string mapperPath)
        {
            var requiredMods = new List<ModFile>();
            var submods = new List<Submod>();
            var ck3ModFileNames = new List<string>();
            var ck3ModNames = new List<string>();
            string modsPath = Path.Combine(mapperPath, "Mods.xml");
            if (File.Exists(modsPath))
            {
                XmlDocument xmlDocument = new XmlDocument();
                xmlDocument.Load(modsPath);
                if (xmlDocument.DocumentElement != null)
                {
                    string? ck3Attr = xmlDocument.DocumentElement.Attributes?["ck3_mod_file_names"]?.Value;
                    if (!string.IsNullOrWhiteSpace(ck3Attr))
                    {
                        ck3ModFileNames.AddRange(ck3Attr.Split(',').Select(s => s.Trim()).Where(s => s.Length > 0));
                    }
                    string? ck3NamesAttr = xmlDocument.DocumentElement.Attributes?["ck3_mod_names"]?.Value;
                    if (!string.IsNullOrWhiteSpace(ck3NamesAttr))
                    {
                        ck3ModNames.AddRange(ck3NamesAttr.Split(',').Select(s => s.Trim()).Where(s => s.Length > 0));
                    }
                    string? screenNameAttr = xmlDocument.DocumentElement.Attributes?["playthrough_screen_name"]?.Value;
                    string? screenNameShortAttr = xmlDocument.DocumentElement.Attributes?["playthrough_screen_name_short"]?.Value;
                    // Null-safe key: ActivePlaythroughTag is null when this runs outside a battle load
                    // (e.g. dynamic tab generation), which previously caused an NRE here.
                    string screenNameKey = ActivePlaythroughTag ?? string.Empty;
                    if (!string.IsNullOrEmpty(screenNameAttr))
                    {
                        _playthroughScreenNames[screenNameKey] = screenNameAttr;
                    }
                    if (!string.IsNullOrEmpty(screenNameShortAttr))
                    {
                        _playthroughScreenNamesShort[screenNameKey] = screenNameShortAttr;
                    }
                    foreach (XmlNode node in xmlDocument.DocumentElement.ChildNodes)
                    {
                        if (node is XmlComment) continue;
                        if (node.Name == "Mod")
                        {
                            var modFile = new ModFile
                            {
                                FileName = node.InnerText,
                                Sha256 = node.Attributes?["sha256"]?.Value ?? string.Empty,
                                ScreenName = node.Attributes?["screen_name"]?.Value,
                                Url = node.Attributes?["url"]?.Value
                            };
                            requiredMods.Add(modFile);
                        }
                        else if (node.Name == "Submod")
                        {
                            var submod = new Submod
                            {
                                Tag = node.Attributes?["submod_tag"]?.Value ?? string.Empty,
                                ScreenName = node.Attributes?["screen_name"]?.Value ?? string.Empty,
                            };
                            string? replaceAttr = node.Attributes?["replace"]?.Value;
                            if (!string.IsNullOrEmpty(replaceAttr))
                            {
                                submod.Replaces.AddRange(replaceAttr.Split(',').Select(m => m.Trim()));
                            }
                            foreach (XmlNode submod_modNode in node.ChildNodes)
                            {
                                if (submod_modNode.Name == "Mod")
                                {
                                    var modFile = new ModFile
                                    {
                                        FileName = submod_modNode.InnerText,
                                        Sha256 = submod_modNode.Attributes?["sha256"]?.Value ?? string.Empty,
                                        ScreenName = submod_modNode.Attributes?["screen_name"]?.Value,
                                        Url = submod_modNode.Attributes?["url"]?.Value
                                    };
                                    submod.Mods.Add(modFile);
                                }
                            }
                            if (!string.IsNullOrEmpty(submod.Tag))
                            {
                                submods.Add(submod);
                            }
                        }
                    }
                }
            }
            else
            {
                MessageBox.Show($"Mods.xml was not found in {mapperPath}", "Crusader Conflicts: Crusader Conflicts: Unit Mappers Error",
                MessageBoxButtons.OK, MessageBoxIcon.Error, MessageBoxDefaultButton.Button1, MessageBoxOptions.DefaultDesktopOnly);
            }
            if (ck3ModNames.Count > ck3ModFileNames.Count)
                Program.Logger.Debug($"Warning: 'ck3_mod_names' has {ck3ModNames.Count} entries but 'ck3_mod_file_names' has {ck3ModFileNames.Count}. Extra names ignored.");
            var ck3ModPairs = new List<(string fileName, string? displayName)>();
            for (int i = 0; i < ck3ModFileNames.Count; i++)
                ck3ModPairs.Add((ck3ModFileNames[i], i < ck3ModNames.Count ? ck3ModNames[i] : null));
            return (requiredMods, submods, ck3ModPairs);
        }
        [SupportedOSPlatform("windows")]
        public static (List<ModFile> requiredMods, List<Submod> submods, List<(string fileName, string? displayName)> ck3ModFileNames) GetUnitMappersModsCollectionFromTag(string tag, string gameType)
        {
            var allRequiredMods = new List<ModFile>();
            var allSubmods = new List<Submod>();
            var allCk3ModFileNames = new List<(string fileName, string? displayName)>();

            var unit_mappers_folder = GetMapperDirectories(gameType);
            if (tag == "Custom")
            {
                string selectedMapperTag = ModOptions.GetSelectedCustomMapper();
                if (!string.IsNullOrEmpty(selectedMapperTag))
                {
                    foreach (var mapper in unit_mappers_folder)
                    {
                        string tagFile = Path.Combine(mapper, "tag.txt");
                        if (File.Exists(tagFile))
                        {
                            string fileTag = File.ReadAllText(tagFile).Trim();
                            if (selectedMapperTag.Equals(fileTag, StringComparison.OrdinalIgnoreCase))
                            {
                                var (mods, submods, ck3ModFileNames) = ParseModsFileFromMapperPath(mapper);
                                allRequiredMods.AddRange(mods);
                                foreach (var pair in ck3ModFileNames)
                                {
                                    if (!allCk3ModFileNames.Any(p => p.fileName.Equals(pair.fileName, StringComparison.OrdinalIgnoreCase)))
                                        allCk3ModFileNames.Add(pair);
                                }
                                foreach (var newSubmod in submods)
                                {
                                    var existingSubmod = allSubmods.FirstOrDefault(s => s.Tag == newSubmod.Tag);
                                    if (existingSubmod != null)
                                    {
                                        // Merge Mods, ensuring no duplicates
                                        foreach (var newModFile in newSubmod.Mods)
                                        {
                                            if (!existingSubmod.Mods.Any(m => m.FileName == newModFile.FileName))
                                            {
                                                existingSubmod.Mods.Add(newModFile);
                                            }
                                        }
                                        // Merge Replaces, ensuring no duplicates
                                        foreach (var newReplace in newSubmod.Replaces)
                                        {
                                            if (!existingSubmod.Replaces.Contains(newReplace))
                                            {
                                                existingSubmod.Replaces.Add(newReplace);
                                            }
                                        }
                                    }
                                    else
                                    {
                                        allSubmods.Add(newSubmod);
                                    }
                                }
                            }
                        }
                    }
                }
            }
            else
            {
                foreach (var mapper in unit_mappers_folder)
                {
                    string tagFile = Path.Combine(mapper, "tag.txt");
                    if (File.Exists(tagFile))
                    {
                        string fileTag = File.ReadAllText(tagFile).Trim();
                        if (tag == fileTag)
                        {
                            var (mods, submods, ck3ModFileNames) = ParseModsFileFromMapperPath(mapper);
                            allRequiredMods.AddRange(mods);
                            foreach (var pair in ck3ModFileNames)
                            {
                                if (!allCk3ModFileNames.Any(p => p.fileName.Equals(pair.fileName, StringComparison.OrdinalIgnoreCase)))
                                    allCk3ModFileNames.Add(pair);
                            }
                            foreach (var newSubmod in submods)
                            {
                                var existingSubmod = allSubmods.FirstOrDefault(s => s.Tag == newSubmod.Tag);
                                if (existingSubmod != null)
                                {
                                    // Merge Mods, ensuring no duplicates
                                    foreach (var newModFile in newSubmod.Mods)
                                    {
                                        if (!existingSubmod.Mods.Any(m => m.FileName == newModFile.FileName))
                                        {
                                            existingSubmod.Mods.Add(newModFile);
                                        }
                                    }
                                    // Merge Replaces, ensuring no duplicates
                                    foreach (var newReplace in newSubmod.Replaces)
                                    {
                                        if (!existingSubmod.Replaces.Contains(newReplace))
                                        {
                                            existingSubmod.Replaces.Add(newReplace);
                                        }
                                    }
                                }
                                else
                                {
                                    allSubmods.Add(newSubmod);
                                }
                            }
                        }
                    }
                }
            }

            return (allRequiredMods, allSubmods, allCk3ModFileNames);
        }

        // Fix for CS8602 and CS8600
        public static string? GetLoadedUnitMapperName() { return LoadedUnitMapper_FolderPath is string path ? Path.GetFileName(path) : null; }

        /// <summary>Full folder path of the active (tag + time-period matching) mapper, or null.</summary>
        public static string? GetLoadedUnitMapperPath() { return LoadedUnitMapper_FolderPath; }

        /// <summary>
        /// Root of the unit mappers directory (contains the 'attila' and 'schemas' subdirectories).
        /// </summary>
        public static string UnitMappersRootDir => @".\unit_mappers";

        /// <summary>
        /// Directory containing the Attila unit mapper folders (unit_mappers\attila).
        /// </summary>
        public static string AttilaMappersDir => Path.Combine(UnitMappersRootDir, "attila");

        /// <summary>
        /// Directory containing the XML schemas (unit_mappers\schemas).
        /// </summary>
        public static string SchemasDir => Path.Combine(UnitMappersRootDir, "schemas");

        /// <summary>
        /// Maps a game type identifier ("attila"/"rome_2") to its unit mapper subdirectory
        /// name under <see cref="UnitMappersRootDir"/> ("attila"/"rome_2"). Unknown game
        /// types fall back to "attila" to preserve legacy behaviour.
        /// </summary>
        public static string GetMapperSubDir(string gameType)
        {
            return gameType switch
            {
                "rome_2" => "rome_2",
                _ => "attila",
            };
        }

        /// <summary>
        /// Returns all unit mapper folders located in the game-specific subdirectory
        /// (unit_mappers\attila or unit_mappers\rome_2) resolved from <paramref name="gameType"/>.
        /// </summary>
        public static string[] GetMapperDirectories(string gameType)
        {
            string dir = Path.Combine(UnitMappersRootDir, GetMapperSubDir(gameType));
            return Directory.Exists(dir)
                ? Directory.GetDirectories(dir)
                : Array.Empty<string>();
        }

        public static string[] GetMapperDirectories()
        {
            return Directory.Exists(AttilaMappersDir)
                ? Directory.GetDirectories(AttilaMappersDir)
                : Array.Empty<string>();
        }

        /// <summary>
        /// Returns all mapper folders across both game subdirectories (attila/ and rome_2/).
        /// Discovery and asset lookups use this so a playthrough living in either game's folder
        /// is found regardless of the active game type.
        /// </summary>
        private static List<string> GetAllMapperDirectories()
        {
            var dirs = new List<string>();
            foreach (var subDir in new[] { "attila", "rome_2" })
            {
                string subDirPath = Path.Combine(UnitMappersRootDir, subDir);
                if (Directory.Exists(subDirPath))
                    dirs.AddRange(Directory.GetDirectories(subDirPath));
            }
            return dirs;
        }

        /// <summary>
        /// Scans the game subdirectories (unit_mappers\attila and unit_mappers\rome_2) for mapper
        /// folders and returns one <see cref="PlaythroughInfo"/> per distinct playthrough tag
        /// (multiple era folders sharing a tag collapse into one entry, keeping the folder with the
        /// earliest StartDate for ordering). Custom and Custom_* folders are excluded — they feed the
        /// Custom tab dropdown, not their own tabs. Folders without a tag.txt are skipped.
        /// Non-numeric StartDate (e.g. "DEFAULT") is treated as year 0.
        /// </summary>
        public static List<PlaythroughInfo> GetAllPlaythroughInfos()
        {
            var byTag = new Dictionary<string, PlaythroughInfo>(StringComparer.OrdinalIgnoreCase);

            var allMapperDirs = GetAllMapperDirectories();

            foreach (var mapper in allMapperDirs)
            {
                string tagFile = Path.Combine(mapper, "tag.txt");
                if (!File.Exists(tagFile)) continue;

                string tag;
                try
                {
                    tag = File.ReadAllText(tagFile).Trim();
                }
                catch (Exception ex)
                {
                    Program.Logger.Debug($"Error reading tag.txt in '{mapper}': {ex.Message}");
                    continue;
                }
                if (string.IsNullOrEmpty(tag)) continue;

                // Custom and Custom_* folders are not their own playthroughs; they populate the
                // Custom tab's dropdown instead of getting a dedicated tab.
                if (tag.Equals("Custom", StringComparison.OrdinalIgnoreCase) ||
                    tag.StartsWith("Custom_", StringComparison.OrdinalIgnoreCase)) continue;

                var info = ReadPlaythroughInfoFromFolder(mapper, tag);

                if (byTag.TryGetValue(tag, out var existing))
                {
                    // Keep the representative folder with the earliest StartDate for ordering,
                    // but preserve any richer metadata already collected from a sibling folder.
                    if (info.StartYear < existing.StartYear)
                    {
                        info.ScreenName = string.IsNullOrEmpty(info.ScreenName) ? existing.ScreenName : info.ScreenName;
                        info.ScreenNameShort = string.IsNullOrEmpty(info.ScreenNameShort) ? existing.ScreenNameShort : info.ScreenNameShort;
                        info.LoadingScreenName = string.IsNullOrEmpty(info.LoadingScreenName) ? existing.LoadingScreenName : info.LoadingScreenName;
                        info.Tooltip = string.IsNullOrEmpty(info.Tooltip) ? existing.Tooltip : info.Tooltip;
                        info.HasThumbnail = info.HasThumbnail || existing.HasThumbnail;
                        info.HasLoadingScreen = info.HasLoadingScreen || existing.HasLoadingScreen;
                        byTag[tag] = info;
                    }
                    else
                    {
                        existing.HasThumbnail = existing.HasThumbnail || info.HasThumbnail;
                        existing.HasLoadingScreen = existing.HasLoadingScreen || info.HasLoadingScreen;
                        if (string.IsNullOrEmpty(existing.ScreenName)) existing.ScreenName = info.ScreenName;
                        if (string.IsNullOrEmpty(existing.ScreenNameShort)) existing.ScreenNameShort = info.ScreenNameShort;
                        if (string.IsNullOrEmpty(existing.LoadingScreenName)) existing.LoadingScreenName = info.LoadingScreenName;
                    }
                }
                else
                {
                    byTag[tag] = info;
                }
            }

            return byTag.Values.ToList();
        }

        /// <summary>
        /// Minimal self-check for <see cref="GetAllPlaythroughInfos"/> ordering and dedupe semantics.
        /// Debug.Assert based — no test framework — so it fails fast in Debug builds if the
        /// ordering/fallback contract regresses.
        /// </summary>
        private static void AssertPlaythroughOrdering(List<PlaythroughInfo> infos)
        {
            // Dedupe contract: at most one entry per tag (case-insensitive).
            var tags = infos.Select(i => i.Tag).ToList();
            System.Diagnostics.Debug.Assert(tags.Count == tags.Distinct(StringComparer.OrdinalIgnoreCase).Count(),
                "GetAllPlaythroughInfos must return at most one PlaythroughInfo per tag.");

            // Custom and Custom_* must never appear as discovered playthroughs (the UI appends the
            // Custom tab last, and Custom_* tags populate its dropdown).
            System.Diagnostics.Debug.Assert(!infos.Any(i => i.Tag.Equals("Custom", StringComparison.OrdinalIgnoreCase)
                || i.Tag.StartsWith("Custom_", StringComparison.OrdinalIgnoreCase)),
                "GetAllPlaythroughInfos must exclude Custom and Custom_*.");

            // Non-numeric/absent StartDate must clamp to 0 so it sorts before dated playthroughs.
            System.Diagnostics.Debug.Assert(infos.All(i => i.StartYear >= 0),
                "StartYear must be clamped to >= 0 for unparseable dates.");

            // Ordering contract (mirrors Options.BuildPlaythroughTabs): DefaultCK3 first, then by StartYear.
            var ordered = infos
                .OrderBy(i => i.Tag.Equals("DefaultCK3", StringComparison.OrdinalIgnoreCase) ? 0 : 1)
                .ThenBy(i => i.StartYear)
                .ThenBy(i => i.Tag, StringComparer.OrdinalIgnoreCase)
                .ToList();
            int defaultCount = ordered.Count(o => o.Tag.Equals("DefaultCK3", StringComparison.OrdinalIgnoreCase));
            System.Diagnostics.Debug.Assert(defaultCount <= 1, "Only one DefaultCK3 playthrough may exist.");
            for (int k = 1; k < ordered.Count; k++)
            {
                if (ordered[k - 1].StartYear <= ordered[k].StartYear) continue;
                // Only equal tags (impossible after dedupe) could legitimately tie; anything else is a regression.
                System.Diagnostics.Debug.Assert(false,
                $"Playthroughs must be ordered by StartYear: '{ordered[k - 1].Tag}' ({ordered[k - 1].StartYear}) precedes '{ordered[k].Tag}' ({ordered[k].StartYear}).");
            }
        }

        /// <summary>
        /// Discovers playthroughs from the mapper folders and asserts the ordering/fallback
        /// contract (Step 9 self-check). Returns the number of discovered playthroughs.
        /// </summary>
        public static int RunPlaythroughDiscoverySelfCheck()
        {
            var infos = GetAllPlaythroughInfos();
            AssertPlaythroughOrdering(infos);
            Program.Logger.Debug($"Playthrough discovery self-check passed: {infos.Count} playthrough(s) discovered.");
            return infos.Count;
        }

        /// <summary>
        /// Reads Mods.xml (screen names) and TimePeriod.xml (dates, loading screen name) from a
        /// single mapper folder. Never throws: unreadable/missing files yield defaults.
        /// </summary>
        private static PlaythroughInfo ReadPlaythroughInfoFromFolder(string mapperPath, string tag)
        {
            var info = new PlaythroughInfo
            {
                Tag = tag,
                FolderPath = mapperPath,
                StartYear = 0,
                EndYear = 9999,
                HasThumbnail = File.Exists(Path.Combine(mapperPath, PlaythroughThumbnailFileName)),
                HasLoadingScreen = File.Exists(Path.Combine(mapperPath, LoadingScreenFileName)),
            };

            string modsPath = Path.Combine(mapperPath, "Mods.xml");
            if (File.Exists(modsPath))
            {
                try
                {
                    XmlDocument xmlDocument = new XmlDocument();
                    xmlDocument.Load(modsPath);
                    if (xmlDocument.DocumentElement != null)
                    {
                        info.ScreenName = xmlDocument.DocumentElement.Attributes?["playthrough_screen_name"]?.Value ?? string.Empty;
                        info.ScreenNameShort = xmlDocument.DocumentElement.Attributes?["playthrough_screen_name_short"]?.Value ?? string.Empty;
                    }
                }
                catch (Exception ex)
                {
                    Program.Logger.Debug($"Error reading Mods.xml in '{mapperPath}': {ex.Message}");
                }
            }

            string timePeriodPath = Path.Combine(mapperPath, "Time Period.xml");
            if (!File.Exists(timePeriodPath))
                timePeriodPath = Path.Combine(mapperPath, "TimePeriod.xml");
            if (File.Exists(timePeriodPath))
            {
                try
                {
                    XmlDocument xmlDocument = new XmlDocument();
                    xmlDocument.Load(timePeriodPath);
                    if (xmlDocument.DocumentElement != null)
                    {
                        info.LoadingScreenName = xmlDocument.DocumentElement.Attributes?["loading_screen_name"]?.Value ?? string.Empty;
                    }
                    string startYearStr = xmlDocument.SelectSingleNode("//StartDate")?.InnerText ?? "Default";
                    string endYearStr = xmlDocument.SelectSingleNode("//EndDate")?.InnerText ?? "Default";
                    // Non-numeric (e.g. "DEFAULT") means "any year": start 0, end 9999.
                    if (!int.TryParse(startYearStr, out int startYear)) startYear = 0;
                    if (!int.TryParse(endYearStr, out int endYear)) endYear = 9999;
                    info.StartYear = startYear;
                    info.EndYear = endYear;
                }
                catch (Exception ex)
                {
                    Program.Logger.Debug($"Error reading TimePeriod.xml in '{mapperPath}': {ex.Message}");
                }
            }

            return info;
        }
        public static string? GetLoadedUnitMapperString(string gameType)
        {
            // Prioritize the dynamically loaded name from TimePeriod.xml
            if (!string.IsNullOrWhiteSpace(MapperLoadingScreenName))
            {
                return MapperLoadingScreenName;
            }

            var mapperName = GetLoadedUnitMapperName();
            if (mapperName == null) return null;
            // Fallback to legacy logic based on mapper folder name
            return mapperName switch
            {
                "OfficialCC_DefaultCK3_EarlyMedieval_919Mod" => "EARLY MEDIEVAL",
                "OfficialCC_DefaultCK3_HighMedieval_MK1212Mod" => "HIGH MEDIEVAL",
                "OfficialCC_DefaultCK3_LateMedieval_MK1212Mod" => "LATE MEDIEVAL",
                "OfficialCC_DefaultCK3_Renaissance_MK1212Mod" => "RENAISSANCE",
                "OfficialCC_TheFallenEagle_FallOfTheEagles" => "LATE ANTIQUITY",
                "OfficialCC_TheFallenEagle_FireforgedEmpire" => "LATE ANTIQUITY",
                "OfficialCC_TheFallenEagle_AgeOfJustinian" => "POST ROMAN",
                "OfficialCC_RealmsInExile_TheDawnlessDays" => "SECOND AGE",
                "OfficialCC_AGOT_SevenKingdoms" => "AGE OF THE TARGARYENS",
                "OfficialCC_BookmarksPlus_AncientEmpires" => "PAX ROMANA",
                "OfficialCC_BookmarksPlus_FallOfTheEagles" => "LATE ANTIQUITY",
                "OfficialCC_BookmarksPlus_FireforgedEmpire" => "LATE ANTIQUITY",
                "OfficialCC_BookmarksPlus_AgeOfJustinian" => "POST ROMAN",
                _ => null
            };
        }


        /// <summary>
        /// Returns the playthrough screen name from Mods.xml for the given tag, or null if not found.
        /// </summary>
        public static string? GetPlaythroughScreenName(string tag)
        {
            if (_playthroughScreenNames.TryGetValue(tag, out var name))
            {
                return name;
            }
            return null;
        }

        /// <summary>
        /// Returns the playthrough short screen name from Mods.xml for the given tag, or null if not found.
        /// </summary>
        public static string? GetPlaythroughScreenNameShort(string tag)
        {
            if (_playthroughScreenNamesShort.TryGetValue(tag, out var name))
            {
                return name;
            }
            return null;
        }

        public const string PlaythroughThumbnailFileName = "playthrough_thumbnail.png";

        /// <summary>
        /// Returns the <see cref="PlaythroughInfo"/> for a playthrough tag discovered from the
        /// mapper folders (screen names, tooltip, dates), or null when the tag is unknown.
        /// Unlike <see cref="GetPlaythroughScreenName"/> this does not depend on a battle having
        /// been loaded, so it is safe to call for tab labels and tooltips at startup.
        /// </summary>
        public static PlaythroughInfo? GetPlaythroughInfoByTag(string tag)
        {
            if (string.IsNullOrEmpty(tag)) return null;
            return GetAllPlaythroughInfos().FirstOrDefault(p => p.Tag.Equals(tag, StringComparison.OrdinalIgnoreCase));
        }

        public const string LoadingScreenFileName = "loading_screen.png";

        /// <summary>
        /// Returns the path to playthrough_thumbnail.png inside the mapper folder(s) matching
        /// the given playthrough tag (Custom resolves to the selected custom mapper), or null
        /// when no mapper folder for the tag contains the file.
        /// </summary>
        public static string? GetPlaythroughThumbnailPath(string tag)
        {
            string tagToFind = tag == "Custom" ? ModOptions.GetSelectedCustomMapper() : tag;
            if (string.IsNullOrEmpty(tagToFind)) return null;

            foreach (var mapper in GetAllMapperDirectories())
            {
                string tagFile = Path.Combine(mapper, "tag.txt");
                if (File.Exists(tagFile) && File.ReadAllText(tagFile).Trim().Equals(tagToFind, StringComparison.OrdinalIgnoreCase))
                {
                    string thumb = Path.Combine(mapper, PlaythroughThumbnailFileName);
                    if (File.Exists(thumb)) return thumb;
                }
            }
            return null;
        }

        /// <summary>
        /// Hardcoded fallback thumbnail per playthrough tag, used when the mapper folder
        /// has no playthrough_thumbnail.png.
        /// </summary>
        public static Bitmap GetFallbackPlaythroughThumbnail(string tag)
        {
            return tag switch
            {
                "TheFallenEagle" => Properties.Resources.tfe,
                "RealmsInExile" => Properties.Resources.LOTR,
                "AGOT" => Properties.Resources.playthrough_agot,
                "BookmarksPlus" => Properties.Resources.playthrough_bookmarksplus,
                _ => Properties.Resources._default,
            };
        }

        /// <summary>
        /// Loads the playthrough thumbnail for a tag: playthrough_thumbnail.png from the
        /// mapper folder when present, otherwise the hardcoded fallback resource (or the
        /// provided fallback). The file is read into memory so the source file is never
        /// locked; the returned Bitmap is owned by the caller.
        /// </summary>
        public static Bitmap LoadPlaythroughThumbnail(string tag, Bitmap? fallback = null)
        {
            string? thumbPath = GetPlaythroughThumbnailPath(tag);
            if (thumbPath != null)
            {
                try
                {
                    byte[] imageBytes = File.ReadAllBytes(thumbPath);
                    using (var ms = new MemoryStream(imageBytes))
                    {
                        return new Bitmap(ms);
                    }
                }
                catch (Exception ex)
                {
                    Program.Logger.Debug($"Error loading playthrough thumbnail '{thumbPath}': {ex.Message}. Using fallback.");
                }
            }
            // Copy the shared resource bitmap so the caller can safely dispose it.
            Bitmap fb = fallback ?? GetFallbackPlaythroughThumbnail(tag);
            return new Bitmap(fb);
        }

        /// <summary>
        /// Returns the path to loading_screen.png inside the mapper folder matching the tag AND
        /// whose TimePeriod.xml range covers the current game year (Date.Year). Prefers the
        /// actively loaded mapper (LoadedUnitMapper_FolderPath). Custom resolves like thumbnails.
        /// </summary>
        public static string? GetLoadingScreenPath(string tag)
        {
            string tagToFind = tag == "Custom" ? ModOptions.GetSelectedCustomMapper() : tag;
            if (string.IsNullOrEmpty(tagToFind)) return null;

            // Priority 1: the actively loaded mapper (already tag + time-period matched by ProcessMapper).
            if (LoadedUnitMapper_FolderPath is string loadedPath)
            {
                string loadedTagFile = Path.Combine(loadedPath, "tag.txt");
                if (File.Exists(loadedTagFile) &&
                    File.ReadAllText(loadedTagFile).Trim().Equals(tagToFind, StringComparison.OrdinalIgnoreCase))
                {
                    string loadedScreen = Path.Combine(loadedPath, LoadingScreenFileName);
                    if (File.Exists(loadedScreen)) return loadedScreen;
                }
            }

            // Priority 2: scan mapper folders for a tag + time-period match (covers the first-battle
            // ordering gap where LoadedUnitMapper_FolderPath is not yet set). Last match wins.
            string? result = null;
            foreach (var mapper in GetAllMapperDirectories())
            {
                string tagFile = Path.Combine(mapper, "tag.txt");
                if (!File.Exists(tagFile) ||
                    !File.ReadAllText(tagFile).Trim().Equals(tagToFind, StringComparison.OrdinalIgnoreCase))
                    continue;

                if (!IsYearInMapperTimePeriod(mapper)) continue;

                string screen = Path.Combine(mapper, LoadingScreenFileName);
                if (File.Exists(screen)) result = screen;
            }
            return result;
        }

        /// <summary>
        /// True when the current game year (Date.Year) falls within the mapper folder's
        /// Time Period.xml / TimePeriod.xml range. Missing/unparseable dates are treated as
        /// the full range (0..9999), mirroring ProcessMapper.
        /// </summary>
        private static bool IsYearInMapperTimePeriod(string mapperPath)
        {
            string timePeriodPath = Path.Combine(mapperPath, "Time Period.xml");
            if (!File.Exists(timePeriodPath))
                timePeriodPath = Path.Combine(mapperPath, "TimePeriod.xml");
            if (!File.Exists(timePeriodPath)) return false;

            try
            {
                XmlDocument xmlDocument = new XmlDocument();
                xmlDocument.Load(timePeriodPath);
                string startYearStr = xmlDocument.SelectSingleNode("//StartDate")?.InnerText ?? "Default";
                string endYearStr = xmlDocument.SelectSingleNode("//EndDate")?.InnerText ?? "Default";

                int startYear = 0, endYear = 9999;
                if (!int.TryParse(startYearStr, out startYear)) startYear = 0;
                if (!int.TryParse(endYearStr, out endYear)) endYear = 9999;

                return Date.Year >= startYear && Date.Year <= endYear;
            }
            catch (Exception ex)
            {
                Program.Logger.Debug($"Error reading time period for mapper '{mapperPath}': {ex.Message}");
                return false;
            }
        }

        /// <summary>
        /// Loads loading_screen.png from the active mapper (in memory, no file locks), or returns
        /// a copy of the provided fallback bitmap when absent. The returned Bitmap is owned by the caller.
        /// </summary>
        public static Bitmap LoadLoadingScreen(string tag, Bitmap fallback)
        {
            string? screenPath = GetLoadingScreenPath(tag);
            if (screenPath != null)
            {
                try
                {
                    byte[] imageBytes = File.ReadAllBytes(screenPath);
                    using (var ms = new MemoryStream(imageBytes))
                    {
                        return new Bitmap(ms);
                    }
                }
                catch (Exception ex)
                {
                    Program.Logger.Debug($"Error loading loading screen '{screenPath}': {ex.Message}. Using fallback.");
                }
            }
            return new Bitmap(fallback);
        }

        public static void ClearProvinceMapCache()
        {
            _provinceMapCache.Clear();
            Program.Logger.Debug("Province settlement map cache has been cleared for the new battle.");
        }

        public static int GetDeterministicIndex(string input, int listCount)
        {
            if (listCount <= 0) return 0;

            using (SHA256 sha256 = SHA256.Create())
            {
                // 1. Convert the input string to a byte array.
                byte[] inputBytes = Encoding.UTF8.GetBytes(input);

                // 2. Compute the hash.
                byte[] hashBytes = sha256.ComputeHash(inputBytes);

                // 3. Convert the first 4 bytes of the hash to an integer.
                // This gives us a stable, well-distributed number.
                int hashAsInt = BitConverter.ToInt32(hashBytes, 0);

                // 4. Use the absolute value and the modulo operator to get a valid index.
                int baseIndex = Math.Abs(hashAsInt % listCount);

                int offset = BattleState.AutofixMapVariantOffset;
                if (offset > 0)
                {
                    if (listCount <= 1) return baseIndex; // Cannot find an alternative if there's only one option

                    var alternativeIndices = Enumerable.Range(0, listCount).ToList();
                    alternativeIndices.Remove(baseIndex);

                    int newIndexInAlternatives = (offset - 1) % alternativeIndices.Count;
                    return alternativeIndices[newIndexInAlternatives];
                }
                else
                {
                    return baseIndex;
                }
            }
        }

        private static List<string> GetSortedFilePaths(string directoryPath, string priorityFilePattern)
        {
            var activeSubmods = string.IsNullOrEmpty(ActivePlaythroughTag)
                ? new List<string>()
                : CrusaderWars.mod_manager.SubmodManager.GetActiveSubmodsForPlaythrough(ActivePlaythroughTag);

            // Memoize the expensive directory scan + per-file XML tag read. The result depends only
            // on the directory, the priority pattern, and the active submod set, so cache on that
            // key and invalidate via ClearFactionCache().
            string submodFingerprint = ActivePlaythroughTag + "|" + string.Join(",", activeSubmods);
            var cacheKey = (directoryPath, priorityFilePattern, submodFingerprint);
            // Phase 2 (task 2.4): cache read under the lock; the directory scan below stays
            // outside it (two concurrent misses may both scan - same result, last write wins).
            lock (_cacheLock)
            {
                _sortedFilePathsCache ??= new Dictionary<(string, string, string), List<string>>();
                if (_sortedFilePathsCache.TryGetValue(cacheKey, out var cachedPaths))
                {
                    // Return a copy: several callers mutate the returned list (e.g. Reverse()).
                    return new List<string>(cachedPaths);
                }
            }

            var allFiles = Directory.GetFiles(directoryPath, "*.xml").ToList();

            var priorityFiles = new List<string>();
            var otherFiles = new List<string>();
            var submodFiles = new List<string>();
            var addonFiles = new List<string>(); // New list for add-ons

            // Simple wildcard matching for '*' at the end
            string patternStart = priorityFilePattern.TrimEnd('*');

            foreach (var file in allFiles)
            {
                string fileName = Path.GetFileName(file);

                if (!string.IsNullOrEmpty(patternStart) && fileName.StartsWith(patternStart, StringComparison.OrdinalIgnoreCase))
                {
                    priorityFiles.Add(file);
                    continue;
                }

                try
                {
                    using (var reader = XmlReader.Create(file))
                    {
                        reader.MoveToContent();
                        string? addonForTag = reader.GetAttribute("submod_addon_tag");
                        string? submodTag = reader.GetAttribute("submod_tag");

                        if (!string.IsNullOrEmpty(addonForTag) && activeSubmods.Contains(addonForTag))
                        {
                            // File is an add-on for an active sub-mod.
                            addonFiles.Add(file);
                        }
                        else if (!string.IsNullOrEmpty(submodTag) && activeSubmods.Contains(submodTag))
                        {
                            // File is a main file for an active sub-mod.
                            submodFiles.Add(file);
                        }
                        else if (string.IsNullOrEmpty(addonForTag) && string.IsNullOrEmpty(submodTag))
                        {
                            // File has no sub-mod tags, it's an "Other" file.
                            otherFiles.Add(file);
                        }
                        else
                        {
                            // File has a tag for an inactive sub-mod, so we skip it.
                            if (!string.IsNullOrEmpty(addonForTag))
                            {
                                Program.Logger.Debug($"Skipping file '{fileName}' because its submod_addon_tag tag '{addonForTag}' is not active.");
                            }
                            if (!string.IsNullOrEmpty(submodTag))
                            {
                                Program.Logger.Debug($"Skipping file '{fileName}' because its submod_tag '{submodTag}' is not active.");
                            }
                        }
                    }
                }
                catch (Exception ex)
                {
                    Program.Logger.Debug($"Error reading XML file '{fileName}' for sorting/filtering. Skipping. Error: {ex.Message}");
                }
            }

            // Sort all lists alphabetically
            priorityFiles.Sort((a, b) => String.Compare(Path.GetFileName(a), Path.GetFileName(b), StringComparison.OrdinalIgnoreCase));
            otherFiles.Sort((a, b) => String.Compare(Path.GetFileName(a), Path.GetFileName(b), StringComparison.OrdinalIgnoreCase));
            submodFiles.Sort((a, b) => String.Compare(Path.GetFileName(a), Path.GetFileName(b), StringComparison.OrdinalIgnoreCase));
            addonFiles.Sort((a, b) => String.Compare(Path.GetFileName(a), Path.GetFileName(b), StringComparison.OrdinalIgnoreCase));

            // Combine the lists in the new specified order
            var combinedList = new List<string>();
            combinedList.AddRange(priorityFiles);
            combinedList.AddRange(otherFiles);
            combinedList.AddRange(submodFiles);
            combinedList.AddRange(addonFiles);

            // Phase 2 (task 2.4): store under the lock (last write wins on concurrent misses).
            lock (_cacheLock)
            {
                var cache = _sortedFilePathsCache ?? new Dictionary<(string, string, string), List<string>>();
                cache[cacheKey] = combinedList;
                _sortedFilePathsCache = cache;
            }
            return new List<string>(combinedList);
        }

        private static void ReadTerrainsFile()
        {
            SiegeEngines.Clear(); // Clear the list to prevent duplicate data on re-read

            if (LoadedUnitMapper_FolderPath == null) { Terrains = null; return; }

            string terrainsFolderPath = Path.Combine(LoadedUnitMapper_FolderPath, "terrains");
            if (!Directory.Exists(terrainsFolderPath))
            {
                terrainsFolderPath = Path.Combine(LoadedUnitMapper_FolderPath, "Terrains");
                if (!Directory.Exists(terrainsFolderPath))
                {
                    Terrains = null;
                    return;
                }
            }

            string priorityFilePattern = !string.IsNullOrEmpty(ActivePlaythroughTag) ? $"OfficialCC_{ActivePlaythroughTag}_*" : string.Empty;
            var terrainFiles = GetSortedFilePaths(terrainsFolderPath, priorityFilePattern);

            try
            {
                string attilaMap = "";
                string rome2Map = "";
                var historicMaps = new Dictionary<string, (string x, string y)>();
                var normalMapsByTerrain = new Dictionary<string, List<(string x, string y)>>();
                var settlementMapsByCompositeKey = new Dictionary<(string faction, string battleType, string provinces), SettlementMap>();
                var uniqueSettlementMapsByCompositeKey = new Dictionary<(string battleType, string provinces), UniqueSettlementMap>();
                var siegeEngines = new Dictionary<string, SiegeEngine>();
                var landBridgeMaps = new List<LandBridgeMap>();
                var coastalMaps = new List<CoastalMap>();

                foreach (var file in terrainFiles)
                {
                    XmlDocument TerrainsFile = new XmlDocument();
                    TerrainsFile.Load(file);
                    if (TerrainsFile.DocumentElement == null) continue;

                    foreach (XmlElement Element in TerrainsFile.DocumentElement.ChildNodes)
                    {
                        if (Element.Name == "Attila_Map" || Element.Name == "Map")
                        {
                            attilaMap = Element.Name == "Map" ? Element.Attributes?["name"]?.Value ?? string.Empty : Element.InnerText;
                        }
                        else if (Element.Name == "Rome2_Map")
                        {
                            rome2Map = Element.InnerText;
                        }
                        else if (Element.Name == "Historic_Maps")
                        {
                            foreach (XmlElement historic_map in Element.ChildNodes)
                            {
                                string building = historic_map.Attributes["ck3_building_key"]?.Value ?? string.Empty;
                                if (!string.IsNullOrEmpty(building))
                                {
                                    historicMaps[building] = (historic_map.Attributes["x"]?.Value ?? string.Empty, historic_map.Attributes["y"]?.Value ?? string.Empty);
                                }
                            }
                        }
                        else if (Element.Name == "Normal_Maps")
                        {
                            foreach (XmlElement terrain_type in Element.ChildNodes)
                            {
                                string terrain = terrain_type.Attributes["ck3_name"]?.Value ?? string.Empty;
                                if (!string.IsNullOrEmpty(terrain))
                                {
                                    var mapsForTerrain = new List<(string x, string y)>();
                                    foreach (XmlElement map in terrain_type.ChildNodes)
                                    {
                                        mapsForTerrain.Add((map.Attributes["x"]?.Value ?? string.Empty, map.Attributes["y"]?.Value ?? string.Empty));
                                    }
                                    normalMapsByTerrain[terrain] = mapsForTerrain;
                                }
                            }
                        }
                        else if (Element.Name == "Settlement_Maps")
                        {
                            foreach (XmlElement settlementNode in Element.ChildNodes)
                            {
                                if (settlementNode.Name == "Settlement")
                                {
                                    var settlementMap = new SettlementMap
                                    {
                                        Faction = settlementNode.Attributes?["faction"]?.Value ?? string.Empty,
                                        BattleType = settlementNode.Attributes?["battle_type"]?.Value ?? string.Empty
                                    };
                                    string provinceNamesAttr = settlementNode.Attributes?["province_names"]?.Value ?? "";
                                    if (!string.IsNullOrEmpty(provinceNamesAttr))
                                    {
                                        settlementMap.ProvinceNames.AddRange(provinceNamesAttr.Split(',').Select(p => p.Trim()));
                                    }

                                    foreach (XmlElement variantNode in settlementNode.ChildNodes)
                                    {
                                        if (variantNode.Name == "Variant")
                                        {
                                            var settlementVariant = new SettlementVariant
                                            {
                                                Key = variantNode.Attributes?["key"]?.Value ?? string.Empty,
                                                BesiegedDeploymentZoneWidth = variantNode.Attributes?["besieged_deployment_zone_width"]?.Value,
                                                BesiegedDeploymentZoneHeight = variantNode.Attributes?["besieged_deployment_zone_height"]?.Value
                                            };

                                            string? orientationsAttr = variantNode.Attributes?["besieger_orientations"]?.Value;
                                            if (!string.IsNullOrEmpty(orientationsAttr))
                                            {
                                                settlementVariant.BesiegerOrientations = orientationsAttr.Split(',').Select(o => o.Trim()).ToList();
                                            }

                                            XmlElement? mapNode = variantNode.SelectSingleNode("Map") as XmlElement;
                                            if (mapNode != null)
                                            {
                                                settlementVariant.X = mapNode.Attributes?["x"]?.Value ?? string.Empty;
                                                settlementVariant.Y = mapNode.Attributes?["y"]?.Value ?? string.Empty;
                                            }
                                            settlementMap.Variants.Add(settlementVariant);
                                        }
                                    }
                                    if (!string.IsNullOrEmpty(settlementMap.Faction) && !string.IsNullOrEmpty(settlementMap.BattleType))
                                    {
                                        var key = (settlementMap.Faction, settlementMap.BattleType, provinceNamesAttr);
                                        settlementMapsByCompositeKey[key] = settlementMap;
                                    }
                                }
                            }
                        }
                        else if (Element.Name == "Settlement_Maps_Unique")
                        {
                            foreach (XmlElement settlementUniqueNode in Element.ChildNodes)
                            {
                                if (settlementUniqueNode.Name == "Settlement_Unique")
                                {
                                    var uniqueSettlementMap = new UniqueSettlementMap
                                    {
                                        BattleType = settlementUniqueNode.Attributes?["battle_type"]?.Value ?? string.Empty
                                    };
                                    string provinceNamesAttr = settlementUniqueNode.Attributes?["province_names"]?.Value ?? "";
                                    if (!string.IsNullOrEmpty(provinceNamesAttr))
                                    {
                                        uniqueSettlementMap.ProvinceNames.AddRange(provinceNamesAttr.Split(',').Select(p => p.Trim()));
                                    }

                                    foreach (XmlElement variantNode in settlementUniqueNode.ChildNodes)
                                    {
                                        if (variantNode.Name == "Variant")
                                        {
                                            var settlementVariant = new SettlementVariant
                                            {
                                                Key = variantNode.Attributes?["key"]?.Value ?? string.Empty,
                                                BesiegedDeploymentZoneWidth = variantNode.Attributes?["besieged_deployment_zone_width"]?.Value,
                                                BesiegedDeploymentZoneHeight = variantNode.Attributes?["besieged_deployment_zone_height"]?.Value
                                            };

                                            string? orientationsAttr = variantNode.Attributes?["besieger_orientations"]?.Value;
                                            if (!string.IsNullOrEmpty(orientationsAttr))
                                            {
                                                settlementVariant.BesiegerOrientations = orientationsAttr.Split(',').Select(o => o.Trim()).ToList();
                                            }

                                            XmlElement? mapNode = variantNode.SelectSingleNode("Map") as XmlElement;
                                            if (mapNode != null)
                                            {
                                                settlementVariant.X = mapNode.Attributes?["x"]?.Value ?? string.Empty;
                                                settlementVariant.Y = mapNode.Attributes?["y"]?.Value ?? string.Empty;
                                            }
                                            uniqueSettlementMap.Variants.Add(settlementVariant);
                                        }
                                    }
                                    if (!string.IsNullOrEmpty(uniqueSettlementMap.BattleType) && !string.IsNullOrEmpty(provinceNamesAttr))
                                    {
                                        var key = (uniqueSettlementMap.BattleType, provinceNamesAttr);
                                        uniqueSettlementMapsByCompositeKey[key] = uniqueSettlementMap;
                                    }
                                }
                            }
                        }
                        else if (BattleState.IsSiegeBattle && Element.Name == "Siege_Engines")
                        {
                            foreach (XmlElement siegeEngineNode in Element.ChildNodes)
                            {
                                if (siegeEngineNode.Name == "Siege_Engine")
                                {
                                    var siegeEngine = new SiegeEngine
                                    {
                                        Key = siegeEngineNode.Attributes?["key"]?.Value ?? string.Empty,
                                        Type = siegeEngineNode.Attributes?["type"]?.Value ?? string.Empty
                                    };

                                    if (siegeEngineNode.Attributes?["siege_effort_cost"]?.Value is string costStr && int.TryParse(costStr, out int cost))
                                    {
                                        siegeEngine.SiegeEffortCost = cost;
                                    }
                                    else
                                    {
                                        Program.Logger.Debug($"Warning: Missing or invalid 'siege_effort_cost' for siege engine '{siegeEngine.Key}'. Defaulting to 0.");
                                        siegeEngine.SiegeEffortCost = 0;
                                    }
                                    if (!string.IsNullOrEmpty(siegeEngine.Key))
                                    {
                                        siegeEngines[siegeEngine.Key] = siegeEngine;
                                    }
                                }
                            }
                        }
                        else if (Element.Name == "Land_Bridge_Maps")
                        {
                            foreach (XmlElement landBridgeNode in Element.ChildNodes)
                            {
                                if (landBridgeNode.Name == "Land_Bridge")
                                {
                                    var landBridgeMap = new LandBridgeMap
                                    {
                                        Name = landBridgeNode.Attributes?["name"]?.Value ?? string.Empty,
                                        ProvinceFrom = landBridgeNode.Attributes?["ck3_province_from"]?.Value ?? string.Empty,
                                        ProvinceTo = landBridgeNode.Attributes?["ck3_province_to"]?.Value ?? string.Empty,
                                        CK3Type = landBridgeNode.Attributes?["ck3_type"]?.Value ?? string.Empty,
                                        BattleType = landBridgeNode.Attributes?["battle_type"]?.Value ?? string.Empty,
                                    };

                                    foreach (XmlElement variantNode in landBridgeNode.ChildNodes)
                                    {
                                        if (variantNode.Name == "Variant")
                                        {
                                            var variant = new SettlementVariant
                                            {
                                                Key = variantNode.Attributes?["key"]?.Value ?? string.Empty,
                                            };
                                            string? orientationsAttr = variantNode.Attributes?["orientations"]?.Value;
                                            if (!string.IsNullOrEmpty(orientationsAttr))
                                            {
                                                variant.Orientations = orientationsAttr.Split(',').Select(o => o.Trim()).ToList();
                                            }
                                            XmlElement? mapNode = variantNode.SelectSingleNode("Map") as XmlElement;
                                            if (mapNode != null)
                                            {
                                                variant.X = mapNode.Attributes?["x"]?.Value ?? string.Empty;
                                                variant.Y = mapNode.Attributes?["y"]?.Value ?? string.Empty;
                                            }
                                            landBridgeMap.Variants.Add(variant);
                                        }
                                    }
                                    landBridgeMaps.Add(landBridgeMap);
                                }
                            }
                        }
                        else if (Element.Name == "Coastal_Maps")
                        {
                            foreach (XmlElement coastalNode in Element.ChildNodes)
                            {
                                if (coastalNode.Name == "Coastal")
                                {
                                    var coastalMap = new CoastalMap
                                    {
                                        Name = coastalNode.Attributes?["name"]?.Value ?? string.Empty,
                                        Province = coastalNode.Attributes?["ck3_province"]?.Value ?? string.Empty,
                                        BattleType = coastalNode.Attributes?["battle_type"]?.Value ?? string.Empty,
                                    };

                                    foreach (XmlElement variantNode in coastalNode.ChildNodes)
                                    {
                                        if (variantNode.Name == "Variant")
                                        {
                                            var variant = new SettlementVariant
                                            {
                                                Key = variantNode.Attributes?["key"]?.Value ?? string.Empty,
                                            };
                                            string? orientationsAttr = variantNode.Attributes?["orientations"]?.Value;
                                            if (!string.IsNullOrEmpty(orientationsAttr))
                                            {
                                                variant.Orientations = orientationsAttr.Split(',').Select(o => o.Trim()).ToList();
                                            }
                                            XmlElement? mapNode = variantNode.SelectSingleNode("Map") as XmlElement;
                                            if (mapNode != null)
                                            {
                                                variant.X = mapNode.Attributes?["x"]?.Value ?? string.Empty;
                                                variant.Y = mapNode.Attributes?["y"]?.Value ?? string.Empty;
                                            }
                                            coastalMap.Variants.Add(variant);
                                        }
                                    }
                                    coastalMaps.Add(coastalMap);
                                }
                            }
                        }
                    }
                }

                var historicMapsList = historicMaps.Select(kvp => (kvp.Key, kvp.Value.x, kvp.Value.y)).ToList();
                var normalMapsList = normalMapsByTerrain.SelectMany(kvp => kvp.Value.Select(map => (terrain: kvp.Key, x: map.x, y: map.y))).ToList();
                var settlementMapsList = settlementMapsByCompositeKey.Values.ToList();
                var uniqueSettlementMapsList = uniqueSettlementMapsByCompositeKey.Values.ToList();
                SiegeEngines.AddRange(siegeEngines.Values);

                Terrains = new TerrainsUM(attilaMap, rome2Map, historicMapsList, normalMapsList, settlementMapsList, uniqueSettlementMapsList, landBridgeMaps, coastalMaps);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error reading {GetLoadedUnitMapperName()} terrains file: {ex.Message}", "Crusader Conflicts: Unit Mapper Error",
                MessageBoxButtons.OK, MessageBoxIcon.Error, MessageBoxDefaultButton.Button1, MessageBoxOptions.DefaultDesktopOnly);
            }

            // Load custom weather definitions from Weather subfolder (optional)
            WeatherData.Instance.LoadFromMapper(LoadedUnitMapper_FolderPath);
        }

        [SupportedOSPlatform("windows")]
        /// <summary>Game type resolved for the current battle ("attila" | "rome_2").
        /// Set by <see cref="GetUnitMapperModFromTagAndTimePeriod"/> via
        /// <see cref="ResolveMapperForBattle"/>; the default "attila" preserves legacy behaviour
        /// for reads that happen before a battle is processed.</summary>
        public static string ResolvedBattleGameType { get; private set; } = "attila";

        /// <summary>Name of the game-specific battle-files staging folder
        /// ("rome_2_battle_files" | "attila_battle_files") for the resolved battle game type.
        /// Shared by the battle-file/script/localization writers so they target the same game
        /// folder the .pack is built from.</summary>
        public static string BattleFilesDirName => ResolvedBattleGameType == "rome_2" ? "rome_2_battle_files" : "attila_battle_files";

        /// <summary>
        /// Resolves which game's mapper folders cover a playthrough tag in a given year
        /// (design 5.15.4 / 5.15.5). Scans both game subdirectories, keeps only folders whose
        /// tag.txt matches the playthrough tag and whose TimePeriod.xml range covers the
        /// year, then applies:
        ///  1. A user selection from MapperSelections.xml wins only when it is itself still
        ///     valid (its folder covers the year AND that game's exe is configured) — stale
        ///     selections self-heal back to D1 instead of producing a broken battle.
        ///  2. Otherwise an overlap (both games covering) resolves to Attila silently (D1),
        ///     with a Debug log recording the implicit decision.
        /// Returns "attila" with an empty list when nothing covers, so callers keep the
        /// existing "no valid configuration for year" error path.
        /// </summary>
        public static (string gameType, List<string> coveringFolderPaths) ResolveMapperForBattle(string tag, int year)
        {
            var attilaDirs = ScanMapperFolders("attila");
            var rome2Dirs = ScanMapperFolders("rome_2");

            // Scope the scan to folders belonging to this playthrough's tag. Without this,
            // a tag that only exists under one game (e.g. a Rome 2-only playthrough with no
            // Attila counterpart) would inherit year coverage from OTHER playthroughs' folders
            // in the other game and wrongly resolve there. Custom resolves to the selected
            // custom mapper's tag because Custom_* folders carry that tag, not "Custom".
            string tagToMatch = tag == "Custom" ? ModOptions.GetSelectedCustomMapper() : tag;
            if (!string.IsNullOrEmpty(tagToMatch))
            {
                attilaDirs = attilaDirs.Where(d => FolderTagMatches(d, tagToMatch)).ToList();
                rome2Dirs = rome2Dirs.Where(d => FolderTagMatches(d, tagToMatch)).ToList();
            }

            // Year coverage first, then per-game availability (design 5.15.5 step C).
            var attilaYearCovering = FilterCoveringFolders(attilaDirs, year);
            var rome2YearCovering = FilterCoveringFolders(rome2Dirs, year);

            bool attilaAvailable = IsGameConfigured("attila");
            bool rome2Available = IsGameConfigured("rome_2");

            List<string> attilaCovering = attilaAvailable ? attilaYearCovering : new List<string>();
            List<string> rome2Covering = rome2Available ? rome2YearCovering : new List<string>();

            if (!string.IsNullOrEmpty(tag))
            {
                // Step F: user selection wins only while it is currently valid (5.15.5).
                foreach (var (game, folder) in MapperSelectionsStore.GetSelectionsForTag(tag))
                {
                    bool isRome2 = game.Equals("rome_2", StringComparison.OrdinalIgnoreCase);
                    string normalized = isRome2 ? "rome_2" : "attila";
                    var gameCovering = isRome2 ? rome2Covering : attilaCovering;

                    var match = gameCovering.FirstOrDefault(d =>
                        Path.GetFileName(d).Equals(folder, StringComparison.OrdinalIgnoreCase));
                    if (match != null)
                    {
                        // Aggregate every covering folder of the resolved game (step K).
                        Program.Logger.Debug(
                            $"Mapper selection honored for '{tag}': year {year} -> {normalized} folder '{folder}'.");
                        return (normalized, gameCovering);
                    }

                    if (isRome2 && !rome2Available)
                        Program.Logger.Debug(
                            $"Mapper selection for '{tag}' names Rome2 folder '{folder}' but Rome 2 is not configured; falling back to D1.");
                }
            }

            bool attilaCovers = attilaCovering.Any();
            bool rome2Covers = rome2Covering.Any();

            if (attilaCovers && rome2Covers)
            {
                Program.Logger.Debug(
                    $"Mapper overlap in year {year} for playthrough '{tag}' resolved to Attila (no/expired selection).");
                return ("attila", attilaCovering);
            }
            if (attilaCovers) return ("attila", attilaCovering);
            if (rome2Covers) return ("rome_2", rome2Covering);

            // Nothing available and covering: fall back to year-only coverage so the existing
            // configuration-error popup fires from ProcessMapper instead of the battle silently
            // losing its mapper (mirrors pre-5.15.5 behaviour when a game exe was unset).
            if (attilaYearCovering.Any() && rome2YearCovering.Any()) return ("attila", attilaYearCovering);
            if (attilaYearCovering.Any()) return ("attila", attilaYearCovering);
            if (rome2YearCovering.Any()) return ("rome_2", rome2YearCovering);

            return ("attila", new List<string>());
        }

        /// <summary>Folders directly under the game's mapper subdirectory (empty when absent).</summary>
        private static List<string> ScanMapperFolders(string subDir)
        {
            string subDirPath = Path.Combine(UnitMappersRootDir, subDir);
            return Directory.Exists(subDirPath)
                ? Directory.GetDirectories(subDirPath).ToList()
                : new List<string>();
        }

        /// <summary>True when the mapper folder's tag.txt matches the given tag
        /// (case-insensitive). Folders without a readable tag.txt never match, mirroring
        /// playthrough discovery which skips tag-less folders.</summary>
        private static bool FolderTagMatches(string mapperFolder, string tagToMatch)
        {
            string tagFile = Path.Combine(mapperFolder, "tag.txt");
            if (!File.Exists(tagFile)) return false;
            try
            {
                return File.ReadAllText(tagFile).Trim().Equals(tagToMatch, StringComparison.OrdinalIgnoreCase);
            }
            catch (Exception ex)
            {
                Program.Logger.Debug($"Error reading tag.txt in '{mapperFolder}': {ex.Message}");
                return false;
            }
        }

        /// <summary>Filters mapper folders to those whose TimePeriod.xml range covers the year.
        /// Missing or unparseable dates mean "any year", matching <see cref="ProcessMapper"/>.</summary>
        private static List<string> FilterCoveringFolders(List<string> folders, int year)
        {
            var result = new List<string>();
            foreach (var mapper in folders)
            {
                string timePeriodPath = Path.Combine(mapper, "Time Period.xml");
                if (!File.Exists(timePeriodPath))
                    timePeriodPath = Path.Combine(mapper, "TimePeriod.xml");
                if (!File.Exists(timePeriodPath)) continue;

                try
                {
                    var xmlDocument = new XmlDocument();
                    xmlDocument.Load(timePeriodPath);
                    if (xmlDocument.DocumentElement == null) continue;

                    string startYearStr = xmlDocument.SelectSingleNode("//StartDate")?.InnerText ?? "Default";
                    string endYearStr = xmlDocument.SelectSingleNode("//EndDate")?.InnerText ?? "Default";

                    int startYear = 0, endYear = 9999;
                    if (!int.TryParse(startYearStr, out startYear)) startYear = 0;
                    if (!int.TryParse(endYearStr, out endYear)) endYear = 9999;

                    if (year >= startYear && year <= endYear) result.Add(mapper);
                }
                catch (Exception ex)
                {
                    Program.Logger.Debug($"Error reading time period for mapper '{mapper}': {ex.Message}");
                }
            }
            return result;
        }

        /// <summary>True when the game's executable path is set and names the expected exe,
        /// reusing GameService.ValidatePath (no new check invented — design 5.15.5).</summary>
        private static bool IsGameConfigured(string game)
        {
            try
            {
                var service = CrusaderWars.games.GameServiceFactory.GetGameService(game);
                return service.ValidatePath(service.GetGamePath());
            }
            catch (Exception ex)
            {
                Program.Logger.Debug($"IsGameConfigured('{game}') check failed: {ex.Message}");
                return false;
            }
        }

        public static List<string> GetUnitMapperModFromTagAndTimePeriod(string tag, List<string> activeSubmods)
        {
            // Phase 1 (task 1.9): invalidate the parsed-document caches only when the mapper
            // context (playthrough tag + active submods) changes. Same-context re-entry keeps
            // the cache warm across battles instead of re-parsing every mapper XML each time.
            string newSubmodFingerprint = string.Join(",", activeSubmods);
            if (_cacheContextTag != tag || _cacheContextSubmods != newSubmodFingerprint)
            {
                ClearFactionCache();
            }
            _cacheContextTag = tag;
            _cacheContextSubmods = newSubmodFingerprint;

            ActivePlaythroughTag = tag;
            AvailableSubmods.Clear();
            List<string> requiredMods = new List<string>();

            // 5.15.4: resolve the battle's game from (tag, Date.Year, MapperSelections) and scan
            // ONLY that game's subdirectory. Fixes the same-year double-load bug: both games'
            // packs can no longer be activated for one battle, and LoadedUnitMapper_FolderPath /
            // Terrains can no longer be clobbered by the other game's last-processed folder.
            var (resolvedGame, _) = ResolveMapperForBattle(tag, Date.Year);
            ResolvedBattleGameType = resolvedGame;
            string resolvedSubDir = GetMapperSubDir(resolvedGame);
            var unit_mappers_folder = new List<string>();
            string resolvedSubDirPath = Path.Combine(UnitMappersRootDir, resolvedSubDir);
            if (Directory.Exists(resolvedSubDirPath))
                unit_mappers_folder.AddRange(Directory.GetDirectories(resolvedSubDirPath));

            Program.Logger.Debug(
                $"GetUnitMapperModFromTagAndTimePeriod: tag '{tag}', year {Date.Year} resolved to {resolvedGame} ({unit_mappers_folder.Count} folder(s) scanned).");

            if (tag == "Custom")
            {
                string customMapperTag = ModOptions.GetSelectedCustomMapper();
                if (string.IsNullOrEmpty(customMapperTag))
                {
                    LoadedUnitMapper_FolderPath = null;
                    Terrains = null;
                    return requiredMods;
                }

                var matchingMappers = new List<string>();
                foreach (var mapper in unit_mappers_folder)
                {
                    string tagFilePath = Path.Combine(mapper, "tag.txt");
                    if (File.Exists(tagFilePath))
                    {
                        string fileTag = File.ReadAllText(tagFilePath).Trim();
                        if (customMapperTag.Equals(fileTag, StringComparison.OrdinalIgnoreCase))
                        {
                            matchingMappers.Add(mapper);
                        }
                    }
                }

                if (matchingMappers.Any())
                {
                    foreach (var mapperPath in matchingMappers)
                    {
                        var mods = ProcessMapper(mapperPath, activeSubmods);
                        if (mods.Any()) // ProcessMapper returns empty list on time period mismatch
                        {
                            requiredMods.AddRange(mods); // Aggregate mods
                        }
                    }
                }

                if (!requiredMods.Any()) // If no mods were found after checking all custom mappers
                {
                    MessageBox.Show($"The selected custom unit mapper '{customMapperTag}' does not have a valid configuration for the current in-game year ({Date.Year}).", "Crusader Conflicts: Configuration Error",
                                    MessageBoxButtons.OK, MessageBoxIcon.Error, MessageBoxDefaultButton.Button1, MessageBoxOptions.DefaultDesktopOnly);
                }
                return requiredMods;
            }

            foreach (var mapper in unit_mappers_folder)
            {
                string tagFilePath = Path.Combine(mapper, "tag.txt");
                if (File.Exists(tagFilePath))
                {
                    string fileTag = File.ReadAllText(tagFilePath).Trim();
                    if (tag == fileTag)
                    {
                        var mods = ProcessMapper(mapper, activeSubmods);
                        if (mods.Any()) // ProcessMapper returns empty list on time period mismatch
                        {
                            requiredMods.AddRange(mods); // Aggregate mods
                        }
                    }
                }
            }

            return requiredMods; // Return empty list if no suitable mapper is found
        }

        [SupportedOSPlatform("windows")]
        private static List<string> ProcessMapper(string mapperPath, List<string> activeSubmods)
        {
            List<string> requiredMods = new List<string>();

            // TIME PERIOD CHECK
            int startYear = -1, endYear = -1;
            bool isDefault = false;
            string timePeriodPath = Path.Combine(mapperPath, "Time Period.xml");
            if (!File.Exists(timePeriodPath))
            {
                timePeriodPath = Path.Combine(mapperPath, "TimePeriod.xml");
            }

            if (File.Exists(timePeriodPath))
            {
                XmlDocument xmlDocument = new XmlDocument();
                xmlDocument.Load(timePeriodPath);
                if (xmlDocument.DocumentElement == null) return requiredMods;

                string startYearStr = xmlDocument.SelectSingleNode("//StartDate")?.InnerText ?? "Default";
                string endYearStr = xmlDocument.SelectSingleNode("//EndDate")?.InnerText ?? "Default";

                if (startYearStr.Equals("Default", StringComparison.OrdinalIgnoreCase)) isDefault = true;
                if (!int.TryParse(startYearStr, out startYear)) isDefault = true;
                if (!int.TryParse(endYearStr, out endYear)) isDefault = true;

                if (isDefault) { startYear = 0; endYear = 9999; }

                if ((Date.Year >= startYear && Date.Year <= endYear))
                {
                    // Only record the time period of the mapper that actually covers the
                    // current battle year; otherwise the last-processed mapper (e.g. a later
                    // era in the same playthrough) would overwrite these for telemetry.
                    MapperStartDate = startYearStr;
                    MapperEndDate = endYearStr;
                    MapperLoadingScreenName = xmlDocument.DocumentElement.Attributes?["loading_screen_name"]?.Value ?? string.Empty;
                    // MODS and SUBMODS
                    string modsPath = Path.Combine(mapperPath, "Mods.xml");
                    if (File.Exists(modsPath))
                    {
                        XmlDocument xmlMods = new XmlDocument();
                        xmlMods.Load(modsPath);
                        if (xmlMods.DocumentElement != null)
                        {
                            MapperUnitsCardsNamesFolder = xmlMods.DocumentElement.Attributes?["units_cards_names_folder"]?.Value ?? string.Empty;
                            var activeSubmodTags = new HashSet<string>(activeSubmods); // For faster lookups

                            foreach (XmlNode node in xmlMods.DocumentElement.ChildNodes)
                            {
                                if (node is XmlComment) continue;
                                if (node.Name == "Mod")
                                {
                                    requiredMods.Add(node.InnerText);
                                }
                                else if (node.Name == "Submod")
                                {
                                    var submod = new Submod
                                    {
                                        Tag = node.Attributes?["submod_tag"]?.Value ?? string.Empty,
                                        ScreenName = node.Attributes?["screen_name"]?.Value ?? string.Empty,
                                    };
                                    string? replaceAttr = node.Attributes?["replace"]?.Value;
                                    if (!string.IsNullOrEmpty(replaceAttr))
                                    {
                                        submod.Replaces.AddRange(replaceAttr.Split(',').Select(m => m.Trim()));
                                    }
                                    foreach (XmlNode submod_modNode in node.ChildNodes)
                                    {
                                        if (submod_modNode.Name == "Mod")
                                        {
                                            var modFile = new ModFile
                                            {
                                                FileName = submod_modNode.InnerText,
                                                Sha256 = submod_modNode.Attributes?["sha256"]?.Value ?? string.Empty,
                                                ScreenName = submod_modNode.Attributes?["screen_name"]?.Value,
                                                Url = submod_modNode.Attributes?["url"]?.Value
                                            };
                                            submod.Mods.Add(modFile);
                                        }
                                    }
                                    if (!string.IsNullOrEmpty(submod.Tag))
                                    {
                                        AvailableSubmods.Add(submod);

                                        // If this submod is active, add its mods to the list in order.
                                        if (activeSubmodTags.Contains(submod.Tag))
                                        {
                                            foreach (var modFile in submod.Mods)
                                            {
                                                requiredMods.Add(modFile.FileName);
                                            }
                                        }
                                    }
                                }
                            }
                        }
                        // Phase 1 (task 1.9) + qa_tester Phase 3 regression fix: a different mapper
                        // folder means different XML content — invalidate the FOLDER-DERIVED caches
                        // so they rebuild from the new folder, but PRESERVE the tag/submods context
                        // fingerprint the caller just recorded (a full ClearFactionCache() here nulled
                        // it and made every subsequent call look like a context change).
                        if (_cacheContextFolder != mapperPath)
                        {
                            ClearFolderDerivedCaches();
                            _cacheContextFolder = mapperPath;
                        }
                        LoadedUnitMapper_FolderPath = mapperPath; // This will only store the last loaded mapper path.
                        ReadTerrainsFile(); // This will only read terrains from the last loaded mapper path.
                    }
                    else
                    {
                        MessageBox.Show($"Mods.xml was not found in {mapperPath}", "Crusader Conflicts: Unit Mappers Error",
                                        MessageBoxButtons.OK, MessageBoxIcon.Error, MessageBoxDefaultButton.Button1, MessageBoxOptions.DefaultDesktopOnly);
                    }
                }
            }
            else
            {
                MessageBox.Show($"Time Period.xml or TimePeriod.xml was not found in {mapperPath}", "Crusader Conflicts: Unit Mappers Error",
                                MessageBoxButtons.OK, MessageBoxIcon.Error, MessageBoxDefaultButton.Button1, MessageBoxOptions.DefaultDesktopOnly);
            }

            return requiredMods;
        }

        public static LandBridgeMap? GetLandBridgeMap(string? provinceId)
        {
            if (Terrains?.LandBridgeMaps == null) return null;

            return Terrains.LandBridgeMaps.FirstOrDefault(lb => lb.ProvinceFrom == provinceId || lb.ProvinceTo == provinceId);
        }

        public static CoastalMap? GetCoastalMap(string? provinceId)
        {
            if (Terrains?.CoastalMaps == null) return null;

            return Terrains.CoastalMaps.FirstOrDefault(cm => cm.Province == provinceId);
        }

        struct MaxType
        {
            public static int GetMax(string MaxValue)
            {
                switch (MaxValue)
                {
                    case "INFANTRY":
                        return ModOptions.GetInfantryMax();
                    case "RANGED":
                        return ModOptions.GetRangedMax();
                    case "CAVALRY":
                        return ModOptions.GetCavalryMax();
                    case "LEVY":
                        return ModOptions.GetLevyMax();
                    case "SPECIAL":
                        return 1111;
                    default:
                        if (int.TryParse(MaxValue, out int max_int))
                            return max_int;
                        else
                            return ModOptions.GetInfantryMax();

                }
            }
        };
        public static int GetMax(Unit unit)
        {
            Program.Logger.Debug($"Entering GetMax for unit: {unit.GetName()} (Type: {unit.GetRegimentType()}, Faction: {unit.GetAttilaFaction()})");

            if (LoadedUnitMapper_FolderPath == null)
            {
                Program.Logger.Debug("Error: LoadedUnitMapper_FolderPath is not set. Cannot get unit max.");
                return 0; // Or throw an exception
            }

            // Phase 1 perf: memoized per (faction, unit name, regiment type) — the max depends
            // on which unit node matches, not the faction alone, so the key includes the unit.
            EnsureFactionCacheLoaded();
            var maxCacheKey = (unit.GetAttilaFaction(), unit.GetName(), unit.GetRegimentType());
            if (_factionMaxCache != null && _factionMaxCache.TryGetValue(maxCacheKey, out int cachedMax))
            {
                Program.Logger.Debug($"GetMax cache hit for '{unit.GetName()}' (faction '{maxCacheKey.Item1}'): {cachedMax}");
                return cachedMax;
            }

            string factions_folder_path = LoadedUnitMapper_FolderPath + @"\Factions";
            string priorityFilePattern = !string.IsNullOrEmpty(ActivePlaythroughTag) ? $"OfficialCC_{ActivePlaythroughTag}_*" : string.Empty;
            var files_paths = GetSortedFilePaths(factions_folder_path, priorityFilePattern);

            int max = 0;
            foreach (var xml_file in files_paths)
            {
                if (Path.GetExtension(xml_file) == ".xml")
                {
                    Program.Logger.Debug($"Processing XML file: {Path.GetFileName(xml_file)}");
                    // Phase 1 perf: read the parsed document from the shared faction-file cache
                    // instead of re-loading every faction XML on each call.
                    if (_factionFileCache == null || !_factionFileCache.TryGetValue(xml_file, out var FactionsFile)) continue;
                    if (FactionsFile.DocumentElement == null) continue; // Added null check

                    foreach (XmlNode element in FactionsFile.DocumentElement.ChildNodes)
                    {
                        if (element is XmlComment) continue;
                        string faction = element.Attributes?["name"]?.Value ?? string.Empty;
                        // Program.Logger.Debug($"Checking faction node: {faction}");

                        //Store Default unit max first
                        if (faction == "Default" || faction == "DEFAULT")
                        {
                            Program.Logger.Debug($"Matched 'Default' faction.");
                            foreach (XmlNode node in element.ChildNodes)
                            {
                                if (node is XmlComment) continue;
                                if (node.Name == "General" || node.Name == "Knights") continue;

                                if (node.Name == "Levies" &&
                                    node.Attributes?["max"] != null)
                                {
                                    if (unit.GetRegimentType() == RegimentType.Levy)
                                    {
                                        if (node.Attributes?["max"]?.Value is string maxAttrValue)
                                        {
                                            max = MaxType.GetMax(maxAttrValue);
                                            Program.Logger.Debug($"Assigned max for Default Levy (from attribute '{maxAttrValue}'): {max}");
                                        }
                                        continue;
                                    }
                                    else
                                        continue;
                                }
                                // New Garrison handling
                                if (node.Name == "Garrison" && node.Attributes?["max"] != null)
                                {
                                    if (unit.GetRegimentType() == RegimentType.Garrison) // Changed from unit.GetName() == "Garrison"
                                    {
                                        if (node.Attributes?["max"]?.Value is string maxAttrValue)
                                        {
                                            max = MaxType.GetMax(maxAttrValue);
                                            Program.Logger.Debug($"Assigned max for Default Garrison (from attribute '{maxAttrValue}'): {max}");
                                        }
                                        continue;
                                    }
                                    else
                                        continue;
                                }
                                if (node.Attributes?["type"]?.Value == unit.GetName())
                                {
                                    if (node.Attributes?["max"]?.Value is string maxAttrValue)
                                    {
                                        max = MaxType.GetMax(maxAttrValue);
                                        Program.Logger.Debug($"Assigned max for Default unit '{unit.GetName()}' (from attribute '{maxAttrValue}'): {max}");
                                    }
                                    else
                                    {
                                        Program.Logger.Debug($"WARNING: Unit '{unit.GetName()}' in 'Default' faction found, but 'max' attribute is missing. Keeping previous max value: {max}");
                                        break;
                                    }
                                }
                            }
                        }
                        //Then stores culture specific unit max
                        else if (faction == unit.GetAttilaFaction())
                        {
                            Program.Logger.Debug($"Matched specific faction: {faction}.");
                            foreach (XmlNode node in element.ChildNodes)
                            {
                                if (node is XmlComment) continue;
                                if (node.Name == "General" || node.Name == "Knights") continue;

                                if (node.Name == "Levies")
                                {
                                    if (unit.GetRegimentType() == RegimentType.Levy && node.Attributes?["max"]?.Value is string maxAttrValue)
                                    {
                                        max = MaxType.GetMax(maxAttrValue);
                                        Program.Logger.Debug($"Assigned max for specific faction '{faction}' Levy (from attribute '{maxAttrValue}'): {max}");
                                        continue;
                                    }
                                    else
                                        continue;
                                }
                                // New Garrison handling
                                if (node.Name == "Garrison")
                                {
                                    if (unit.GetRegimentType() == RegimentType.Garrison && node.Attributes?["max"]?.Value is string maxAttrValue) // Changed from unit.GetName() == "Garrison"
                                    {
                                        max = MaxType.GetMax(maxAttrValue);
                                        Program.Logger.Debug($"Assigned max for specific faction '{faction}' Garrison (from attribute '{maxAttrValue}'): {max}");
                                        continue;
                                    }
                                    else
                                        continue;
                                }

                                // Line 187 - Add null check
                                if (node?.Attributes?["type"]?.Value == unit.GetName())
                                {
                                    if (node?.Attributes?["max"]?.Value is string maxAttrValue)
                                    {
                                        max = MaxType.GetMax(maxAttrValue);
                                        Program.Logger.Debug($"Assigned max for specific faction '{faction}' unit '{unit.GetName()}' (from attribute '{maxAttrValue}'): {max}");
                                    }
                                    else
                                    {
                                        Program.Logger.Debug($"WARNING: Unit '{unit.GetName()}' in faction '{faction}' found, but 'max' attribute is missing. Keeping previous max value: {max}");
                                        break;
                                    }
                                }
                            }
                        }
                    }
                }
            }

            // Phase 1 perf: memoize the resolved max (including 0 = unmapped) for this
            // faction/unit/type combination so repeat lookups skip the XML scan.
            if (_factionMaxCache != null) _factionMaxCache[maxCacheKey] = max;

            Program.Logger.Debug($"Exiting GetMax for unit: {unit.GetName()}. Final max value: {max}");
            if (max == 0)
            {
                Program.Logger.Debug($"WARNING: GetMax returned 0 for unit '{unit.GetName()}'. This might indicate a missing mapping.");
            }
            return max;
        }

        public static string GetSubculture(string attila_faction)
        {
            Program.Logger.Debug($"Getting subculture for faction: '{attila_faction}'");
            if (LoadedUnitMapper_FolderPath == null)
            {
                Program.Logger.Debug("Error: LoadedUnitMapper_FolderPath is not set. Cannot get subculture.");
                return ""; // Return empty string if not found
            }

            // Phase 1 perf: memoized per-faction subculture lookup — the XML scan below runs
            // once per faction, then the cached value (including the empty "not found" result)
            // is returned directly.
            EnsureFactionCacheLoaded();
            if (_factionSubcultureCache != null && _factionSubcultureCache.TryGetValue(attila_faction, out var cachedSubculture))
            {
                Program.Logger.Debug($"Found subculture '{cachedSubculture}' for faction '{attila_faction}' from cache.");
                return cachedSubculture;
            }

            string factions_folder_path = LoadedUnitMapper_FolderPath + @"\Factions";
            string priorityFilePattern = !string.IsNullOrEmpty(ActivePlaythroughTag) ? $"OfficialCC_{ActivePlaythroughTag}_*" : string.Empty;
            var files_paths = GetSortedFilePaths(factions_folder_path, priorityFilePattern);

            string specific_subculture = "";
            string default_subculture = "";

            foreach (var xml_file in files_paths)
            {
                if (Path.GetExtension(xml_file) == ".xml")
                {
                    // Phase 1 perf: read the parsed document from the shared faction-file cache
                    // instead of re-loading every faction XML on each call.
                    if (_factionFileCache == null || !_factionFileCache.TryGetValue(xml_file, out var FactionsFile)) continue;
                    if (FactionsFile.DocumentElement == null) continue;

                    // Check for specific faction
                    XmlNode? specificNode = FactionsFile.SelectSingleNode($"/Factions/Faction[@name='{attila_faction}']");
                    if (specificNode?.Attributes?["subculture"]?.Value is string foundSpecificSubculture)
                    {
                        specific_subculture = foundSpecificSubculture;
                        Program.Logger.Debug($"Found specific subculture '{specific_subculture}' for faction '{attila_faction}' in file '{Path.GetFileName(xml_file)}'.");
                    }

                    // Check for default faction
                    XmlNode? defaultNode = FactionsFile.SelectSingleNode($"/Factions/Faction[@name='Default']");
                    if (defaultNode?.Attributes?["subculture"]?.Value is string foundDefaultSubculture)
                    {
                        default_subculture = foundDefaultSubculture;
                        Program.Logger.Debug($"Found default subculture '{default_subculture}' in file '{Path.GetFileName(xml_file)}'.");
                    }
                }
            }

            // Phase 1 perf: memoize the resolved subculture (specific wins over Default; an
            // empty result is cached too so unmapped factions skip the rescan).
            if (_factionSubcultureCache != null) _factionSubcultureCache[attila_faction] = !string.IsNullOrEmpty(specific_subculture) ? specific_subculture : default_subculture;
            if (!string.IsNullOrEmpty(specific_subculture))
            {
                return specific_subculture;
            }

            if (!string.IsNullOrEmpty(default_subculture))
            {
                Program.Logger.Debug($"No specific subculture found for faction '{attila_faction}'. Using 'Default' subculture '{default_subculture}'.");
                return default_subculture;
            }

            Program.Logger.Debug($"WARNING: No subculture found for faction '{attila_faction}' or for 'Default' faction.");
            return ""; // Return empty if nothing found
        }

        static List<(int porcentage, string unit_key, string name, string max)> Levies(XmlDocument factions_file, string attila_faction)
        {
            var levies_nodes = factions_file.SelectNodes($"/Factions/Faction[@name=\"{attila_faction}\"]/Levies");
            List<(int porcentage, string unit_key, string name, string max)> list = new List<(int porcentage, string unit_key, string name, string max)>();

            if (levies_nodes?.Count == 0)
                return list;


            foreach (XmlNode levies_node in levies_nodes!)
            {
                int porcentage = 0;
                string key = string.Empty;
                string name = string.Empty;
                string max = MaxType.GetMax("LEVY").ToString();

                if (levies_node.Attributes?["percentage"]?.Value is string porcentageStr && Int32.TryParse(porcentageStr, out int parsedPorcentage))
                {
                    porcentage = parsedPorcentage;
                }
                else
                {
                    Program.Logger.Debug($"WARNING: Missing or invalid 'percentage' attribute for levy in faction '{attila_faction}'. Defaulting to 0.");
                }

                if (levies_node.Attributes?["key"]?.Value is string keyStr)
                {
                    key = keyStr;
                }
                else
                {
                    Program.Logger.Debug($"WARNING: Missing 'key' attribute for levy in faction '{attila_faction}'. Defaulting to empty string.");
                }

                name = $"Levy_{porcentage}";

                if (levies_node.Attributes?["max"]?.Value is string maxAttr)
                    max = MaxType.GetMax(maxAttr).ToString();

                list.Add((porcentage, key, name, max));
            }

            return list;
        }

        private static List<(int percentage, string unit_key, string name, string max, int level)> Garrison(XmlDocument factions_file, string attila_faction)
        {
            var garrison_nodes = factions_file.SelectNodes($"/Factions/Faction[@name=\"{attila_faction}\"]/Garrison");
            List<(int percentage, string unit_key, string name, string max, int level)> list = new List<(int percentage, string unit_key, string name, string max, int level)>();

            if (garrison_nodes?.Count == 0)
                return list;

            foreach (XmlNode garrison_node in garrison_nodes!)
            {
                int percentage = 0;
                string key = string.Empty;
                string name = string.Empty;
                string max = MaxType.GetMax("LEVY").ToString(); // Garrisons are typically levies, use Levy max as default
                int level = 1; // Default level

                if (garrison_node.Attributes?["percentage"]?.Value is string percentageStr && Int32.TryParse(percentageStr, out int parsedPercentage))
                {
                    percentage = parsedPercentage;
                }
                else
                {
                    Program.Logger.Debug($"WARNING: Missing or invalid 'percentage' attribute for garrison in faction '{attila_faction}'. Defaulting to 0.");
                }

                if (garrison_node.Attributes?["key"]?.Value is string keyStr && !string.IsNullOrEmpty(keyStr))
                {
                    key = keyStr;
                }
                else
                {
                    Program.Logger.Debug($"WARNING: Missing or empty 'key' attribute for a garrison entry in faction '{attila_faction}'. This entry will be skipped.");
                    continue;
                }

                if (garrison_node.Attributes?["level"]?.Value is string levelStr && Int32.TryParse(levelStr, out int parsedLevel))
                {
                    level = parsedLevel;
                }
                else
                {
                    Program.Logger.Debug($"WARNING: Missing or invalid 'level' attribute for garrison in faction '{attila_faction}'. Defaulting to 1.");
                }

                name = $"Garrison_{percentage}"; // Naming convention for garrison units

                if (garrison_node.Attributes?["max"]?.Value is string maxAttr)
                    max = MaxType.GetMax(maxAttr).ToString();

                list.Add((percentage, key, name, max, level));
            }

            return list;
        }


        public static (List<(int percentage, string unit_key, string name, string max)>, string) GetFactionLevies(string attila_faction)
        {
            Program.Logger.Debug($"Getting faction levies: '{attila_faction}'");
            EnsureFactionCacheLoaded();

            if (_levyCache != null && _levyCache.TryGetValue(attila_faction, out var specificLevies))
            {
                Program.Logger.Debug($"Found specific levy definitions for faction '{attila_faction}' in cache.");
                return specificLevies;
            }

            if (_levyCache != null && _levyCache.TryGetValue("Default", out var defaultLevies))
            {
                Program.Logger.Debug($"No specific levy definitions found for faction '{attila_faction}'. Using 'Default' definitions from cache.");
                return defaultLevies;
            }

            throw new Exception($"Unit Mapper Error: Could not find any levy definitions for faction '{attila_faction}' or for the 'Default' faction. Please check your unit mapper configuration.");
        }

        public static List<(int percentage, string unit_key, string name, string max)> GetFactionGarrison(string attila_faction, int holdingLevel) // refactored
        {
            if (!BattleState.IsSiegeBattle)
            {
                Program.Logger.Debug("GetFactionGarrison called for a non-siege battle. Returning empty list as a safeguard.");
                return new List<(int, string, string, string)>();
            }

            Program.Logger.Debug($"Getting faction garrison for: '{attila_faction}' at holding level: {holdingLevel}");
            EnsureFactionCacheLoaded();

            List<(int percentage, string unit_key, string name, string max, int level)> garrisonDefinitions = new List<(int percentage, string unit_key, string name, string max, int level)>();

            if (_garrisonCache != null && _garrisonCache.TryGetValue(attila_faction, out var specificGarrisons))
            {
                Program.Logger.Debug($"Found specific garrison definitions for faction '{attila_faction}' in cache.");
                garrisonDefinitions = specificGarrisons;
            }
            else if (_garrisonCache != null && _garrisonCache.TryGetValue("Default", out var defaultGarrisons))
            {
                Program.Logger.Debug($"No specific garrison definitions found for faction '{attila_faction}'. Using 'Default' definitions from cache.");
                garrisonDefinitions = defaultGarrisons;
            }

            List<(int percentage, string unit_key, string name, string max)> finalGarrisonComposition;

            // Attempt to find garrisons at or below the current holding level
            var suitableGarrisons = garrisonDefinitions.Where(g => g.level <= holdingLevel).ToList();

            if (suitableGarrisons.Any())
            {
                // If suitable garrisons are found, use the highest level among them
                int highestAvailableLevel = suitableGarrisons.Max(g => g.level);
                Program.Logger.Debug($"Found suitable garrisons. Using highest available level: {highestAvailableLevel}");
                finalGarrisonComposition = suitableGarrisons.Where(g => g.level == highestAvailableLevel).Select(g => (g.percentage, g.unit_key, g.name, g.max)).ToList();
            }
            else
            {
                // Fallback: No garrisons at or below the holding level, so use the lowest level available
                if (!garrisonDefinitions.Any())
                {
                    throw new Exception($"Unit Mapper Error: No garrison definitions found at all for faction '{attila_faction}'.");
                }

                int lowestAvailableLevel = garrisonDefinitions.Min(g => g.level);
                Program.Logger.Debug($"No garrisons found at or below holding level {holdingLevel}. Falling back to lowest available level: {lowestAvailableLevel}");
                finalGarrisonComposition = garrisonDefinitions.Where(g => g.level == lowestAvailableLevel).Select(g => (g.percentage, g.unit_key, g.name, g.max)).ToList();
            }

            if (!finalGarrisonComposition.Any())
            {
                throw new Exception($"Unit Mapper Error: After filtering, no garrison units remain for faction '{attila_faction}'. This indicates a configuration issue.");
            }

            Program.Logger.Debug($"Final garrison composition for '{attila_faction}' includes {finalGarrisonComposition.Count} unit types.");
            return finalGarrisonComposition;
        }

        /// <summary>
        /// Returns the distinct (unit_key, name) garrison composition for a faction in a single pass
        /// over the cached garrison definitions. Used by the Unit Replacer to avoid calling
        /// GetFactionGarrison once per holding level (1..20). Mirrors GetFactionGarrison's
        /// non-siege safeguard and returns an empty list when the faction has no garrison data.
        /// </summary>
        public static List<(string unit_key, string name)> GetFactionGarrisonComposition(string attila_faction)
        {
            if (!BattleState.IsSiegeBattle)
            {
                return new List<(string, string)>();
            }

            EnsureFactionCacheLoaded();

            List<(int percentage, string unit_key, string name, string max, int level)>? definitions = null;
            if (_garrisonCache != null && _garrisonCache.TryGetValue(attila_faction, out var specificGarrisons))
            {
                definitions = specificGarrisons;
            }
            else if (_garrisonCache != null && _garrisonCache.TryGetValue("Default", out var defaultGarrisons))
            {
                definitions = defaultGarrisons;
            }

            if (definitions == null)
            {
                return new List<(string, string)>();
            }


            return definitions
                .Select(g => (g.unit_key, g.name))
                .Distinct()
                .ToList();
        }


        public static string GetGarrisonUnit(string unitType, string culture, string heritage)
        {
            string attilaFaction = GetAttilaFaction(culture, heritage);
            // This method is now deprecated as garrison units are directly provided by GetFactionGarrison
            // However, if it's still called, we need a fallback.
            // For now, it will return NOT_FOUND_KEY, as the new system provides full unit keys.
            Program.Logger.Debug($"WARNING: GetGarrisonUnit is deprecated. Called for unitType: {unitType}, culture: {culture}, heritage: {heritage}. Returning NOT_FOUND_KEY.");
            return NOT_FOUND_KEY;
        }

        /// <summary>
        /// CC-325: Searches the mapper's Dynasties folder for a unit mapping keyed by the
        /// owner's CK3 dynasty ID. Mirrors SearchInTitlesFile but matches on the dynasty_key
        /// attribute instead of title_key. Dynasties override Titles (which override Factions).
        /// Optional-folder semantics: an absent Dynasties folder silently falls through to
        /// Titles/Factions so existing mappers keep working unchanged.
        /// </summary>
        static (string, bool) SearchInDynastiesFile(Unit unit)
        {
            if (LoadedUnitMapper_FolderPath == null)
            {
                Program.Logger.Debug("Error: LoadedUnitMapper_FolderPath is not set. Cannot search in dynasties file.");
                return (NOT_FOUND_KEY, false);
            }

            string dynasties_folder_path = LoadedUnitMapper_FolderPath + @"\Dynasties";
            if (!Directory.Exists(dynasties_folder_path)) return (NOT_FOUND_KEY, false);

            string priorityFilePattern = !string.IsNullOrEmpty(ActivePlaythroughTag) ? $"OfficialCC_{ActivePlaythroughTag}_*" : string.Empty;
            var files_paths = GetSortedFilePaths(dynasties_folder_path, priorityFilePattern);

            var owner = unit.GetOwner();
            if (owner == null || string.IsNullOrEmpty(owner.GetDynastyId()))
                return (NOT_FOUND_KEY, false);

            (string key, bool isSiege) unit_data = (NOT_FOUND_KEY, false);
            foreach (var xml_file in files_paths)
            {
                if (Path.GetExtension(xml_file) == ".xml")
                {
                    // Phase 1 perf: parse each Dynasties XML once per battle and reuse the cached document.
                    XmlDocument DynastiesFile = GetOrLoadCachedDocument(_optionalFolderFileCache, xml_file);
                    if (DynastiesFile.DocumentElement == null) continue;

                    //MAA|COMMANDER|KNIGHT
                    foreach (XmlNode element in DynastiesFile.DocumentElement.ChildNodes)
                    {
                        if (element as XmlNode is XmlComment) continue;
                        string? dynastyKey = element.Attributes?["dynasty_key"]?.Value;

                        //Then stores dynasty specific unit key
                        if (dynastyKey != null && dynastyKey == owner.GetDynastyId())
                        {
                            var found_data = FindUnitKeyInFaction(element, unit, null);
                            if (found_data.Item1 != NOT_FOUND_KEY)
                            {
                                unit_data = found_data;
                            }
                        }
                    }
                }
            }

            return unit_data;
        }

        static (string, bool) SearchInTitlesFile(Unit unit)
        {
            if (LoadedUnitMapper_FolderPath == null)
            {
                Program.Logger.Debug("Error: LoadedUnitMapper_FolderPath is not set. Cannot search in titles file.");
                return (NOT_FOUND_KEY, false);
            }

            string titles_folder_path = LoadedUnitMapper_FolderPath + @"\Titles";
            if (!Directory.Exists(titles_folder_path)) return (NOT_FOUND_KEY, false);

            string priorityFilePattern = !string.IsNullOrEmpty(ActivePlaythroughTag) ? $"OfficialCC_{ActivePlaythroughTag}_*" : string.Empty;
            var files_paths = GetSortedFilePaths(titles_folder_path, priorityFilePattern);

            var owner = unit.GetOwner();
            if (owner == null || owner.GetPrimaryTitleKey() == string.Empty)
                return (NOT_FOUND_KEY, false);


            (string key, bool isSiege) unit_data = (NOT_FOUND_KEY, false);
            foreach (var xml_file in files_paths)
            {
                if (Path.GetExtension(xml_file) == ".xml")
                {
                    // Phase 1 perf: parse each Titles XML once per battle and reuse the cached document.
                    XmlDocument TitlesFile = GetOrLoadCachedDocument(_optionalFolderFileCache, xml_file);
                    if (TitlesFile.DocumentElement == null) continue;

                    //MAA|COMMANDER|KNIGHT
                    foreach (XmlNode element in TitlesFile.DocumentElement.ChildNodes)
                    {
                        if (element as XmlNode is XmlComment) continue;
                        string? titleKey = element.Attributes?["title_key"]?.Value;

                        //Then stores culture specific unit key
                        if (titleKey != null && titleKey == owner.GetPrimaryTitleKey())
                        {
                            var found_data = FindUnitKeyInFaction(element, unit, null);
                            if (found_data.Item1 != NOT_FOUND_KEY)
                            {
                                unit_data = found_data;
                            }
                        }
                    }
                }
            }

            return unit_data;
        }

        static (string, bool) SearchInFactionFiles(Unit unit)
        {
            if (LoadedUnitMapper_FolderPath == null)
            {
                Program.Logger.Debug("Error: LoadedUnitMapper_FolderPath is not set. Cannot search in faction files.");
                return (NOT_FOUND_KEY, false);
            }

            string factions_folder_path = LoadedUnitMapper_FolderPath + @"\Factions";
            string priorityFilePattern = !string.IsNullOrEmpty(ActivePlaythroughTag) ? $"OfficialCC_{ActivePlaythroughTag}_*" : string.Empty;
            var files_paths = GetSortedFilePaths(factions_folder_path, priorityFilePattern);
            files_paths.Reverse(); // Search from last-loaded (submods) to first (OfficialCC)

            // Phase 1 perf: reuse the shared faction-file cache instead of re-loading every
            // faction XML per unit-key lookup. Iteration still follows the reversed sorted
            // file list so submod overrides keep winning over base mappers.
            EnsureFactionCacheLoaded();

            //LEVIES skip
            if (unit.GetRegimentType() == RegimentType.Levy) return (NOT_FOUND_KEY, false);
            //Garrison units also skip this, as their keys are set directly
            if (unit.GetRegimentType() == RegimentType.Garrison) return (NOT_FOUND_KEY, false); // Changed from unit.GetName() == "Garrison"

            bool isPotentiallySiege = false; // Latch to remember siege status

            // Priority 1: Search for a specific faction mapping in reverse file order
            foreach (var xml_file in files_paths)
            {
                // Phase 1 perf: read the parsed document from the shared faction-file cache.
                if (_factionFileCache == null || !_factionFileCache.TryGetValue(xml_file, out var FactionsFile)) continue;
                if (FactionsFile.DocumentElement == null) continue;
                XmlNode? factionNode = FactionsFile.SelectSingleNode($"/Factions/Faction[@name='{unit.GetAttilaFaction()}']");

                if (factionNode != null)
                {
                    var (foundKey, foundIsSiege) = FindUnitKeyInFaction(factionNode, unit, null);
                    if (foundIsSiege) isPotentiallySiege = true; // Remember if it's ever marked as siege
                    if (foundKey != NOT_FOUND_KEY)
                    {
                        Program.Logger.Debug($"  - INFO: Found mapping for unit '{unit.GetName()}' in faction '{unit.GetAttilaFaction()}' from file '{Path.GetFileName(xml_file)}'.");
                        return (foundKey, foundIsSiege);
                    }
                }
            }

            // Priority 2: If no specific mapping found, search for a default mapping in reverse file order
            Program.Logger.Debug($"  - INFO: Unit '{unit.GetName()}' not found in its specific faction '{unit.GetAttilaFaction()}'. Searching for fallback mapping in 'Default' faction.");
            foreach (var xml_file in files_paths)
            {
                // Phase 1 perf: read the parsed document from the shared faction-file cache.
                if (_factionFileCache == null || !_factionFileCache.TryGetValue(xml_file, out var FactionsFile)) continue;
                if (FactionsFile.DocumentElement == null) continue;
                XmlNode? factionNode = FactionsFile.SelectSingleNode($"/Factions/Faction[@name='Default' or @name='DEFAULT']");

                if (factionNode != null)
                {
                    var (foundKey, foundIsSiege) = FindUnitKeyInFaction(factionNode, unit, null);
                    if (foundIsSiege) isPotentiallySiege = true; // Remember if it's ever marked as siege
                    if (foundKey != NOT_FOUND_KEY)
                    {
                        Program.Logger.Debug($"  - INFO: Found 'Default' fallback mapping for unit '{unit.GetName()}' from file '{Path.GetFileName(xml_file)}'.");
                        return (foundKey, foundIsSiege);
                    }
                }
            }

            return (NOT_FOUND_KEY, isPotentiallySiege);
        }

        private static string SelectRankedUnitKey(List<(int rank, string key)> candidates, int requiredRank, string? keyToExclude = null)
        {
            Program.Logger.Debug($"      - SelectRankedUnitKey: Called with {candidates.Count} candidates, required rank <= {requiredRank}.");
            if (!candidates.Any()) return NOT_FOUND_KEY;

            // NEW: Exclude the problematic key if provided
            if (!string.IsNullOrEmpty(keyToExclude))
            {
                candidates = candidates.Where(c => c.key != keyToExclude).ToList();
                if (!candidates.Any())
                {
                    Program.Logger.Debug($"      - SelectRankedUnitKey: All candidates were excluded (key: {keyToExclude}).");
                    return NOT_FOUND_KEY; // All candidates were the one to be excluded
                }
            }

            // Find all candidates at or below the required rank
            var suitableCandidates = candidates.Where(t => t.rank <= requiredRank).ToList();
            Program.Logger.Debug($"      - SelectRankedUnitKey: Found {suitableCandidates.Count} suitable candidates with rank <= {requiredRank}.");

            List<(int rank, string key)> finalSelectionPool;

            if (suitableCandidates.Any())
            {
                // Find the best rank among the suitable candidates
                int bestRank = suitableCandidates.Max(t => t.rank);
                finalSelectionPool = suitableCandidates.Where(t => t.rank == bestRank).ToList();
                Program.Logger.Debug($"      - SelectRankedUnitKey: Best suitable rank is {bestRank}. Final pool has {finalSelectionPool.Count} units.");
            }
            else
            {
                // Fallback: No suitable rank found, so use the lowest available rank overall
                int lowestRank = candidates.Min(t => t.rank);
                finalSelectionPool = candidates.Where(t => t.rank == lowestRank).ToList();
                Program.Logger.Debug($"      - SelectRankedUnitKey: No suitable rank found. Falling back to lowest available rank {lowestRank}. Final pool has {finalSelectionPool.Count} units.");
            }

            // Deterministically select one candidate from the final pool
            if (finalSelectionPool.Any())
            {
                string selectedKey = finalSelectionPool.OrderBy(c => c.key).First().key;
                Program.Logger.Debug($"      - SelectRankedUnitKey: Deterministically selected '{selectedKey}' from the final pool.");
                return selectedKey;
            }

            Program.Logger.Debug("      - SelectRankedUnitKey: Final selection pool was empty. Returning NOT_FOUND_KEY.");
            return NOT_FOUND_KEY;
        }


        static (string, bool) FindUnitKeyInFaction(XmlNode factionElement, Unit unit, string? keyToExclude = null)
        {
            if (unit.GetRegimentType() == RegimentType.Commander)
            {
                Program.Logger.Debug($"    - FindUnitKeyInFaction: Searching for COMMANDER unit in faction '{factionElement.Attributes?["name"]?.Value ?? "Unknown"}'.");
                var generalRanks = new List<(int rank, string key)>();
                foreach (XmlNode generalNode in factionElement.SelectNodes("General"))
                {
                    string? key = generalNode.Attributes?["key"]?.Value;
                    if (string.IsNullOrEmpty(key)) continue;

                    int rank = 1; // Default rank is 1 if attribute is missing or invalid
                    string? rankAttr = generalNode.Attributes?["rank"]?.Value;
                    if (!string.IsNullOrEmpty(rankAttr) && int.TryParse(rankAttr, out int parsedRank))
                    {
                        rank = parsedRank;
                    }
                    generalRanks.Add((rank, key));
                }

                if (generalRanks.Any())
                {
                    Program.Logger.Debug($"    - FindUnitKeyInFaction: Found {generalRanks.Count} possible general units: [{string.Join(", ", generalRanks.Select(g => $"{g.key} (rank {g.rank})"))}]");
                    // Map CK3 title Rank to a required rank level for the general unit
                    int requiredRank = 1;
                    if (unit.CharacterRank >= 4) requiredRank = 3; // King or Emperor gets rank 3 general
                    else if (unit.CharacterRank == 3) requiredRank = 2; // Duke gets rank 2 general
                    Program.Logger.Debug($"    - FindUnitKeyInFaction: Commander's CK3 rank is {unit.CharacterRank}, required Attila rank is {requiredRank}.");

                    string selectedKey = SelectRankedUnitKey(generalRanks, requiredRank, keyToExclude);
                    if (selectedKey != NOT_FOUND_KEY)
                    {
                        Program.Logger.Debug($"    - FindUnitKeyInFaction: Selected general unit key '{selectedKey}'.");
                        return (selectedKey, false);
                    }
                    Program.Logger.Debug($"    - FindUnitKeyInFaction: No suitable general unit key found for rank {requiredRank}.");
                }
                else
                {
                    Program.Logger.Debug($"    - FindUnitKeyInFaction: No <General> nodes found in this faction block.");
                }
            }
            else if (unit.GetRegimentType() == RegimentType.Knight)
            {
                var knightRanks = new List<(int rank, string key)>();
                foreach (XmlNode knightNode in factionElement.SelectNodes("Knights"))
                {
                    string? key = knightNode.Attributes?["key"]?.Value;
                    if (string.IsNullOrEmpty(key)) continue;

                    int rank = 1; // Default rank is 1 if attribute is missing or invalid
                    string? rankAttr = knightNode.Attributes?["rank"]?.Value;
                    if (!string.IsNullOrEmpty(rankAttr) && int.TryParse(rankAttr, out int parsedRank))
                    {
                        rank = parsedRank;
                    }
                    knightRanks.Add((rank, key));
                }

                if (knightRanks.Any())
                {
                    int requiredRank = unit.CharacterRank; // Directly use the 1-3 rank from Prowess

                    string selectedKey = SelectRankedUnitKey(knightRanks, requiredRank, keyToExclude);
                    if (selectedKey != NOT_FOUND_KEY)
                    {
                        return (selectedKey, false);
                    }
                }
            }
            else
            {
                bool isPotentiallySiege = false;
                // Existing logic for MenAtArms
                foreach (XmlNode node in factionElement.ChildNodes)
                {
                    if (node is XmlComment) continue;

                    //Levies
                    if (node.Name == "Levies" && unit.GetRegimentType() == RegimentType.Levy)
                    {
                        if (node.Attributes?["key"]?.Value is string levyKey && !string.IsNullOrEmpty(levyKey))
                        {
                            if (levyKey == keyToExclude) continue;
                            Program.Logger.Debug($"    - FindUnitKeyInFaction: Found Levy unit key '{levyKey}' in Titles XML.");
                            return (levyKey, false);
                        }
                    }

                    //Garrison
                    if (node.Name == "Garrison" && unit.GetRegimentType() == RegimentType.Garrison)
                    {
                        if (node.Attributes?["key"]?.Value is string garrisonKey && !string.IsNullOrEmpty(garrisonKey))
                        {
                            if (garrisonKey == keyToExclude) continue;
                            Program.Logger.Debug($"    - FindUnitKeyInFaction: Found Garrison unit key '{garrisonKey}' in Titles XML.");
                            return (garrisonKey, false);
                        }
                    }

                    //MenAtArms
                    if (node.Name == "MenAtArm" && unit.GetRegimentType() == RegimentType.MenAtArms)
                    {
                        if (node.Attributes?["type"]?.Value == unit.GetName())
                        {
                            // We found a match for the unit type.
                            // Check if this definition marks it as a siege unit.
                            if (node.Attributes?["siege"]?.Value == "true")
                            {
                                isPotentiallySiege = true;
                            }

                            // Now, check if there's a key we can use.
                            if (node.Attributes?["key"]?.Value is string unit_key && !string.IsNullOrEmpty(unit_key))
                            {
                                if (unit_key == keyToExclude) continue;

                                bool isSiege = node.Attributes?["siege"]?.Value == "true";
                                if (isSiege)
                                {
                                    bool siegeEnginePerUnit = node.Attributes?["siege_engine_per_unit"]?.Value == "true";
                                    if (siegeEnginePerUnit)
                                    {
                                        unit.SetIsSiegeEnginePerUnit(true);
                                    }
                                    if (node.Attributes?["num_guns"]?.Value is string numGunsStr && int.TryParse(numGunsStr, out int numGuns) && numGuns > 0)
                                    {
                                        unit.SetNumGuns(numGuns);
                                    }
                                }
                                return (unit_key, isSiege);
                            }
                        }
                    }
                }
                // If we exit the loop without returning, it means no key was found.
                // Return NOT_FOUND_KEY, but with the knowledge of whether it's a siege type.
                return (NOT_FOUND_KEY, isPotentiallySiege);
            }

            return (NOT_FOUND_KEY, false);
        }

        public static int ConvertMachinesToMen(int ck3SiegeWeaponCount)
        {
            // This formula calculates the minimum number of soldiers required to produce
            // the target number of siege engines, based on Attila's rounding logic
            // (round(soldiers / 4.0) = engines).
            if (ck3SiegeWeaponCount <= 0) return 0;
            if (ck3SiegeWeaponCount == 1) return 3; // Special case for 1 engine, minimum crew is 3.
            if (ck3SiegeWeaponCount == 2) return 7; // Special case for 2 engine
            return (ck3SiegeWeaponCount * 4) - 2;
        }

        private static (string, bool) ProcessUnitKeyResult(Unit unit, string key, bool isSiege)
        {
            // Store the natural mapped key as the original key before any replacements are applied.
            // This preserves the key that matches localization file entries for unit card naming.
            unit.OriginalAttilaKey = key;

            // Check for manual replacements first.
            if (key != NOT_FOUND_KEY && key is not null && BattleState.ManualUnitReplacements.TryGetValue((key, unit.IsPlayer()), out var manualReplacement))
            {
                Program.Logger.Debug($"Manual Replace: Applying replacement for unit key '{key}' with '{manualReplacement.replacementKey}' for {(unit.IsPlayer() ? "player" : "enemy")} alliance.");
                unit.SetIsSiege(manualReplacement.isSiege);
                return (manualReplacement.replacementKey, manualReplacement.isSiege);
            }

            // Check if the determined key has an autofix replacement.
            if (key != NOT_FOUND_KEY && key is not null && BattleProcessor.AutofixReplacements.TryGetValue(key, out var replacement))
            {
                Program.Logger.Debug($"Autofix: Applying replacement for unit key '{key}' with '{replacement.replacementKey}'.");
                unit.SetIsSiege(replacement.isSiege);
                return (replacement.replacementKey, replacement.isSiege);
            }

            unit.SetIsSiege(isSiege);
            // Soldier conversion logic is now handled by the caller (in UnitsFile.cs)
            // to support both single- and multi-engine units.
            return (key, isSiege);
        }


        public static (string, bool) GetUnitKey(Unit unit)
        {
            (string unit_key, bool isSiege) result;
            string? initial_key = unit.GetAttilaUnitKey();

            // 0. Check for manual replacements first, using the key already on the unit if available.
            // This is crucial for levies and garrisons which are handled as compositions.
            // For garrison units, the AttilaUnitKey is set directly in GarrisonGenerator.
            if (unit.GetRegimentType() == RegimentType.Garrison && !string.IsNullOrEmpty(initial_key) && initial_key != NOT_FOUND_KEY)
            {
                // Store the pre-set garrison key as the original key for unit card naming.
                unit.OriginalAttilaKey = initial_key;

                if (BattleState.ManualUnitReplacements.TryGetValue((initial_key, unit.IsPlayer()), out var manualReplacement))
                {
                    Program.Logger.Debug($"Manual Replace (Pre-check): Applying replacement for pre-set garrison unit key '{initial_key}' with '{manualReplacement.replacementKey}'.");
                    unit.SetIsSiege(manualReplacement.isSiege);
                    return (manualReplacement.replacementKey, manualReplacement.isSiege);
                }
                // If no manual replacement, return the pre-set garrison key.
                return (initial_key, false);
            }


            // 1. Initial search in specific files
            result = SearchInDynastiesFile(unit); // CC-325: Dynasties > Titles > Factions
            if (result.unit_key == NOT_FOUND_KEY)
            {
                result = SearchInTitlesFile(unit);
            }
            if (result.unit_key == NOT_FOUND_KEY)
            {
                result = SearchInFactionFiles(unit);
            }


            // 2. Check for exclusion based on initial search result
            bool siegeEnginesInFieldBattles = !ModOptions.optionsValuesCollection.TryGetValue("SiegeEnginesInFieldBattles", out string? siegeEnginesOption) || siegeEnginesOption == "Enabled";

            if (result.isSiege && !BattleState.IsSiegeBattle && !siegeEnginesInFieldBattles)
            {
                Program.Logger.Debug($"Excluding siege unit type '{unit.GetName()}' from field battle as per option.");
                return ProcessUnitKeyResult(unit, NOT_FOUND_KEY, true); // Exclude it.
            }

            // 3. If no key found yet, try default
            if (result.unit_key == NOT_FOUND_KEY)
            {
                var (default_key, defaultIsSiege) = GetDefaultUnitKey(unit);
                if (default_key != NOT_FOUND_KEY)
                {
                    Program.Logger.Debug($"  - INFO: Could not map CK3 Unit '{unit.GetName()}' (Type: {unit.GetRegimentType()}). Substituting with default Attila unit '{default_key}'.");
                    result = (default_key, defaultIsSiege);

                    // 4. Re-check for exclusion if the default unit is a siege unit
                    if (result.isSiege && !BattleState.IsSiegeBattle && !siegeEnginesInFieldBattles)
                    {
                        Program.Logger.Debug($"Excluding default substitute (which is a siege unit, key: {result.unit_key}) for '{unit.GetName()}' from field battle as per option.");
                        return ProcessUnitKeyResult(unit, NOT_FOUND_KEY, true); // Exclude it.
                    }
                }
                else
                {
                    // No specific key, no default key. Log and return NOT_FOUND.
                    if (unit.GetRegimentType() == RegimentType.Levy || unit.GetRegimentType() == RegimentType.Garrison)
                    {
                        Program.Logger.Debug($"  - INFO: No single key mapping for '{unit.GetName()}' (Type: {unit.GetRegimentType()}). This is expected as they are processed as a composition later.");
                    }
                    else
                    {
                        Program.Logger.Debug($"  - ERROR: Could not map CK3 Unit '{unit.GetName()}' (Type: {unit.GetRegimentType()}). All mapping attempts including default fallback failed.");
                    }
                    result = (NOT_FOUND_KEY, result.isSiege); // Keep the isSiege info from initial search
                }
            }

            // 5. Return final result
            return ProcessUnitKeyResult(unit, result.unit_key, result.isSiege);
        }

        private static string GetUnitMaxCategory(Unit unit)
        {
            if (LoadedUnitMapper_FolderPath == null) return "INFANTRY";

            string factions_folder_path = LoadedUnitMapper_FolderPath + @"\Factions";
            string priorityFilePattern = !string.IsNullOrEmpty(ActivePlaythroughTag) ? $"OfficialCC_{ActivePlaythroughTag}_*" : string.Empty;
            var files_paths = GetSortedFilePaths(factions_folder_path, priorityFilePattern);
            files_paths.Reverse(); // Prioritize submods over base mappers
            EnsureFactionCacheLoaded(); // Phase 1 perf: populate the shared parsed-document cache before reading from it

            string? maxCategory = null;

            foreach (var xml_file in files_paths)
            {
                // Phase 1 perf: read the parsed document from the shared faction-file cache.
                if (_factionFileCache == null || !_factionFileCache.TryGetValue(xml_file, out var FactionsFile)) continue;
                if (FactionsFile.DocumentElement == null) continue;

                // Search for the specific unit type in any faction to determine its category
                XmlNode? unitNode = FactionsFile.SelectSingleNode($"//MenAtArm[@type='{unit.GetName()}']");
                if (unitNode?.Attributes?["max"]?.Value is string foundCategory)
                {
                    maxCategory = foundCategory.ToUpper();
                    break; // Found it, no need to search more files
                }
            }

            switch (maxCategory)
            {
                case "INFANTRY":
                case "RANGED":
                case "CAVALRY":
                    return maxCategory;
                default:
                    Program.Logger.Debug($"Could not determine max category for MAA unit '{unit.GetName()}'. Defaulting to INFANTRY.");
                    return "INFANTRY"; // Fallback
            }
        }

        public static (string, bool) GetDefaultUnitKey(Unit unitToReplace, string? keyToExclude = null)
        {
            if (LoadedUnitMapper_FolderPath == null)
            {
                Program.Logger.Debug("Error: LoadedUnitMapper_FolderPath is not set. Cannot get default unit key.");
                return (NOT_FOUND_KEY, false);
            }

            string factionsFolderPath = Path.Combine(LoadedUnitMapper_FolderPath, "Factions");
            if (!Directory.Exists(factionsFolderPath)) return (NOT_FOUND_KEY, false);

            string priorityFilePattern = !string.IsNullOrEmpty(ActivePlaythroughTag) ? $"OfficialCC_{ActivePlaythroughTag}_*" : string.Empty;
            var filesPaths = GetSortedFilePaths(factionsFolderPath, priorityFilePattern);
            EnsureFactionCacheLoaded(); // Phase 1 perf: populate the shared parsed-document cache before reading from it

            XmlNode? defaultFactionNode = null;
            foreach (var xmlFile in filesPaths)
            {
                // Phase 1 perf: read the parsed document from the shared faction-file cache.
                if (_factionFileCache == null || !_factionFileCache.TryGetValue(xmlFile, out var factionsFile)) continue;
                XmlNode? currentNode = factionsFile.SelectSingleNode("/Factions/Faction[@name='Default' or @name='DEFAULT']");
                if (currentNode != null)
                {
                    defaultFactionNode = currentNode;
                }
            }

            if (defaultFactionNode == null)
            {
                Program.Logger.Debug("Error: Could not find a 'Default' faction in any unit mapper file.");
                return (NOT_FOUND_KEY, false);
            }

            switch (unitToReplace.GetRegimentType())
            {
                case RegimentType.Commander:
                    var generalRanks = new List<(int rank, string key)>();
                    foreach (XmlNode generalNode in defaultFactionNode.SelectNodes("General"))
                    {
                        string? key = generalNode.Attributes?["key"]?.Value;
                        if (string.IsNullOrEmpty(key)) continue;
                        int rank = 1;
                        if (generalNode.Attributes?["rank"]?.Value is string rankAttr && int.TryParse(rankAttr, out int parsedRank))
                        {
                            rank = parsedRank;
                        }
                        generalRanks.Add((rank, key));
                    }
                    int requiredGeneralRank = (unitToReplace.CharacterRank >= 4) ? 3 : (unitToReplace.CharacterRank == 3) ? 2 : 1;
                    return (SelectRankedUnitKey(generalRanks, requiredGeneralRank, keyToExclude), false);

                case RegimentType.Knight:
                    var knightRanks = new List<(int rank, string key)>();
                    foreach (XmlNode knightNode in defaultFactionNode.SelectNodes("Knights"))
                    {
                        string? key = knightNode.Attributes?["key"]?.Value;
                        if (string.IsNullOrEmpty(key)) continue;
                        int rank = 1;
                        if (knightNode.Attributes?["rank"]?.Value is string rankAttr && int.TryParse(rankAttr, out int parsedRank))
                        {
                            rank = parsedRank;
                        }
                        knightRanks.Add((rank, key));
                    }
                    return (SelectRankedUnitKey(knightRanks, unitToReplace.CharacterRank, keyToExclude), false);

                case RegimentType.MenAtArms:
                    string category = GetUnitMaxCategory(unitToReplace);
                    var candidates = new List<(string? key, bool isSiege)>();
                    var fallbackCandidates = new List<(string? key, bool isSiege)>();
                    foreach (XmlNode maaNode in defaultFactionNode.SelectNodes("MenAtArm"))
                    {
                        string? key = maaNode.Attributes?["key"]?.Value;
                        if (string.IsNullOrEmpty(key) || key == keyToExclude) continue;

                        bool isSiege = maaNode.Attributes?["siege"]?.Value == "true";

                        fallbackCandidates.Add((key, isSiege));
                        if (maaNode.Attributes?["max"]?.Value?.ToUpper() == category)
                        {
                            candidates.Add((key, isSiege));
                        }
                    }
                    if (candidates.Any())
                    {
                        var candidate = candidates.OrderBy(c => c.key).First();
                        if (candidate.key != null) return (candidate.key, candidate.isSiege);
                    }
                    if (fallbackCandidates.Any())
                    {
                        var candidate = fallbackCandidates.OrderBy(c => c.key).First();
                        if (candidate.key != null) return (candidate.key, candidate.isSiege);
                    }
                    break;

                case RegimentType.Garrison:
                    int garrisonTier = BattleState.IsSiegeBattle ? Sieges.GetGarrisonTier() : 1;
                    var allGarrisons = new List<(string key, int level)>();
                    foreach (XmlNode garrisonNode in defaultFactionNode.SelectNodes("Garrison"))
                    {
                        string? key = garrisonNode.Attributes?["key"]?.Value;
                        if (string.IsNullOrEmpty(key) || key == keyToExclude) continue;
                        int level = 1;
                        if (garrisonNode.Attributes?["level"]?.Value is string levelStr && int.TryParse(levelStr, out int parsedLevel))
                        {
                            level = parsedLevel;
                        }
                        allGarrisons.Add((key, level));
                    }
                    if (allGarrisons.Any())
                    {
                        var suitableGarrisons = allGarrisons.Where(g => g.level <= garrisonTier).ToList();
                        List<(string key, int level)> finalSelectionPool = suitableGarrisons.Any()
                            ? suitableGarrisons.Where(g => g.level == suitableGarrisons.Max(s => s.level)).ToList()
                            : allGarrisons.Where(g => g.level == allGarrisons.Min(s => s.level)).ToList();
                        if (finalSelectionPool.Any()) return (finalSelectionPool.OrderBy(g => g.key).First().key, false);
                    }
                    break;

                case RegimentType.Levy:
                    var levyKeys = defaultFactionNode.SelectNodes("Levies")?.Cast<XmlNode>()
                        .Select(node => node.Attributes?["key"]?.Value)
                        .Where(key => !string.IsNullOrEmpty(key) && key != keyToExclude)
                        .ToList();
                    if (levyKeys != null && levyKeys.Any())
                    {
                        string? firstKey = levyKeys.OrderBy(k => k).FirstOrDefault();
                        if (firstKey != null) return (firstKey, false);
                    }
                    break;
            }

            return (NOT_FOUND_KEY, false);
        }

        public static (string, bool) GetReplacementUnitKeyFromFaction(Unit unitToReplace, string targetFaction, string? keyToExclude = null)
        {
            if (LoadedUnitMapper_FolderPath == null)
            {
                Program.Logger.Debug("Error: LoadedUnitMapper_FolderPath is not set. Cannot get replacement unit key.");
                return (NOT_FOUND_KEY, false);
            }

            string factions_folder_path = LoadedUnitMapper_FolderPath + @"\Factions";
            string priorityFilePattern = !string.IsNullOrEmpty(ActivePlaythroughTag) ? $"OfficialCC_{ActivePlaythroughTag}_*" : string.Empty;
            var files_paths = GetSortedFilePaths(factions_folder_path, priorityFilePattern);
            files_paths.Reverse(); // Prioritize sub-mods
            EnsureFactionCacheLoaded(); // Phase 1 perf: populate the shared parsed-document cache before reading from it

            foreach (var xml_file in files_paths)
            {
                // Phase 1 perf: read the parsed document from the shared faction-file cache.
                if (_factionFileCache == null || !_factionFileCache.TryGetValue(xml_file, out var FactionsFile)) continue;
                if (FactionsFile.DocumentElement == null) continue;
                XmlNode? factionNode = FactionsFile.SelectSingleNode($"/Factions/Faction[@name='{targetFaction}']");

                if (factionNode != null)
                {
                    var (foundKey, foundIsSiege) = FindUnitKeyInFaction(factionNode, unitToReplace, keyToExclude);
                    if (foundKey != NOT_FOUND_KEY)
                    {
                        return (foundKey, foundIsSiege);
                    }
                }
            }

            return (NOT_FOUND_KEY, false);
        }

        public static List<string> GetFactionsByHeritage(string heritageName)
        {
            var factions = new HashSet<string>();
            if (string.IsNullOrEmpty(LoadedUnitMapper_FolderPath) || string.IsNullOrEmpty(heritageName))
            {
                return new List<string>();
            }

            string cultures_folder_path = LoadedUnitMapper_FolderPath + @"\Cultures";
            string priorityFilePattern = !string.IsNullOrEmpty(ActivePlaythroughTag) ? $"OfficialCC_{ActivePlaythroughTag}_*" : string.Empty;
            var files_paths = GetSortedFilePaths(cultures_folder_path, priorityFilePattern);

            foreach (var xml_file in files_paths)
            {
                XmlDocument CulturesFile = new XmlDocument();
                CulturesFile.Load(xml_file);
                if (CulturesFile.DocumentElement == null) continue;

                foreach (XmlNode heritageNode in CulturesFile.DocumentElement.SelectNodes($"Heritage[@name='{heritageName}']"))
                {
                    if (heritageNode.Attributes?["faction"]?.Value is string heritageFaction && !string.IsNullOrEmpty(heritageFaction)) factions.Add(heritageFaction);
                    foreach (XmlNode cultureNode in heritageNode.SelectNodes("Culture"))
                    {
                        if (cultureNode.Attributes?["faction"]?.Value is string cultureFaction && !string.IsNullOrEmpty(cultureFaction)) factions.Add(cultureFaction);
                    }
                }
            }
            return factions.ToList();
        }

        /// <summary>
        /// Reverse lookup of <see cref="GetFactionsByHeritage"/>: returns the heritage name
        /// whose Heritage/@faction or Heritage/Culture/@faction equals the given Attila
        /// faction. Used by the Unit Replacer bulk-replace fallback chain to find
        /// heritage-sibling factions. Returns an empty string when no match is found.
        /// </summary>
        public static string GetHeritageByFaction(string attilaFaction)
        {
            if (string.IsNullOrEmpty(LoadedUnitMapper_FolderPath) || string.IsNullOrEmpty(attilaFaction))
            {
                return string.Empty;
            }

            string cultures_folder_path = LoadedUnitMapper_FolderPath + @"\Cultures";
            string priorityFilePattern = !string.IsNullOrEmpty(ActivePlaythroughTag) ? $"OfficialCC_{ActivePlaythroughTag}_*" : string.Empty;
            var files_paths = GetSortedFilePaths(cultures_folder_path, priorityFilePattern);

            foreach (var xml_file in files_paths)
            {
                XmlDocument CulturesFile = new XmlDocument();
                CulturesFile.Load(xml_file);
                if (CulturesFile.DocumentElement == null) continue;

                foreach (XmlNode heritageNode in CulturesFile.DocumentElement.SelectNodes("Heritage"))
                {
                    string? heritageName = heritageNode.Attributes?["name"]?.Value;
                    if (string.IsNullOrEmpty(heritageName)) continue;

                    if (heritageNode.Attributes?["faction"]?.Value is string heritageFaction &&
                        heritageFaction.Equals(attilaFaction, StringComparison.OrdinalIgnoreCase))
                    {
                        return heritageName;
                    }

                    foreach (XmlNode cultureNode in heritageNode.SelectNodes("Culture"))
                    {
                        if (cultureNode.Attributes?["faction"]?.Value is string cultureFaction &&
                            cultureFaction.Equals(attilaFaction, StringComparison.OrdinalIgnoreCase))
                        {
                            return heritageName;
                        }
                    }
                }
            }

            return string.Empty;
        }

        /// <summary>
        /// Returns the factions whose resolved subculture equals the given (already-resolved)
        /// subculture. Resolution mirrors <see cref="GetSubculture"/>: a faction's subculture is
        /// its own Faction/@subculture attribute, else the Default/DEFAULT faction's subculture.
        /// Single pass over the Factions XMLs; distinct, ordered alphabetically. Empty list when
        /// the subculture is null/empty or no faction matches.
        /// </summary>
        public static List<string> GetFactionsBySubculture(string subculture)
        {
            var factions = new List<string>();
            if (string.IsNullOrEmpty(LoadedUnitMapper_FolderPath) || string.IsNullOrEmpty(subculture))
            {
                return factions;
            }

            string factions_folder_path = LoadedUnitMapper_FolderPath + @"\Factions";
            string priorityFilePattern = !string.IsNullOrEmpty(ActivePlaythroughTag) ? $"OfficialCC_{ActivePlaythroughTag}_*" : string.Empty;
            var files_paths = GetSortedFilePaths(factions_folder_path, priorityFilePattern);

            // Resolve each faction's subculture with the same rules as GetSubculture: the
            // faction's own @subculture wins; otherwise the Default faction's subculture.
            var resolvedSubcultures = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            string defaultSubculture = string.Empty;

            foreach (var xml_file in files_paths)
            {
                if (Path.GetExtension(xml_file) != ".xml") continue;

                XmlDocument FactionsFile = new XmlDocument();
                FactionsFile.Load(xml_file);
                if (FactionsFile.DocumentElement == null) continue;

                XmlNode? defaultNode = FactionsFile.SelectSingleNode("/Factions/Faction[@name='Default' or @name='DEFAULT']");
                if (defaultNode?.Attributes?["subculture"]?.Value is string foundDefaultSubculture && !string.IsNullOrEmpty(foundDefaultSubculture))
                {
                    defaultSubculture = foundDefaultSubculture;
                }

                foreach (XmlNode factionNode in FactionsFile.SelectNodes("/Factions/Faction"))
                {
                    string? factionName = factionNode.Attributes?["name"]?.Value;
                    if (string.IsNullOrEmpty(factionName)) continue;

                    string? ownSubculture = factionNode.Attributes?["subculture"]?.Value;
                    if (!string.IsNullOrEmpty(ownSubculture))
                    {
                        resolvedSubcultures[factionName] = ownSubculture;
                    }
                    else if (!resolvedSubcultures.ContainsKey(factionName))
                    {
                        // Placeholder: resolved against the Default subculture after the scan.
                        resolvedSubcultures[factionName] = string.Empty;
                    }
                }
            }

            foreach (var entry in resolvedSubcultures)
            {
                string resolved = string.IsNullOrEmpty(entry.Value) ? defaultSubculture : entry.Value;
                if (!string.IsNullOrEmpty(resolved) && resolved.Equals(subculture, StringComparison.OrdinalIgnoreCase))
                {
                    factions.Add(entry.Key);
                }
            }

            return factions
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(x => x, StringComparer.Ordinal)
                .ToList();
        }

        /// <summary>How a culture/heritage pair resolved to a Total War faction.</summary>
        public enum FactionResolution { None, Override, CultureMatch, HeritageMatch, DefaultFallback }

        public static string GetAttilaFaction(string CultureName, string HeritageName) => GetAttilaFaction(CultureName, HeritageName, out _);

        public static string GetAttilaFaction(string CultureName, string HeritageName, out FactionResolution resolution)
        {
            resolution = FactionResolution.None;
            Program.Logger.Debug($"Searching faction for Culture:{CultureName}, Heritage:{HeritageName}");

            // User-selected override from the culture mapping popup wins over the mapper XML.
            if (CultureMappingOverrideStore.TryGet(CultureName, HeritageName, out var overrideFaction))
            {
                Program.Logger.Debug($"Using culture mapping override for '{CultureName}/{HeritageName}' -> '{overrideFaction}'.");
                resolution = FactionResolution.Override;
                return overrideFaction;
            }
            // Heritage-level override: applies when the culture has no mapping but the user
            // chose a faction for the whole heritage.
            if (CultureMappingOverrideStore.TryGetHeritage(HeritageName, out var heritageOverrideFaction))
            {
                Program.Logger.Debug($"Using heritage mapping override for '{CultureName}/{HeritageName}' -> '{heritageOverrideFaction}'.");
                resolution = FactionResolution.Override;
                return heritageOverrideFaction;
            }
            if (string.IsNullOrEmpty(CultureName))
            {
                Program.Logger.Debug("WARNING: CultureName is null/empty");
            }
            if (string.IsNullOrEmpty(HeritageName))
            {
                Program.Logger.Debug("WARNING: HeritageName is null/empty");
            }

            // Phase 1 perf: memoized culture/heritage -> faction resolution. Checked AFTER the
            // CultureMappingOverrideStore checks so a user-chosen override always wins; the
            // cached resolution (faction + resolution kind) is returned verbatim on a hit.
            EnsureFactionCacheLoaded();
            var cultureCacheKey = (CultureName ?? string.Empty, HeritageName ?? string.Empty);
            // Phase 2 (task 2.4): read under the cache lock - concurrent warmup threads may
            // write distinct keys simultaneously and Dictionary is not thread-safe.
            lock (_cacheLock)
            {
                if (_cultureFactionCache != null && _cultureFactionCache.TryGetValue(cultureCacheKey, out var cachedResolution))
                {
                    resolution = cachedResolution.resolution;
                    Program.Logger.Debug($"Culture-faction cache hit for '{CultureName}/{HeritageName}' -> '{cachedResolution.faction}'.");
                    return cachedResolution.faction;
                }
            }

            (string faction, string file) heritage_mapping = ("", "");
            (string faction, string file) culture_mapping = ("", "");

            if (string.IsNullOrEmpty(LoadedUnitMapper_FolderPath))
            {
                Program.Logger.Debug("Error: LoadedUnitMapper_FolderPath is not set. Cannot get Attila faction.");
                throw new Exception("Unit mapper folder path not configured");
            }

            string cultures_folder_path = LoadedUnitMapper_FolderPath + @"\Cultures";
            Program.Logger.Debug($"Searching for Attila faction for Culture '{CultureName}', Heritage '{HeritageName}' in: {cultures_folder_path}");

            string priorityFilePattern = !string.IsNullOrEmpty(ActivePlaythroughTag) ? $"OfficialCC_{ActivePlaythroughTag}_*" : string.Empty;
            var files_paths = GetSortedFilePaths(cultures_folder_path, priorityFilePattern);
            foreach (var xml_file in files_paths)
            {
                if (Path.GetExtension(xml_file) == ".xml")
                {
                    string currentFile = Path.GetFileName(xml_file);
                    Program.Logger.Debug($"Scanning cultures file: {currentFile}");
                    XmlDocument CulturesFile = new XmlDocument();
                    CulturesFile.Load(xml_file);

                    if (CulturesFile.DocumentElement == null) continue; // Add null check for DocumentElement
                    foreach (XmlNode heritage in CulturesFile.DocumentElement.ChildNodes)
                    {
                        if (heritage is XmlComment) continue;

                        string heritage_name = heritage.Attributes?["name"]?.Value ?? string.Empty;

                        if (heritage_name == HeritageName && !string.IsNullOrEmpty(HeritageName))
                        {
                            bool cultureMatchFoundInThisBlock = false;
                            // First, loop for a specific culture match
                            foreach (XmlNode culture in heritage.ChildNodes)
                            {
                                if (culture is XmlComment) continue;
                                string culture_name = culture.Attributes?["name"]?.Value ?? string.Empty;

                                if (culture_name == CultureName && !string.IsNullOrEmpty(CultureName))
                                {
                                    string? found_culture_faction = culture.Attributes?["faction"]?.Value;
                                    if (!string.IsNullOrEmpty(found_culture_faction))
                                    {
                                        culture_mapping = (found_culture_faction, currentFile);
                                        Program.Logger.Debug($"  - Found/Updated culture mapping: {CultureName} -> {culture_mapping.faction}");
                                        cultureMatchFoundInThisBlock = true;

                                        // Also update heritage mapping from this file, as it's the most relevant context
                                        string? found_heritage_faction_context = heritage.Attributes?["faction"]?.Value;
                                        if (!string.IsNullOrEmpty(found_heritage_faction_context))
                                        {
                                            heritage_mapping = (found_heritage_faction_context, currentFile);
                                            Program.Logger.Debug($"  - Contextual heritage mapping updated: {HeritageName} -> {heritage_mapping.faction}");
                                        }
                                    }
                                }
                            }

                            // If no specific culture was found in this block, check for a heritage-level mapping
                            if (!cultureMatchFoundInThisBlock)
                            {
                                string? found_heritage_faction = heritage.Attributes?["faction"]?.Value;
                                // Only apply this heritage mapping if we haven't found a specific culture mapping in a *previous* file.
                                if (!string.IsNullOrEmpty(found_heritage_faction) && string.IsNullOrEmpty(culture_mapping.faction))
                                {
                                    heritage_mapping = (found_heritage_faction, currentFile);
                                    Program.Logger.Debug($"  - Found/Updated heritage mapping: {HeritageName} -> {heritage_mapping.faction}.");
                                }
                            }
                        }
                    }
                }
            }

            string faction = "";
            if (!string.IsNullOrEmpty(culture_mapping.faction))
            {
                faction = culture_mapping.faction;
                resolution = FactionResolution.CultureMatch;
                Program.Logger.Debug($"Resolved faction for '{CultureName}/{HeritageName}' to '{faction}' using specific culture mapping from '{culture_mapping.file}'.");
            }
            else if (!string.IsNullOrEmpty(heritage_mapping.faction))
            {
                faction = heritage_mapping.faction;
                resolution = FactionResolution.HeritageMatch;
                Program.Logger.Debug($"Resolved faction for '{CultureName}/{HeritageName}' to '{faction}' using heritage mapping from '{heritage_mapping.file}' (no specific culture match).");
            }

            if (string.IsNullOrEmpty(faction))
            {
                // Try fallback to Default heritage and Default culture
                foreach (var xml_file in files_paths)
                {
                    if (Path.GetExtension(xml_file) == ".xml")
                    {
                        XmlDocument CulturesFile = new XmlDocument();
                        CulturesFile.Load(xml_file);

                        if (CulturesFile.DocumentElement == null) continue; // Add null check for DocumentElement
                        foreach (XmlNode heritage in CulturesFile.DocumentElement.ChildNodes)
                        {
                            if (heritage is XmlComment) continue;
                            string heritage_name = heritage.Attributes?["name"]?.Value ?? string.Empty;
                            if (heritage_name == "Default")
                            {
                                foreach (XmlNode culture in heritage.ChildNodes)
                                {
                                    if (culture is XmlComment) continue;
                                    string culture_name = culture.Attributes?["name"]?.Value ?? string.Empty;
                                    if (culture_name == "Default" && heritage.Attributes?["faction"]?.Value is string factionValue)
                                    {
                                        faction = factionValue;
                                        resolution = FactionResolution.DefaultFallback;
                                        if (!string.IsNullOrEmpty(faction))
                                        {
                                            Program.Logger.Debug($"Resolved faction for '{CultureName}/{HeritageName}' to '{faction}' using fallback 'Default/Default' mapping from '{Path.GetFileName(xml_file)}'.");
                                            break;
                                        }
                                    }
                                }
                                if (!string.IsNullOrEmpty(faction)) break;
                            }
                        }
                    }
                    if (!string.IsNullOrEmpty(faction)) break;
                }
            }

            // Phase 1 perf: memoize the resolved faction (including the empty "not found"
            // result) for this culture/heritage pair. Store under the cache lock (task 2.4).
            lock (_cacheLock)
            {
                if (_cultureFactionCache != null) _cultureFactionCache[cultureCacheKey] = (faction, resolution);
            }
            if (string.IsNullOrEmpty(faction))
            {
                Program.Logger.Debug($"ERROR: Faction not found for Culture '{CultureName}', Heritage '{HeritageName}'. All fallbacks failed.");
            }
            else
            {
                Program.Logger.Debug($"Final faction for '{CultureName}/{HeritageName}' is '{faction}'.");
            }

            return faction;
        }

        private static bool MatchesVariantKey(SettlementVariant variant, string provinceName)
        {
            if (string.IsNullOrEmpty(variant.Key)) return false;

            // Word-based match: split the key into words (e.g. "custom_edessa" -> "custom", "edessa")
            // and match if any whole word appears in the province name, case-insensitive.
            // Partial words like "edes" or "cust" never match.
            var keyWords = Regex.Split(variant.Key, @"[^\p{L}\p{N}]+");
            return keyWords.Any(word => word.Length > 0
                && Regex.IsMatch(provinceName, $@"\b{Regex.Escape(word)}\b", RegexOptions.IgnoreCase));
        }

        public static (string X, string Y, List<string>? orientations)? GetSettlementMap(string faction, string battleType, string provinceName)
        {
            BattleStateBridge.Clear(); // Clear any previous overrides at the start of a new map search.

            // Set defaults first
            if (battleType == "settlement_standard")
            {
                BattleStateBridge.BesiegedDeploymentWidth = "1500";
                BattleStateBridge.BesiegedDeploymentHeight = "1500";
            }
            else if (battleType == "settlement_unfortified")
            {
                BattleStateBridge.BesiegedDeploymentWidth = "1350";
                BattleStateBridge.BesiegedDeploymentHeight = "1350";
            }

            Program.Logger.Debug($"Attempting to get settlement map for Faction: '{faction}', BattleType: '{battleType}', Province: '{provinceName}'");

            bool forceGeneric = BattleState.AutofixForceGenericMap;
            if (forceGeneric)
            {
                Program.Logger.Debug("Autofix: Forcing use of generic settlement map.");
            }

            string cacheKey = $"{provinceName}_{battleType}";
            if (BattleState.AutofixMapVariantOffset > 0) cacheKey += $"_offset{BattleState.AutofixMapVariantOffset}";
            if (forceGeneric) cacheKey += "_forcegeneric";

            if (_provinceMapCache.TryGetValue(cacheKey, out var cachedMap))
            {
                Program.Logger.Debug($"Found cached settlement map for '{cacheKey}'. Coordinates: ({cachedMap.X}, {cachedMap.Y})");
                return cachedMap;
            }

            SettlementVariant? selectedVariant = null;
            string usedFactionForLog = faction; // For logging

            // Priority 1: Unique Map by province_names attribute
            if (!forceGeneric && Terrains?.UniqueSettlementMaps != null)
            {
                var uniqueMapByProvName = Terrains.UniqueSettlementMaps
                    .FirstOrDefault(sm => sm.BattleType.Equals(battleType, StringComparison.OrdinalIgnoreCase) &&
                                           sm.ProvinceNames.Any(p => provinceName.IndexOf(p, StringComparison.OrdinalIgnoreCase) >= 0));

                if (uniqueMapByProvName != null && uniqueMapByProvName.Variants.Any())
                {
                    Program.Logger.Debug($"Found unique settlement map by 'province_names' attribute for Province '{provinceName}'.");
                    int deterministicIndex = GetDeterministicIndex(provinceName, uniqueMapByProvName.Variants.Count);
                    selectedVariant = uniqueMapByProvName.Variants[deterministicIndex];
                }
            }

            // Priority 2: Unique Map by Variant key (existing logic)
            if (selectedVariant == null && !forceGeneric && Terrains?.UniqueSettlementMaps != null)
            {
                var matchingUniqueMaps = Terrains.UniqueSettlementMaps
                                         .Where(sm => sm.BattleType.Equals(battleType, StringComparison.OrdinalIgnoreCase))
                                         .ToList();

                foreach (var uniqueMap in matchingUniqueMaps)
                {
                    var uniqueMatch = uniqueMap.Variants.FirstOrDefault(v => MatchesVariantKey(v, provinceName));
                    if (uniqueMatch != null)
                    {
                        Program.Logger.Debug($"Found unique settlement map variant '{uniqueMatch.Key}' for Province '{provinceName}'.");
                        selectedVariant = uniqueMatch;
                        break;
                    }
                }
            }

            // Priority 3: Generic Map by province_names attribute (Specific Faction then Default)
            if (selectedVariant == null && Terrains?.SettlementMaps != null)
            {
                var genericMapByProvName = Terrains.SettlementMaps
                    .FirstOrDefault(sm => sm.Faction.Equals(faction, StringComparison.OrdinalIgnoreCase) &&
                                           sm.BattleType.Equals(battleType, StringComparison.OrdinalIgnoreCase) &&
                                           sm.ProvinceNames.Any(p => provinceName.IndexOf(p, StringComparison.OrdinalIgnoreCase) >= 0));

                if (genericMapByProvName == null)
                {
                    genericMapByProvName = Terrains.SettlementMaps
                        .FirstOrDefault(sm => sm.Faction.Equals("Default", StringComparison.OrdinalIgnoreCase) &&
                                               sm.BattleType.Equals(battleType, StringComparison.OrdinalIgnoreCase) &&
                                               sm.ProvinceNames.Any(p => provinceName.IndexOf(p, StringComparison.OrdinalIgnoreCase) >= 0));
                }

                if (genericMapByProvName != null && genericMapByProvName.Variants.Any())
                {
                    Program.Logger.Debug($"Found generic settlement map for Faction '{genericMapByProvName.Faction}' by 'province_names' attribute for Province '{provinceName}'.");
                    int deterministicIndex = GetDeterministicIndex(provinceName, genericMapByProvName.Variants.Count);
                    selectedVariant = genericMapByProvName.Variants[deterministicIndex];
                }
            }

            // Priority 4 & 5: Generic Map by faction (existing logic, excluding those with province_names)
            if (selectedVariant == null && Terrains?.SettlementMaps != null)
            {
                var matchingGenericMaps = Terrains.SettlementMaps
                                          .Where(sm => sm.Faction.Equals(faction, StringComparison.OrdinalIgnoreCase) &&
                                                       sm.BattleType.Equals(battleType, StringComparison.OrdinalIgnoreCase) &&
                                                       !sm.ProvinceNames.Any())
                                          .ToList();

                if (!matchingGenericMaps.Any())
                {
                    matchingGenericMaps = Terrains.SettlementMaps
                                          .Where(sm => sm.Faction.Equals("Default", StringComparison.OrdinalIgnoreCase) &&
                                                       sm.BattleType.Equals(battleType, StringComparison.OrdinalIgnoreCase) &&
                                                       !sm.ProvinceNames.Any())
                                          .ToList();
                    usedFactionForLog = "Default";
                }

                if (matchingGenericMaps.Any())
                {
                    var allGenericVariants = matchingGenericMaps.SelectMany(sm => sm.Variants).ToList();
                    if (allGenericVariants.Any())
                    {
                        int deterministicIndex = GetDeterministicIndex(provinceName, allGenericVariants.Count);
                        selectedVariant = allGenericVariants[deterministicIndex];
                        Program.Logger.Debug($"Deterministically selected settlement map variant '{selectedVariant.Key}' for Faction '{usedFactionForLog}', BattleType '{battleType}'.");
                    }
                }
            }

            // If a variant was found by any method, apply overrides and return it
            if (selectedVariant != null)
            {
                if (!string.IsNullOrEmpty(selectedVariant.BesiegedDeploymentZoneWidth))
                {
                    BattleStateBridge.BesiegedDeploymentWidth = selectedVariant.BesiegedDeploymentZoneWidth;
                    Program.Logger.Debug($"Overriding besieged deployment width to: {selectedVariant.BesiegedDeploymentZoneWidth}");
                }
                if (!string.IsNullOrEmpty(selectedVariant.BesiegedDeploymentZoneHeight))
                {
                    BattleStateBridge.BesiegedDeploymentHeight = selectedVariant.BesiegedDeploymentZoneHeight;
                    Program.Logger.Debug($"Overriding besieged deployment height to: {selectedVariant.BesiegedDeploymentZoneHeight}");
                }

                Program.Logger.Debug($"Coordinates: ({selectedVariant.X}, {selectedVariant.Y})");
                _provinceMapCache[cacheKey] = (selectedVariant.X, selectedVariant.Y, selectedVariant.BesiegerOrientations);
                return (selectedVariant.X, selectedVariant.Y, selectedVariant.BesiegerOrientations);
            }
            else
            {
                // Final Fallback
                Program.Logger.Debug($"No suitable settlement map variant found for Faction: '{faction}', BattleType: '{battleType}', Province: '{provinceName}'. Returning null.");
                return null;
            }
        }

        public static string? GetSiegeBattleType(string faction, string battleType, string provinceName)
        {
            Program.Logger.Debug($"Attempting to get siege battle type for Faction: '{faction}', BattleType: '{battleType}', Province: '{provinceName}'");

            bool forceGeneric = BattleState.AutofixForceGenericMap;

            // Priority 1: Unique Map by province_names attribute
            if (!forceGeneric && Terrains?.UniqueSettlementMaps != null)
            {
                var uniqueMapByProvName = Terrains.UniqueSettlementMaps
                    .FirstOrDefault(sm => sm.BattleType.Equals(battleType, StringComparison.OrdinalIgnoreCase) &&
                                           sm.ProvinceNames.Any(p => provinceName.IndexOf(p, StringComparison.OrdinalIgnoreCase) >= 0));

                if (uniqueMapByProvName != null)
                {
                    Program.Logger.Debug($"Found siege battle type '{uniqueMapByProvName.BattleType}' from unique map by province name.");
                    return uniqueMapByProvName.BattleType;
                }
            }

            // Priority 2: Unique Map by Variant key (existing logic)
            if (!forceGeneric && Terrains?.UniqueSettlementMaps != null)
            {
                var matchingUniqueMaps = Terrains.UniqueSettlementMaps
                                         .Where(sm => sm.BattleType.Equals(battleType, StringComparison.OrdinalIgnoreCase))
                                         .ToList();

                foreach (var uniqueMap in matchingUniqueMaps)
                {
                    var uniqueMatch = uniqueMap.Variants.FirstOrDefault(v => MatchesVariantKey(v, provinceName));
                    if (uniqueMatch != null)
                    {
                        Program.Logger.Debug($"Found siege battle type '{uniqueMap.BattleType}' from unique map by variant key '{uniqueMatch.Key}'.");
                        return uniqueMap.BattleType;
                    }
                }
            }

            // Priority 3: Generic Map by province_names attribute (Specific Faction then Default)
            if (Terrains?.SettlementMaps != null)
            {
                var genericMapByProvName = Terrains.SettlementMaps
                    .FirstOrDefault(sm => sm.Faction.Equals(faction, StringComparison.OrdinalIgnoreCase) &&
                                           sm.BattleType.Equals(battleType, StringComparison.OrdinalIgnoreCase) &&
                                           sm.ProvinceNames.Any(p => provinceName.IndexOf(p, StringComparison.OrdinalIgnoreCase) >= 0));

                if (genericMapByProvName == null)
                {
                    genericMapByProvName = Terrains.SettlementMaps
                        .FirstOrDefault(sm => sm.Faction.Equals("Default", StringComparison.OrdinalIgnoreCase) &&
                                               sm.BattleType.Equals(battleType, StringComparison.OrdinalIgnoreCase) &&
                                               sm.ProvinceNames.Any(p => provinceName.IndexOf(p, StringComparison.OrdinalIgnoreCase) >= 0));
                }

                if (genericMapByProvName != null)
                {
                    Program.Logger.Debug($"Found siege battle type '{genericMapByProvName.BattleType}' from generic map by province name for faction '{genericMapByProvName.Faction}'.");
                    return genericMapByProvName.BattleType;
                }
            }

            // Priority 4 & 5: Generic Map by faction (existing logic, excluding those with province_names)
            if (Terrains?.SettlementMaps != null)
            {
                var matchingGenericMaps = Terrains.SettlementMaps
                                          .Where(sm => sm.Faction.Equals(faction, StringComparison.OrdinalIgnoreCase) &&
                                                       sm.BattleType.Equals(battleType, StringComparison.OrdinalIgnoreCase) &&
                                                       !sm.ProvinceNames.Any())
                                          .ToList();

                if (matchingGenericMaps.Any())
                {
                    Program.Logger.Debug($"Found siege battle type '{matchingGenericMaps.First().BattleType}' from generic map for faction '{faction}'.");
                    return matchingGenericMaps.First().BattleType;
                }

                matchingGenericMaps = Terrains.SettlementMaps
                                          .Where(sm => sm.Faction.Equals("Default", StringComparison.OrdinalIgnoreCase) &&
                                                       sm.BattleType.Equals(battleType, StringComparison.OrdinalIgnoreCase) &&
                                                       !sm.ProvinceNames.Any())
                                          .ToList();

                if (matchingGenericMaps.Any())
                {
                    Program.Logger.Debug($"Found siege battle type '{matchingGenericMaps.First().BattleType}' from generic map for 'Default' faction.");
                    return matchingGenericMaps.First().BattleType;
                }
            }

            Program.Logger.Debug($"No specific siege battle type found for Faction: '{faction}', BattleType: '{battleType}', Province: '{provinceName}'. Returning null.");
            return null; // Fallback
        }

        public static string GetSettlementMapDescription(string faction, string battleType, string provinceName)
        {
            if (Terrains == null) return "Unknown Map";

            // This method replicates the logic of GetSettlementMap to find the *original* map, ignoring autofix overrides.

            // Local function to get the original deterministic index without autofix offsets.
            int GetOriginalDeterministicIndex(string input, int listCount)
            {
                if (listCount <= 0) return 0;
                using (SHA256 sha256 = SHA256.Create())
                {
                    byte[] inputBytes = Encoding.UTF8.GetBytes(input);
                    byte[] hashBytes = sha256.ComputeHash(inputBytes);
                    int hashAsInt = BitConverter.ToInt32(hashBytes, 0);
                    return Math.Abs(hashAsInt % listCount);
                }
            }

            // Priority 1 & 2: Unique Maps
            var uniqueMapByProvName = Terrains.UniqueSettlementMaps
                .FirstOrDefault(sm => sm.BattleType.Equals(battleType, StringComparison.OrdinalIgnoreCase) &&
                                       sm.ProvinceNames.Any(p => provinceName.IndexOf(p, StringComparison.OrdinalIgnoreCase) >= 0));
            if (uniqueMapByProvName != null && uniqueMapByProvName.Variants.Any())
            {
                int index = GetOriginalDeterministicIndex(provinceName, uniqueMapByProvName.Variants.Count);
                return $"Unique Map ('{uniqueMapByProvName.Variants[index].Key}')";
            }

            var matchingUniqueMaps = Terrains.UniqueSettlementMaps
                                     .Where(sm => sm.BattleType.Equals(battleType, StringComparison.OrdinalIgnoreCase))
                                     .ToList();
            foreach (var uniqueMap in matchingUniqueMaps)
            {
                var uniqueMatch = uniqueMap.Variants.FirstOrDefault(v => MatchesVariantKey(v, provinceName));
                if (uniqueMatch != null)
                {
                    return $"Unique Map ('{uniqueMatch.Key}')";
                }
            }

            // Priority 3: Generic Map by province_names
            var genericMapByProvName = Terrains.SettlementMaps
                .FirstOrDefault(sm => sm.Faction.Equals(faction, StringComparison.OrdinalIgnoreCase) &&
                                       sm.BattleType.Equals(battleType, StringComparison.OrdinalIgnoreCase) &&
                                       sm.ProvinceNames.Any(p => provinceName.IndexOf(p, StringComparison.OrdinalIgnoreCase) >= 0));
            if (genericMapByProvName != null && genericMapByProvName.Variants.Any())
            {
                int index = GetOriginalDeterministicIndex(provinceName, genericMapByProvName.Variants.Count);
                return $"Generic Map ('{genericMapByProvName.Variants[index].Key}')";
            }

            var defaultGenericMapByProvName = Terrains.SettlementMaps
                .FirstOrDefault(sm => sm.Faction.Equals("Default", StringComparison.OrdinalIgnoreCase) &&
                                       sm.BattleType.Equals(battleType, StringComparison.OrdinalIgnoreCase) &&
                                       sm.ProvinceNames.Any(p => provinceName.IndexOf(p, StringComparison.OrdinalIgnoreCase) >= 0));
            if (defaultGenericMapByProvName != null && defaultGenericMapByProvName.Variants.Any())
            {
                int index = GetOriginalDeterministicIndex(provinceName, defaultGenericMapByProvName.Variants.Count);
                return $"Generic Map ('{defaultGenericMapByProvName.Variants[index].Key}')";
            }

            // Priority 4 & 5: Generic Map by faction
            var matchingGenericMaps = Terrains.SettlementMaps
                                      .Where(sm => sm.Faction.Equals(faction, StringComparison.OrdinalIgnoreCase) &&
                                                   sm.BattleType.Equals(battleType, StringComparison.OrdinalIgnoreCase) &&
                                                   !sm.ProvinceNames.Any())
                                      .ToList();
            if (matchingGenericMaps.Any())
            {
                var allGenericVariants = matchingGenericMaps.SelectMany(sm => sm.Variants).ToList();
                if (allGenericVariants.Any())
                {
                    int index = GetOriginalDeterministicIndex(provinceName, allGenericVariants.Count);
                    return $"Generic Map ('{allGenericVariants[index].Key}')";
                }
            }

            return "Unknown Map";
        }

        public static void SetMapperImage()
        {
            string destination_path = Directory.GetCurrentDirectory() + (UnitMappers_BETA.ResolvedBattleGameType == "rome_2" ? @"\data\rome_2_battle_files\campaign_maps\main_rome_map\main_rome_map.png" : @"\data\attila_battle_files\campaign_maps\main_attila_map\main_attila_map.png");
            try
            {
                if (LoadedUnitMapper_FolderPath == null)
                {
                    Program.Logger.Debug("LoadedUnitMapper_FolderPath is null. Cannot set mapper image.");
                    throw new InvalidOperationException("LoadedUnitMapper_FolderPath is not set.");
                }

                string mapperFolderPath = LoadedUnitMapper_FolderPath; // Local variable for compiler analysis
                var image_path = Directory.GetFiles(mapperFolderPath).Where(x => x.EndsWith(".png")).FirstOrDefault();

                if (image_path != null)
                {
                    File.Copy(image_path, destination_path, true);
                    return;
                }
                else
                {
                    Program.Logger.Debug($"No image found in {mapperFolderPath}. Falling back to default image.");
                    throw new FileNotFoundException($"No .png image found in {mapperFolderPath}");
                }
            }
            catch (Exception ex)
            {
                Program.Logger.Debug($"Error setting mapper image: {ex.Message}. Using default image.");
                // In case of error or no image found, use default image
                string default_image_path = Directory.GetCurrentDirectory() + (UnitMappers_BETA.ResolvedBattleGameType == "rome_2" ? "\\settings\\main_rome_map.png" : "\\settings\\main_attila_map.png");
                File.Copy(default_image_path, destination_path, true);
                return;
            }
        }

        public static bool IsUnitTypeSiege(RegimentType regimentType, string unitName, string attilaFaction)
        {
            // Only Men-at-Arms can be siege units according to the current mapping logic.
            if (regimentType != RegimentType.MenAtArms)
            {
                return false;
            }

            if (LoadedUnitMapper_FolderPath == null)
            {
                Program.Logger.Debug("Error: LoadedUnitMapper_FolderPath is not set. Cannot determine if unit is siege type.");
                return false;
            }

            string factions_folder_path = LoadedUnitMapper_FolderPath + @"\Factions";
            string priorityFilePattern = !string.IsNullOrEmpty(ActivePlaythroughTag) ? $"OfficialCC_{ActivePlaythroughTag}_*" : string.Empty;
            var files_paths = GetSortedFilePaths(factions_folder_path, priorityFilePattern);
            files_paths.Reverse(); // Search from last-loaded (submods) to first (OfficialCC)
            EnsureFactionCacheLoaded(); // Phase 1 perf: populate the shared parsed-document cache before reading from it

            // This function will check a given faction node for the siege attribute.
            bool CheckFactionNodeForSiege(XmlNode factionNode, string maaName)
            {
                XmlNode? maaNode = factionNode.SelectSingleNode($"MenAtArm[@type='{maaName}']");
                if (maaNode != null)
                {
                    if (maaNode.Attributes?["siege"]?.Value == "true")
                    {
                        return true;
                    }
                }
                return false;
            }

            // Priority 1: Search for a specific faction mapping in reverse file order
            foreach (var xml_file in files_paths)
            {
                // Phase 1 perf: read the parsed document from the shared faction-file cache.
                if (_factionFileCache == null || !_factionFileCache.TryGetValue(xml_file, out var FactionsFile)) continue;
                if (FactionsFile.DocumentElement == null) continue;
                XmlNode? factionNode = FactionsFile.SelectSingleNode($"/Factions/Faction[@name='{attilaFaction}']");

                if (factionNode != null)
                {
                    if (CheckFactionNodeForSiege(factionNode, unitName))
                    {
                        return true;
                    }
                }
            }

            // Priority 2: If no specific mapping found, search for a default mapping in reverse file order
            foreach (var xml_file in files_paths)
            {
                // Phase 1 perf: read the parsed document from the shared faction-file cache.
                if (_factionFileCache == null || !_factionFileCache.TryGetValue(xml_file, out var FactionsFile)) continue;
                XmlNode? factionNode = FactionsFile.SelectSingleNode($"/Factions/Faction[@name='Default' or @name='DEFAULT']");

                if (factionNode != null)
                {
                    if (CheckFactionNodeForSiege(factionNode, unitName))
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        public static List<AvailableUnit> GetAllAvailableUnits()
        {
            // Phase 1 perf: the full available-units list parses every faction XML and is
            // requested repeatedly (autofix replacement pool, Unit Replacer). Build it once
            // per battle and cache; invalidated by ClearFactionCache().
            if (_allAvailableUnitsCache != null) return _allAvailableUnitsCache;

            var allUnits = new List<AvailableUnit>();
            var uniqueUnitTracker = new HashSet<(string, string)>(); // To track faction + key to avoid duplicates

            if (LoadedUnitMapper_FolderPath == null) return allUnits;

            string factions_folder_path = LoadedUnitMapper_FolderPath + @"\Factions";
            if (!Directory.Exists(factions_folder_path)) return allUnits;

            string priorityFilePattern = !string.IsNullOrEmpty(ActivePlaythroughTag) ? $"OfficialCC_{ActivePlaythroughTag}_*" : string.Empty;
            var files_paths = GetSortedFilePaths(factions_folder_path, priorityFilePattern);
            EnsureFactionCacheLoaded(); // Phase 1 perf: populate the shared parsed-document cache before reading from it

            foreach (var xml_file in files_paths)
            {
                try
                {
                    // Phase 1 perf: read the parsed document from the shared faction-file cache.
                    if (_factionFileCache == null || !_factionFileCache.TryGetValue(xml_file, out var FactionsFile)) continue;
                    if (FactionsFile.DocumentElement == null) continue;

                    foreach (XmlNode factionNode in FactionsFile.SelectNodes("/Factions/Faction"))
                    {
                        string factionName = factionNode.Attributes?["name"]?.Value ?? "Unknown";

                        foreach (XmlNode unitNode in factionNode.ChildNodes)
                        {
                            if (unitNode is XmlComment) continue;

                            string? key = unitNode.Attributes?["key"]?.Value;
                            if (string.IsNullOrEmpty(key)) continue;

                            if (uniqueUnitTracker.Contains((factionName, key))) continue; // Skip duplicates from files with lower priority

                            var availableUnit = new AvailableUnit
                            {
                                FactionName = factionName,
                                AttilaUnitKey = key,
                                UnitType = unitNode.Name,
                                DisplayName = key, // Default display name is the key
                                IsSiege = false
                            };

                            if (unitNode.Name == "MenAtArm")
                            {
                                availableUnit.DisplayName = unitNode.Attributes?["type"]?.Value ?? key;
                                availableUnit.MaxCategory = unitNode.Attributes?["max"]?.Value;
                                availableUnit.IsSiege = unitNode.Attributes?["siege"]?.Value == "true";
                            }
                            else if (unitNode.Name == "General" || unitNode.Name == "Knights")
                            {
                                if (unitNode.Attributes?["rank"]?.Value is string rankStr && int.TryParse(rankStr, out int rank))
                                {
                                    availableUnit.Rank = rank;
                                }
                            }
                            else if (unitNode.Name == "Garrison")
                            {
                                if (unitNode.Attributes?["level"]?.Value is string levelStr && int.TryParse(levelStr, out int level))
                                {
                                    availableUnit.Level = level;
                                }
                            }

                            allUnits.Add(availableUnit);
                            uniqueUnitTracker.Add((factionName, key));
                        }
                    }
                }
                catch (Exception ex)
                {
                    Program.Logger.Debug($"Error reading or parsing faction file '{Path.GetFileName(xml_file)}' in GetAllAvailableUnits: {ex.Message}");
                }
            }

            _allAvailableUnitsCache = allUnits.OrderBy(u => u.FactionName).ThenBy(u => u.UnitType).ThenBy(u => u.DisplayName).ToList();
            return _allAvailableUnitsCache;
        }

        /// <summary>
        /// Parses the mapper's Titles folder into AvailableUnit entries so the Unit Replacer
        /// can offer title-specific units as replacements. Titles XML elements share the
        /// Faction element structure (General/Knights/MenAtArm/Levies/Garrison with
        /// key/rank/type/max/siege attributes) — SearchInTitlesFile reuses FindUnitKeyInFaction
        /// on them. Each entry carries TitleKey (and FactionName = the title key, so existing
        /// grouping code works unchanged). Cached; invalidated by ClearFactionCache().
        /// Returns an empty list when the mapper has no Titles folder.
        /// </summary>
        public static List<AvailableUnit> GetTitleAvailableUnits()
        {
            if (_titleAvailableUnitsCache != null) return _titleAvailableUnitsCache;

            var titleUnits = new List<AvailableUnit>();
            var uniqueUnitTracker = new HashSet<(string, string)>(); // title key + unit key

            if (LoadedUnitMapper_FolderPath != null)
            {
                string titles_folder_path = LoadedUnitMapper_FolderPath + @"\Titles";
                if (Directory.Exists(titles_folder_path))
                {
                    string priorityFilePattern = !string.IsNullOrEmpty(ActivePlaythroughTag) ? $"OfficialCC_{ActivePlaythroughTag}_*" : string.Empty;
                    var files_paths = GetSortedFilePaths(titles_folder_path, priorityFilePattern);

                    foreach (var xml_file in files_paths)
                    {
                        try
                        {
                            XmlDocument TitlesFile = new XmlDocument();
                            TitlesFile.Load(xml_file);
                            if (TitlesFile.DocumentElement == null) continue;

                            foreach (XmlNode titleNode in TitlesFile.DocumentElement.ChildNodes)
                            {
                                if (titleNode is XmlComment) continue;
                                string? titleKey = titleNode.Attributes?["title_key"]?.Value;
                                if (string.IsNullOrEmpty(titleKey)) continue;

                                foreach (XmlNode unitNode in titleNode.ChildNodes)
                                {
                                    if (unitNode is XmlComment) continue;

                                    string? key = unitNode.Attributes?["key"]?.Value;
                                    if (string.IsNullOrEmpty(key)) continue;
                                    if (uniqueUnitTracker.Contains((titleKey, key))) continue;

                                    var availableUnit = new AvailableUnit
                                    {
                                        FactionName = titleKey,
                                        TitleKey = titleKey,
                                        AttilaUnitKey = key,
                                        UnitType = unitNode.Name,
                                        DisplayName = key, // Default display name is the key
                                        IsSiege = false
                                    };

                                    if (unitNode.Name == "MenAtArm")
                                    {
                                        availableUnit.DisplayName = unitNode.Attributes?["type"]?.Value ?? key;
                                        availableUnit.MaxCategory = unitNode.Attributes?["max"]?.Value;
                                        availableUnit.IsSiege = unitNode.Attributes?["siege"]?.Value == "true";
                                    }
                                    else if (unitNode.Name == "General" || unitNode.Name == "Knights")
                                    {
                                        if (unitNode.Attributes?["rank"]?.Value is string rankStr && int.TryParse(rankStr, out int rank))
                                        {
                                            availableUnit.Rank = rank;
                                        }
                                    }
                                    else if (unitNode.Name == "Garrison")
                                    {
                                        if (unitNode.Attributes?["level"]?.Value is string levelStr && int.TryParse(levelStr, out int level))
                                        {
                                            availableUnit.Level = level;
                                        }
                                    }

                                    titleUnits.Add(availableUnit);
                                    uniqueUnitTracker.Add((titleKey, key));
                                }
                            }
                        }
                        catch (Exception ex)
                        {
                            Program.Logger.Debug($"Error reading or parsing titles file '{Path.GetFileName(xml_file)}' in GetTitleAvailableUnits: {ex.Message}");
                        }
                    }
                }
            }

            _titleAvailableUnitsCache = titleUnits
                .OrderBy(u => u.TitleKey, StringComparer.Ordinal)
                .ThenBy(u => u.UnitType)
                .ThenBy(u => u.DisplayName)
                .ToList();
            return _titleAvailableUnitsCache;
        }

        /// <summary>
        /// CC-325: Parses the mapper's Dynasties folder into AvailableUnit entries so the Unit
        /// Replacer can offer dynasty-specific units as replacements. Mirrors GetTitleAvailableUnits
        /// but matches on dynasty_key. Each entry carries DynastyKey (and FactionName = the dynasty
        /// ID, so existing grouping code works unchanged). Cached; invalidated by ClearFactionCache().
        /// Returns an empty list when the mapper has no Dynasties folder.
        /// </summary>
        public static List<AvailableUnit> GetDynastyAvailableUnits()
        {
            if (_dynastyAvailableUnitsCache != null) return _dynastyAvailableUnitsCache;

            var dynastyUnits = new List<AvailableUnit>();
            var uniqueUnitTracker = new HashSet<(string, string)>(); // dynasty key + unit key

            if (LoadedUnitMapper_FolderPath != null)
            {
                string dynasties_folder_path = LoadedUnitMapper_FolderPath + @"\Dynasties";
                if (Directory.Exists(dynasties_folder_path))
                {
                    string priorityFilePattern = !string.IsNullOrEmpty(ActivePlaythroughTag) ? $"OfficialCC_{ActivePlaythroughTag}_*" : string.Empty;
                    var files_paths = GetSortedFilePaths(dynasties_folder_path, priorityFilePattern);

                    foreach (var xml_file in files_paths)
                    {
                        try
                        {
                            XmlDocument DynastiesFile = new XmlDocument();
                            DynastiesFile.Load(xml_file);
                            if (DynastiesFile.DocumentElement == null) continue;

                            foreach (XmlNode dynastyNode in DynastiesFile.DocumentElement.ChildNodes)
                            {
                                if (dynastyNode is XmlComment) continue;
                                string? dynastyKey = dynastyNode.Attributes?["dynasty_key"]?.Value;
                                if (string.IsNullOrEmpty(dynastyKey)) continue;

                                foreach (XmlNode unitNode in dynastyNode.ChildNodes)
                                {
                                    if (unitNode is XmlComment) continue;

                                    string? key = unitNode.Attributes?["key"]?.Value;
                                    if (string.IsNullOrEmpty(key)) continue;
                                    if (uniqueUnitTracker.Contains((dynastyKey, key))) continue;

                                    var availableUnit = new AvailableUnit
                                    {
                                        FactionName = dynastyKey,
                                        DynastyKey = dynastyKey,
                                        AttilaUnitKey = key,
                                        UnitType = unitNode.Name,
                                        DisplayName = key,
                                        IsSiege = false
                                    };

                                    if (unitNode.Name == "MenAtArm")
                                    {
                                        availableUnit.DisplayName = unitNode.Attributes?["type"]?.Value ?? key;
                                        availableUnit.MaxCategory = unitNode.Attributes?["max"]?.Value;
                                        availableUnit.IsSiege = unitNode.Attributes?["siege"]?.Value == "true";
                                    }
                                    else if (unitNode.Name == "General" || unitNode.Name == "Knights")
                                    {
                                        if (unitNode.Attributes?["rank"]?.Value is string rankStr && int.TryParse(rankStr, out int rank))
                                        {
                                            availableUnit.Rank = rank;
                                        }
                                    }
                                    else if (unitNode.Name == "Garrison")
                                    {
                                        if (unitNode.Attributes?["level"]?.Value is string levelStr && int.TryParse(levelStr, out int level))
                                        {
                                            availableUnit.Level = level;
                                        }
                                    }

                                    dynastyUnits.Add(availableUnit);
                                    uniqueUnitTracker.Add((dynastyKey, key));
                                }
                            }
                        }
                        catch (Exception ex)
                        {
                            Program.Logger.Debug($"Error reading or parsing dynasties file '{Path.GetFileName(xml_file)}' in GetDynastyAvailableUnits: {ex.Message}");
                        }
                    }
                }
            }

            _dynastyAvailableUnitsCache = dynastyUnits
                .OrderBy(u => u.DynastyKey, StringComparer.Ordinal)
                .ThenBy(u => u.UnitType)
                .ThenBy(u => u.DisplayName)
                .ToList();
            return _dynastyAvailableUnitsCache;
        }

        /// <summary>
        /// Returns the CK3 title key when the unit's natural mapping (OriginalAttilaKey, set in
        /// ProcessUnitKeyResult) came from a Titles XML override — i.e. the owner's primary
        /// title key resolves to the same unit key. Mirrors SearchInTitlesFile's scan but
        /// compares the found key against the unit's natural key instead of returning it, so
        /// faction-mapped units (and units whose title entry does not match their type) return
        /// null. Cached per (title key, unit name, regiment type, rank); invalidated by
        /// ClearFactionCache(). Returns null when the owner has no title, the mapper has no
        /// Titles folder, or the unit is not title-mapped.
        /// </summary>
        public static string? GetTitleOverrideForUnit(Unit unit)
        {
            if (unit == null) return null;

            string titleKey = unit.GetOwner()?.GetPrimaryTitleKey() ?? string.Empty;
            if (string.IsNullOrEmpty(titleKey)) return null;

            string naturalKey = unit.OriginalAttilaKey;
            if (string.IsNullOrEmpty(naturalKey) || naturalKey == NOT_FOUND_KEY) return null;

            var cacheKey = (titleKey, unit.GetName(), unit.GetRegimentType(), unit.CharacterRank);
            _titleOverrideCache ??= new Dictionary<(string, string, RegimentType, int), string?>();
            if (_titleOverrideCache.TryGetValue(cacheKey, out var cached)) return cached;

            string? result = null;
            if (LoadedUnitMapper_FolderPath != null)
            {
                string titles_folder_path = LoadedUnitMapper_FolderPath + @"\Titles";
                if (Directory.Exists(titles_folder_path))
                {
                    string priorityFilePattern = !string.IsNullOrEmpty(ActivePlaythroughTag) ? $"OfficialCC_{ActivePlaythroughTag}_*" : string.Empty;
                    var files_paths = GetSortedFilePaths(titles_folder_path, priorityFilePattern);

                    foreach (var xml_file in files_paths)
                    {
                        if (Path.GetExtension(xml_file) != ".xml") continue;
                        try
                        {
                            XmlDocument TitlesFile = new XmlDocument();
                            TitlesFile.Load(xml_file);
                            if (TitlesFile.DocumentElement == null) continue;

                            foreach (XmlNode element in TitlesFile.DocumentElement.ChildNodes)
                            {
                                if (element as XmlNode is XmlComment) continue;
                                if (element.Attributes?["title_key"]?.Value != titleKey) continue;

                                var (foundKey, _) = FindUnitKeyInFaction(element, unit, null);
                                if (foundKey != NOT_FOUND_KEY && foundKey == naturalKey)
                                {
                                    result = titleKey;
                                    break;
                                }
                            }
                        }
                        catch (Exception ex)
                        {
                            Program.Logger.Debug($"Error reading titles file '{Path.GetFileName(xml_file)}' in GetTitleOverrideForUnit: {ex.Message}");
                        }
                        if (result != null) break;
                    }
                }
            }

            _titleOverrideCache[cacheKey] = result;
            return result;
        }

        /// <summary>
        /// CC-325 follow-up: Returns the CK3 dynasty ID when the unit's natural mapping
        /// (OriginalAttilaKey, set in ProcessUnitKeyResult) came from a Dynasties XML override —
        /// i.e. the owner's dynasty ID resolves to the same unit key. Mirrors SearchInDynastiesFile's
        /// scan but compares the found key against the unit's natural key instead of returning it,
        /// so faction/title-mapped units (and units whose dynasty entry does not match their type)
        /// return null. Cached per (dynasty key, unit name, regiment type, rank); invalidated by
        /// ClearFactionCache(). Returns null when the owner has no dynasty, the mapper has no
        /// Dynasties folder, or the unit is not dynasty-mapped.
        /// </summary>
        public static string? GetDynastyOverrideForUnit(Unit unit)
        {
            if (unit == null) return null;

            string dynastyKey = unit.GetOwner()?.GetDynastyId() ?? string.Empty;
            if (string.IsNullOrEmpty(dynastyKey)) return null;

            string naturalKey = unit.OriginalAttilaKey;
            if (string.IsNullOrEmpty(naturalKey) || naturalKey == NOT_FOUND_KEY) return null;

            var cacheKey = (dynastyKey, unit.GetName(), unit.GetRegimentType(), unit.CharacterRank);
            _dynastyOverrideCache ??= new Dictionary<(string, string, RegimentType, int), string?>();
            if (_dynastyOverrideCache.TryGetValue(cacheKey, out var cached)) return cached;

            string? result = null;
            if (LoadedUnitMapper_FolderPath != null)
            {
                string dynasties_folder_path = LoadedUnitMapper_FolderPath + @"\Dynasties";
                if (Directory.Exists(dynasties_folder_path))
                {
                    string priorityFilePattern = !string.IsNullOrEmpty(ActivePlaythroughTag) ? $"OfficialCC_{ActivePlaythroughTag}_*" : string.Empty;
                    var files_paths = GetSortedFilePaths(dynasties_folder_path, priorityFilePattern);

                    foreach (var xml_file in files_paths)
                    {
                        if (Path.GetExtension(xml_file) != ".xml") continue;
                        try
                        {
                            XmlDocument DynastiesFile = new XmlDocument();
                            DynastiesFile.Load(xml_file);
                            if (DynastiesFile.DocumentElement == null) continue;

                            foreach (XmlNode element in DynastiesFile.DocumentElement.ChildNodes)
                            {
                                if (element as XmlNode is XmlComment) continue;
                                if (element.Attributes?["dynasty_key"]?.Value != dynastyKey) continue;

                                var (foundKey, _) = FindUnitKeyInFaction(element, unit, null);
                                if (foundKey != NOT_FOUND_KEY && foundKey == naturalKey)
                                {
                                    result = dynastyKey;
                                    break;
                                }
                            }
                        }
                        catch (Exception ex)
                        {
                            Program.Logger.Debug($"Error reading dynasties file '{Path.GetFileName(xml_file)}' in GetDynastyOverrideForUnit: {ex.Message}");
                        }
                        if (result != null) break;
                    }
                }
            }

            _dynastyOverrideCache[cacheKey] = result;
            return result;
        }

        // CW-331 (AGOT Kingsguard): MenAtArm type under which mappers declare the
        // Kingsguard unit. GetKingsguardUnitKey resolves its Attila unit key per faction.
        public const string KINGSGUARD_MAA_TYPE = "agot_kingsguard";

        /// <summary>
        /// CW-331: Returns the Attila unit key mapped for the Kingsguard unit
        /// (<see cref="KINGSGUARD_MAA_TYPE"/>) under the given faction, or null when the
        /// active mapper has no such entry (non-AGOT mappers, or mapper not yet updated).
        /// Falls back from the specific faction to the Default faction, mirroring the
        /// other faction lookups in this class.
        /// </summary>
        public static string? GetKingsguardUnitKey(string? attilaFaction)
        {
            if (LoadedUnitMapper_FolderPath == null) return null;

            string factions_folder_path = LoadedUnitMapper_FolderPath + @"\Factions";
            if (!Directory.Exists(factions_folder_path)) return null;

            string priorityFilePattern = !string.IsNullOrEmpty(ActivePlaythroughTag) ? $"OfficialCC_{ActivePlaythroughTag}_*" : string.Empty;
            var files_paths = GetSortedFilePaths(factions_folder_path, priorityFilePattern);
            files_paths.Reverse(); // Prioritize submods over base mappers

            string? defaultFactionKey = null;
            foreach (var xml_file in files_paths)
            {
                if (Path.GetExtension(xml_file) != ".xml") continue;
                try
                {
                    XmlDocument doc = new XmlDocument();
                    doc.Load(xml_file);
                    if (doc.DocumentElement == null) continue;

                    // Specific faction wins immediately; Default is remembered as fallback.
                    if (!string.IsNullOrEmpty(attilaFaction))
                    {
                        XmlNode? factionNode = doc.SelectSingleNode($"/Factions/Faction[@name='{attilaFaction}']");
                        XmlNode? maaNode = factionNode?.SelectSingleNode($"MenAtArm[@type='{KINGSGUARD_MAA_TYPE}']");
                        string? key = maaNode?.Attributes?["key"]?.Value;
                        if (!string.IsNullOrEmpty(key)) return key;
                    }

                    if (defaultFactionKey == null)
                    {
                        XmlNode? defaultNode = doc.SelectSingleNode("/Factions/Faction[@name='Default' or @name='DEFAULT']");
                        XmlNode? defaultMaa = defaultNode?.SelectSingleNode($"MenAtArm[@type='{KINGSGUARD_MAA_TYPE}']");
                        defaultFactionKey = defaultMaa?.Attributes?["key"]?.Value;
                    }
                }
                catch (Exception ex)
                {
                    Program.Logger.Debug($"Error reading factions file '{Path.GetFileName(xml_file)}' in GetKingsguardUnitKey: {ex.Message}");
                }
            }

            if (string.IsNullOrEmpty(defaultFactionKey))
                Program.Logger.Debug($"GetKingsguardUnitKey: no MenAtArm[@type='{KINGSGUARD_MAA_TYPE}'] found for faction '{attilaFaction}' or Default. Kingsguard will use the normal knight unit key.");
            return defaultFactionKey;
        }

        public static bool IsUnitKeySiege(string unitKey)
        {
            if (string.IsNullOrEmpty(unitKey) || LoadedUnitMapper_FolderPath == null) return false;

            string factions_folder_path = LoadedUnitMapper_FolderPath + @"\Factions";
            if (!Directory.Exists(factions_folder_path)) return false;

            string priorityFilePattern = !string.IsNullOrEmpty(ActivePlaythroughTag) ? $"OfficialCC_{ActivePlaythroughTag}_*" : string.Empty;
            var files_paths = GetSortedFilePaths(factions_folder_path, priorityFilePattern);
            files_paths.Reverse(); // Prioritize submods, as they can override base files

            // Read the parsed documents from the shared faction-file cache instead of
            // re-loading every faction XML on each call (this runs once per unit key).
            EnsureFactionCacheLoaded();

            foreach (var xml_file in files_paths)
            {
                if (_factionFileCache == null || !_factionFileCache.TryGetValue(xml_file, out var FactionsFile)) continue;
                if (FactionsFile.DocumentElement == null) continue;

                // Find a MenAtArm node with the matching key
                XmlNode? maaNode = FactionsFile.SelectSingleNode($"//MenAtArm[@key='{unitKey}']");
                if (maaNode != null)
                {
                    // If we find the key, we have our answer.
                    return maaNode.Attributes?["siege"]?.Value == "true";
                }
            }

            // If the key is not found in any file, it's not a siege unit (or not a MenAtArm).
            return false;
        }
        public static string? GetMenAtArmMaxCategory(string menAtArmType)
        {
            if (string.IsNullOrEmpty(menAtArmType) || LoadedUnitMapper_FolderPath == null) return null;

            string factions_folder_path = LoadedUnitMapper_FolderPath + @"\Factions";
            if (!Directory.Exists(factions_folder_path)) return null;

            string priorityFilePattern = !string.IsNullOrEmpty(ActivePlaythroughTag) ? $"OfficialCC_{ActivePlaythroughTag}_*" : string.Empty;
            var files_paths = GetSortedFilePaths(factions_folder_path, priorityFilePattern);
            files_paths.Reverse(); // Prioritize submods

            // Read the parsed documents from the shared faction-file cache instead of
            // re-loading every faction XML on each call (this runs once per MAA group).
            EnsureFactionCacheLoaded();

            foreach (var xml_file in files_paths)
            {
                if (_factionFileCache == null || !_factionFileCache.TryGetValue(xml_file, out var FactionsFile)) continue;
                if (FactionsFile.DocumentElement == null) continue;

                // Find a MenAtArm node with the matching type attribute
                XmlNode? maaNode = FactionsFile.SelectSingleNode($"//MenAtArm[@type='{menAtArmType}']");
                if (maaNode != null)
                {
                    return maaNode.Attributes?["max"]?.Value;
                }
            }

            return null; // Not found
        }
    }
}

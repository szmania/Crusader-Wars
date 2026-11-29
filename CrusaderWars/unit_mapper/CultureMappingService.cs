using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml;

namespace CrusaderWars.unit_mapper
{
    /// <summary>
    /// Collects culture/heritage pairs that failed to resolve to a Total War faction in the
    /// active unit mapper, and exposes the mapper's available cultures so the UI can offer
    /// valid replacements. Failures are deduplicated per (cultureId, heritage).
    /// </summary>
    public static class CultureMappingService
    {
        private static readonly object _lock = new object();
        private static readonly List<CultureMappingFailure> _pendingFailures = new List<CultureMappingFailure>();

        public static void RegisterFailure(
            string cultureId,
            string cultureName,
            string heritage,
            string unitName,
            string regimentType,
            string armyId,
            string mapperPath)
        {
            lock (_lock)
            {
                var key = (cultureId ?? string.Empty, heritage ?? string.Empty);
                if (_pendingFailures.Any(f => (f.CultureId, f.Heritage) == key))
                    return;

                var failure = new CultureMappingFailure(
                    cultureId ?? string.Empty,
                    cultureName ?? string.Empty,
                    heritage ?? string.Empty,
                    GetAvailableCultures(mapperPath),
                    unitName ?? string.Empty,
                    regimentType ?? string.Empty,
                    armyId ?? string.Empty);
                failure.HeritageFaction = GetHeritageFaction(heritage ?? string.Empty, mapperPath);
                _pendingFailures.Add(failure);
            }
        }

        public static List<CultureMappingFailure> GetPendingFailures()
        {
            lock (_lock)
            {
                return _pendingFailures.ToList();
            }
        }

        public static void ClearFailures()
        {
            lock (_lock)
            {
                _pendingFailures.Clear();
            }
        }

        /// <summary>
        /// Reads every Cultures XML under the mapper's Cultures folder and returns the
        /// available (Heritage, CultureName, CultureId) entries. CultureId is the culture
        /// node's "id" attribute when present, otherwise the culture name (mapper XML keys
        /// cultures by name).
        /// </summary>
        /// <summary>
        /// Computes one failure per unique (cultureId, heritage) pair whose units have no Attila
        /// faction assigned. The mapperPath overload uses ResolveCultureIdToName to recover the
        /// culture name when the unit's Culture object lacks one, and attaches the mapper's
        /// available cultures list so the UI can offer valid replacements.
        /// </summary>
        public static List<CultureMappingFailure> CollectFailures(List<CrusaderWars.data.save_file.Unit> units, string mapperPath)
        {
            var failures = new List<CultureMappingFailure>();
            var seen = new HashSet<(string, string)>();
            if (units == null || string.IsNullOrEmpty(mapperPath))
                return failures;

            List<(string Heritage, string CultureName, string CultureId, string Faction)>? availableCultures = null;

            foreach (var unit in units)
            {
                if (!string.IsNullOrEmpty(unit.GetAttilaFaction()))
                    continue;

                string cultureId = unit.GetObjCulture()?.ID ?? string.Empty;
                string heritage = unit.GetHeritage();
                if (!seen.Add((cultureId, heritage)))
                    continue;

                string cultureName = unit.GetCulture();
                if (cultureName == "not_found" || string.IsNullOrEmpty(cultureName))
                    cultureName = ResolveCultureIdToName(cultureId, mapperPath) ?? cultureId;

                availableCultures ??= GetAvailableCultures(mapperPath);

                var failure = new CultureMappingFailure(
                    cultureId,
                    cultureName,
                    heritage,
                    availableCultures,
                    unit.GetName(),
                    unit.GetRegimentType().ToString(),
                    string.Empty);
                failure.HeritageFaction = GetHeritageFaction(heritage, mapperPath);
                failures.Add(failure);
            }

            return failures;
        }

        public static List<(string Heritage, string CultureName, string CultureId, string Faction)> GetAvailableCultures(string mapperPath)
        {
            var result = new List<(string Heritage, string CultureName, string CultureId, string Faction)>();
            if (string.IsNullOrEmpty(mapperPath))
                return result;

            string culturesDir = Path.Combine(mapperPath, "Cultures");
            if (!Directory.Exists(culturesDir))
                return result;

            foreach (var file in Directory.GetFiles(culturesDir, "*.xml"))
            {
                XmlDocument doc;
                try
                {
                    doc = new XmlDocument();
                    doc.Load(file);
                }
                catch (Exception ex)
                {
                    Program.Logger.Debug($"CultureMappingService: skipping unreadable cultures file '{file}': {ex.Message}");
                    continue;
                }

                if (doc.DocumentElement == null)
                    continue;

                foreach (XmlNode heritageNode in doc.DocumentElement.ChildNodes)
                {
                    if (heritageNode is XmlComment)
                        continue;

                    string heritageName = heritageNode.Attributes?["name"]?.Value ?? string.Empty;
                    string heritageFaction = heritageNode.Attributes?["faction"]?.Value ?? string.Empty;
                    foreach (XmlNode cultureNode in heritageNode.ChildNodes)
                    {
                        if (cultureNode is XmlComment)
                            continue;

                        string cultureName = cultureNode.Attributes?["name"]?.Value ?? string.Empty;
                        if (string.IsNullOrEmpty(cultureName))
                            continue;

                        string cultureId = cultureNode.Attributes?["id"]?.Value ?? cultureName;
                        string faction = cultureNode.Attributes?["faction"]?.Value;
                        if (string.IsNullOrEmpty(faction)) faction = heritageFaction;
                        result.Add((heritageName, cultureName, cultureId, faction ?? string.Empty));
                    }
                }
            }

            return result
                .Distinct()
                .OrderBy(x => x.Heritage, StringComparer.OrdinalIgnoreCase)
                .ThenBy(x => x.CultureName, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        /// <summary>
        /// Returns the heritage-level @faction for the given heritage name from the mapper's
        /// Cultures XML, or an empty string when none is declared.
        /// </summary>
        public static string GetHeritageFaction(string heritage, string mapperPath)
        {
            if (string.IsNullOrEmpty(heritage) || string.IsNullOrEmpty(mapperPath))
                return string.Empty;

            string culturesDir = Path.Combine(mapperPath, "Cultures");
            if (!Directory.Exists(culturesDir))
                return string.Empty;

            foreach (var file in Directory.GetFiles(culturesDir, "*.xml"))
            {
                try
                {
                    var doc = new XmlDocument();
                    doc.Load(file);
                    if (doc.DocumentElement == null) continue;
                    foreach (XmlNode heritageNode in doc.DocumentElement.ChildNodes)
                    {
                        if (heritageNode is XmlComment) continue;
                        string name = heritageNode.Attributes?["name"]?.Value ?? string.Empty;
                        if (string.Equals(name, heritage, StringComparison.OrdinalIgnoreCase))
                            return heritageNode.Attributes?["faction"]?.Value ?? string.Empty;
                    }
                }
                catch (Exception ex)
                {
                    Program.Logger.Debug($"CultureMappingService: skipping unreadable cultures file '{file}' in GetHeritageFaction: {ex.Message}");
                }
            }
            return string.Empty;
        }

        /// <summary>
        /// Resolves a CK3 culture ID to its culture name using the mapper's Cultures XML.
        /// Matches the culture node's "id" attribute first, then falls back to matching the
        /// culture name itself. Returns null when no match is found.
        /// </summary>
        public static string? ResolveCultureIdToName(string cultureId, string mapperPath)
        {
            if (string.IsNullOrEmpty(cultureId) || string.IsNullOrEmpty(mapperPath))
                return null;

            string culturesDir = Path.Combine(mapperPath, "Cultures");
            if (!Directory.Exists(culturesDir))
                return null;

            foreach (var file in Directory.GetFiles(culturesDir, "*.xml"))
            {
                XmlDocument doc;
                try
                {
                    doc = new XmlDocument();
                    doc.Load(file);
                }
                catch
                {
                    continue;
                }

                if (doc.DocumentElement == null)
                    continue;

                foreach (XmlNode heritageNode in doc.DocumentElement.ChildNodes)
                {
                    if (heritageNode is XmlComment)
                        continue;

                    foreach (XmlNode cultureNode in heritageNode.ChildNodes)
                    {
                        if (cultureNode is XmlComment)
                            continue;

                        string? idAttr = cultureNode.Attributes?["id"]?.Value;
                        string cultureName = cultureNode.Attributes?["name"]?.Value ?? string.Empty;

                        if (idAttr == cultureId || (!string.IsNullOrEmpty(cultureName) && cultureName == cultureId))
                            return cultureName;
                    }
                }
            }

            return null;
        }
    }
}

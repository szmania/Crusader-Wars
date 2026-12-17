using System.Collections.Generic;

namespace CrusaderWars.unit_mapper
{
    /// <summary>
    /// Session/battle-scoped overrides chosen by the user when a CK3 culture/heritage
    /// has no mapping in the active unit mapper. Keyed by (culture name, heritage name).
    /// </summary>
    public static class CultureMappingOverrideStore
    {
        private static readonly object _lock = new object();
        private static readonly Dictionary<(string culture, string heritage), string> _overrides =
            new Dictionary<(string, string), string>();
        private static readonly Dictionary<string, string> _heritageOverrides =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        public static string? Get(string culture, string heritage)
        {
            lock (_lock)
            {
                return _overrides.TryGetValue((culture ?? string.Empty, heritage ?? string.Empty), out var faction)
                    ? faction
                    : null;
            }
        }

        public static bool TryGet(string culture, string heritage, out string faction)
        {
            lock (_lock)
            {
                if (_overrides.TryGetValue((culture ?? string.Empty, heritage ?? string.Empty), out var value) && !string.IsNullOrEmpty(value))
                {
                    faction = value;
                    return true;
                }
                faction = string.Empty;
                return false;
            }
        }

        public static void Set(string culture, string heritage, string faction)
        {
            lock (_lock)
            {
                _overrides[(culture ?? string.Empty, heritage ?? string.Empty)] = faction ?? string.Empty;
            }
        }

        /// <summary>Stores a heritage-level override: the TW faction to use for any
        /// culture under this heritage that has no culture-level mapping.</summary>
        public static void SetHeritage(string heritage, string faction)
        {
            lock (_lock)
            {
                _heritageOverrides[heritage ?? string.Empty] = faction ?? string.Empty;
            }
        }

        public static bool TryGetHeritage(string heritage, out string faction)
        {
            lock (_lock)
            {
                if (_heritageOverrides.TryGetValue(heritage ?? string.Empty, out var value) && !string.IsNullOrEmpty(value))
                {
                    faction = value;
                    return true;
                }
                faction = string.Empty;
                return false;
            }
        }

        public static void Clear()
        {
            lock (_lock)
            {
                _overrides.Clear();
                _heritageOverrides.Clear();
            }
        }
    }
}

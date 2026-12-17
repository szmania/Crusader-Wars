using System.Collections.Generic;

namespace CrusaderWars.unit_mapper
{
    /// <summary>
    /// One unresolved CK3 culture/heritage encountered while assigning Total War factions.
    /// AvailableCultures is the mapper's culture list, used by the UI to offer valid choices.
    /// Each entry carries the mapped TW faction (culture-level @faction, falling back to the
    /// heritage-level @faction). HeritageFaction is the heritage-level TW faction for the
    /// failed heritage, surfaced as a pre-selected fallback in the popup.
    /// </summary>
    public record CultureMappingFailure(
        string CultureId,
        string CultureName,
        string Heritage,
        List<(string Heritage, string CultureName, string CultureId, string Faction)> AvailableCultures,
        string UnitName,
        string RegimentType,
        string ArmyId)
    {
        /// <summary>The TW faction mapped at the heritage level for this failure's heritage (empty when none).</summary>
        public string HeritageFaction { get; set; } = string.Empty;
    }
}

using System.Collections.Generic;

namespace CrusaderWars.unit_mapper
{
    /// <summary>
    /// One unresolved CK3 culture/heritage encountered while assigning Total War factions.
    /// AvailableCultures is the mapper's culture list, used by the UI to offer valid choices.
    /// </summary>
    public record CultureMappingFailure(
        string CultureId,
        string CultureName,
        string Heritage,
        List<(string Heritage, string CultureName, string CultureId)> AvailableCultures,
        string UnitName,
        string RegimentType,
        string ArmyId);
}
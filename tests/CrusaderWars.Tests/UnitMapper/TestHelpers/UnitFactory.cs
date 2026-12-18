using CrusaderWars.data.save_file;
using CrusaderWars.unit_mapper;

namespace CrusaderWars.Tests.UnitMapper.TestHelpers
{
    /// <summary>
    /// Helpers to construct Unit objects for mapper tests, against the REAL Unit API:
    /// Unit(name, soldiers, culture, regimentType, isMerc, owner, garrisonLevel).
    /// Culture(id, name, heritage) makes GetCulture() return the culture id and
    /// GetHeritage() return the heritage, matching the mapper Cultures XML lookups.
    /// </summary>
    public static class UnitFactory
    {
        public static Unit CreateUnit(
            string name,
            int soldiers,
            string cultureId,
            string heritage,
            RegimentType regimentType,
            string? attilaUnitKey = null,
            string? attilaFaction = null,
            bool isPlayer = false,
            int characterRank = 1,
            int garrisonLevel = 0)
        {
            var culture = new Culture(cultureId, cultureId, heritage);
            var unit = new Unit(name, soldiers, culture, regimentType, is_merc: false, owner: null, garrisonLevel: garrisonLevel);

            if (!string.IsNullOrEmpty(attilaUnitKey))
                unit.SetUnitKey(attilaUnitKey);
            if (!string.IsNullOrEmpty(attilaFaction))
                unit.SetAttilaFaction(attilaFaction);

            unit.SetIsPlayer(isPlayer);
            unit.SetCharacterRank(characterRank);
            return unit;
        }

        public static Unit CreateCommander(
            string name, string cultureId, string heritage,
            bool isPlayer = false, int characterRank = 1)
            => CreateUnit(name, 500, cultureId, heritage, RegimentType.Commander,
                isPlayer: isPlayer, characterRank: characterRank);

        public static Unit CreateKnight(
            string name, string cultureId, string heritage,
            bool isPlayer = false, int characterRank = 1)
            => CreateUnit(name, 100, cultureId, heritage, RegimentType.Knight,
                isPlayer: isPlayer, characterRank: characterRank);

        public static Unit CreateMenAtArms(
            string name, string cultureId, string heritage,
            bool isPlayer = false, int characterRank = 1, bool isSiege = false)
        {
            var unit = CreateUnit(name, 200, cultureId, heritage, RegimentType.MenAtArms,
                isPlayer: isPlayer, characterRank: characterRank);
            if (isSiege) unit.SetIsSiege(true);
            return unit;
        }

        public static Unit CreateLevy(
            string name, string cultureId, string heritage, bool isPlayer = false)
            => CreateUnit(name, 300, cultureId, heritage, RegimentType.Levy, isPlayer: isPlayer);

        public static Unit CreateGarrison(
            string name, string cultureId, string heritage, int holdingLevel, bool isPlayer = false)
            => CreateUnit(name, 250, cultureId, heritage, RegimentType.Garrison,
                isPlayer: isPlayer, garrisonLevel: holdingLevel);
    }
}

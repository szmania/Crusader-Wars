using System;
using System.IO;
using System.Text;

namespace CrusaderWars.Tests.UnitMapper.TestHelpers
{
    /// <summary>
    /// Materializes a complete synthetic unit mapper under &lt;root&gt;\unit_mappers\attila\OfficialCC_&lt;tag&gt;_Synthetic\.
    /// Deterministic content only — no randomness. Layout matches exactly what UnitMappers_BETA scans:
    /// tag.txt, TimePeriod.xml (StartDate/EndDate), Mods.xml (required by ProcessMapper),
    /// Factions\*.xml (Default + att_norse + att_roman + empty att_arab/att_frank),
    /// Cultures\*.xml (heritage/culture mappings + Default fallback), Titles\ and Dynasties\ overrides.
    /// </summary>
    public static class SyntheticMapperBuilder
    {
        public const string Tag = "SyntheticTest";
        public const string MapperFolderName = "OfficialCC_" + Tag + "_Synthetic";

        // ---- Expected values the test suites assert against (single source of truth). ----
        public const string FactionNorse = "att_norse";
        public const string FactionRoman = "att_roman";
        public const string FactionArab = "att_arab";   // exists in Cultures only, no Factions nodes
        public const string FactionFrank = "att_frank"; // exists in Cultures only, no Factions nodes
        public const string FactionDefault = "Default";

        public const string CultureNorwegian = "norwegian";
        public const string HeritageNorthGermanic = "north_germanic";
        public const string CultureGreek = "greek";
        public const string HeritageByzantine = "byzantine";
        public const string CultureUnmapped = "unmapped_culture"; // no specific mapping -> Default fallback
        public const string HeritageUnmapped = "unmapped_heritage";

        public const string SubcultureNorse = "norse_sub";
        public const string SubcultureRoman = "roman_sub";
        public const string SubcultureDefault = "default_sub";

        public const string TitleNorse = "k_test_norse";
        public const string TitleRoman = "k_test_roman";
        public const string DynastyNorse = "101";

        public const string LevyKeyDefault = "att_default_levy";
        public const string LevyKeyNorse = "att_norse_levy";
        public const string GarrisonKeyNorseL1 = "att_norse_garrison_l1";
        public const string GarrisonKeyNorseL5 = "att_norse_garrison_l5";

        public const int FixedYear = 1100;
        public const int FixedMonth = 6;
        public const int FixedDay = 15;

        /// <summary>Writes the mapper tree under &lt;root&gt;\unit_mappers\attila\&lt;folder&gt; and returns the mapper folder path.</summary>
        public static string CreateMapper(string root)
        {
            string mapperDir = Path.Combine(root, "unit_mappers", "attila", MapperFolderName);
            Directory.CreateDirectory(Path.Combine(mapperDir, "Factions"));
            Directory.CreateDirectory(Path.Combine(mapperDir, "Cultures"));
            Directory.CreateDirectory(Path.Combine(mapperDir, "Titles"));
            Directory.CreateDirectory(Path.Combine(mapperDir, "Dynasties"));

            File.WriteAllText(Path.Combine(mapperDir, "tag.txt"), Tag);
            File.WriteAllText(Path.Combine(mapperDir, "TimePeriod.xml"), TimePeriodXml());
            File.WriteAllText(Path.Combine(mapperDir, "Mods.xml"), ModsXml());
            File.WriteAllText(Path.Combine(mapperDir, "Factions", "OfficialCC_" + Tag + "_Factions.xml"), FactionsXml());
            File.WriteAllText(Path.Combine(mapperDir, "Cultures", "OfficialCC_" + Tag + "_Cultures.xml"), CulturesXml());
            File.WriteAllText(Path.Combine(mapperDir, "Titles", "OfficialCC_" + Tag + "_Titles.xml"), TitlesXml());
            File.WriteAllText(Path.Combine(mapperDir, "Dynasties", "OfficialCC_" + Tag + "_Dynasties.xml"), DynastiesXml());
            return mapperDir;
        }

        private static string TimePeriodXml() =>
            "<?xml version=\"1.0\" encoding=\"utf-8\"?>\n" +
            "<TimePeriod loading_screen_name=\"synthetic_test\">\n" +
            "  <StartDate>0</StartDate>\n" +
            "  <EndDate>9999</EndDate>\n" +
            "</TimePeriod>\n";

        // ProcessMapper throws into a blocking MessageBox when Mods.xml is missing — always write one.
        private static string ModsXml() =>
            "<?xml version=\"1.0\" encoding=\"utf-8\"?>\n" +
            "<Mods playthrough_screen_name=\"Synthetic Test\" playthrough_screen_name_short=\"Synth\" />\n";

        private static string FactionsXml()
        {
            var sb = new StringBuilder();
            sb.AppendLine("<?xml version=\"1.0\" encoding=\"utf-8\"?>");
            sb.AppendLine("<Factions>");

            sb.AppendLine($"  <Faction name=\"{FactionDefault}\" subculture=\"{SubcultureDefault}\">");
            sb.AppendLine("    <General key=\"att_default_general\" rank=\"1\" />");
            sb.AppendLine("    <General key=\"att_default_general_king\" rank=\"3\" />");
            sb.AppendLine("    <Knights key=\"att_default_knight\" rank=\"1\" />");
            sb.AppendLine("    <Knights key=\"att_default_knight2\" rank=\"2\" />");
            sb.AppendLine("    <MenAtArm type=\"heavy_infantry\" key=\"att_default_heavy_infantry\" max=\"INFANTRY\" />");
            sb.AppendLine("    <MenAtArm type=\"archers\" key=\"att_default_archers\" max=\"RANGED\" />");
            sb.AppendLine("    <MenAtArm type=\"spearmen\" key=\"att_default_spearmen\" max=\"INFANTRY\" />");
            sb.AppendLine("    <MenAtArm type=\"cataphracts\" key=\"att_default_cataphracts\" max=\"CAVALRY\" />");
            sb.AppendLine("    <MenAtArm type=\"onsager\" key=\"att_default_onsager\" max=\"SPECIAL\" siege=\"true\" />");
            sb.AppendLine($"    <Levies percentage=\"60\" key=\"{LevyKeyDefault}\" max=\"LEVY\" />");
            sb.AppendLine("    <Garrison percentage=\"50\" key=\"att_default_garrison_l1\" level=\"1\" max=\"LEVY\" />");
            sb.AppendLine("    <Garrison percentage=\"70\" key=\"att_default_garrison_l5\" level=\"5\" max=\"LEVY\" />");
            sb.AppendLine("  </Faction>");

            sb.AppendLine($"  <Faction name=\"{FactionNorse}\" subculture=\"{SubcultureNorse}\">");
            sb.AppendLine("    <General key=\"att_norse_general\" rank=\"1\" />");
            sb.AppendLine("    <Knights key=\"att_norse_knight\" rank=\"1\" />");
            sb.AppendLine("    <MenAtArm type=\"heavy_infantry\" key=\"att_norse_heavy_infantry\" max=\"INFANTRY\" />");
            sb.AppendLine("    <MenAtArm type=\"onsager\" key=\"att_norse_onsager\" max=\"SPECIAL\" siege=\"true\" />");
            sb.AppendLine($"    <Levies percentage=\"40\" key=\"{LevyKeyNorse}\" max=\"LEVY\" />");
            sb.AppendLine($"    <Garrison percentage=\"60\" key=\"{GarrisonKeyNorseL1}\" level=\"1\" max=\"LEVY\" />");
            sb.AppendLine($"    <Garrison percentage=\"80\" key=\"{GarrisonKeyNorseL5}\" level=\"5\" max=\"LEVY\" />");
            sb.AppendLine("  </Faction>");

            sb.AppendLine($"  <Faction name=\"{FactionRoman}\" subculture=\"{SubcultureRoman}\">");
            sb.AppendLine("    <General key=\"att_roman_general\" rank=\"2\" />");
            sb.AppendLine("    <Knights key=\"att_roman_knight\" rank=\"1\" />");
            sb.AppendLine("    <MenAtArm type=\"cataphracts\" key=\"att_roman_cataphracts\" max=\"CAVALRY\" />");
            sb.AppendLine("    <Levies percentage=\"50\" key=\"att_roman_levy\" max=\"LEVY\" />");
            sb.AppendLine("    <Garrison percentage=\"50\" key=\"att_roman_garrison_l1\" level=\"1\" max=\"LEVY\" />");
            sb.AppendLine("  </Faction>");

            // Culture-mapped factions with NO unit nodes: faction lookups must fall back to Default.
            sb.AppendLine($"  <Faction name=\"{FactionArab}\" subculture=\"arab_sub\" />");
            sb.AppendLine($"  <Faction name=\"{FactionFrank}\" subculture=\"frank_sub\" />");

            sb.AppendLine("</Factions>");
            return sb.ToString();
        }

        private static string CulturesXml()
        {
            var sb = new StringBuilder();
            sb.AppendLine("<?xml version=\"1.0\" encoding=\"utf-8\"?>");
            sb.AppendLine("<Cultures>");
            sb.AppendLine($"  <Heritage name=\"{HeritageNorthGermanic}\" faction=\"{FactionNorse}\">");
            sb.AppendLine($"    <Culture name=\"{CultureNorwegian}\" faction=\"{FactionNorse}\" />");
            sb.AppendLine($"    <Culture name=\"{CultureNorwegian}_sibling\" />"); // heritage-level resolution path
            sb.AppendLine("  </Heritage>");
            sb.AppendLine($"  <Heritage name=\"{HeritageByzantine}\" faction=\"{FactionRoman}\">");
            sb.AppendLine($"    <Culture name=\"{CultureGreek}\" faction=\"{FactionRoman}\" />");
            sb.AppendLine("  </Heritage>");
            sb.AppendLine("  <Heritage name=\"Default\" faction=\"Default\">");
            sb.AppendLine("    <Culture name=\"Default\" faction=\"Default\" />");
            sb.AppendLine("  </Heritage>");
            sb.AppendLine("</Cultures>");
            return sb.ToString();
        }

        private static string TitlesXml()
        {
            var sb = new StringBuilder();
            sb.AppendLine("<?xml version=\"1.0\" encoding=\"utf-8\"?>");
            sb.AppendLine("<Titles>");
            sb.AppendLine($"  <Title title_key=\"{TitleNorse}\">");
            sb.AppendLine("    <General key=\"att_norse_hirdman_general\" rank=\"1\" />");
            sb.AppendLine("    <Knights key=\"att_norse_huscarl\" rank=\"1\" />");
            sb.AppendLine("    <MenAtArm type=\"heavy_infantry\" key=\"att_norse_huscarl\" max=\"INFANTRY\" />");
            sb.AppendLine($"    <Levies percentage=\"30\" key=\"{LevyKeyNorse}\" max=\"LEVY\" />");
            sb.AppendLine("  </Title>");
            sb.AppendLine($"  <Title title_key=\"{TitleRoman}\">");
            sb.AppendLine("    <MenAtArm type=\"cataphracts\" key=\"att_roman_tagma\" max=\"CAVALRY\" />");
            sb.AppendLine("  </Title>");
            sb.AppendLine("</Titles>");
            return sb.ToString();
        }

        private static string DynastiesXml()
        {
            var sb = new StringBuilder();
            sb.AppendLine("<?xml version=\"1.0\" encoding=\"utf-8\"?>");
            sb.AppendLine("<Dynasties>");
            sb.AppendLine($"  <Dynasty dynasty_key=\"{DynastyNorse}\">");
            sb.AppendLine("    <MenAtArm type=\"heavy_infantry\" key=\"att_dynasty_101_housecarls\" max=\"INFANTRY\" />");
            sb.AppendLine("    <Knights key=\"att_dynasty_101_knight\" rank=\"1\" />");
            sb.AppendLine("  </Dynasty>");
            sb.AppendLine("</Dynasties>");
            return sb.ToString();
        }
    }
}

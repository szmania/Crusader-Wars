using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.Versioning;
using System.Text.RegularExpressions;
using CrusaderWars.armies;
using CrusaderWars.client;
using CrusaderWars.data.save_file;
using CrusaderWars.locs;
using CrusaderWars.terrain;
using System.Text;
using System.Globalization; // Added for CultureInfo
using CrusaderWars.data.battle_results;


namespace CrusaderWars
{
    internal enum DataSearchSides
    {
        LeftSide,
        RightSide
    }

    public class PlayerChar
    {
        string ID { get; set; }
        string CultureID { get; set; }

        public PlayerChar(string iD, string culture_id)
        {
            ID = iD; ;
            CultureID = culture_id;
        }

        public string GetID() { return ID; }
        public string GetCultureID() { return CultureID; }
    }


    public static class CK3LogData
    {
        // MAIN PARTICIPANTS
        static (string id, string culture_id) LeftSide_MainParticipant { get; set; }
        static (string id, string culture_id) RightSide_MainParticipant { get; set; }

        // COMMANDERS
        static (string name, string id, int prowess, int martial, int rank, string culture_id) LeftSide_Commander { get; set; }
        static (string name, string id, int prowess, int martial, int rank, string culture_id) RightSide_Commander { get; set; }

        // MAIN REALM NAMES
        static string LeftSide_RealmName { get; set; } = string.Empty;
        static string RightSide_RealmName { get; set; } = string.Empty;

        // MODIFIERS
        static Modifiers? LeftSide_Modifiers { get; set; }
        static Modifiers? RightSide_Modifiers { get; set; }

        // KNIGHTS
        static List<(string id, string prowess, string name, int effectiveness)> LeftSide_Knights { get; set; } = new();
        static List<(string id, string prowess, string name, int effectiveness)> RightSide_Knights { get; set; } = new();




        public struct LeftSide
        {
            internal static void SetMainParticipant((string id, string culture_id) data) { LeftSide_MainParticipant = data; }
            internal static void SetCommander((string name, string id, int prowess, int martial, int rank, string culture_id) data) { LeftSide_Commander = data; }
            internal static void SetRealmName(string name) { LeftSide_RealmName = name; }
            internal static void SetModifiers(Modifiers t) { LeftSide_Modifiers = t; }
            internal static void SetKnights(List<(string id, string prowess, string name, int effectiveness)> t) { LeftSide_Knights = t; }

            public static (string id, string culture_id) GetMainParticipant() { return LeftSide_MainParticipant; }
            public static (string name, string id, int prowess, int martial, int rank, string culture_id) GetCommander() { return LeftSide_Commander; }
            public static string GetRealmName() { return LeftSide_RealmName; }
            public static Modifiers? GetModifiers() { return LeftSide_Modifiers; }
            public static List<(string id, string prowess, string name, int effectiveness)> GetKnights() { return LeftSide_Knights; }
            public static bool CheckIfHasKnight(string character_id)
            {
                foreach (var knight in LeftSide_Knights)
                {
                    if (knight.id == character_id)
                    {
                        return true;
                    }
                }

                return false;
            }
        }

        public struct RightSide
        {
            internal static void SetMainParticipant((string id, string culture_id) data) { RightSide_MainParticipant = data; }
            internal static void SetCommander((string name, string id, int prowess, int martial, int rank, string culture_id) data) { RightSide_Commander = data; }
            internal static void SetRealmName(string name) { RightSide_RealmName = name; }
            internal static void SetModifiers(Modifiers t) { RightSide_Modifiers = t; }
            internal static void SetKnights(List<(string id, string prowess, string name, int effectiveness)> t) { RightSide_Knights = t; }

            public static (string id, string culture_id) GetMainParticipant() { return RightSide_MainParticipant; }
            public static (string name, string id, int prowess, int martial, int rank, string culture_id) GetCommander() { return RightSide_Commander; }
            public static string GetRealmName() { return RightSide_RealmName; }
            public static Modifiers? GetModifiers() { return RightSide_Modifiers; }
            public static List<(string id, string prowess, string name, int effectiveness)> GetKnights() { return RightSide_Knights; }
            public static bool CheckIfHasKnight(string character_id)
            {
                foreach (var knight in RightSide_Knights)
                {
                    if (knight.id == character_id)
                    {
                        return true;
                    }
                }

                return false;
            }
        }
    }

    public static class DataSearch
    {

        // ------------------------------------------------------------------
        // Phase 2 (task 2.5): compiled, cached regexes. DataSearch previously called
        // Regex.Match/Matches/Replace with literal patterns ~60x per battle, which
        // recompiled each pattern on every call. RxMatch/RxMatches/RxReplace compile
        // each distinct pattern once (RegexOptions.Compiled) and reuse it.
        // Behavior is identical: static RxMatch(p) == new Regex(p).Match().
        // ponytail: ConcurrentDictionary keyed by the pattern string - a few dozen
        // small patterns per session, so no eviction policy is needed.
        // ------------------------------------------------------------------
        private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, Regex> _regexCache = new System.Collections.Concurrent.ConcurrentDictionary<string, Regex>();

        private static Regex Rx(string pattern) => _regexCache.GetOrAdd(pattern, p => new Regex(p, RegexOptions.Compiled));

        private static Match RxMatch(string input, string pattern) => Rx(pattern).Match(input);

        private static MatchCollection RxMatches(string input, string pattern) => Rx(pattern).Matches(input);

        private static string RxReplace(string input, string pattern, string replacement) => Rx(pattern).Replace(input, replacement);

        // ------------------------------------------------------------------
        // Phase 2 (task 2.5): marker-anchored slicing for the big army sections.
        // The army-section extractions in Search() previously ran lazy [\s\S]*?
        // regexes across the whole log; IndexOf-based slicing returns the identical
        // substring (text between the markers, markers excluded; empty when either
        // marker is missing, same as a failed regex match) without re-scanning
        // every position for the end marker.
        // ------------------------------------------------------------------
        private static string SliceBetween(string log, string startMarker, string endMarker)
        {
            int start = log.IndexOf(startMarker, StringComparison.Ordinal);
            if (start < 0) return string.Empty;
            start += startMarker.Length;
            int end = log.IndexOf(endMarker, start, StringComparison.Ordinal);
            return end < 0 ? string.Empty : log.Substring(start, end - start);
        }


        public static PlayerChar? Player_Character { get; set; }
        public static string? Player_Heir_ID { get; set; }

        static string LogPath = Properties.Settings.Default.VAR_log_ck3;

        private static void IdentifyBattleType(string log)
        {
            if (log.Contains("BattleType:SIEGE"))
            {
                Program.Logger.Debug("Siege battle detected.");
                twbattle.BattleState.IsSiegeBattle = true;
            }
            else if (log.Contains("BattleType:BATTLE"))
            {
                Program.Logger.Debug("Field battle detected.");
                twbattle.BattleState.IsSiegeBattle = false;
            }
            else
            {
                Program.Logger.Debug("Could not determine battle type from keyword. Defaulting to field battle.");
                twbattle.BattleState.IsSiegeBattle = false;
            }
        }

        /// <summary>
        /// CC-171 Phase 7: detects the ambusher from the parsed advantage modifiers.
        /// The cc_ambush_advantage entry (advantage = 5) appears in the CK3 log's Modifiers
        /// section of the side that performed the ambush: the left block is the player's
        /// side ("Our Advantage") and the right block the enemy's ("Their Advantage") - the
        /// same convention the window_combat.gui console chain and BattleFile.SetArmiesSides
        /// use for field battles. When BOTH sides carry the modifier the percentage tie-break
        /// is finished by BattleProcessor.ResolveAmbush, because the AI chance rises when the
        /// AI army is smaller and army sizes are only known after the save file is read.
        /// Siege battles never have an ambusher.
        /// The terrain restriction (ambushes only on forest/taiga/jungle) is enforced by
        /// BattleProcessor.ResolveAmbush, the final authority over BattleState.AmbushSide.
        /// </summary>
        private static void IdentifyAmbushSide()
        {
            // Ambush is a field-battle mechanic only (sieges have their own battle type).
            if (twbattle.BattleState.IsSiegeBattle)
            {
                twbattle.BattleState.AmbushSide = twbattle.AmbushSide.None;
                return;
            }

            bool leftHasAmbush = CK3LogData.LeftSide.GetModifiers()?.IsAmbushAdvantage() ?? false;
            bool rightHasAmbush = CK3LogData.RightSide.GetModifiers()?.IsAmbushAdvantage() ?? false;

            if (!leftHasAmbush && !rightHasAmbush)
            {
                twbattle.BattleState.AmbushSide = twbattle.AmbushSide.None;
                Program.Logger.Debug("No ambush this battle (no cc_ambush_advantage on either side).");
                return;
            }

            if (leftHasAmbush && rightHasAmbush)
            {
                // Both sides carry the modifier: BattleProcessor.ResolveAmbush breaks the
                // tie once army sizes are available (percentage comparison, 50% cap).
                Program.Logger.Debug("Both sides carry cc_ambush_advantage; BattleProcessor will break the tie from the configured ambush chances.");
                return;
            }

            // Exactly one side has the modifier.
            twbattle.BattleState.AmbushSide = leftHasAmbush ? twbattle.AmbushSide.Player : twbattle.AmbushSide.Ai;
            Program.Logger.Debug($"Ambush detected: {twbattle.AmbushResolver.DescribeSide(twbattle.BattleState.AmbushSide)}");
        }

        private static void SearchSiegeData(string log)
        {
            Program.Logger.Debug("Searching for siege-specific data in log...");

            // Holding type key
            string holdingLevel = RxMatch(log, @"HoldingLevel:\s*(.+)").Groups[1].Value.Trim();
            Program.Logger.Debug($"Found HoldingLevel Key: {holdingLevel}");
            twbattle.Sieges.SetHoldingLevelKey(holdingLevel);

            // Disease
            string diseaseFrameStr = RxMatch(log, @"Diseases:\s*(.+)").Groups[1].Value.Trim();
            Program.Logger.Debug($"Found Sickness Status: {diseaseFrameStr}");
            twbattle.Sieges.SetHoldingSickness(diseaseFrameStr);

            // Starvation
            string suppliesStr = RxMatch(log, @"Supplies:\s*(.+)").Groups[1].Value.Trim();
            Program.Logger.Debug($"Found Supply Status: {suppliesStr}");
            twbattle.Sieges.SetHoldingSupplies(suppliesStr);

            // Walls
            string wallsStr = RxMatch(log, @"Walls:\s*(.+)").Groups[1].Value.Trim();
            Program.Logger.Debug($"Found Breach Status: {wallsStr}");
            twbattle.Sieges.SetHoldingEscalation(wallsStr);

            // Fort Level
            string fortLevelStr = Regex
                .Match(log, @"FortLevel:.*?TOOLTIP:GAME_CONCEPT[,]*fort_level Fort Level.*[:;]* [V]*\s*(\d+)").Groups[1].Value
                .Trim();
            if (int.TryParse(fortLevelStr, out int fortLevel))
            {
                Program.Logger.Debug($"Found Fort Level: {fortLevel}");
                twbattle.Sieges.SetFortLevel(fortLevel); // Changed from SetGarrisonSize to SetFortLevel
            }

            // Garrison culture and heritage
            string garrisonCulture = RxMatch(log, @"GarrisonCulture:.*?ONCLICK:CULTURE[,]*(\d+)").Groups[1].Value.Trim();
            string garrisonHeritage = RxMatch(log, @"GarrisonHeritage:.*?TOOLTIP:CULTURE_PILLAR[,]*(\S+)").Groups[1].Value.Trim();
            Program.Logger.Debug($"Found Garrison Culture: {garrisonCulture}, Heritage: {garrisonHeritage}");
            twbattle.Sieges.SetGarrisonCulture(garrisonCulture);
            twbattle.Sieges.SetGarrisonHeritage(garrisonHeritage);

            // Garrison size
            string garrisonSizeStr = RxMatch(log, @"GarrisonSize:\s*(\d+)").Groups[1].Value;
            if (int.TryParse(garrisonSizeStr, out int garrisonSize))
            {
                Program.Logger.Debug($"Found Garrison Size: {garrisonSize}");
                twbattle.Sieges.SetGarrisonSize(garrisonSize);
            }

            // Attacker's army composition string.
            string attackerArmyComposition = RxMatch(log, @"---------Attacker Army---------([\s\S]*?)Attacker Martial:").Groups[1].Value.Trim();
            Program.Logger.Debug($"Found Attacker Army Composition for siege.");
            twbattle.Sieges.SetAttackerArmyComposition(attackerArmyComposition);

            // Calculate the holding level after all siege data is parsed.
            twbattle.Sieges.CalculateAndSetHoldingLevel();
        }

        [SupportedOSPlatform("windows")]
        public static void Search(string log)
        {
            Program.Logger.Debug("Starting CK3 log search...");
            /*---------------------------------------------
             * ::::::::::::::::Army Ratio::::::::::::::::::
             ---------------------------------------------*/

            //Get Army Ratio in log file...
            ArmyProportions.SetRatio(ModOptions.GetBattleScale());
            Program.Logger.Debug($"Battle scale set to: {ModOptions.GetBattleScale()}");

            /*---------------------------------------------
             * :::::::::::::::::::General Data:::::::::::::::
             ---------------------------------------------*/

            IdentifyBattleType(log);

            DateSearch(log);
            BattleNameSearch(log);

            if (twbattle.BattleState.IsSiegeBattle)
            {
                SearchSiegeData(log);
            }

            /*---------------------------------------------
             * :::::::::::::::::Modifiers::::::::::::::::::
             ---------------------------------------------*/
            var modifiers_texts = GetModifiersText(log);
            CK3LogData.LeftSide.SetModifiers(new Modifiers(modifiers_texts.left));
            CK3LogData.RightSide.SetModifiers(new Modifiers(modifiers_texts.right));
            Program.Logger.Debug("Modifiers searched and set for both sides.");


            /*---------------------------------------------
             * ::::::::::::::Player Character::::::::::::::
             ---------------------------------------------*/
            string player_culture_id = RxMatch(log, @"PlayerCharacter_Culture:\s*(.+)").Groups[1].Value.Trim();
            string playerID = RxMatch(log, @"PlayerCharacter_ID:\s*(.+)").Groups[1].Value.Trim();
            Player_Character = new PlayerChar(playerID, player_culture_id);
            Program.Logger.Debug($"Player character: ID={playerID}, CultureID={player_culture_id}");

            /*---------------------------------------------
             * ::::::::::::::Main Participants::::::::::::::
             ---------------------------------------------*/
            string left_side_mainparticipant_id = RxMatch(log, @"LeftSide_Owner_ID:\s*(\d*)").Groups[1].Value.Trim();
            string left_side_mainparticipant_culture_id = RxMatch(log, @"LeftSide_Owner_Culture:\s*(\d*)").Groups[1].Value.Trim();

            string right_side_mainparticipant_id = RxMatch(log, @"RightSide_Owner_ID:\s*(\d*)").Groups[1].Value.Trim();
            string right_side_mainparticipant_culture_id = RxMatch(log, @"RightSide_Owner_Culture:\s*(\d*)").Groups[1].Value.Trim();

            /*---------------------------------------------
             * ::::::::::::Commanders ID's:::::::::::::::::
             ---------------------------------------------*/

            //Search player ID
            string left_side_commander_id = RxMatch(log, @"LeftSide_ID:\s*(\d*)").Groups[1].Value.Trim();
            string left_side_commander_culture_id = "";
            if (twbattle.BattleState.IsSiegeBattle)
            {
                left_side_commander_culture_id = RxMatch(log, @"LeftSide_Commander_Culture:.*ONCLICK:CULTURE[,]*(\d*)").Groups[1].Value.Trim();
            }
            else
            {
                left_side_commander_culture_id = RxMatch(log, @"LeftSide_Commander_Culture:\s*(\d*)").Groups[1].Value.Trim();
            }

            //Search enemy ID
            string right_side_commander_id = RxMatch(log, @"RightSide_ID:\s*(\d*)").Groups[1].Value.Trim();
            string right_side_commander_culture_id = RxMatch(log, @"RightSide_Commander_Culture:\s*(\d*)").Groups[1].Value.Trim();

            // --- Consolidated Fallback & Correction Logic ---
            // Left Side
            if (string.IsNullOrEmpty(left_side_commander_id) || left_side_commander_id == "4294967295")
            {
                Program.Logger.Debug("Left side commander ID is missing or invalid. Using owner ID as fallback.");
                left_side_commander_id = left_side_mainparticipant_id;
                left_side_commander_culture_id = left_side_mainparticipant_culture_id;
            }
            else if (left_side_mainparticipant_id == "4294967295")
            {
                Program.Logger.Debug("Left side owner ID is invalid. Using commander ID as fallback.");
                left_side_mainparticipant_id = left_side_commander_id;
                left_side_mainparticipant_culture_id = left_side_commander_culture_id;
            }

            // Right Side
            if (string.IsNullOrEmpty(right_side_commander_id) || right_side_commander_id == "4294967295")
            {
                Program.Logger.Debug("Right side commander ID is missing or invalid. Using owner ID as fallback.");
                right_side_commander_id = right_side_mainparticipant_id;
                right_side_commander_culture_id = right_side_mainparticipant_culture_id;
            }
            else if (right_side_mainparticipant_id == "4294967295")
            {
                Program.Logger.Debug("Right side owner ID is invalid. Using commander ID as fallback.");
                right_side_mainparticipant_id = right_side_commander_id;
                right_side_mainparticipant_culture_id = right_side_commander_culture_id;
            }
            // --- End Consolidated Logic ---

            CK3LogData.LeftSide.SetMainParticipant((left_side_mainparticipant_id, left_side_mainparticipant_culture_id));
            Program.Logger.Debug($"Left side main participant: ID={left_side_mainparticipant_id}, CultureID={left_side_mainparticipant_culture_id}");

            CK3LogData.RightSide.SetMainParticipant((right_side_mainparticipant_id, right_side_mainparticipant_culture_id));
            Program.Logger.Debug($"Right side main participant: ID={right_side_mainparticipant_id}, CultureID={right_side_mainparticipant_culture_id}");

            Program.Logger.Debug($"Left side commander: ID={left_side_commander_id}, CultureID={left_side_commander_culture_id}");

            Program.Logger.Debug($"Right side commander: ID={right_side_commander_id}, CultureID={right_side_commander_culture_id}");

            /*---------------------------------------------
             * :::::::::::::::::Terrain::::::::::::::::::::
             ---------------------------------------------*/
            SearchForProvinceID(log);

            TerrainSearch(log);

            UniqueMapsSearch(log);


            /*---------------------------------------------
             * ::::::::::::::Left-Side-Army:::::::::::::::::::
             ---------------------------------------------*/

            // Phase 2 (task 2.5): marker-anchored slicing instead of a lazy [\s\S]*?
            // regex over the whole log. SliceBetween returns the identical substring
            // (text between the markers, markers excluded; empty when a marker is
            // missing, same as a failed match) without re-scanning every position.
            string PlayerArmy = SliceBetween(log, "---------Left-Side-Army---------", "---------Right-Side-Army---------");

            /*---------------------------------------------
             * ::::::::::Player Commander System:::::::::::
             ---------------------------------------------*/

            CommanderSearch(log, PlayerArmy, DataSearchSides.LeftSide, left_side_commander_id, left_side_commander_culture_id);

            /*---------------------------------------------
             * :::::::::::Player Knight System:::::::::::::
             ---------------------------------------------*/

            KnightsSearch(PlayerArmy, DataSearchSides.LeftSide);


            /*---------------------------------------------
             * ::::::::::::::::Right-Side-Army::::::::::::::::::
             ---------------------------------------------*/

            // Phase 2 (task 2.5): same anchored slicing for the enemy army section.
            string EnemyArmy = SliceBetween(log, "---------Right-Side-Army---------", "---------Completed---------");

            /*---------------------------------------------
             * ::::::::::Enemy Commander System:::::::::::
             ---------------------------------------------*/

            CommanderSearch(log, EnemyArmy, DataSearchSides.RightSide, right_side_commander_id, right_side_commander_culture_id);

            /*---------------------------------------------
             * :::::::::::Enemy Knight System:::::::::::::
             ---------------------------------------------*/

            KnightsSearch(EnemyArmy, DataSearchSides.RightSide);

            // CC-171 Phase 7: detect the ambusher from the parsed advantage modifiers.
            IdentifyAmbushSide();

            RealmsNamesSearch(log);
            Program.Logger.Debug("Finished CK3 log search.");
        }

        private static void BattleNameSearch(string log)
        {
            string battle_name = RxMatch(log, @"BattleName:(?<BattleName>.+)\n").Groups["BattleName"].Value.Trim();

            // If it's a siege battle, the name might contain extra GUI metadata from GetName.
            if (twbattle.BattleState.IsSiegeBattle && battle_name.Contains("ONCLICK:PROVINCE"))
            {
                Program.Logger.Debug($"Original siege battle name: '{battle_name}'");

                // New simplified replacement logic
                battle_name = RxReplace(battle_name, @"ONCLICK:.*?( L |L;)", " ");

                // First, truncate at the first exclamation mark
                int exclamationIndex = battle_name.IndexOf('!');
                if (exclamationIndex >= 0)
                {
                    battle_name = battle_name.Substring(0, exclamationIndex);
                }

                // Second, remove any trailing non-letter, non-whitespace, non-hyphen characters
                battle_name = RxReplace(battle_name, @"[^\p{L}\s-]*$", "").Trim();

                // Existing cleanup logic for multiple spaces
                battle_name = RxReplace(battle_name, @"\s{2,}", " ").Trim();

                Program.Logger.Debug($"Cleaned siege battle name: '{battle_name}'");
            }

            BattleDetails.SetBattleName(battle_name);
            Program.Logger.Debug($"Battle name set to: {battle_name}");
        }

        static void DateSearch(string log)
        {
            if (Date.Year != 0)
            {
                Program.Logger.Debug($"Date already set to {Date.Year}.{Date.Month}.{Date.Day}. Skipping date parsing from log.");
                string season = Date.GetSeason();
                Weather.SetSeason(season);
                Program.Logger.Debug($"Season set to: {season}");
                return;
            }

            string month;
            string year;
            try
            {
                month = RxMatch(log, @"DateMonth:\s*(\d+)").Groups[1].Value;
                year = RxMatch(log, @"DateYear:\s*(\d+)").Groups[1].Value;
                Date.Month = Int32.Parse(month);
                Date.Year = Int32.Parse(year);
                Date.Day = 1; // Day is not available in the log, default to 1
                Program.Logger.Debug($"Date searched from log: Year={year}, Month={month}, Day=1");

                string season = Date.GetSeason();
                Weather.SetSeason(season);
                Program.Logger.Debug($"Season set to: {season}");
            }
            catch
            {
                Date.Month = 1;
                Date.Year = 1300;
                Date.Day = 1;
                Weather.SetSeason("random");
                Program.Logger.Debug($"Failed to parse date from log. Defaulting to {Date.Year}.{Date.Month}.{Date.Day} and random season.");
            }

        }


        public static (string left, string right) GetModifiersText(string log)
        {
            string left_side_advantages = "";
            string right_side_advantages = "";

            using (StringReader stringReader = new StringReader(log))
            {
                bool searchStarted = false;
                bool leftReadStart = false;
                bool rightReadStart = false;

                string? line;
                while ((line = stringReader.ReadLine()) != null)
                {
                    if (!searchStarted && line == "---------Modifiers---------")
                    {
                        searchStarted = true;
                    }
                    else if (searchStarted)
                    {
                        if (line.StartsWith("Keyword:"))
                        {
                            break;
                        }

                        if (!leftReadStart && line == "")
                        {
                            leftReadStart = true;
                        }
                        else if (leftReadStart && line == "")
                        {
                            leftReadStart = false;
                            rightReadStart = true;
                            continue;
                        }
                        else if (leftReadStart)
                        {
                            left_side_advantages += line;
                        }
                        else if (rightReadStart)
                        {
                            right_side_advantages += line;
                        }


                    }
                }
            }

            return (left_side_advantages, right_side_advantages);
        }
        [SupportedOSPlatform("windows")]
        static void TerrainSearch(string log)
        {
            TerrainGenerator.TerrainType = SearchForTerrain(log);
            Program.Logger.Debug($"Terrain type found: {TerrainGenerator.TerrainType}");
            Weather.SetWinterSeverity(SearchForWinter(log));
        }
        static void CommanderSearch(string log, string army_data, DataSearchSides side, string id, string culture_id)
        {
            string name = "";
            int martial = 0;
            int prowess = 0;
            int rank = 0;


            Match martial_match = RxMatch(army_data, @"(?:positive_value|zero_value|negative_value)\s+(\d+)");
            if (martial_match.Success)
            {
                string martial_str = martial_match.Groups[1].Value;
                martial = Int32.Parse(martial_str);
            }
            else
            {
                martial = 0;
            }


            string pattern = @"";
            if (side is DataSearchSides.LeftSide)
            {
                pattern = @"LeftSide_Prowess:(?<Num>\d+)";
                rank = Int32.Parse(RxMatch(log, @"LeftSide_Rank:(?<Name>.+)").Groups["Name"].Value);
                name = RxMatch(log, @"LeftSide_Name:(?<Name>.+)").Groups["Name"].Value;
            }
            else if (side is DataSearchSides.RightSide)
            {
                pattern = @"RightSide_Prowess:(?<Num>\d+)";
                rank = Int32.Parse(RxMatch(log, @"RightSide_Rank:(?<Name>.+)").Groups["Name"].Value);
                name = RxMatch(log, @"RightSide_Name:(?<Name>.+)").Groups["Name"].Value;
            }

            Match prowess_match = RxMatch(army_data, pattern);
            if (prowess_match.Success)
            {
                string prowess_str = prowess_match.Groups["Num"].Value;
                prowess = Int32.Parse(prowess_str);
            }
            else
            {
                prowess = 0;
            }




            if (side is DataSearchSides.LeftSide)
            {
                CK3LogData.LeftSide.SetCommander((name, id, prowess, martial, rank, culture_id));
            }
            else if (side is DataSearchSides.RightSide)
            {
                CK3LogData.RightSide.SetCommander((name, id, prowess, martial, rank, culture_id));
            }

        }
        static void RealmsNamesSearch(string log)
        {
            if (twbattle.BattleState.IsSiegeBattle)
            {
                // New, specific logic for siege battles
                string text = RxMatch(log, @"([\s\S]*?)---------Left-Side-Army---------").Groups[1].Value;
                MatchCollection found_armies = RxMatches(text, @"TOOLTIP:LANDED_TITLE.+L (.+)");

                if (found_armies.Count >= 2)
                {
                    string player_army = found_armies[0].Groups[1].Value;
                    string enemy_army = found_armies[1].Groups[1].Value;

                    // Clean the names
                    player_army = RxReplace(player_army, @"(\s*!)+$", "").Trim();
                    enemy_army = RxReplace(enemy_army, @"(\s*!)+$", "").Trim();

                    CK3LogData.LeftSide.SetRealmName(player_army);
                    CK3LogData.RightSide.SetRealmName(enemy_army);
                    Program.Logger.Debug($"Left side realm name (siege): {player_army}");
                    Program.Logger.Debug($"Right side realm name (siege): {enemy_army}");
                }
                else
                {
                    Program.Logger.Debug("WARNING: Could not find enough realm names for siege battle.");
                }
            }
            else
            {
                // Original logic for field battles, with minor improvements
                string text = RxMatch(log, "(Log[\\s\\S]*?)---------Left-Side-Army---------[\\s\\S]*?").Groups[1].Value;
                MatchCollection found_armies = RxMatches(text, "L (.+)");

                if (found_armies.Count >= 2) // Corrected condition
                {
                    string player_army = found_armies[0].Groups[1].Value;
                    string enemy_army = found_armies[1].Groups[1].Value;

                    // Clean the names
                    player_army = RxReplace(player_army, @"(\s*!)+$", "").Trim();
                    enemy_army = RxReplace(enemy_army, @"(\s*!)+$", "").Trim();

                    CK3LogData.LeftSide.SetRealmName(player_army);
                    CK3LogData.RightSide.SetRealmName(enemy_army);
                    Program.Logger.Debug($"Left side realm name (field): {player_army}");
                    Program.Logger.Debug($"Right side realm name (field): {enemy_army}");
                }
                else
                {
                    Program.Logger.Debug("WARNING: Could not find enough realm names for field battle.");
                }
            }
        }



        static void KnightsSearch(string army_data, DataSearchSides side)
        {
            string Knights = RxMatch(army_data, @"(?<Knights>ONCLICK:CHARACTER[\s\S]*?)\z[\s\S]*?").Groups["Knights"].Value;
            MatchCollection knights_text_data = RxMatches(Knights, @"ONCLICK:CHARACTER(?<ID>\d+).+ (?<Prowess>\d+)");

            List<(string id, string prowess, string name, int effectiveness)> data = new List<(string id, string prowess, string name, int effectiveness)>();
            string names = Knights;
            names = names.Replace("high", "");
            string[] names_arr = new string[knights_text_data.Count];
            int count = 0;
            foreach (Match knight in RxMatches(names, @"L  (.+): "))
            {
                string name = knight.Groups[1].Value;
                name = RxReplace(name, @"\s+", " ");
                names_arr[count] = name;
                count++;
            }

            MatchCollection knight_effectiveness = RxMatches(Knights, @"(?<Effectiveness>\d+)%");
            int effectiveness = 0;
            foreach (Match effect in knight_effectiveness)
            {
                int value = Int32.Parse(effect.Groups["Effectiveness"].Value);
                effectiveness += value;
            }

            for (int i = 0; i < knights_text_data.Count; i++)
            {
                var knight = knights_text_data[i];
                data.Add((knight.Groups["ID"].Value, knight.Groups["Prowess"].Value, names_arr[i], effectiveness));
            }




            if (side == DataSearchSides.LeftSide)
            {
                CK3LogData.LeftSide.SetKnights(data);
            }
            else if (side == DataSearchSides.RightSide)
            {
                CK3LogData.RightSide.SetKnights(data);
            }

        }


        static void UniqueMapsSearch(string log)
        {
            Match match = RxMatch(log, @"SpecialBuilding:(.+)");
            if (match.Success)
            {
                string building_key = match.Groups[1].Value;
                UniqueMaps.ReadSpecialBuilding(building_key);
            }
        }

        [SupportedOSPlatform("windows")]
        static string SearchForTerrain(string content)
        {
            string terrain_data = RxMatch(content, "---------Completed---------([\\s\\S]*?)LeftSide_ID").Groups[1].Value;
            terrain_data = HomePage.RemoveASCII(terrain_data);

            string region_data = RxMatch(terrain_data, @"Region:(.+)").Groups[1].Value;
            TerrainGenerator.SetRegion(region_data);

            string terrain = RxMatch(terrain_data, @"TOOLTIP:TERRAIN,?(?<terrain>\w+)\s+L;?").Groups["terrain"].Value;
            return terrain;
        }

        public static void ClearLogFile()
        {
            Program.Logger.Debug($"Clearing CK3 log file at: {LogPath}");
            if (!File.Exists(LogPath)) File.Create(LogPath)?.Close(); // Close the created file stream immediately

            using (var fileStream = new FileStream(LogPath, FileMode.Truncate))
            {
                // Truncate the file, effectively clearing its contents
                fileStream.Close();
            }


        }


        static string SearchForWinter(string content)
        {
            string terrain_data = RxMatch(content, "---------Completed---------([\\s\\S]*?)LeftSide_ID").Groups[1].Value;

            string[] AllWinter = new string[] {"Mild", "Normal", "Harsh" ,
                                              "suave", "normal", "duro" ,
                                              "Hiver doux", "Hiver normal", "Hiver rude",
                                              "Milde", "Normale", "Raue",
                                              "Мягкие", "Обычные", "Суровые",
                                              "温暖的", "普通的", "严酷的",
                                              "穏やかな", "普通の", "厳しい",
                                              "온후한", "평범한", "가혹한",
                                              "łagodna", "zwyczajna", "surowa"
             };


            for (int i = 0; i < AllWinter.Length; i++)
            {
                Match hasFound = RxMatch(terrain_data, $"{AllWinter[i]}");

                if (hasFound.Success)
                {
                    string winter = hasFound.Value;
                    return winter;
                }
            }

            return string.Empty;

        }

        static void SearchForProvinceID(string log)
        {
            string provinceID = "not found"; // Default value
            string provinceName = ""; // Default to empty
            try
            {
                // Extract the entire line containing "ProvinceID:"
                string provinceIDLine = RxMatch(log, @"ProvinceID:(.+)\n").Groups[1].Value.Trim();

                if (provinceIDLine.Contains("ONCLICK:PROVINCE"))
                {
                    // Complex format (siege battle)
                    Match match = RxMatch(provinceIDLine, @"ONCLICK:PROVINCE[,]*(\d+)");
                    if (match.Success)
                    {
                        provinceID = match.Groups[1].Value;
                        Program.Logger.Debug($"Province ID found (complex format): {provinceID}");
                    }
                    else
                    {
                        Program.Logger.Debug($"Province ID line contains 'ONCLICK:PROVINCE,' but could not parse ID from: '{provinceIDLine}'");
                    }

                    // New logic to parse the province name as suggested
                    Match nameMatch = RxMatch(provinceIDLine, @"\s*L[;]*\s*(.*)");
                    if (nameMatch.Success)
                    {
                        provinceName = nameMatch.Groups[1].Value;
                        // First, truncate at the first exclamation mark
                        int exclamationIndex = provinceName.IndexOf('!');
                        if (exclamationIndex >= 0)
                        {
                            provinceName = provinceName.Substring(0, exclamationIndex);
                        }
                        // Second, remove any trailing non-letter, non-whitespace, non-hyphen characters
                        provinceName = RxReplace(provinceName, @".*\d+\s*L[;\s]+", "").Trim();
                        Program.Logger.Debug($"Province Name found and cleaned (complex format): '{provinceName}'");
                    }
                    else
                    {
                        Program.Logger.Debug($"Could not parse Province Name from: '{provinceIDLine}'");
                    }
                }
                else
                {
                    // Simple format (field battle)
                    provinceID = provinceIDLine;
                    // For field battles, we don't have the name in this line, so provinceName remains empty.
                    // This is acceptable because we only need the name for siege battles.
                    Program.Logger.Debug($"Province ID found (simple format): {provinceID}");
                }
            }
            catch (Exception ex)
            {
                Program.Logger.Debug($"Error searching for Province ID: {ex.Message}. Defaulting to '{provinceID}'.");
            }

            BattleResult.ProvinceID = provinceID;
            BattleResult.ProvinceName = provinceName; // Store the parsed name
        }


        public static void FindSiegeCombatID()
        {
            // 1. Initial Check
            if (!twbattle.BattleState.IsSiegeBattle || string.IsNullOrEmpty(BattleResult.ProvinceID))
            {
                Program.Logger.Debug("Skipping FindSiegeCombatID: Not a siege battle or ProvinceID is empty.");
                return;
            }

            Program.Logger.Debug($"Starting FindSiegeCombatID for province: {BattleResult.ProvinceID}");

            try
            {
                string siegesPath = Writter.DataFilesPaths.Sieges_Path();
                string? siegeId = null;

                // 2. Find Siege ID and Progress from Sieges.txt
                Program.Logger.Debug($"Searching for siege ID and progress in {siegesPath} for province {BattleResult.ProvinceID}");
                using (StreamReader sr = new StreamReader(siegesPath))
                {
                    string? currentBlockId = null;
                    string? line;
                    while ((line = sr.ReadLine()) != null)
                    {
                        Match idMatch = RxMatch(line, @"\t\t(\d+)={");
                        if (idMatch.Success)
                        {
                            currentBlockId = idMatch.Groups[1].Value;
                        }
                        else if (line.Trim() == $"province={BattleResult.ProvinceID}" && currentBlockId != null)
                        {
                            siegeId = currentBlockId;
                            Program.Logger.Debug($"Found siege ID '{siegeId}' for province {BattleResult.ProvinceID}.");

                            // Read siege progress from the same block
                            while ((line = sr.ReadLine()) != null)
                            {
                                if (line.Trim().StartsWith("progress="))
                                {
                                    string progressValueStr = RxMatch(line, @"progress=([\d\.]+)").Groups[1].Value;
                                    if (double.TryParse(progressValueStr, NumberStyles.Any, CultureInfo.InvariantCulture, out double parsedProgress))
                                    {
                                        twbattle.Sieges.SetSiegeProgress(parsedProgress);
                                        Program.Logger.Debug($"Found siege progress: {parsedProgress}");
                                    }
                                    else
                                    {
                                        Program.Logger.Debug($"Warning: Could not parse siege progress from line: '{line}'");
                                    }
                                    break; // Exit the inner while loop after finding progress
                                }
                                if (line.Trim() == "}") // Stop if we reach the end of the block
                                {
                                    break;
                                }
                            }
                            break; // Exit the outer while loop once the correct province is found
                        }
                    }
                }

                if (string.IsNullOrEmpty(siegeId))
                {
                    Program.Logger.Debug($"Could not find siege ID for province {BattleResult.ProvinceID} in Sieges.txt.");
                    return;
                }

                // 3. Set BattleResult SiegeID. Do NOT set CombatID or search Combats.txt for sieges.
                BattleResult.SiegeID = siegeId;
                Program.Logger.Debug($"Set BattleResult.SiegeID to '{siegeId}'. No combat block is searched for sieges.");
            }
            catch (Exception ex)
            {
                Program.Logger.Debug($"Error in FindSiegeCombatID: {ex.Message}");
                BattleResult.SiegeID = null;
                BattleResult.CombatID = null;
                BattleResult.Player_Combat = null;
            }
        }
    }
}

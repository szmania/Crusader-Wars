using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using System.Runtime.Versioning;
using CrusaderWars.armies;
using CrusaderWars.client;
using CrusaderWars.data.save_file;
using CrusaderWars.locs;
using CrusaderWars.sieges;
using CrusaderWars.terrain;
using CrusaderWars.twbattle;
using CrusaderWars.unit_mapper;
using static CrusaderWars.terrain.Lands;
using System.Text;
using CrusaderWars.data.battle_results;
using CrusaderWars.games;


namespace CrusaderWars
{
    public static class BattleFile
    {
        private static bool PlayerIsSiegeDefender { get; set; }
        private static string GameMap = (UnitMappers_BETA.ResolvedBattleGameType == "rome_2" ? "Terrain/battles/main_rome_map/" : "Terrain/battles/main_attila_map/");
        public static string? Unit_Script_Name { get; set; }

        //Get User Path
        // Resolved lazily via ResolveBattleTemplatePath() instead of an eager initializer:
        // the template lives in a subfolder of the game-specific battle-files 'script' folder that may not exist
        // relative to the current working directory, and a throwing field initializer only
        // surfaces as an opaque TypeInitializationException.
        static readonly string battlePath = ResolveBattleTemplatePath();

        // ------------------------------------------------------------------
        // Phase 2 (task 2.2): buffered battle-file writer. The battle XML is
        // accumulated in memory and flushed to disk in ONE write per battle
        // instead of one File.AppendAllText open/close cycle per unit/section
        // (hundreds of cycles for large battles).
        // ponytail: a single StringBuilder buffer is safe because battle file
        // generation is strictly sequential (one battle at a time); if battle
        // files are ever written concurrently, switch to a lock + StreamWriter.
        // ------------------------------------------------------------------
        static readonly StringBuilder _battleBuffer = new StringBuilder(capacity: 256 * 1024);

        /// <summary>Appends text to the in-memory battle file buffer.</summary>
        private static void AppendBattle(string text)
        {
            _battleBuffer.Append(text);
        }

        /// <summary>Flushes the buffered battle XML to disk in a single write.</summary>
        private static void FlushBattleBuffer()
        {
            if (_battleBuffer.Length == 0) return;
            File.WriteAllText(battlePath, _battleBuffer.ToString());
            _battleBuffer.Clear();
            Program.Logger.Debug("Battle file buffer flushed to disk.");
        }

        /// <summary>Drops buffered battle XML without writing (error paths).</summary>
        internal static void DiscardBattleBuffer()
        {
            _battleBuffer.Clear();
        }


        private static string ResolveBattleTemplatePath()
        {
            const string templateName = "tut_battle.xml";
            var searchRoots = new List<string>();
            string battleFilesDirName = UnitMappers_BETA.BattleFilesDirName;

            // 1 & 2: current working directory and the executable's directory
            searchRoots.Add(Path.Combine(Directory.GetCurrentDirectory(), "data", battleFilesDirName, "script"));
            searchRoots.Add(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "data", battleFilesDirName, "script"));

            // 3: walk up from each base (max 4 parent levels) — covers running the exe
            // from bin\Debug\... with the data folder at a repo/parent root.
            foreach (var basePath in searchRoots.ToList())
            {
                var dir = new DirectoryInfo(basePath);
                for (int i = 0; i < 4 && dir.Parent != null; i++)
                {
                    dir = dir.Parent;
                    searchRoots.Add(Path.Combine(dir.FullName, "data", battleFilesDirName, "script"));
                }
            }

            foreach (var candidate in searchRoots.Distinct(StringComparer.OrdinalIgnoreCase))
            {
                if (!Directory.Exists(candidate)) continue;
                try
                {
                    string? match = Directory.GetFiles(candidate, templateName, SearchOption.AllDirectories).FirstOrDefault();
                    if (match != null)
                    {
                        Program.Logger.Debug($"Battle template resolved: {match}");
                        return match;
                    }
                }
                catch (Exception ex)
                {
                    Program.Logger.Debug($"Could not search '{candidate}' for '{templateName}': {ex.Message}");
                }
            }

            string searched = string.Join(", ", searchRoots.Distinct(StringComparer.OrdinalIgnoreCase));
            Program.Logger.Debug($"ERROR: Battle template '{templateName}' not found. Searched: {searched}");
            throw new FileNotFoundException(
                $"Battle template '{templateName}' was not found. The application data folder is incomplete. " +
                $"Expected under 'data\\{battleFilesDirName}\\script'. Copy the full 'data' folder from your Crusader Conflicts " +
                $"installation or release package into the application folder. Directories searched: {searched}");
        }

        public static void ClearFile()
        {
            // Phase 2: drop stale in-memory battle XML so a failed attempt cannot leak into the next battle.
            DiscardBattleBuffer();


            bool isCreated = false;
            if (isCreated == false)
            {
                using (FileStream logFile = File.Open(battlePath, FileMode.Create, FileAccess.Write, FileShare.ReadWrite))
                {
                    //File.Create(path_log);
                    isCreated = true;
                }

            }
        }

        public static void SetArmiesSides(List<Army> attacker_armies, List<Army> defender_armies)
        {
            if (twbattle.BattleState.IsSiegeBattle)
            {
                // New logic for siege battles
                string player_character_id = DataSearch.Player_Character.GetID();

                bool playerIsOnLeftSide = CK3LogData.LeftSide.GetMainParticipant().id == player_character_id ||
                                          CK3LogData.LeftSide.GetCommander().id == player_character_id ||
                                          CK3LogData.LeftSide.CheckIfHasKnight(player_character_id);

                bool playerIsOnRightSide = CK3LogData.RightSide.GetMainParticipant().id == player_character_id ||
                                           CK3LogData.RightSide.GetCommander().id == player_character_id ||
                                           CK3LogData.RightSide.CheckIfHasKnight(player_character_id);

                bool playerIsDefender;

                if (playerIsOnLeftSide)
                {
                    playerIsDefender = false; // Player is on the left side, thus attacking
                    Program.Logger.Debug("Siege battle: Player identified on LeftSide (Attacker).");
                }
                else if (playerIsOnRightSide)
                {
                    playerIsDefender = true; // Player is on the right side, thus defending
                    Program.Logger.Debug("Siege battle: Player identified on RightSide (Defender).");
                }
                else
                {
                    // Fallback: If player character is not explicitly found on either side,
                    // assume they are defending if their army is not among the attackers.
                    playerIsDefender = !attacker_armies.Any(army => army.Owner != null && army.Owner.GetID() == player_character_id);
                    Program.Logger.Debug($"Siege battle: Player side not explicitly found in log. Using fallback: playerIsDefender = {playerIsDefender}.");
                }

                PlayerIsSiegeDefender = playerIsDefender; // Store the player's role for siege battles

                if (playerIsDefender)
                {
                    Program.Logger.Debug("Siege battle: Player is defending. Assigning defender_armies as player side, attacker_armies as enemy side.");
                    foreach (var army in defender_armies) { army.IsPlayer(true); }
                    foreach (var army in attacker_armies) { army.IsEnemy(true); }
                }
                else
                {
                    Program.Logger.Debug("Siege battle: Player is attacking. Assigning attacker_armies as player side, defender_armies as enemy side.");
                    foreach (var army in attacker_armies) { army.IsPlayer(true); }
                    foreach (var army in defender_armies) { army.IsEnemy(true); }
                }
            }
            else
            {
                PlayerIsSiegeDefender = false; // Reset for non-siege battles
                // Original logic for field battles
                string player_commander_id = CK3LogData.LeftSide.GetCommander().id;

                bool isPlayerTheAttacker = attacker_armies.Any(army => army.CommanderID == player_commander_id);

                if (isPlayerTheAttacker)
                {
                    // Player is attacker, enemy is defender
                    foreach (var army in attacker_armies) { army.IsPlayer(true); }
                    foreach (var army in defender_armies) { army.IsEnemy(true); }
                }
                else
                {
                    // Player is defender, enemy is attacker
                    foreach (var army in attacker_armies) { army.IsEnemy(true); }
                    foreach (var army in defender_armies) { army.IsPlayer(true); } // Corrected line
                }
            }

            foreach (var army in attacker_armies.Concat(defender_armies))
            {
                if (army.Units == null) continue;
                bool isPlayerArmy = army.IsPlayer();
                foreach (var unit in army.Units)
                {
                    unit.SetIsPlayer(isPlayerArmy);
                }
            }
        }

        [SupportedOSPlatform("windows")]
        static void AllControledArmies(List<Army> temp_attacker_armies, List<Army> temp_defender_armies, Army player_army, Army enemy_main_army, int total_soldiers, (string X, string Y, string[] attPositions, string[] defPositions) battleMap, Dictionary<string, int> siegeEngines)
        {
            //----------------------------------------------
            //  Merge armies until there are only one
            //----------------------------------------------
            ArmiesControl.MergeIntoOneArmy(temp_attacker_armies);
            if (!twbattle.BattleState.IsSiegeBattle)
            {
                ArmiesControl.MergeIntoOneArmy(temp_defender_armies);
            }
            else
            {
                ArmiesControl.MergeSiegeDefendersForCombinedArmyTag(temp_defender_armies);
            }

            // WRITE DECLARATIONS
            DeclarationsFile.CreateAlliances(temp_attacker_armies, temp_defender_armies);

            //Write essential data
            OpenBattle();
            //Write essential data
            OpenPlayerAlliance();


            if (player_army.CombatSide == "attacker")
            {
                //#### WRITE HUMAN PLAYER ARMY
                WriteArmy(temp_attacker_armies[0], total_soldiers, temp_attacker_armies[0].IsReinforcementArmy(), "stark", siegeEngines);
            }
            else if (player_army.CombatSide == "defender")
            {
                foreach (var army in temp_defender_armies)
                {
                    WriteArmy(army, total_soldiers, army.IsReinforcementArmy(), "stark", siegeEngines);
                }
            }

            //Write essential data
            SetVictoryCondition(player_army);
            //Write essential data
            CloseAlliance();
            //Write essential data
            OpenEnemyAlliance();

            if (enemy_main_army.CombatSide == "attacker")
            {
                //#### WRITE HUMAN PLAYER ARMY
                WriteArmy(temp_attacker_armies[0], total_soldiers, temp_attacker_armies[0].IsReinforcementArmy(), "bolton", siegeEngines);
            }
            else if (enemy_main_army.CombatSide == "defender")
            {
                foreach (var army in temp_defender_armies)
                {
                    WriteArmy(army, total_soldiers, army.IsReinforcementArmy(), "bolton", siegeEngines);
                }
            }

            //Write essential data
            SetVictoryCondition(enemy_main_army);
            //Write essential data
            CloseAlliance();
            //Write battle description
            SetBattleDescription(player_army, total_soldiers);
            //Write battle map
            SetBattleTerrain(battleMap.X, battleMap.Y, Weather.GetWeather(), GameMap);
            //Write essential data
            CloseBattle();
        }

        [SupportedOSPlatform("windows")]
        [SupportedOSPlatform("windows")]
        static void FriendliesOnlyArmies(List<Army> temp_attacker_armies, List<Army> temp_defender_armies, Army player_main_army, Army enemy_main_army, int total_soldiers, (string X, string Y, string[] attPositions, string[] defPositions) battleMap, Dictionary<string, int> siegeEngines)
        {
            Program.Logger.Debug("--- Starting FriendliesOnlyArmies setup ---");
            Program.Logger.Debug($"Initial armies: {temp_attacker_armies.Count} attackers, {temp_defender_armies.Count} defenders.");
            Program.Logger.Debug($"Player main army: {player_main_army.ID}, Enemy main army: {enemy_main_army.ID}");

            //----------------------------------------------
            //  Merge friendly armies to main army
            //----------------------------------------------
            bool isUserAlly = false; Army? userAlliedArmy = null;
            if (player_main_army.Owner?.GetID() == DataSearch.Player_Character?.GetID())
            {
                Program.Logger.Debug("Player character is the main commander of their side.");
                isUserAlly = false;
                if (player_main_army.CombatSide == "attacker")
                {
                    Program.Logger.Debug($"Merging friendly attacker armies into player's main army ({player_main_army.ID}).");
                    player_main_army = ArmiesControl.MergeFriendlies(temp_attacker_armies, player_main_army);
                }
                else if (player_main_army.CombatSide == "defender")
                {
                    Program.Logger.Debug($"Merging friendly defender armies into player's main army ({player_main_army.ID}).");
                    player_main_army = ArmiesControl.MergeFriendlies(temp_defender_armies, player_main_army);
                }
            }
            else // Player character is an ally, not the main commander
            {
                Program.Logger.Debug("Player character is an ally, not the main commander. Prompting user to change 'Armies Control' setting.");

                string message = "To control your army as an ally, the 'Armies Control' setting must be 'All Controlled'.\n\n" +
                                 "Do you want to change it automatically and proceed with the battle?";
                string title = "Crusader Conflicts: Ally Army Control";
                DialogResult result = MessageBox.Show(message, title, MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button1, MessageBoxOptions.DefaultDesktopOnly);

                if (result == DialogResult.Yes)
                {
                    Program.Logger.Debug("User agreed to change 'Armies Control' to 'All Controlled'.");
                    // Update the setting programmatically
                    Options.SetArmiesControl(ModOptions.ArmiesSetup.All_Controled);
                    Program.Logger.Debug($"'Armies Control' setting updated to: {ModOptions.SeparateArmies()}");

                    // Now call AllControledArmies and return
                    AllControledArmies(temp_attacker_armies, temp_defender_armies, player_main_army!, enemy_main_army!, total_soldiers, battleMap, siegeEngines);
                    return; // Exit FriendliesOnlyArmies after calling AllControledArmies
                }
                else // User clicked No
                {
                    Program.Logger.Debug("User declined to change 'Armies Control' setting. Aborting battle generation.");
                    MessageBox.Show(CrusaderWars.client.LocalizationService.GetString("UM_NoPlayerArmy"), CrusaderWars.client.LocalizationService.GetString("UM_NoPlayerArmyTitle"),
                    MessageBoxButtons.OK, MessageBoxIcon.Error, MessageBoxDefaultButton.Button1, MessageBoxOptions.DefaultDesktopOnly);
                    throw new Exception("Battle aborted: Player declined to change 'Armies Control' setting.");
                }
            }

            if (enemy_main_army.CombatSide == "attacker")
            {
                Program.Logger.Debug($"Merging friendly attacker armies into enemy's main army ({enemy_main_army.ID}).");
                enemy_main_army = ArmiesControl.MergeFriendlies(temp_attacker_armies, enemy_main_army);
            }
            else if (enemy_main_army.CombatSide == "defender")
            {
                Program.Logger.Debug($"Merging friendly defender armies into enemy's main army ({enemy_main_army.ID}).");
                enemy_main_army = ArmiesControl.MergeFriendlies(temp_defender_armies, enemy_main_army);
            }

            if (twbattle.BattleState.IsSiegeBattle)
            {
                ArmiesControl.MergeSiegeDefendersForCombinedArmyTag(temp_defender_armies);
            }

            //----------------------------------------------
            //  Merge armies until there are only three
            //----------------------------------------------
            Program.Logger.Debug($"Armies before merging down to three: {temp_attacker_armies.Count} attackers, {temp_defender_armies.Count} defenders.");
            ArmiesControl.MergeArmiesUntilThree(temp_attacker_armies);
            ArmiesControl.MergeArmiesUntilThree(temp_defender_armies);
            Program.Logger.Debug($"Armies after merging down to three: {temp_attacker_armies.Count} attackers, {temp_defender_armies.Count} defenders.");

            // WRITE DECLARATIONS
            if (!isUserAlly)
                DeclarationsFile.CreateAlliances(temp_attacker_armies, temp_defender_armies, player_main_army, enemy_main_army);
            else
                DeclarationsFile.CreateAlliances(temp_attacker_armies, temp_defender_armies, userAlliedArmy!, enemy_main_army);

            //Write essential data
            OpenBattle();
            //Write essential data
            Program.Logger.Debug("Writing player alliance to battle file...");
            OpenPlayerAlliance();

            //#### WRITE HUMAN PLAYER ARMY
            if (!isUserAlly)
            {
                Program.Logger.Debug($"Writing player main army {player_main_army.ID} to file.");
                WriteArmy(player_main_army, total_soldiers, player_main_army.IsReinforcementArmy(), "stark", siegeEngines);
            }
            else
            {
                Program.Logger.Debug($"Writing player allied army {userAlliedArmy!.ID} to file.");
                WriteArmy(userAlliedArmy!, total_soldiers, userAlliedArmy.IsReinforcementArmy(), "stark", siegeEngines);
            }


            //#### WRITE AI ALLIED ARMIES
            Program.Logger.Debug("Writing AI allied armies for player's side...");
            if (player_main_army.CombatSide == "attacker")
            {
                if (!isUserAlly)
                {
                    if (player_main_army != null) temp_attacker_armies.Remove(player_main_army);
                }
                else
                {
                    if (userAlliedArmy != null) temp_attacker_armies.Remove(userAlliedArmy);
                }
                foreach (var army in temp_attacker_armies.Where(a => a != null))
                {
                    Program.Logger.Debug($"Writing attacker/defender allied army {army.ID} to file.");
                    WriteArmy(army, total_soldiers, army.IsReinforcementArmy(), "stark", siegeEngines);

                }
            }
            else if (player_main_army.CombatSide == "defender")
            {
                if (!isUserAlly)
                {
                    if (player_main_army != null) temp_defender_armies.Remove(player_main_army);
                }
                else
                {
                    if (userAlliedArmy != null) temp_defender_armies.Remove(userAlliedArmy);
                }
                foreach (var army in temp_defender_armies.Where(a => a != null))
                {
                    Program.Logger.Debug($"Writing attacker/defender allied army {army.ID} to file.");
                    WriteArmy(army, total_soldiers, army.IsReinforcementArmy(), "stark", siegeEngines);
                }
            }

            //Write essential data
            SetVictoryCondition(player_main_army!);
            //Write essential data
            CloseAlliance();
            //Write essential data
            Program.Logger.Debug("Writing enemy alliance to battle file...");
            OpenEnemyAlliance();



            //#### WRITE ENEMY MAIN ARMY
            Program.Logger.Debug($"Writing enemy main army {enemy_main_army.ID} to file.");
            WriteArmy(enemy_main_army, total_soldiers, enemy_main_army.IsReinforcementArmy(), "bolton", siegeEngines);

            //#### WRITE ENEMY ALLIED ARMIES
            if (enemy_main_army.CombatSide == "attacker")
            {
                if (enemy_main_army != null) temp_attacker_armies.Remove(enemy_main_army);
                foreach (var army in temp_attacker_armies.Where(a => a != null))
                {
                    WriteArmy(army, total_soldiers, army.IsReinforcementArmy(), "bolton", siegeEngines);
                }
            }
            else if (enemy_main_army.CombatSide == "defender")
            {
                if (enemy_main_army != null) temp_defender_armies.Remove(enemy_main_army);
                foreach (var army in temp_defender_armies.Where(a => a != null))
                {
                    WriteArmy(army, total_soldiers, army.IsReinforcementArmy(), "bolton", siegeEngines);
                }
            }

            //Write essential data
            SetVictoryCondition(enemy_main_army);
            //Write essential data
            CloseAlliance();
            //Write battle description
            SetBattleDescription(player_main_army, total_soldiers);
            //Write battle map
            SetBattleTerrain(battleMap.X, battleMap.Y, Weather.GetWeather(), GameMap);
            //Write essential data
            CloseBattle();
            Program.Logger.Debug("--- Finished FriendliesOnlyArmies setup ---");

        }

        [SupportedOSPlatform("windows")]
        static void AllSeparateArmies(List<Army> temp_attacker_armies, List<Army> temp_defender_armies, Army player_main_army, Army enemy_main_army, int total_soldiers, (string X, string Y, string[] attPositions, string[] defPositions) battleMap, Dictionary<string, int> siegeEngines)
        {
            bool isUserAlly = false; Army? userAlliedArmy = null;
            //----------------------------------------------
            //  Merge armies until there are only four
            //----------------------------------------------

            if (player_main_army.Owner?.GetID() == DataSearch.Player_Character?.GetID())
            {
                isUserAlly = false;
                ArmiesControl.MergeArmiesUntilFour(temp_attacker_armies);
                if (!twbattle.BattleState.IsSiegeBattle)
                {
                    ArmiesControl.MergeArmiesUntilFour(temp_defender_armies);
                }
            }
            else
            {
                isUserAlly = true;
                userAlliedArmy = temp_attacker_armies.Find(x => x.Owner?.GetID() == DataSearch.Player_Character?.GetID()) ?? temp_defender_armies.Find(x => x.Owner?.GetID() == DataSearch.Player_Character?.GetID());

                if (userAlliedArmy == null)
                {
                    // This should not happen anymore due to the pre-check in MainFile.cs, but serves as a safeguard.
                    throw new InvalidOperationException("Player army not found in battle, but the pre-check passed. This indicates a logic error.");
                }

                if (userAlliedArmy.CombatSide == "attacker")
                {
                    temp_attacker_armies.Remove(userAlliedArmy);
                    temp_attacker_armies.Insert(0, userAlliedArmy);
                }
                else
                {
                    temp_defender_armies.Remove(userAlliedArmy);
                    temp_defender_armies.Insert(0, userAlliedArmy);
                }

                ArmiesControl.MergeArmiesUntilFour(temp_attacker_armies);
                if (!twbattle.BattleState.IsSiegeBattle)
                {
                    ArmiesControl.MergeArmiesUntilFour(temp_defender_armies);
                }
            }


            // WRITE DECLARATIONS
            DeclarationsFile.CreateAlliances(temp_attacker_armies, temp_defender_armies);

            //Write essential data
            OpenBattle();
            //Write essential data
            OpenPlayerAlliance();

            //#### WRITE HUMAN PLAYER ARMY
            if (!isUserAlly)
                WriteArmy(player_main_army, total_soldiers, player_main_army.IsReinforcementArmy(), "stark", siegeEngines);
            else
                WriteArmy(userAlliedArmy!, total_soldiers, userAlliedArmy.IsReinforcementArmy(), "stark", siegeEngines);

            //#### WRITE AI ALLIED ARMIES
            if (player_main_army.CombatSide == "attacker")
            {
                if (!isUserAlly)
                {
                    if (player_main_army != null) temp_attacker_armies.Remove(player_main_army);
                }
                else
                {
                    if (userAlliedArmy != null) temp_attacker_armies.Remove(userAlliedArmy);
                }
                foreach (var army in temp_attacker_armies.Where(a => a != null))
                {
                    WriteArmy(army, total_soldiers, army.IsReinforcementArmy(), "stark", siegeEngines);

                }
            }
            else if (player_main_army.CombatSide == "defender")
            {
                if (!isUserAlly)
                {
                    if (player_main_army != null) temp_defender_armies.Remove(player_main_army);
                }
                else
                {
                    if (userAlliedArmy != null) temp_defender_armies.Remove(userAlliedArmy);
                }
                foreach (var army in temp_defender_armies.Where(a => a != null))
                {
                    WriteArmy(army, total_soldiers, army.IsReinforcementArmy(), "stark", siegeEngines);
                }
            }

            //Write essential data
            SetVictoryCondition(player_main_army!);
            //Write essential data
            CloseAlliance();
            //Write essential data
            OpenEnemyAlliance();



            //#### WRITE ENEMY MAIN ARMY
            WriteArmy(enemy_main_army, total_soldiers, enemy_main_army.IsReinforcementArmy(), "bolton", siegeEngines);

            //#### WRITE ENEMY ALLIED ARMIES
            if (enemy_main_army.CombatSide == "attacker")
            {
                if (enemy_main_army != null) temp_attacker_armies.Remove(enemy_main_army);
                foreach (var army in temp_attacker_armies.Where(a => a != null))
                {
                    WriteArmy(army, total_soldiers, army.IsReinforcementArmy(), "bolton", siegeEngines);
                }
            }
            else if (enemy_main_army.CombatSide == "defender")
            {
                if (enemy_main_army != null) temp_defender_armies.Remove(enemy_main_army);
                foreach (var army in temp_defender_armies.Where(a => a != null))
                {
                    WriteArmy(army, total_soldiers, army.IsReinforcementArmy(), "bolton", siegeEngines);
                }
            }

            //Write essential data
            SetVictoryCondition(enemy_main_army);
            //Write essential data
            CloseAlliance();
            //Write battle description
            SetBattleDescription(player_main_army, total_soldiers);
            //Write battle map
            SetBattleTerrain(battleMap.X, battleMap.Y, Weather.GetWeather(), GameMap);
            //Write essential data
            CloseBattle();
        }

        /// <summary>
        /// CC-332: gates the mapper's Land_Bridge battle_type by the user-configurable
        /// frequency settings. TerrainGenerator.CheckForSpecialCrossingBattle already rolled
        /// CoastalBattleFrequency / RiverCrossingBattleFrequency and set isCoastal / isRiver,
        /// so a river-crossing or coastal mapper type is only honored when its matching roll
        /// succeeded; otherwise the caller falls back to the TerrainGenerator flag logic.
        /// Other custom types (and strait land bridges, which have no frequency setting)
        /// are always allowed.
        /// </summary>
        private static bool MapperBattleTypeAllowedByFrequency(string mapperBattleType)
        {
            // Straits are not frequency-gated (no user setting controls them), so the
            // mapper's battle_type always applies there.
            if (TerrainGenerator.isStrait) return true;

            if (mapperBattleType.Equals("land_bridge", StringComparison.OrdinalIgnoreCase) ||
                mapperBattleType.Equals("river_crossing_battle", StringComparison.OrdinalIgnoreCase))
            {
                if (!TerrainGenerator.isRiver)
                {
                    Program.Logger.Debug($"Land_Bridge mapper battle_type '{mapperBattleType}' rejected: RiverCrossingBattleFrequency roll failed. Falling back to TerrainGenerator flags.");
                }
                return TerrainGenerator.isRiver;
            }

            if (mapperBattleType.Equals("coastal_battle", StringComparison.OrdinalIgnoreCase))
            {
                if (!TerrainGenerator.isCoastal)
                {
                    Program.Logger.Debug($"Land_Bridge mapper battle_type '{mapperBattleType}' rejected: CoastalBattleFrequency roll failed. Falling back to TerrainGenerator flags.");
                }
                return TerrainGenerator.isCoastal;
            }

            return true;
        }

        private static void DetermineBattleType()
        {
            string battleType = "land_normal";

            // Try to get battle type from Land_Bridge tag in UnitMappers_BETA
            // This allows CK3 mods to specify battle_type in their Land_Bridge XML tags
            // Falls back to TerrainGenerator flags for backward compatibility with existing saves
            var landBridgeMap = UnitMappers_BETA.GetLandBridgeMap(data.battle_results.BattleResult.ProvinceID);
            if (landBridgeMap != null && !string.IsNullOrEmpty(landBridgeMap.BattleType) && MapperBattleTypeAllowedByFrequency(landBridgeMap.BattleType))
            {
                battleType = landBridgeMap.BattleType;
                Program.Logger.Debug($"Battle type read from Land_Bridge mapper: '{battleType}'");
            }
            else
            {
                // Coastal and river crossing battle types are decided solely by the percentage
                // rolls in TerrainGenerator.CheckForSpecialCrossingBattle (which sets isCoastal /
                // isRiver). No second roll here: rolling again would double-gate the battle type.
                if (TerrainGenerator.isCoastal)
                {
                    battleType = "coastal_battle";
                    Program.Logger.Debug($"Coastal battle detected. Setting battle type to '{battleType}'.");
                }
                else if (TerrainGenerator.isRiver)
                {
                    battleType = "land_bridge";
                    Program.Logger.Debug($"River crossing battle detected. Setting battle type to '{battleType}'.");
                }
            }

            if (twbattle.BattleState.IsSiegeBattle)
            {
                string defenderAttilaFaction = UnitMappers_BETA.GetAttilaFaction(twbattle.Sieges.GetGarrisonCulture(), twbattle.Sieges.GetGarrisonHeritage());
                string provinceName = BattleResult.ProvinceName ?? "";

                // This is used as a search parameter and a fallback
                // Attila settlement level 2 = standard (high walls), level 1 = unfortified.
                string searchBattleType = (twbattle.Sieges.GetSettlementLevel() >= 2) ? "settlement_standard" : "settlement_unfortified";

                // Try to get the specific battle type from the mapper
                string? mapperBattleType = UnitMappers_BETA.GetSiegeBattleType(defenderAttilaFaction, searchBattleType, provinceName);

                if (!string.IsNullOrEmpty(mapperBattleType))
                {
                    battleType = mapperBattleType;
                    Program.Logger.Debug($"Siege battle detected. Setting battle type to '{battleType}' from mapper.");
                }
                else
                {
                    // Fallback to original logic if mapper doesn't specify a type
                    battleType = searchBattleType;
                    Program.Logger.Debug($"Siege battle detected. No specific battle type in mapper. Falling back to '{battleType}'.");
                }
            }

            // CC-171: Set battle type to ambush for ambush battles (takes precedence over terrain defaults)
            if (BattleState.AmbushSide != AmbushSide.None && !BattleState.IsSiegeBattle)
            {
                battleType = "ambush";
                Program.Logger.Debug($"Ambush battle detected. Setting battle type to '{battleType}'.");
            }

            twbattle.BattleState.BattleType = battleType;
        }

        [SupportedOSPlatform("windows")]
        public static void BETA_CreateBattle(List<Army> attacker_armies, List<Army> defender_armies)
        {
            Program.Logger.Debug("Starting TW:Attila battle file creation...");

            // Phase 2 (task 2.1): [PERF] checkpoints identify slow phases per battle.
            Stopwatch battleCreationStopwatch = Stopwatch.StartNew();
            long checkpointMs = 0;

            // CC-171: reset the night-ambush decision so each battle-file generation
            // (including autofix re-runs) re-rolls the 50/50 night chance.
            _ambushNightResolved = false;
            _ambushNightEnvironmentKey = null;
            //  TEMP OBJETS TO USE HERE
            List<Army> temp_attacker_armies = new List<Army>(),
                       temp_defender_armies = new List<Army>();

            temp_attacker_armies.AddRange(attacker_armies);
            temp_defender_armies.AddRange(defender_armies);


            // SIDES MAIN ARMIES
            Army? player_main_army = null;
            Army? enemy_main_army = null;
            player_main_army = temp_attacker_armies.FirstOrDefault(x => x.IsPlayer() && x.isMainArmy);
            if (player_main_army == null) player_main_army = temp_defender_armies.FirstOrDefault(x => x.IsPlayer() && x.isMainArmy);

            enemy_main_army = temp_attacker_armies.FirstOrDefault(x => x.IsEnemy() && x.isMainArmy);
            if (enemy_main_army == null) enemy_main_army = temp_defender_armies.FirstOrDefault(x => x.IsEnemy() && x.isMainArmy);


            // Fallback logic for main armies
            if (player_main_army == null)
            {
                Program.Logger.Debug("Main player army not found, attempting to find any player army as fallback.");
                player_main_army = temp_attacker_armies.FirstOrDefault(x => x.IsPlayer()) ?? temp_defender_armies.FirstOrDefault(x => x.IsPlayer());
            }
            if (enemy_main_army == null)
            {
                Program.Logger.Debug("Main enemy army not found, attempting to find any enemy army as fallback.");
                enemy_main_army = temp_attacker_armies.FirstOrDefault(x => x.IsEnemy()) ?? temp_defender_armies.FirstOrDefault(x => x.IsEnemy());
            }

            if (player_main_army == null || enemy_main_army == null)
            {
                throw new InvalidOperationException("Could not determine main player and enemy armies for the battle.");
            }

            //
            if (player_main_army.Commander != null)
            {
                UnitsFile.PlayerCommanderTraits = player_main_army.Commander.CommanderTraits;
            }
            else
            {
                UnitsFile.PlayerCommanderTraits = null;
            }
            if (enemy_main_army.Commander != null)
            {
                UnitsFile.EnemyCommanderTraits = enemy_main_army.Commander.CommanderTraits;
            }
            else
            {
                UnitsFile.EnemyCommanderTraits = null;
            }



            // TOTAL SOLDIERS
            int total_soldiers = 0;
            total_soldiers = temp_attacker_armies.SelectMany(army => army.Units).Sum(unit => unit.GetSoldiers()) +
                             temp_defender_armies.SelectMany(army => army.Units).Sum(unit => unit.GetSoldiers());
            Program.Logger.Debug($"Total soldiers for battle: {total_soldiers}");

            //  BATTLE MAP
            (string X, string Y, string[] attPositions, string[] defPositions) battleMap = ("", "", new string[0], new string[0]); // Initialize as mutable tuple
            Dictionary<string, int> siegeEngines = new Dictionary<string, int>(); // Initialize siegeEngines
            List<string>? besiegerOrientations = null;

            if (twbattle.BattleState.IsSiegeBattle)
            {
                Program.Logger.Debug("Siege battle detected. Attempting to find custom settlement map.");
                string defenderAttilaFaction = UnitMappers_BETA.GetAttilaFaction(twbattle.Sieges.GetGarrisonCulture(), twbattle.Sieges.GetGarrisonHeritage());

                string siegeBattleType;
                int settlementLevel = twbattle.Sieges.GetSettlementLevel();
                if (settlementLevel >= 2)
                {
                    siegeBattleType = "settlement_standard";
                }
                else
                {
                    siegeBattleType = "settlement_unfortified";
                }

                // Get the province name for unique map selection
                string provinceName = BattleResult.ProvinceName ?? "";

                var customSettlementMap = UnitMappers_BETA.GetSettlementMap(defenderAttilaFaction, siegeBattleType, provinceName);

                if (customSettlementMap.HasValue)
                {
                    battleMap.X = customSettlementMap.Value.X;
                    battleMap.Y = customSettlementMap.Value.Y;
                    besiegerOrientations = customSettlementMap.Value.orientations;
                    BattleState.SiegeBesiegerOrientations = besiegerOrientations;
                    battleMap.attPositions = new string[] { "All", "All" }; // Default for custom maps if not specified
                    battleMap.defPositions = new string[] { "All", "All" }; // Default for custom maps if not specified
                    Program.Logger.Debug($"Custom settlement map found for Faction '{defenderAttilaFaction}', BattleType '{siegeBattleType}', Province '{provinceName}': ({battleMap.X}, {battleMap.Y})");
                }
                else
                {
                    Program.Logger.Debug($"No custom settlement map found for Faction '{defenderAttilaFaction}', BattleType '{siegeBattleType}', Province '{provinceName}'. Falling back to TerrainGenerator.GetBattleMap().");
                    battleMap = TerrainGenerator.GetBattleMap(); // Fallback to existing logic
                    BattleState.SiegeBesiegerOrientations = null;
                }
                Program.Logger.Debug("Setting up siege-specific deployment...");
                Deployments.beta_SetSiegeDeployment(battleMap, total_soldiers, besiegerOrientations);

                // Generate siege engines for the attacker
                siegeEngines = SiegeEngineGenerator.Generate(attacker_armies); // Pass attacker_armies
                Program.Logger.Debug($"Generated {siegeEngines.Count} siege engine types for the attacker.");
            }
            else
            {
                Program.Logger.Debug("Land battle detected. Using TerrainGenerator.GetBattleMap().");
                battleMap = TerrainGenerator.GetBattleMap(); // Existing logic for land battles

                var playerCommanderTraits = UnitsFile.GetCommanderTraitsObj(true);
                var enemyCommanderTraits = UnitsFile.GetCommanderTraitsObj(false);

                bool shouldPlayerRotateDeployment = playerCommanderTraits?.ShouldRotateDeployment(player_main_army.CombatSide, TerrainGenerator.TerrainType) ?? false;
                bool shouldEnemyRotateDeployment = enemyCommanderTraits?.ShouldRotateDeployment(enemy_main_army.CombatSide, TerrainGenerator.TerrainType) ?? false;

                // CC-171 Phase 4: ambush battles use the ambush deployment geometry
                // (two flank zones for the ambusher, one middle column for the ambushee)
                // instead of the standard opposing-edge deployment.
                if (BattleState.AmbushSide != AmbushSide.None && !BattleState.IsSiegeBattle)
                {
                    Deployments.SetAmbushDeployment(total_soldiers, BattleState.AmbushSide);
                }
                else if (shouldPlayerRotateDeployment || shouldEnemyRotateDeployment)
                {
                    Deployments.beta_SetSidesDirections(total_soldiers, battleMap, true);
                }
                else
                    Deployments.beta_SetSidesDirections(total_soldiers, battleMap, false);
            }


            Program.Logger.Debug(string.Format("[PERF] BattleFile map/deployment setup: {0} ms", battleCreationStopwatch.ElapsedMilliseconds - checkpointMs));
            checkpointMs = battleCreationStopwatch.ElapsedMilliseconds;

            DetermineBattleType();

            GameMap = (games.GameServiceFactory.GetCurrentGameService().GetGameType() == "rome_2") ? GetRome2Map() : GetAttilaMap();

            // Phase 2 (task 2.4): pre-warm the culture -> Attila faction mapping for every
            // distinct (culture, heritage) pair in the battle BEFORE the per-unit writing
            // loop. GetAttilaFaction is idempotent and memoizes internally, so resolving
            // each distinct pair once here turns the hundreds of per-unit lookups in
            // UnitsFile/BattleFile into cache hits instead of repeated Cultures-XML scans.
            // Single-threaded on purpose: UnitMappers_BETA caches are plain Dictionaries,
            // so Parallel.ForEach over GetAttilaFaction would race their writes.
            {
                var distinctPairs = new HashSet<(string, string)>();
                foreach (var army in attacker_armies.Concat(defender_armies))
                {
                    if (army?.Units != null)
                    {
                        foreach (var unit in army.Units)
                        {
                            if (unit == null) continue;
                            var cultureObj = unit.GetObjCulture();
                            if (cultureObj == null) continue;
                            distinctPairs.Add((cultureObj.GetCultureName() ?? string.Empty, cultureObj.GetHeritageName() ?? string.Empty));
                        }
                    }
                    if (army?.Owner != null)
                    {
                        var ownerCulture = army.Owner.GetCulture();
                        if (ownerCulture != null)
                            distinctPairs.Add((ownerCulture.GetCultureName() ?? string.Empty, ownerCulture.GetHeritageName() ?? string.Empty));
                    }
                    if (army?.Commander != null)
                        distinctPairs.Add((army.Commander.GetCultureName() ?? string.Empty, army.Commander.GetHeritageName() ?? string.Empty));
                    if (army?.Knights != null && army.Knights.GetKnightsList() != null)
                    {
                        foreach (var knight in army.Knights.GetKnightsList())
                        {
                            if (knight == null) continue;
                            distinctPairs.Add((knight.GetCultureName() ?? string.Empty, knight.GetHeritageName() ?? string.Empty));
                        }
                    }
                }
                foreach (var pair in distinctPairs)
                {
                    try { UnitMappers_BETA.GetAttilaFaction(pair.Item1, pair.Item2); }
                    catch (Exception prewarmEx)
                    {
                        Program.Logger.Debug($"[PERF] Faction pre-warm failed for culture {pair.Item1}, heritage {pair.Item2}: {prewarmEx.Message}");
                    }
                }
                Program.Logger.Debug($"[PERF] Pre-warmed faction mapping for {distinctPairs.Count} distinct culture/heritage pair(s).");
            }


            Program.Logger.Debug(string.Format("[PERF] BattleFile battle type/map resolution: {0} ms", battleCreationStopwatch.ElapsedMilliseconds - checkpointMs));
            checkpointMs = battleCreationStopwatch.ElapsedMilliseconds;

            // Phase 2 (task 2.4): batch-resolve every army's commander/knight unit keys in ONE
            // pre-pass before the per-army file-writing loop. MAA/levy/garrison keys are already
            // resolved during Armies_Functions.CreateUnits; this pre-pass covers the commander
            // and combined-knight units that were previously resolved inside the write loop,
            // removing the remaining mapping cost from the I/O path.
            UnitsFile.PreResolveArmyUnitKeys(temp_attacker_armies.Concat(temp_defender_armies));

            //  ALL CONTROLED ARMIES
            //
            if (ModOptions.SeparateArmies() == ModOptions.ArmiesSetup.All_Controled)
            {
                AllControledArmies(temp_attacker_armies, temp_defender_armies, player_main_army!, enemy_main_army!, total_soldiers, battleMap, siegeEngines);
            }
            //  FRIENDLIES ONLY ARMIES
            //
            else if (ModOptions.SeparateArmies() == ModOptions.ArmiesSetup.Friendly_Only)
            {
                FriendliesOnlyArmies(temp_attacker_armies, temp_defender_armies, player_main_army!, enemy_main_army!, total_soldiers, battleMap, siegeEngines);
            }
            //  ALL SEPARATE ARMIES
            //
            else if (ModOptions.SeparateArmies() == ModOptions.ArmiesSetup.All_Separate)
            {
                AllSeparateArmies(temp_attacker_armies, temp_defender_armies, player_main_army!, enemy_main_army!, total_soldiers, battleMap, siegeEngines);
            }

            if (ModOptions.UnitCards())
            {
                string mapperName = UnitMappers_BETA.GetLoadedUnitMapperName() ?? "default_mapper";
                UnitsCardsNames.ChangeUnitsCardsNames(mapperName, attacker_armies, defender_armies);
            }

            Program.Logger.Debug(string.Format("[PERF] BattleFile.BETA_CreateBattle army writing + unit cards: {0} ms", battleCreationStopwatch.ElapsedMilliseconds - checkpointMs));
            Program.Logger.Debug(string.Format("[PERF] BattleFile.BETA_CreateBattle TOTAL: {0} ms", battleCreationStopwatch.ElapsedMilliseconds));

            UnitMappers_BETA.SetMapperImage();

        }

        private static void WriteArmy(Army army, int total_soldiers, bool isReinforcement, string x, Dictionary<string, int> siegeEngines)
        {
            Program.Logger.Debug($"Writing army {army.ID} to battle file. Side: {army.CombatSide}, Alliance: {x}, IsReinforcement: {isReinforcement}");

            // Determine player and enemy realm names dynamically
            string playerRealmName;
            string enemyRealmName;
            string playerCharId = DataSearch.Player_Character.GetID();

            // The player is on LeftSide if their character ID matches the main participant or commander of LeftSide.
            // This logic needs to be consistent with how playerIsDefender is determined in SetArmiesSides.
            // If playerIsDefender is true, then the player is on the defender_armies side.
            // If playerIsDefender is false, then the player is on the attacker_armies side.
            // The CK3LogData.LeftSide/RightSide refers to the log's perspective, which might be swapped for besieged player.
            // We need to use the `army.IsPlayer()` and `army.IsEnemy()` flags set by `SetArmiesSides` for consistency.

            if (army.IsPlayer())
            {
                // If this army is a player army, its realm name is the player's realm name.
                // The enemy realm name is the other side's realm name from the log.
                if (CK3LogData.LeftSide.GetMainParticipant().id == playerCharId || CK3LogData.LeftSide.GetCommander().id == playerCharId)
                {
                    playerRealmName = CK3LogData.LeftSide.GetRealmName();
                    enemyRealmName = CK3LogData.RightSide.GetRealmName();
                }
                else
                {
                    playerRealmName = CK3LogData.RightSide.GetRealmName();
                    enemyRealmName = CK3LogData.LeftSide.GetRealmName();
                }
            }
            else // This is an enemy army
            {
                // If this army is an enemy army, its realm name is the enemy's realm name.
                // The player realm name is the player's realm name from the log.
                if (CK3LogData.LeftSide.GetMainParticipant().id == playerCharId || CK3LogData.LeftSide.GetCommander().id == playerCharId)
                {
                    playerRealmName = CK3LogData.LeftSide.GetRealmName();
                    enemyRealmName = CK3LogData.RightSide.GetRealmName();
                }
                else
                {
                    playerRealmName = CK3LogData.RightSide.GetRealmName();
                    enemyRealmName = CK3LogData.LeftSide.GetRealmName();
                }
            }


            //Write essential data
            if (isReinforcement)
                OpenReinforcementArmy();
            else
                OpenArmy();

            //Write army faction name
            if (army.IsPlayer() && army.isMainArmy)
                AddArmyName(playerRealmName);
            else if (army.IsEnemy() && army.isMainArmy)
                AddArmyName(enemyRealmName);
            else
                AddArmyName("Allied Army");

            // CC-171 Phase 10: the ambushee (caught unprepared) cannot choose where to
            // deploy - Total War forces it into the scripted central column. Emitted only
            // for the ambushee side of an ambush field battle; every other battle unchanged
            // (IsAmbusheeSide is false for sieges and non-ambush battles).
            if (BattleState.IsAmbusheeSide(army.CombatSide))
                AppendBattle("<not_allowed_to_choose_deployment></not_allowed_to_choose_deployment>\n\n");


            //Write essential data
            if (x == "stark")
                SetPlayerFaction(army);
            else
                SetEnemyFaction(army);

            // CC-171: in ambush battles only the ambusher may withdraw (the ambushee is caught).
            // Non-ambush field battles keep the existing rule (attacker may withdraw); sieges: none.
            if (!twbattle.BattleState.IsSiegeBattle)
            {
                bool armyMayWithdraw = BattleState.AmbushSide != AmbushSide.None
                    ? string.Equals(army.CombatSide, BattleState.AmbushAmbusherCombatSide, StringComparison.OrdinalIgnoreCase)
                    : army.CombatSide == "attacker";
                if (armyMayWithdraw)
                    AppendBattle("<can_withdraw>true</can_withdraw>\n\n");
            }

            // Set deployment area and unit positions
            string deploymentDirection;

            if (isReinforcement)
            {
                // This logic applies to any reinforcement army (currently only in sieges)
                deploymentDirection = Deployments.GetOppositeDirection(Deployments.beta_GeDirection("attacker"));

                // Only add a deployment area for reinforcements in a siege battle, as requested.
                if (twbattle.BattleState.IsSiegeBattle)
                {
                    // Removed the reinforcementDeployment writing for siege battles.
                }
            }
            else // Not a reinforcement army
            {
                // army.CombatSide correctly reflects the strategic role for deployment:
                // "attacker" for besiegers, "defender" for the entire besieged force (garrison + relief).
                string strategic_side = army.CombatSide;
                deploymentDirection = Deployments.beta_GeDirection(strategic_side);

                if (twbattle.BattleState.IsSiegeBattle)
                {
                    if (PlayerIsSiegeDefender)
                    {
                        // For player-defended sieges, use deployment_area_alliance_index
                        string allianceIndex = (strategic_side == "defender") ? "1" : "0";
                        AppendBattle($"<deployment_area_alliance_index>{allianceIndex}</deployment_area_alliance_index>\n\n");
                    }
                    // If PlayerIsSiegeDefender is false (player is besieger), do nothing.
                    AddDeployablesDefenses(army);
                }
                else // Not a siege battle (field battle)
                {
                    SetDeploymentArea(strategic_side);
                    AddDeployablesDefenses(army);
                }
            }

            // CC-171 Phase 10: ambusher armies split their units 50/50 across the two flank
            // zones (unit 0 -> left flank, unit 1 -> right flank, ...). The flag is consumed
            // by ApplyAmbushFlankSplit and reset for every army so ambushee and non-ambush
            // armies are unaffected.
            _ambushUnitSplitActive = !isReinforcement
                && BattleState.AmbushSide != AmbushSide.None
                && !twbattle.BattleState.IsSiegeBattle
                && string.Equals(army.CombatSide, BattleState.AmbushAmbusherCombatSide, StringComparison.OrdinalIgnoreCase);

            // CC-171 Phase 10d: ambushee-side commanders emit com_we_stand_and_fight.
            // True only for the ambushee (victim) side of an ambush field battle - the
            // complement of _ambushUnitSplitActive, so an army is never both. Consumed
            // by AddGeneralUnit; non-ambush battles and sieges leave it false.
            _ambushAmbusheeCommanderAbilitiesActive = !isReinforcement
                && BattleState.AmbushSide != AmbushSide.None
                && !twbattle.BattleState.IsSiegeBattle
                && BattleState.IsAmbusheeSide(army.CombatSide);

            SetPositions(total_soldiers, deploymentDirection, army.IsReinforcementArmy());

            //Write all player army units
            UnitsFile.BETA_ConvertandAddArmyUnits(army);

            // Add siege equipment if this is the attacking army in a siege battle
            if (army.CombatSide == "attacker" && siegeEngines != null && siegeEngines.Any())
            {
                AddAssaultEquipment(siegeEngines);
            }

            // Process merged armies (for combined siege defender scenarios)
            if (army.MergedArmies.Any())
            {
                foreach (var mergedArmy in army.MergedArmies)
                {
                    if (mergedArmy.IsReinforcementArmy())
                    {
                        // Set position for reinforcement units to spawn at the map edge
                        string deploymentDirectionForMerged = Deployments.GetOppositeDirection(Deployments.beta_GeDirection("attacker"));
                        SetPositions(total_soldiers, deploymentDirectionForMerged, true);

                        // Write the units for this merged reinforcement army
                        UnitsFile.BETA_ConvertandAddArmyUnits(mergedArmy);
                    }
                }
            }

            //Write essential data
            if (isReinforcement)
                CloseReinforcementArmy();
            else
                CloseArmy();
        }


        private static string GetAttilaMap()
        {
            string default_attila_map = (UnitMappers_BETA.ResolvedBattleGameType == "rome_2" ? "Terrain/battles/main_rome_map/" : "Terrain/battles/main_attila_map/");
            string? attilaMap = UnitMappers_BETA.Terrains?.GetAttilaMap();

            if (!string.IsNullOrEmpty(attilaMap))
            {
                return attilaMap;
            }
            else
            {
                return default_attila_map;
            }
        }

        private static void OpenBattle()
        {
            AppendBattle("<?xml version=\"1.0\"?>\n<battle>\n");

        }

        private static string GetRome2Map()
        {
            string default_rome2_map = "Terrain/battles/main_rome_map/";
            string? rome2Map = UnitMappers_BETA.Terrains?.GetRome2Map();

            if (!string.IsNullOrEmpty(rome2Map))
            {
                return rome2Map;
            }
            else
            {
                return default_rome2_map;
            }
        }

        private static void OpenPlayerAlliance()
        {
            AppendBattle("<alliance id=\"0\">\n");

        }

        private static void OpenArmy()
        {
            AppendBattle("<army>\n\n");
        }

        private static void OpenReinforcementArmy()
        {
            AppendBattle("<army>\n\n");
        }

        private static void AddArmyName(string name)
        {
            if (name != String.Empty)
            {
                AppendBattle($"<army_name>{name}</army_name>\n\n");
            }

        }

        private static void SetPlayerFaction(Army army)
        {
            AppendBattle($"<faction>{GetAOJFaction(army, true)}</faction>\n\n");
        }

        // TEMPORARY CODE FOR AGE OF JUSTINIAN REPEATED UNIT KEYS
        static List<(string? AttilaFaction, string? Faction)> aoj_list = new List<(string? AttilaFaction, string? Faction)>()
        {
                ("Copt", "att_fact_ghassanids"),
                ("Bedouin", "att_fact_lakhmids"),
                ("Abbasid", "att_fact_lakhmids"),
                ("Himyarite", "att_fact_himyar"),
                ("Sahelian", "att_fact_garamantes"),
                ("Syriac", "att_fact_ghassanids"),
                ("Horn African", "att_fact_axum"),
                ("Coptic", "att_fact_axum"),
                ("Kurdish", "att_fact_mazun"),
                ("Burmese", "att_fact_white_huns"),
                ("Tibetan", "att_fact_white_huns"),
                ("Turkic", "att_fact_parthia"),
                ("Eastern Steppe", "att_fact_white_huns"),
                ("Western Steppe", "att_fact_hunni"),
                ("Bulgarian", "att_fact_langobardi"),
                ("Bolghar", "att_fact_hunni"),
                ("Hephthalite", "att_fact_white_huns"),
                ("Permian", "att_fact_hunni"),
                ("Gothic", "att_fact_greuthingi"),
                ("Roman African", "att_fact_mauri"),
                ("Wendish", "att_fact_ostrogothi"),
                ("South Arabian" ,"att_fact_lakhmids")
        };
        private static string GetAOJFaction(Army army, bool isPlayer)
        {
            string faction = isPlayer ? "historical_house_stark" : "historical_house_bolton";

            // Add null check for army.Units
            if (army.Units == null) return faction;

            foreach (Unit unit in army.Units)
            {
                if (unit != null)
                {
                    var cultureObj = unit.GetObjCulture();
                    if (cultureObj != null)
                    {
                        string culture = cultureObj!.GetCultureName();
                        string heritage = cultureObj!.GetHeritageName();
                        string attila_faction = UnitMappers_BETA.GetAttilaFaction(culture, heritage);

                        foreach (var item in aoj_list)
                        {
                            if (item.AttilaFaction == attila_faction)
                            {
                                faction = item.Faction ?? faction;
                                break;
                            }
                        }
                    }
                }
            }
            return faction;
        }

        private static void SetEnemyFaction(Army army)
        {
            AppendBattle($"<faction>{GetAOJFaction(army, false)}</faction>\n\n");
        }

        private static void SetDeploymentArea(string combat_side)
        {
            string? PR_Deployment = Deployments.beta_GetDeployment(combat_side);
            if (PR_Deployment != null)
            {
                AppendBattle(PR_Deployment);
            }
        }

        private static void AddDeployablesDefenses(Army army)
        {
            // CC-171 Phase 10e: in an ambush battle ONLY the ambusher side gets defensive
            // deployables - the ambushee (caught unprepared) could not prepare field defences.
            // Deployables follow the ambusher SIDE, not the combat side: an ambusher on the
            // attacker or defender combat side is eligible either way. Sieges are unaffected
            // (ResolveAmbush forces AmbushSide.None there); non-ambush battles keep the
            // existing defender-combat-side-only rule unchanged.
            bool isAmbushBattle = BattleState.AmbushSide != AmbushSide.None;
            bool eligibleSide = isAmbushBattle
                ? string.Equals(army.CombatSide, BattleState.AmbushAmbusherCombatSide, StringComparison.OrdinalIgnoreCase)
                : army.CombatSide == "defender";

            if (!eligibleSide)
            {
                if (isAmbushBattle)
                    Program.Logger.Debug($"Ambush: skipping deployables for ambushee side '{army.CombatSide}' (army {army.ID}) - only the ambusher side may deploy defences.");
                return;
            }

            if (ModOptions.DefensiveDeployables() is true && army.Commander != null)
            {
                int deployables_boost = UnitsFile.GetCommanderTraitsObj(army.IsPlayer())?.GetDeployablesBoost() ?? 0;
                int army_soldiers = army.Units.Sum(unit => unit.GetSoldiers());
                var defences = new DefensiveSystem(army_soldiers, army.Commander.Martial, deployables_boost);
                army.SetDefences(defences);
                string PR_DefensiveDeployments = defences.GetText();
                AppendBattle(PR_DefensiveDeployments);
            }
        }



        static UnitsDeploymentsPosition? Position;


        static string west_rotation = "1.57";
        static string east_rotation = "4.71";
        static string south_rotation = "0.00";
        static string north_rotation = "3.14";


        static string? Rotation;

        // CC-171 Phase 10: ambush flank-split state. When SetPositions receives one of the
        // flank keys during an ambush battle, it pre-builds the opposite flank's position too
        // so ApplyAmbushFlankSplit can alternate units between the two flanks; each flank
        // accumulates its own stacking.
        // CC-171 Phase 10: ambush 50/50 flank-split state. While _ambushUnitSplitActive is
        // set (an ambusher army is being written in an ambush battle), AddUnit/AddGeneralUnit/
        // AddKnightUnit alternate units between the two cached flank positions instead of
        // stacking everything into the army's primary flank. The flag and counter are reset
        // per army in WriteArmy; the flank positions are (re)built in SetPositions whenever
        // a flank-key direction is set during an ambush battle. The same flag also gates
        // the CC-171 Phase 10b ambusher <unit_capabilities> emission in the Add* methods.
        static bool _ambushUnitSplitActive = false;
        static bool _ambushAmbusheeCommanderAbilitiesActive = false;

        // CC-171 Phase 10d: ambushee-side commander capabilities. While
        // _ambushAmbusheeCommanderAbilitiesActive is set (an ambushee army is being
        // written in an ambush battle), AddGeneralUnit merges these keys into the
        // commander's <unit_capabilities> block after any existing accolade abilities.

        // CC-171 Phase 10b: ambusher special abilities emitted into <unit_capabilities>.
        // Non-commander ambusher units get AmbushUnitAbilities; ambusher commanders/
        // generals get AmbushCommanderAbilities (which includes the unit set). Ambushee
        // units and non-ambush battles emit nothing new. Keys are merged (deduped) after
        // any existing accolade-based abilities so that feature is not regressed.
        private static readonly string[] AmbushUnitAbilities = { "frenzy", "killing_spree" };
        private static readonly string[] AmbushCommanderAbilities = { "com_relentless", "com_shock_and_awe", "com_taunt_group", "com_war_cry_group", "frenzy", "killing_spree" };
        private static readonly string[] AmbushAmbusheeCommanderAbilities = { "com_we_stand_and_fight" };


        // CC-171: 50/50 night chance for ambush battles. Resolved once per battle-file
        // generation; null key means day (either not an ambush, roll lost, or the mapper
        // ships no Night environments).
        static bool _ambushNightResolved = false;
        static string? _ambushNightEnvironmentKey = null;
        private static readonly Random _random = new Random();

        /// <summary>
        /// CC-171: resolves the night-ambush chance once per battle. Ambush battles get a
        /// 50/50 chance to be fought at night, but ONLY when the active unit mapper's
        /// Weather XML defines Night environments; otherwise the ambush stays a day battle.
        /// Non-ambush battles are always day. Idempotent - the first call fixes the outcome
        /// for the whole battle (autofix re-runs reset it via BETA_CreateBattle).
        /// </summary>
        internal static void ResolveAmbushNight()
        {
            if (_ambushNightResolved) return;
            _ambushNightResolved = true;

            if (BattleState.AmbushSide == AmbushSide.None || twbattle.BattleState.IsSiegeBattle)
            {
                Program.Logger.Debug("Night ambush: not an ambush battle - day.");
                return;
            }

            if (_random.Next(2) != 0)
            {
                Program.Logger.Debug("Night ambush: 50/50 roll lost - day ambush.");
                return;
            }

            var nightEnvironments = unit_mapper.WeatherData.Instance.GetAllNightEnvironments();
            if (!nightEnvironments.Any())
            {
                Program.Logger.Debug("Night ambush: roll won but the mapper has no Night environments - day ambush fallback.");
                return;
            }

            _ambushNightEnvironmentKey = nightEnvironments[_random.Next(0, nightEnvironments.Count)].Key;
            Program.Logger.Debug($"Night ambush: 50/50 roll won, using night environment '{_ambushNightEnvironmentKey}'.");
        }

        /// <summary>
        /// CC-171 Phase 10: ambush 50/50 flank split. While active (ambusher army being
        /// written in an ambush battle), alternates units between the two flank zones:
        /// unit 0 -> left flank (direction W, rotation 1.57 = facing east/towards centre),
        /// unit 1 -> right flank (direction E, rotation 4.71 = facing west/towards centre),
        /// unit 2 -> left, ... Re-points the static Position/Rotation and returns the flank
        /// direction so the caller's spacing calls advance the correct flank's stacking.
        /// Call once per unit, after the caller's early-return guards.
        /// </summary>
        private static string ApplyAmbushFlankSplit(string direction)
        {
            if (!_ambushUnitSplitActive || _ambushLeftPosition == null || _ambushRightPosition == null)
                return direction;

            bool leftFlank = (_ambushUnitFlankIndex++ % 2) == 0;
            Position = leftFlank ? _ambushLeftPosition : _ambushRightPosition;
            Rotation = leftFlank ? west_rotation : east_rotation;
            return leftFlank ? "W" : "E";
        }

        public static void SetPositions(int total_soldiers, string direction, bool isReinforcement)
        {

            UnitsDeploymentsPosition UnitsPosition = new UnitsDeploymentsPosition(direction, ModOptions.DeploymentsZones(), total_soldiers, isReinforcement);

            if (UnitsPosition.Direction == "N")
            {
                Position = UnitsPosition;
                Rotation = north_rotation;
            }
            else if (UnitsPosition.Direction == "S")
            {
                Position = UnitsPosition;
                Rotation = south_rotation;
            }
            else if (UnitsPosition.Direction == "E")
            {

                Position = UnitsPosition;
                Rotation = east_rotation;
            }
            else if (UnitsPosition.Direction == "W")
            {
                Position = UnitsPosition;
                Rotation = west_rotation;
            }

            // CC-171 Phase 10: in an ambush battle the ambusher's units split 50/50 across
            // the two flank zones. When the direction just set is one of the flank keys,
            // pre-build the opposite flank's position too so ApplyAmbushFlankSplit can
            // alternate units between them; each flank accumulates its own stacking.
            if (Deployments.IsAmbushDeploymentActive && (direction == "W" || direction == "E"))
            {
                _ambushLeftPosition = direction == "W"
                    ? UnitsPosition
                    : new UnitsDeploymentsPosition("W", ModOptions.DeploymentsZones(), total_soldiers, isReinforcement);
                _ambushRightPosition = direction == "E"
                    ? UnitsPosition
                    : new UnitsDeploymentsPosition("E", ModOptions.DeploymentsZones(), total_soldiers, isReinforcement);
            }
        }


        public static void AddUnit(string troopKey, int numSoldiers, int numUnits, int numRest, string unitScript, string unit_experience, string direction, Knight? knightCommander = null)
        {
            if (Position == null)
            {
                Program.Logger.Debug("CRITICAL: BattleFile.Position was null when trying to add a unit. Aborting unit addition.");
                return;
            }

            if (numSoldiers <= 1 || numUnits == 0) return;

            // CC-171 Phase 10: ambush battles split ambusher units 50/50 across the flanks.
            direction = ApplyAmbushFlankSplit(direction);


            int experience = 0;
            int.TryParse(unit_experience, out experience); // Safely parse

            if (knightCommander != null && knightCommander.IsProminent)
            {
                experience += knightCommander.GetProminentKnightExperienceBoost();
            }

            if (experience < 0) experience = 0;
            if (experience > 9) experience = 9;
            unit_experience = experience.ToString();

            for (int i = 0; i < numUnits; i++)
            {
                //Adding the rest soldiers to the first unit
                if (i == 0) numSoldiers += numRest;

                Unit_Script_Name = unitScript + i.ToString();
                var prUnitBuilder = new StringBuilder();
                prUnitBuilder.Append($"<unit num_soldiers= \"{numSoldiers}\" script_name= \"{Unit_Script_Name}\">\n");
                prUnitBuilder.Append($"<unit_type type=\"{troopKey}\"/>\n");
                prUnitBuilder.Append($"<position x=\"{Position.X}\" y=\"{Position.Y}\"/>\n");
                prUnitBuilder.Append($"<orientation radians=\"{Rotation}\"/>\n");
                prUnitBuilder.Append("<width metres=\"21.70\"/>\n");
                prUnitBuilder.Append($"<unit_experience level=\"{unit_experience}\"/>\n");

                // CC-171 Phase 10b: collect the knight-commander's accolade abilities
                // (existing behaviour), then merge the ambusher unit abilities when this
                // army is the ambusher side of an ambush battle. One capabilities block
                // per unit; non-ambush output is byte-identical to the previous code.
                List<string> unitAbilities = new List<string>();
                if (knightCommander != null)
                {
                    var accolade = knightCommander.GetAccolade();
                    if (accolade != null)
                    {
                        var special_ability = AccoladesAbilities.ReturnAbilitiesKeys(accolade);
                        if (special_ability.primaryKey != "null") unitAbilities.Add(special_ability.primaryKey);
                        if (special_ability.secundaryKey != "null") unitAbilities.Add(special_ability.secundaryKey);
                    }
                }
                if (_ambushUnitSplitActive)
                {
                    foreach (var ability in AmbushUnitAbilities)
                        if (!unitAbilities.Contains(ability)) unitAbilities.Add(ability);
                }
                if (unitAbilities.Any())
                {
                    prUnitBuilder.Append("<unit_capabilities>\n");
                    foreach (var ability in unitAbilities)
                    {
                        prUnitBuilder.Append($"<special_ability>{ability}</special_ability>\n");
                    }
                    prUnitBuilder.Append("</unit_capabilities>\n");
                }

                prUnitBuilder.Append("</unit>\n\n");
                string PR_Unit = prUnitBuilder.ToString();


                //Add horizontal spacing between units
                if (direction is "N" || direction is "S")
                    Position.AddUnitXSpacing(direction);
                else
                {
                    Position.AddUnitYSpacing(direction);
                }

                //Reset soldiers num to normal
                if (i == 0) numSoldiers -= numRest;

                //Adds Declarations and Locals to the Battle Files
                DeclarationsFile.AddUnitDeclaration("UNIT" + Unit_Script_Name, Unit_Script_Name);
                BattleScript.SetLocals(Unit_Script_Name, "UNIT" + Unit_Script_Name);
                Data.units_scripts.Add((Unit_Script_Name, "UNIT" + Unit_Script_Name));

                //Write to file
                AppendBattle(PR_Unit);
            }

            //Add vertical spacing between units
            if (direction is "N" || direction is "S")
                Position.AddUnitYSpacing(direction);
            else
                Position.AddUnitXSpacing(direction);
        }

        public static void AddGeneralUnit(CommanderSystem Commander, string troopType, string unitScript, int experience, string direction)
        {
            if (Position == null)
            {
                Program.Logger.Debug("CRITICAL: BattleFile.Position was null when trying to add a unit. Aborting unit addition.");
                return;
            }

            if (Commander != null)
            {
                string name = Commander.Name;
                int numberOfSoldiers = Commander.GetUnitSoldiers();
                var accolade = Commander.GetAccolade();

                if (numberOfSoldiers < 1) return;

                // CC-171 Phase 10: ambush battles split ambusher units 50/50 across the flanks.
                direction = ApplyAmbushFlankSplit(direction);

                if (experience < 0) experience = 0;
                if (experience > 9) experience = 9;

                for (int i = 0; i < 1; i++)
                {
                    Unit_Script_Name = unitScript + i.ToString();

                    var prGeneralBuilder = new StringBuilder();
                    prGeneralBuilder.Append($"<unit num_soldiers= \"{numberOfSoldiers}\" script_name= \"{Unit_Script_Name}\">\n");
                    prGeneralBuilder.Append($"<unit_type type=\"{troopType}\"/>\n");
                    prGeneralBuilder.Append($"<position x=\"{Position.X}\" y=\"{Position.Y}\"/>\n");
                    prGeneralBuilder.Append($"<orientation radians=\"{Rotation}\"/>\n");
                    prGeneralBuilder.Append("<width metres=\"21.70\"/>\n");
                    prGeneralBuilder.Append($"<unit_experience level=\"{experience}\"/>\n");


                    // CC-171 Phase 10b: collect the commander's accolade abilities (existing
                    // behaviour), then merge the ambusher commander abilities when this army
                    // is the ambusher side of an ambush battle. One capabilities block per
                    // unit; non-ambush output is byte-identical to the previous code.
                    List<string> commanderAbilities = new List<string>();
                    if (accolade != null)
                    {
                        var special_ability = AccoladesAbilities.ReturnAbilitiesKeys(accolade);
                        if (special_ability.primaryKey != "null") commanderAbilities.Add(special_ability.primaryKey);
                        if (special_ability.secundaryKey != "null") commanderAbilities.Add(special_ability.secundaryKey);
                    }
                    if (_ambushUnitSplitActive)
                    {
                        foreach (var ability in AmbushCommanderAbilities)
                            if (!commanderAbilities.Contains(ability)) commanderAbilities.Add(ability);
                    }
                    if (_ambushAmbusheeCommanderAbilitiesActive)
                    {
                        foreach (var ability in AmbushAmbusheeCommanderAbilities)
                            if (!commanderAbilities.Contains(ability)) commanderAbilities.Add(ability);
                    }
                    if (commanderAbilities.Any())
                    {
                        prGeneralBuilder.Append("<unit_capabilities>\n");
                        foreach (var ability in commanderAbilities)
                        {
                            prGeneralBuilder.Append($"<special_ability>{ability}</special_ability>\n");
                        }
                        prGeneralBuilder.Append("</unit_capabilities>\n");
                    }

                    prGeneralBuilder.Append("<general>\n");
                    prGeneralBuilder.Append($"<name>{name}</name>\n");
                    prGeneralBuilder.Append($"<star_rating level=\"{Commander.GetCommanderStarRating()}\"/>\n");
                    prGeneralBuilder.Append("</general>\n");
                    prGeneralBuilder.Append("</unit>\n\n");
                    string PR_General = prGeneralBuilder.ToString();

                    //Add horizontal spacing between units
                    if (direction is "N" || direction is "S")
                        Position.AddUnitXSpacing(direction);
                    else
                    {
                        Position.AddUnitYSpacing(direction);
                    }

                    DeclarationsFile.AddUnitDeclaration("UNIT" + Unit_Script_Name, Unit_Script_Name);
                    BattleScript.SetLocals(Unit_Script_Name, "UNIT" + Unit_Script_Name);
                    Data.units_scripts.Add((Unit_Script_Name, "UNIT" + Unit_Script_Name));
                    AppendBattle(PR_General);
                }

                //Add vertical spacing between units
                if (direction is "N" || direction is "S")
                    Position.AddUnitYSpacing(direction);
                else
                    Position.AddUnitXSpacing(direction);
            }
        }

        public static void AddKnightUnit(KnightSystem Knights, string troopType, string unitScript, int experience, string direction, string? knightNameToDisplay = null)
        {
            if (Position == null)
            {
                Program.Logger.Debug("CRITICAL: BattleFile.Position was null when trying to add a unit. Aborting unit addition.");
                return;
            }

            int numberOfSoldiers = Knights.GetKnightsSoldiers();

            Knights.SetAccolades();
            var accoladesList = Knights.GetAccolades();


            if (numberOfSoldiers == 0) return;

            // CC-171 Phase 10: ambush battles split ambusher units 50/50 across the flanks.
            direction = ApplyAmbushFlankSplit(direction);


            if (experience < 0) experience = 0;
            if (experience > 9) experience = 9;

            for (int i = 0; i < 1; i++)
            {
                Unit_Script_Name = unitScript + i.ToString();

                var prUnitBuilder = new StringBuilder();
                prUnitBuilder.Append($"<unit num_soldiers= \"{numberOfSoldiers}\" script_name= \"{Unit_Script_Name}\">\n");
                prUnitBuilder.Append($"<unit_type type=\"{troopType}\"/>\n");
                prUnitBuilder.Append($"<position x=\"{Position.X}\" y=\"{Position.Y}\"/>\n");
                prUnitBuilder.Append($"<orientation radians=\"{Rotation}\"/>\n");
                prUnitBuilder.Append("<width metres=\"21.70\"/>\n");
                prUnitBuilder.Append($"<unit_experience level=\"{experience}\"/>\n");

                //accolades special abilities
                List<string> validAbilities = new List<string>();
                if (accoladesList != null)
                {
                    foreach (var accolade in accoladesList)
                    {
                        var accoladeAbilites = AccoladesAbilities.ReturnAbilitiesKeys(accolade);
                        if (accoladeAbilites.primaryKey != "null")
                        {
                            validAbilities.Add(accoladeAbilites.primaryKey);
                        }
                        if (accoladeAbilites.secundaryKey != "null")
                        {
                            validAbilities.Add(accoladeAbilites.secundaryKey);
                        }
                    }
                }

                // CC-171 Phase 10b: merge the ambusher unit abilities (knights are
                // non-commander units) when this army is the ambusher side of an
                // ambush battle. Ambushee and non-ambush battles are unchanged.
                if (_ambushUnitSplitActive)
                {
                    foreach (var ability in AmbushUnitAbilities)
                        if (!validAbilities.Contains(ability)) validAbilities.Add(ability);
                }

                if (validAbilities.Any())
                {
                    prUnitBuilder.Append("<unit_capabilities>\n");
                    foreach (var ability in validAbilities)
                    {
                        prUnitBuilder.Append($"<special_ability>{ability}</special_ability>\n");
                    }
                    prUnitBuilder.Append("</unit_capabilities>\n");
                }

                prUnitBuilder.Append("</unit>\n\n");
                string PR_Unit = prUnitBuilder.ToString();

                //Add vertical spacing between units
                if (direction is "N" || direction is "S")
                    Position.AddUnitYSpacing(direction);
                else
                    Position.AddUnitXSpacing(direction);


                DeclarationsFile.AddUnitDeclaration("UNIT" + Unit_Script_Name, Unit_Script_Name);
                BattleScript.SetLocals(Unit_Script_Name, "UNIT" + Unit_Script_Name);
                Data.units_scripts.Add((Unit_Script_Name, "UNIT" + Unit_Script_Name));
                AppendBattle(PR_Unit);
            }

            //Add vertical spacing between units
            if (direction is "N" || direction is "S")
                Position.AddUnitYSpacing(direction);
            else
                Position.AddUnitXSpacing(direction);
        }

        private static void AddAssaultEquipment(Dictionary<string, int> siegeEngines)
        {
            Program.Logger.Debug($"Adding {siegeEngines.Count} types of assault equipment.");
            if (Position == null || Rotation == null)
            {
                Program.Logger.Debug("CRITICAL: Position or Rotation is null when trying to add assault equipment. Aborting.");
                return;
            }

            var assaultEquipmentBuilder = new StringBuilder();
            assaultEquipmentBuilder.Append("<assault_equipment>\n");

            foreach (var entry in siegeEngines)
            {
                string engineKey = entry.Key;
                int quantity = entry.Value;
                Program.Logger.Debug($"Adding {quantity} units of '{engineKey}'.");

                for (int i = 0; i < quantity; i++)
                {
                    assaultEquipmentBuilder.Append($"<assault_equipment_item equipment_name=\"{engineKey}\">\n");
                    assaultEquipmentBuilder.Append($"<position x=\"{Position.X}\" y=\"{Position.Y}\"/>\n");
                    assaultEquipmentBuilder.Append($"<orientation radians=\"{Rotation}\"/>\n");
                    assaultEquipmentBuilder.Append("</assault_equipment_item>\n\n");

                    // Advance position for the next equipment item
                    Position.AddUnitXSpacing(Deployments.beta_GeDirection("attacker"));
                }
            }

            assaultEquipmentBuilder.Append("</assault_equipment>\n\n");
            AppendBattle(assaultEquipmentBuilder.ToString());
            Program.Logger.Debug("Finished adding assault equipment.");
        }


        private static (string x, string y) GetRoutPositionCoordinates(string direction)
        {
            string x = "0.00";
            string y = "0.00";
            string farDistance = "5000.00"; // A large distance off the map

            switch (direction)
            {
                case "N":
                    y = farDistance;
                    break;
                case "S":
                    y = "-" + farDistance;
                    break;
                case "E":
                    x = farDistance;
                    break;
                case "W":
                    x = "-" + farDistance;
                    break;
            }
            return (x, y);
        }

        private static void SetVictoryCondition(Army? army)
        {
            if (army is null) { return; }
            StringBuilder victoryConditions = new StringBuilder();

            // Always add kill_or_rout_enemy
            victoryConditions.Append("<victory_condition>\n");
            victoryConditions.Append("<kill_or_rout_enemy></kill_or_rout_enemy>\n");
            victoryConditions.Append("</victory_condition>\n");

            if (twbattle.BattleState.IsSiegeBattle)
            {
                // In a siege, victory conditions are based on the strategic role (besieger vs. besieged),
                // not the tactical role (attacker/defender in the sally-out).
                // army.CombatSide is "attacker" for besiegers, "defender" for the entire besieged force (garrison + relief).
                string strategic_side = army.CombatSide;

                if (strategic_side == "attacker")
                {
                    // Attacker (besieger) specific conditions for siege
                    victoryConditions.Append("<victory_condition>\n");
                    victoryConditions.Append("<capture_settlement></capture_settlement>\n");
                    victoryConditions.Append("</victory_condition>\n");

                    // Rout position for attacker (same side as deployment)
                    string attackerDeploymentDirection = Deployments.beta_GeDirection("attacker");
                    (string routX, string stringY) = GetRoutPositionCoordinates(attackerDeploymentDirection);
                    victoryConditions.Append($"<rout_position x=\"{routX}\" y=\"{stringY}\"/>\n");
                }
                else // Defender (besieged) specific conditions for siege
                {
                    if (twbattle.BattleState.BattleType == "settlement_standard")
                    {
                        victoryConditions.Append("<starting_tickets>200</starting_tickets>\n");
                    }
                    else // settlement_unfortified or other types
                    {
                        victoryConditions.Append("<starting_tickets>150</starting_tickets>\n");
                    }

                    // Rout position for defender (opposite side of attacker's deployment)
                    string attackerDeploymentDirection = Deployments.beta_GeDirection("attacker");
                    string defenderRoutDirection = Deployments.GetOppositeDirection(attackerDeploymentDirection);
                    (string routX, string routY) = GetRoutPositionCoordinates(defenderRoutDirection);
                    victoryConditions.Append($"<rout_position x=\"{routX}\" y=\"{routY}\"/>\n");
                }

                if (army.IsPlayer())
                {
                    victoryConditions.Append("<deploys_first></deploys_first>\n");
                }
            }
            else // Not a siege battle (field battle)
            {
                // Rout position for field battles (same side as deployment)
                string deploymentDirection = Deployments.beta_GeDirection(army.CombatSide);
                (string routX, string routY) = GetRoutPositionCoordinates(deploymentDirection);
                victoryConditions.Append($"<rout_position x=\"{routX}\" y=\"{routY}\"/>\n");

                // CC-171: In ambush battles, the ambushee (caught side) always deploys first.
                // Non-ambush field battles are unchanged (no deploys_first emitted).
                if (BattleState.AmbushSide != AmbushSide.None && BattleState.IsAmbusheeSide(army.CombatSide))
                {
                    victoryConditions.Append("<deploys_first></deploys_first>\n");
                }
            }

            victoryConditions.Append("\n"); // Add an extra newline for formatting

            AppendBattle(victoryConditions.ToString());
        }

        private static void CloseArmy()
        {
            AppendBattle("</army>\n\n");
        }
        private static void CloseReinforcementArmy()
        {
            AppendBattle("</army>\n\n");
        }

        private static void CloseAlliance()
        {
            AppendBattle("</alliance>\n\n");
        }

        private static void OpenEnemyAlliance()
        {
            AppendBattle("<alliance id=\"1\">\n");
        }

        [SupportedOSPlatform("windows")]
        private static void SetBattleDescription(Army? army, int total_soldiers)
        {
            if (army is null)
            {
                SetBattleDescription("1", total_soldiers);
                return;
            }
            switch (army.CombatSide)
            {
                // 0 = player defender
                // 1 = enemy defender
                case "defender":
                    SetBattleDescription("0", total_soldiers);
                    break;
                case "attacker":
                    SetBattleDescription("1", total_soldiers);
                    break;
                default:
                    SetBattleDescription("1", total_soldiers);
                    break;
            }
        }

        [SupportedOSPlatform("windows")]
        private static void SetBattleDescription(string combat_side, int total_soldiers)
        {
            // 0 = player defender
            // 1 = enemy defender


            string battleType = twbattle.BattleState.BattleType ?? "land_normal";
            string fortificationDamageTags = "";
            string subcultureTag = "";
            string battleScript = "tut_start.lua";

            if (twbattle.BattleState.IsSiegeBattle)
            {
                DeclarationsFile.DeclareSiegeVariables();

                string escalationLevel = twbattle.Sieges.GetHoldingEscalation();
                fortificationDamageTags = Sieges_DataTypes.Fortification.GetFortificationDamageTags(escalationLevel);

                string garrisonCulture = twbattle.Sieges.GetGarrisonCulture();
                string garrisonHeritage = twbattle.Sieges.GetGarrisonHeritage();
                string attilaFaction = UnitMappers_BETA.GetAttilaFaction(garrisonCulture, garrisonHeritage);
                string subculture = UnitMappers_BETA.GetSubculture(attilaFaction);
                if (!string.IsNullOrEmpty(subculture))
                {
                    subcultureTag = $"<subculture>{subculture}</subculture>\n";
                }
                else
                {
                    MessageBox.Show($"Could not determine a subculture for the defending faction '{attilaFaction}'.\n\nThe battle might not load correctly in Total War: Attila.\n\nPlease check your Unit Mapper files.",
                                    "Crusader Conflicts: Subculture Warning",
                                    MessageBoxButtons.OK, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button1, MessageBoxOptions.DefaultDesktopOnly);
                }
            }


            var battleDescriptionBuilder = new StringBuilder();
            battleDescriptionBuilder.Append("<battle_description>\n");
            battleDescriptionBuilder.Append($"<battle_script prepare_for_fade_in=\"false\">{battleScript}</battle_script>\n");
            // CC-171: resolve the night-ambush chance before emitting time_of_day.
            ResolveAmbushNight();
            battleDescriptionBuilder.Append($"<time_of_day>{(_ambushNightEnvironmentKey != null ? "night" : "day")}</time_of_day>\n");
            battleDescriptionBuilder.Append("<season>Summer</season>\n");
            battleDescriptionBuilder.Append("<precipitation_type>snow</precipitation_type>\n");
            battleDescriptionBuilder.Append($"<type>{battleType}</type>\n");
            battleDescriptionBuilder.Append(subcultureTag);
            battleDescriptionBuilder.Append(ModOptions.TimeLimit());
            battleDescriptionBuilder.Append($"<timeout_winning_alliance_index>{combat_side}</timeout_winning_alliance_index>\n");
            battleDescriptionBuilder.Append($"<battlefield_owner_alliance_index>{combat_side}</battlefield_owner_alliance_index>\n");
            battleDescriptionBuilder.Append("<boiling_oil></boiling_oil>\n");
            battleDescriptionBuilder.Append(fortificationDamageTags);
            battleDescriptionBuilder.Append("</battle_description>\n\n");

            battleDescriptionBuilder.Append($"<playable_area dimension=\"{ModOptions.SetMapSize(total_soldiers, twbattle.BattleState.IsSiegeBattle)}\"/>\n\n");

            AppendBattle(battleDescriptionBuilder.ToString());
        }
        private static void SetBattleTerrain(string X, string Y, string weather_key, string game_map)
        {

            // CC-171: night ambush battles use the mapper's Night environment key.
            if (_ambushNightEnvironmentKey != null)
                weather_key = _ambushNightEnvironmentKey;

            string battleMapDefinitionContent;

            if (twbattle.BattleState.IsSiegeBattle)
            {
                var levelUpgradeTag = twbattle.Sieges.GetSettlementBattleMap();
                string escalationLevel = twbattle.Sieges.GetHoldingEscalation();
                string escalationTag = Sieges_DataTypes.Escalation.GetEscalationTileUpgrade(escalationLevel);

                battleMapDefinitionContent = $"<name>{game_map}</name>\n" +
                                             $"<tile_map_position x=\"{X}\" y=\"{Y}\">/</tile_map_position>\n" +
                                             $"{levelUpgradeTag}\n" +
                                             $"{escalationTag}\n";
            }
            else
            {
                battleMapDefinitionContent = $"<name>{game_map}</name>\n" +
                                             $"<tile_map_position x=\"{X}\" y=\"{Y}\">/</tile_map_position>\n";
            }

            var battleTerrainBuilder = new StringBuilder();
            battleTerrainBuilder.Append("<weather>\n");
            battleTerrainBuilder.Append($"<environment_key>{weather_key}</environment_key>\n");
            battleTerrainBuilder.Append("<prevailing_wind x=\"1.00\" y=\"0.00\"/>\n");
            battleTerrainBuilder.Append("</weather>\n\n");
            battleTerrainBuilder.Append("<sea_surface_name>wind_level_4</sea_surface_name>\n\n");
            battleTerrainBuilder.Append("<battle_map_definition>\n");
            battleTerrainBuilder.Append(battleMapDefinitionContent);
            battleTerrainBuilder.Append("</battle_map_definition>\n\n");

            AppendBattle(battleTerrainBuilder.ToString());
        }

        private static void CloseBattle()
        {
            AppendBattle("</battle>\n");
            // Phase 2 (task 2.2): flush the entire buffered battle XML to disk in ONE write.
            FlushBattleBuffer();
        }


    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Text.RegularExpressions;
using System.Text;
using CrusaderWars.data.save_file;
using static CrusaderWars.data.save_file.Writter;
using CrusaderWars.twbattle; // Added for BattleFile access
using System.Globalization; // Added for CultureInfo
using CrusaderWars.armies; // Added for List<Army>


namespace CrusaderWars.data.battle_results
{
    public static class BattleResult
    {

        public static string? CombatID { get; set; }
        public static string? ResultID { get; set; }
        public static string? ProvinceID { get; set; }
        public static string? SiegeID { get; set; }
        public static string? ProvinceName { get; set; }
        public static bool IsAttackerVictorious { get; set; } = false;
        public static double? WarScoreValue { get; set; }
        public static string? WarID { get; set; }
        //public static twbattle.Date FirstDay_Date { get; set; }

        public static string? Original_Player_Combat;
        public static string? Player_CombatResult;
        public static string? Original_Player_CombatResult;


        //Combats
        public static string? Player_Combat;

        public class SuccessorTransferData
        {
            public List<string> LandedDataBlock { get; set; } = new List<string>();
            public string? Culture { get; set; }
            public string? Faith { get; set; }
            public string SlainCharId { get; set; } = "";
            public double Gold { get; set; } = 0;
            public List<string> IncomeBlock { get; set; } = new List<string>();
            public List<string> VassalContractIds { get; set; } = new List<string>();
            public List<string> PlayableDataBlock { get; set; } = new List<string>();
        }

        public static Dictionary<string, SuccessorTransferData> PendingLandedData = new Dictionary<string, SuccessorTransferData>();
        public static HashSet<string> InvalidatedVassalContracts = new HashSet<string>();

        public static void ReadPlayerCombat(string playerID)
        {
            Program.Logger.Debug($"Reading player combat for player ID: {playerID}");
            try
            {
                bool isSearchStarted = false;
                string battleID = "";
                StringBuilder sb = new StringBuilder();
                using (StreamReader sr = new StreamReader(Writter.DataFilesPaths.Combats_Path()))
                {
                    while (!sr.EndOfStream)
                    {
                        string? line = sr.ReadLine();
                        if (line == null) break;
                        if (Regex.IsMatch(line, @"\t\t\d+={"))
                        {
                            battleID = Regex.Match(line, @"\t\t(\d+)={").Groups[1].Value;
                        }
                        else if (line == $"\t\t\t\tcommander={playerID}")
                        {
                            break;
                        }
                    }

                    sr.BaseStream.Position = 0;
                    sr.DiscardBufferedData();

                    while (!sr.EndOfStream)
                    {
                        string? line = sr.ReadLine();
                        if (line == null) break;

                        //Battle ID
                        if (!isSearchStarted && line == $"\t\t{battleID}={{")
                        {
                            sb.AppendLine(line);
                            isSearchStarted = true;
                        }
                        //Battle end line
                        else if (isSearchStarted && line == "\t\t}")
                        {
                            sb.AppendLine(line);
                            isSearchStarted = false;
                            break;
                        }
                        else if (isSearchStarted)
                        {
                            sb.AppendLine(line);
                        }
                    }
                }

                BattleResult.CombatID = battleID;
                Player_Combat = sb.ToString();
                Original_Player_Combat = sb.ToString();
                Program.Logger.Debug("Combat ID - " + battleID);
            }
            catch (Exception ex)
            {
                Program.Logger.Debug($"Error reading player combat: {ex.Message}");
            }



        }

        public static void ReadCombatBlockByProvinceID()
        {
            Program.Logger.Debug($"Searching for combat block using ProvinceID: {ProvinceID}");
            try
            {
                string battle_id = "";
                StringBuilder sb = new StringBuilder();
                using (StreamReader sr = new StreamReader(Writter.DataFilesPaths.Combats_Path()))
                {
                    // First pass to find the battle_id
                    while (!sr.EndOfStream)
                    {
                        string? line = sr.ReadLine();
                        if (line == null) break;
                        if (Regex.IsMatch(line, @"^\t\t\d+={"))
                        {
                            battle_id = Regex.Match(line, @"^\t\t(\d+)={").Groups[1].Value;
                        }
                        else if (line.Trim() == $"province={ProvinceID}")
                        {
                            Program.Logger.Debug($"Found combat block ID: {battle_id} for ProvinceID: {ProvinceID}");
                            break;
                        }
                    }

                    if (string.IsNullOrEmpty(battle_id))
                    {
                        Program.Logger.Debug($"Could not find a combat block for ProvinceID: {ProvinceID}");
                        return;
                    }

                    // Second pass to read the block content
                    sr.BaseStream.Position = 0;
                    sr.DiscardBufferedData();

                    bool isSearchStarted = false;
                    while (!sr.EndOfStream)
                    {
                        string? line = sr.ReadLine();
                        if (line == null) break;

                        if (!isSearchStarted && line == $"\t\t{battle_id}={{")
                        {
                            sb.AppendLine(line);
                            isSearchStarted = true;
                        }
                        else if (isSearchStarted && line == "\t\t}")
                        {
                            sb.AppendLine(line);
                            break;
                        }
                        else if (isSearchStarted)
                        {
                            sb.AppendLine(line);
                        }
                    }
                }

                BattleResult.CombatID = battle_id;
                Player_Combat = sb.ToString();
                Original_Player_Combat = sb.ToString();
                Program.Logger.Debug($"Combat block for ID {battle_id} read successfully.");
            }
            catch (Exception ex)
            {
                Program.Logger.Debug($"Error reading combat block by province ID: {ex.Message}");
            }
        }

        public static void GetPlayerCombatResult()
        {
            Program.Logger.Debug("Getting player combat result...");
            try
            {
                string battle_id = "";
                StringBuilder f = new StringBuilder();
                using (StreamReader sr = new StreamReader(@".\data\save_file_data\CombatResults.txt"))
                {
                    if (twbattle.BattleState.IsSiegeBattle && !twbattle.BattleState.HasReliefArmy && SiegeID != null)
                    {
                        Program.Logger.Debug($"Searching for siege battle result using SiegeID: {SiegeID}");
                        string? current_result_block_id = null;
                        while (!sr.EndOfStream)
                        {
                            string? line = sr.ReadLine();
                            if (line == null) break;

                            Match idMatch = Regex.Match(line, @"\t\t(\d+)={");
                            if (idMatch.Success)
                            {
                                current_result_block_id = idMatch.Groups[1].Value;
                            }
                            else if (line.Trim() == $"siege={SiegeID}") // Trim for safety
                            {
                                battle_id = current_result_block_id ?? ""; // Use the last captured ID
                                Program.Logger.Debug(
                                    $"Found siege battle result block ID: {battle_id} for SiegeID: {SiegeID}");
                                break;
                            }
                        }
                    }
                    else
                    {
                        Program.Logger.Debug($"Searching for field battle result using ProvinceID: {ProvinceID}");
                        while (!sr.EndOfStream)
                        {
                            string? line = sr.ReadLine();
                            if (line == null) break;
                            if (Regex.IsMatch(line, @"\t\t\d+={"))
                            {
                                battle_id = Regex.Match(line, @"\t\t(\d+)={").Groups[1].Value;
                            }
                            else if (line.Trim() == $"location={ProvinceID}")
                            {
                                Program.Logger.Debug(
                                    $"Found field battle result block ID: {battle_id} for ProvinceID: {ProvinceID}");
                                break;
                            }
                        }
                    }

                    sr.BaseStream.Position = 0;
                    sr.DiscardBufferedData();

                    bool isSearchStarted = false;
                    while (!sr.EndOfStream)
                    {
                        string? line = sr.ReadLine();
                        if (line == null) break;
                        if (line == $"\t\t{battle_id}={{")
                        {
                            f.AppendLine(line);
                            isSearchStarted = true;
                        }
                        else if (isSearchStarted && line.Contains("\t\t\tstart_date="))
                        {
                            f.AppendLine(line);
                            Match date = Regex.Match(line, @"(?<year>\d+).(?<month>\d+).(?<day>\d+)");
                            string year = date.Groups["year"].Value,
                                month = date.Groups["month"].Value,
                                day = date.Groups["day"].Value;
                            //FirstDay_Date = new twbattle.Date(Int32.Parse(year), Int32.Parse(month), Int32.Parse(day));

                        }
                        else if (isSearchStarted && line == "\t\t}")
                        {
                            f.AppendLine(line);
                            isSearchStarted = false;
                            break;
                        }
                        else if (isSearchStarted)
                        {
                            f.AppendLine(line);
                        }
                    }
                }

                BattleResult.ResultID = battle_id;
                Player_CombatResult = f.ToString();
                Original_Player_CombatResult = f.ToString();
                Program.Logger.Debug("ResultID - " + battle_id);
                Program.Logger.Debug("All combat results were read successfully");
            }
            catch (Exception ex)
            {
                Program.Logger.Debug($"Error reading all combat results: {ex.Message}");
            }



        }

        public static void GetPlayerSiege()
        {
            Program.Logger.Debug("Getting player siege data...");
            try
            {
                string siege_id = "";
                string siegesPath = CrusaderWars.data.save_file.Writter.DataFilesPaths.Sieges_Path();

                // First pass: Find the correct siege_id
                using (StreamReader sr = new StreamReader(siegesPath))
                {
                    string? current_siege_id = null;
                    while (!sr.EndOfStream)
                    {
                        string? line = sr.ReadLine();
                        if (line == null) break;

                        if (Regex.IsMatch(line, @"\t\t\d+={"))
                        {
                            current_siege_id = Regex.Match(line, @"\t\t(\d+)={").Groups[1].Value;
                        }
                        else if (line.Trim() == $"province={ProvinceID}" && current_siege_id != null)
                        {
                            // We found the province, so the last siege_id we saw is the correct one.
                            siege_id = current_siege_id;
                            break;
                        }
                    }
                }

                if (string.IsNullOrEmpty(siege_id))
                {
                    Program.Logger.Debug($"Could not find a siege for ProvinceID: {ProvinceID}");
                    return;
                }

                BattleResult.SiegeID = siege_id;
                Program.Logger.Debug("SiegeID - " + siege_id);
                Program.Logger.Debug("Siege ID identified. No further modification to Sieges.txt in GetPlayerSiege.");
            }
            catch (Exception ex)
            {
                Program.Logger.Debug($"Error getting player siege data: {ex.Message}");
            }
        }

        public static void SendToSaveFile(string filePath)
        {
            Program.Logger.Debug($"Sending battle results to save file: {filePath}");

            Writter.SendDataToFile(filePath);
            Program.Logger.Debug("Resetting data and collecting garbage.");
            Data.Reset();
            Player_Combat = "";
            ProvinceName = null;
            GC.Collect();
        }

        public static void CalculateAndSetWarScore(List<Army> attacker_armies, List<Army> defender_armies)
        {
            Program.Logger.Debug("Calculating and setting war score...");
            double newWarScore = CalculateWarScore(attacker_armies, defender_armies);
            WarScoreValue = newWarScore;
            Program.Logger.Debug($"War score calculated and set to: {newWarScore}");
        }





        //---------------------------------//
        //----------Functions--------------//
        //---------------------------------//
        public static (bool searchStarted, bool isCommander, CommanderSystem? commander, bool isKnight, Knight? knight, Army? army)
            SearchCharacters(string char_id, List<Army> armies)
        {
            // Program.Logger.Debug($"Searching for character ID: {char_id}");
            foreach (Army army in armies)
            {
                if (army == null) continue; // Added null check for army
                if (army.Commander != null && army.Commander.ID == char_id)
                {
                    Program.Logger.Debug($"Commander {char_id} found in army {army.ID}.");
                    return (true, true, army.Commander, false, null, army);
                }
                else if (army.Knights?.GetKnightsList() != null)
                {
                    foreach (Knight knight_u in army.Knights.GetKnightsList())
                    {
                        if (knight_u.GetID() == char_id)
                        {
                            Program.Logger.Debug($"Knight {char_id} found in army {army.ID}.");
                            return (true, false, null, true, knight_u, army);
                        }
                    }
                }

                if (army.MergedArmies != null)
                {
                    foreach (Army mergedArmy in army.MergedArmies)
                    {
                        if (mergedArmy == null) continue; // Added null check for mergedArmy
                        if (mergedArmy.Commander != null && mergedArmy.Commander.ID == char_id)
                        {
                            Program.Logger.Debug(
                                $"Commander {char_id} found in merged army {mergedArmy.ID} (part of main army {army.ID}).");
                            return (true, true, mergedArmy.Commander, false, null, army);
                        }
                        else if (mergedArmy.Knights?.GetKnightsList() != null)
                        {
                            foreach (Knight knight_u in mergedArmy.Knights.GetKnightsList())
                            {
                                if (knight_u.GetID() == char_id)
                                {
                                    Program.Logger.Debug(
                                        $"Knight {char_id} found in merged army {mergedArmy.ID} (part of main army {army.ID}).");
                                    return (true, false, null, true, knight_u, army);
                                }
                            }
                        }
                    }
                }
            }

            // Program.Logger.Debug($"Character ID: {char_id} not found in any army.");
            return (false, false, null, false, null, null);
        }

        public static void DetermineCharacterFates(List<Army> allArmies)
        {
            Program.Logger.Debug("Determining character fates and extracting succession data...");

            using (StreamReader streamReader = new StreamReader(Writter.DataFilesPaths.Living_Path()))
            {
                string? line;
                while ((line = streamReader.ReadLine()) != null)
                {
                    if (Regex.IsMatch(line, @"^\d+={"))
                    {
                        string char_id = Regex.Match(line, @"\d+").Value;
                        List<string> charBlock = new List<string> { line };
                        int braceCount = line.Count(c => c == '{') - line.Count(c => c == '}');
                        while (braceCount > 0 && (line = streamReader.ReadLine()) != null)
                        {
                            charBlock.Add(line);
                            braceCount += line.Count(c => c == '{');
                            braceCount -= line.Count(c => c == '}');
                        }

                        var searchData = SearchCharacters(char_id, allArmies);
                        if (searchData.searchStarted && searchData.army != null)
                        {
                            bool hasFallen = (searchData.isCommander && searchData.commander != null && searchData.commander.hasFallen) || (searchData.isKnight && searchData.knight != null && searchData.knight.HasFallen());
                            if (hasFallen)
                            {
                                string? traitsLine = charBlock.FirstOrDefault(l => l.Trim().StartsWith("traits={"));

                                if (traitsLine != null)
                                {
                                    bool wasOnLosingSide = (searchData.army.CombatSide == "attacker" && !IsAttackerVictorious) ||
                                                           (searchData.army.CombatSide == "defender" && IsAttackerVictorious);

                                    (bool isSlain, bool isCaptured, string newTraits) healthResult = (false, false, traitsLine);
                                    if (searchData.isCommander && searchData.commander != null)
                                    {
                                        healthResult = searchData.commander.Health(traitsLine, wasOnLosingSide);
                                        searchData.commander.IsSlain = healthResult.isSlain;
                                        searchData.commander.IsPrisoner = healthResult.isCaptured;
                                    }
                                    else if (searchData.isKnight && searchData.knight != null) // isKnight
                                    {
                                        healthResult = searchData.knight.Health(traitsLine, wasOnLosingSide);
                                        searchData.knight.IsSlain = healthResult.isSlain;
                                        searchData.knight.IsPrisoner = healthResult.isCaptured;
                                    }

                                    if (healthResult.isSlain)
                                    {
                                        ExtractSuccessionData(char_id, charBlock);
                                    }
                                }
                            }
                        }
                    }
                }
            }
            Program.Logger.Debug("Finished determining character fates.");
        }

        private static void ExtractSuccessionData(string slainCharId, List<string> charBlock)
        {
            int landedDataStart = charBlock.FindIndex(l => l.Trim() == "landed_data={");
            if (landedDataStart == -1) return;

            List<string> landedBlock = new List<string>();
            int braceCount = 0;
            string? successorId = null;

            for (int i = landedDataStart; i < charBlock.Count; i++)
            {
                string line = charBlock[i];
                landedBlock.Add(line);
                braceCount += line.Count(c => c == '{');
                braceCount -= line.Count(c => c == '}');

                if (line.Trim().StartsWith("succession={"))
                {
                    Match m = Regex.Match(line, @"succession=\{\s*(\d+)");
                    if (m.Success) successorId = m.Groups[1].Value;
                }
                if (braceCount == 0) break;
            }

            if (!string.IsNullOrEmpty(successorId))
            {
                var data = new SuccessorTransferData { LandedDataBlock = landedBlock, SlainCharId = slainCharId };

                // Extract Gold and Income from alive_data
                int aliveDataIdx = charBlock.FindIndex(l => l.Trim() == "alive_data={");
                if (aliveDataIdx != -1)
                {
                    int goldIdx = charBlock.FindIndex(aliveDataIdx, l => l.Trim() == "gold={");
                    if (goldIdx != -1)
                    {
                        string valLine = charBlock[goldIdx + 1];
                        Match mGold = Regex.Match(valLine, @"value=([\d\.-]+)");
                        if (mGold.Success && double.TryParse(mGold.Groups[1].Value, NumberStyles.Any, CultureInfo.InvariantCulture, out double gVal))
                        {
                            data.Gold = gVal;
                        }
                    }

                    int incomeIdx = charBlock.FindIndex(aliveDataIdx, l => l.Trim() == "income={");
                    if (incomeIdx != -1)
                    {
                        int bCount = 0;
                        for (int i = incomeIdx; i < charBlock.Count; i++)
                        {
                            data.IncomeBlock.Add(charBlock[i]);
                            bCount += charBlock[i].Count(c => c == '{');
                            bCount -= charBlock[i].Count(c => c == '}');
                            if (bCount == 0) break;
                        }
                    }
                }

                string? cultureLine = charBlock.FirstOrDefault(l => l.Trim().StartsWith("culture="));
                string? faithLine = charBlock.FirstOrDefault(l => l.Trim().StartsWith("faith="));
                if (cultureLine != null) data.Culture = Regex.Match(cultureLine, @"culture=(.+)").Groups[1].Value;
                if (faithLine != null) data.Faith = Regex.Match(faithLine, @"faith=(.+)").Groups[1].Value;

                // Extract vassal contract IDs using brace counting for proper multi-line support
                int vassalContractsStart = charBlock.FindIndex(l => l.Trim().StartsWith("vassal_contracts={"));
                if (vassalContractsStart != -1)
                {
                    string landedBlockStr = string.Join("\n", charBlock.Skip(landedDataStart));
                    int startIndex = landedBlockStr.IndexOf("vassal_contracts={");
                    if (startIndex != -1)
                    {
                        int contractBraceCount = 0;
                        startIndex += "vassal_contracts={".Length;
                        var endIndex = startIndex;

                        // Use brace counting to find the matching closing brace
                        for (int i = startIndex; i < landedBlockStr.Length; i++)
                        {
                            if (landedBlockStr[i] == '{')
                                contractBraceCount++;
                            else if (landedBlockStr[i] == '}')
                            {
                                if (contractBraceCount == 0)
                                {
                                    endIndex = i;
                                    break;
                                }
                                contractBraceCount--;
                            }
                        }

                        if (endIndex > startIndex)
                        {
                            var contractsContent = landedBlockStr.Substring(startIndex, endIndex - startIndex);
                            var contractIds = contractsContent.Split(new[] { ' ', '\t', '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries);
                            data.VassalContractIds.AddRange(contractIds);
                            Program.Logger.Debug($"Extracted {contractIds.Length} vassal contract IDs for slain character {slainCharId}");
                        }
                    }
                }

                // Extract playable_data
                int playableDataStart = charBlock.FindIndex(l => l.Trim() == "playable_data={");
                if (playableDataStart != -1)
                {
                    int pBraceCount = 0;
                    for (int i = playableDataStart; i < charBlock.Count; i++)
                    {
                        data.PlayableDataBlock.Add(charBlock[i]);
                        pBraceCount += charBlock[i].Count(c => c == '{');
                        pBraceCount -= charBlock[i].Count(c => c == '}');
                        if (pBraceCount == 0) break;
                    }
                    Program.Logger.Debug($"Extracted playable_data block for slain character {slainCharId}.");
                }

                PendingLandedData[successorId] = data;
                Program.Logger.Debug($"Slain character {slainCharId} identified successor {successorId}. Data queued for transfer.");
            }
        }

        /// <summary>
        /// Injects the cc_ambush_flag variable into a character block's alive_data.variables.data
        /// using CK3's own save format (verified against a real save:
        /// alive_data={ variables={ data={ { flag=NAME data={} } } } }). Returns false when the
        /// block has no alive_data (dead character) or the structure is unexpected - the flag is
        /// then skipped, never guessed at.
        /// </summary>
        private static bool InjectAmbushVariable(List<string> charBlock)
        {
            const string flagEntry = "{ flag=cc_ambush_flag data={} }";

            int aliveIdx = charBlock.FindIndex(l => l.Trim() == "alive_data={");
            if (aliveIdx == -1) return false;

            // Find the end of the alive_data block (brace-balanced from its opening line).
            int aliveDepth = 0, aliveEnd = -1;
            for (int i = aliveIdx; i < charBlock.Count; i++)
            {
                aliveDepth += charBlock[i].Count(c => c == '{');
                aliveDepth -= charBlock[i].Count(c => c == '}');
                if (aliveDepth <= 0 && i > aliveIdx) { aliveEnd = i; break; }
            }
            if (aliveEnd == -1) return false;

            // Find variables={ inside alive_data.
            int varIdx = -1;
            for (int i = aliveIdx + 1; i < aliveEnd; i++)
            {
                if (charBlock[i].Trim() == "variables={") { varIdx = i; break; }
            }

            if (varIdx == -1)
            {
                // No variables block yet: create it as the first entry inside alive_data.
                string indent = charBlock[aliveIdx].Substring(0, charBlock[aliveIdx].IndexOf('{')) + "\t";
                charBlock.InsertRange(aliveIdx + 1, new[]
                {
                    indent + "variables={",
                    indent + "\tdata={ " + flagEntry + " }",
                    indent + "}"
                });
                return true;
            }

            // variables exists: locate its data={ child and the end of the variables block.
            int varDepth = 0, varEnd = -1, dataIdx = -1;
            for (int i = varIdx; i < charBlock.Count; i++)
            {
                if (dataIdx == -1 && i > varIdx && charBlock[i].Trim() == "data={") dataIdx = i;
                varDepth += charBlock[i].Count(c => c == '{');
                varDepth -= charBlock[i].Count(c => c == '}');
                if (varDepth <= 0 && i > varIdx) { varEnd = i; break; }
            }
            if (varEnd == -1) return false;

            if (dataIdx != -1 && dataIdx < varEnd)
            {
                // Insert the flag as the first entry inside the existing data block.
                string indent = charBlock[dataIdx].Substring(0, charBlock[dataIdx].IndexOf('{')) + "\t";
                charBlock.Insert(dataIdx + 1, indent + flagEntry);
            }
            else
            {
                // variables exists but has no data child: add one.
                string indent = charBlock[varIdx].Substring(0, charBlock[varIdx].IndexOf('{')) + "\t";
                charBlock.Insert(varIdx + 1, indent + "data={ " + flagEntry + " }");
            }
            return true;
        }

        /// <summary>
        /// CC-171 Phase 5: writes the cc_ambush_flag variable into the living.txt character
        /// blocks of the ambusher side's commander and knights, so the CK3 on_action
        /// (cc_battle_outcome_winner) can apply cc_ambush_advantage_modifier when the battle
        /// outcome is processed after reload. CK3 stores character variables as
        /// alive_data={ variables={ data={ { flag=NAME data={} } } } }; the flag is injected
        /// there so has_variable = cc_ambush_flag reads it. No-op when no ambush occurred.
        /// </summary>
        public static void EditAmbushFlags(List<Army> attacker_armies, List<Army> defender_armies)
        {
            if (twbattle.BattleState.AmbushSide == twbattle.AmbushSide.None)
            {
                Program.Logger.Debug("No ambush this battle - skipping ambush flag write.");
                return;
            }

            // Collect the ambusher side's armies: Player -> IsPlayer(), Ai -> IsEnemy().
            bool ambusherIsPlayer = twbattle.BattleState.AmbushSide == twbattle.AmbushSide.Player;
            var ambusherArmies = attacker_armies.Concat(defender_armies)
                .Where(a => ambusherIsPlayer ? a.IsPlayer() : a.IsEnemy())
                .ToList();

            // Fallback: map via the combat side recorded by ResolveAmbush if the army flags
            // came up empty (e.g. sides not yet assigned).
            if (!ambusherArmies.Any() && !string.IsNullOrEmpty(twbattle.BattleState.AmbushAmbusherCombatSide))
            {
                string side = twbattle.BattleState.AmbushAmbusherCombatSide;
                ambusherArmies = (side == "attacker" ? attacker_armies : defender_armies).ToList();
                Program.Logger.Debug($"Ambush flag: army flags empty, fell back to combat side '{side}' ({ambusherArmies.Count} armies).");
            }

            if (!ambusherArmies.Any())
            {
                Program.Logger.Debug("Ambush flag: no ambusher-side armies found - skipping ambush flag write.");
                return;
            }

            // Collect the ambusher side's commander and knight character IDs.
            var ambusherCharIds = new HashSet<string>();
            foreach (var army in ambusherArmies)
            {
                if (army.Commander != null && !string.IsNullOrEmpty(army.Commander.ID))
                    ambusherCharIds.Add(army.Commander.ID);
                if (army.Knights != null)
                {
                    foreach (var knight in army.Knights.GetKnightsList() ?? new List<Knight>())
                    {
                        if (!string.IsNullOrEmpty(knight.GetID()))
                            ambusherCharIds.Add(knight.GetID());
                    }
                }
                // Merged armies can carry their own commanders/knights.
                if (army.MergedArmies != null)
                {
                    foreach (var merged in army.MergedArmies)
                    {
                        if (merged.Commander != null && !string.IsNullOrEmpty(merged.Commander.ID))
                            ambusherCharIds.Add(merged.Commander.ID);
                        if (merged.Knights != null)
                        {
                            foreach (var knight in merged.Knights.GetKnightsList() ?? new List<Knight>())
                            {
                                if (!string.IsNullOrEmpty(knight.GetID()))
                                    ambusherCharIds.Add(knight.GetID());
                            }
                        }
                    }
                }
            }

            if (!ambusherCharIds.Any())
            {
                Program.Logger.Debug("Ambush flag: no ambusher commander/knight IDs found - skipping ambush flag write.");
                return;
            }

            Program.Logger.Debug($"Writing cc_ambush_flag to {ambusherCharIds.Count} ambusher character(s): {string.Join(", ", ambusherCharIds)}");

            // CC-171 BUG FIX: read from the TEMP file (EditLivingFile's output) so the
            // flag is layered on top of the already-edited living data. Reading the
            // original here would overwrite the temp file and lose every EditLivingFile
            // change (dead_data, prison_data, court_data, gold/landed transfers).
            // Writing back to the same temp path is safe: EditLivingFile has fully
            // finished by the time this runs (called after it in ProcessBattle).
            string livingPath = Writter.DataTEMPFilesPaths.Living_Path();
            string tempPath = Writter.DataTEMPFilesPaths.Living_Path();
            if (!File.Exists(livingPath) || new FileInfo(livingPath).Length == 0)
            {
                Program.Logger.Debug($"Ambush flag: edited living.txt not found or empty at '{livingPath}' - skipping.");
                return;
            }

            int flagsWritten = 0;
            using (StreamReader streamReader = new StreamReader(livingPath))
            using (StreamWriter streamWriter = new StreamWriter(tempPath))
            {
                streamWriter.NewLine = "\n";
                string? line;

                while ((line = streamReader.ReadLine()) != null)
                {
                    if (Regex.IsMatch(line, @"^\d+={")) // Start of a character block
                    {
                        string char_id = Regex.Match(line, @"\d+").Value;

                        if (ambusherCharIds.Contains(char_id))
                        {
                            // Buffer the whole character block (brace-balanced), same as EditLivingFile.
                            List<string> charBlock = new List<string> { line };
                            int braceCount = line.Count(c => c == '{') - line.Count(c => c == '}');
                            while (braceCount > 0 && (line = streamReader.ReadLine()) != null)
                            {
                                charBlock.Add(line);
                                braceCount += line.Count(c => c == '{');
                                braceCount -= line.Count(c => c == '}');
                            }

                            if (InjectAmbushVariable(charBlock))
                            {
                                flagsWritten++;
                                Program.Logger.Debug($"Ambush flag written to character {char_id}.");
                            }
                            else
                            {
                                Program.Logger.Debug($"Ambush flag NOT written to character {char_id}: no alive_data block (dead character or unexpected format).");
                            }

                            foreach (string blockLine in charBlock)
                                streamWriter.WriteLine(blockLine);

                            continue;
                        }
                    }

                    streamWriter.WriteLine(line);
                }
            }

            Program.Logger.Debug($"Ambush flag write complete: {flagsWritten} of {ambusherCharIds.Count} targeted character block(s) updated.");
        }
        public static void EditLivingFile(List<Army> attacker_armies, List<Army> defender_armies)
        {
            Program.Logger.Debug("Editing Living file...");
            var allArmies = attacker_armies.Concat(defender_armies).ToList();
            string? playerCharId = DataSearch.Player_Character?.GetID();
            if (playerCharId is null) { return; }
            string? playerHeirId = DataSearch.Player_Heir_ID;

            // --- Determine which combat side corresponds to the "left" side from CK3 log data ---
            string leftSideCombatRole = "";
            string leftSideParticipantId = CK3LogData.LeftSide.GetMainParticipant().id;
            if (!string.IsNullOrEmpty(leftSideParticipantId))
            {
                if (attacker_armies.Any(a => a.Owner?.GetID() == leftSideParticipantId || a.Commander?.GetID() == leftSideParticipantId || (a.MergedArmies != null && a.MergedArmies.Any(ma => ma.Owner?.GetID() == leftSideParticipantId || ma.Commander?.GetID() == leftSideParticipantId))))
                {
                    leftSideCombatRole = "attacker";
                }
                else if (defender_armies.Any(a => a.Owner?.GetID() == leftSideParticipantId || a.Commander?.GetID() == leftSideParticipantId || (a.MergedArmies != null && a.MergedArmies.Any(ma => ma.Owner?.GetID() == leftSideParticipantId || ma.Commander?.GetID() == leftSideParticipantId))))
                {
                    leftSideCombatRole = "defender";
                }
            }
            Program.Logger.Debug($"Determined Left Side combat role: {leftSideCombatRole}");

            bool playerIsSlain = allArmies.Any(a => a.Commander?.ID == playerCharId && a.Commander.IsSlain);
            if (!playerIsSlain)
            {
                playerIsSlain = allArmies.Any(a => a.Knights?.GetKnightsList().Any(k => k.GetID() == playerCharId && k.IsSlain) ?? false);
            }
            if (playerIsSlain) Program.Logger.Debug($"Player character {playerCharId} was slain.");

            EditPlayerCharacterFiles(playerIsSlain, playerHeirId);

            // --- Clean up Court Positions for slain characters ---
            EditCourtPositionsFile(allArmies);

            // --- Update Vassal Contracts for slain characters ---
            EditVassalContractsFile();

            // --- Update Opinions for slain characters ---
            EditOpinionsFile(allArmies);

            // --- Apply changes and write to temp file ---
            Program.Logger.Debug("Living file: Applying pre-determined fates...");
            using (StreamReader streamReader = new StreamReader(Writter.DataFilesPaths.Living_Path()))
            using (StreamWriter streamWriter = new StreamWriter(Writter.DataTEMPFilesPaths.Living_Path()))
            {
                streamWriter.NewLine = "\n";
                string? line;

                while ((line = streamReader.ReadLine()) != null)
                {
                    if (Regex.IsMatch(line, @"^\d+={")) // Start of a character block
                    {
                        List<string> charBlock = new List<string> { line };
                        string char_id = Regex.Match(line, @"\d+").Value;

                        int braceCount = line.Count(c => c == '{') - line.Count(c => c == '}');
                        while (braceCount > 0 && (line = streamReader.ReadLine()) != null)
                        {
                            charBlock.Add(line);
                            braceCount += line.Count(c => c == '{');
                            braceCount -= line.Count(c => c == '}');
                        }

                        var searchData = SearchCharacters(char_id, allArmies);
                        if (searchData.searchStarted && searchData.army != null)
                        {
                            bool isSlain = (searchData.isCommander && searchData.commander != null && searchData.commander.IsSlain) || (searchData.isKnight && searchData.knight != null && searchData.knight.HasFallen());
                            bool isCaptured = (searchData.isCommander && searchData.commander != null && searchData.commander.IsPrisoner) || (searchData.isKnight && searchData.knight != null && searchData.knight.IsPrisoner);

                            // Remove court_data if employer was slain
                            int courtDataIdx = charBlock.FindIndex(l => l.Trim() == "court_data={");
                            if (courtDataIdx != -1)
                            {
                                int employerLineIdx = charBlock.FindIndex(courtDataIdx, l => l.Trim().StartsWith("employer="));
                                if (employerLineIdx != -1)
                                {
                                    string employerId = Regex.Match(charBlock[employerLineIdx], @"employer=(\d+)").Groups[1].Value;
                                    var employerSearch = SearchCharacters(employerId, allArmies);
                                    bool employerSlain = (employerSearch.isCommander && employerSearch.commander != null && employerSearch.commander.IsSlain) || (employerSearch.isKnight && employerSearch.knight != null && employerSearch.knight.HasFallen());

                                    if (employerSlain)
                                    {
                                        int courtDataEndIdx = -1;
                                        int courtBraceCount = 0;
                                        for (int i = courtDataIdx; i < charBlock.Count; i++)
                                        {
                                            courtBraceCount += charBlock[i].Count(c => c == '{');
                                            courtBraceCount -= charBlock[i].Count(c => c == '}');
                                            if (courtBraceCount == 0) { courtDataEndIdx = i; break; }
                                        }
                                        if (courtDataEndIdx != -1)
                                        {
                                            string indentation = charBlock[courtDataIdx].Substring(0, charBlock[courtDataIdx].IndexOf("court_data="));
                                            charBlock.RemoveRange(courtDataIdx, courtDataEndIdx - courtDataIdx + 1);
                                            charBlock.Insert(courtDataIdx, $"{indentation}court_data={{\n{indentation}}}");
                                            Program.Logger.Debug($"Emptied court_data for {char_id} because employer {employerId} was slain.");
                                        }
                                    }
                                }
                            }

                            // Update employer for courtiers if their liege was slain
                            foreach (var kvp in PendingLandedData)
                            {
                                string successorId = kvp.Key;
                                var transfer = kvp.Value;

                                if (courtDataIdx != -1)
                                {
                                    int employerIdx = charBlock.FindIndex(courtDataIdx, l => l.Trim().StartsWith("employer="));
                                    if (employerIdx != -1 && charBlock[employerIdx].Contains(transfer.SlainCharId))
                                    {
                                        // If this character is a successor, they cannot be their own courtier or remain in the slain liege's court.
                                        // We empty the court_data block for all successors found in the slain liege's court.
                                        if (PendingLandedData.ContainsKey(char_id))
                                        {
                                            int courtDataEndIdx = -1;
                                            int courtBraceCount = 0;
                                            for (int i = courtDataIdx; i < charBlock.Count; i++)
                                            {
                                                courtBraceCount += charBlock[i].Count(c => c == '{');
                                                courtBraceCount -= charBlock[i].Count(c => c == '}');
                                                if (courtBraceCount == 0) { courtDataEndIdx = i; break; }
                                            }

                                            if (courtDataEndIdx != -1)
                                            {
                                                string indentation = charBlock[courtDataIdx].Substring(0, charBlock[courtDataIdx].IndexOf("court_data="));
                                                charBlock.RemoveRange(courtDataIdx, courtDataEndIdx - courtDataIdx + 1);
                                                charBlock.Insert(courtDataIdx, $"{indentation}court_data={{\n{indentation}}}");
                                                Program.Logger.Debug($"Emptied court_data for successor {char_id} as they were previously in the court of slain {transfer.SlainCharId}.");
                                            }
                                        }
                                        else
                                        {
                                            // This is a regular courtier, update their employer to the successor.
                                            string indentation = charBlock[employerIdx].Substring(0, charBlock[employerIdx].IndexOf("employer="));
                                            charBlock[employerIdx] = $"{indentation}employer={successorId}";

                                            // Update join_court_date to current date
                                            string currentDate = $"{Date.Year}.{Date.Month}.{Date.Day}";
                                            int courtDataEndIdx = -1;
                                            int courtBraceCount = 0;
                                            for (int i = courtDataIdx; i < charBlock.Count; i++)
                                            {
                                                courtBraceCount += charBlock[i].Count(c => c == '{');
                                                courtBraceCount -= charBlock[i].Count(c => c == '}');
                                                if (courtBraceCount == 0) { courtDataEndIdx = i; break; }
                                            }

                                            if (courtDataEndIdx != -1)
                                            {
                                                int joinDateIdx = charBlock.FindIndex(courtDataIdx, courtDataEndIdx - courtDataIdx + 1, l => l.Trim().StartsWith("join_court_date="));
                                                if (joinDateIdx != -1)
                                                {
                                                    charBlock[joinDateIdx] = $"{indentation}join_court_date={currentDate}";
                                                }
                                                else
                                                {
                                                    charBlock.Insert(employerIdx + 1, $"{indentation}join_court_date={currentDate}");
                                                }
                                            }

                                            Program.Logger.Debug($"Updated courtier {char_id} employer from {transfer.SlainCharId} to successor {successorId} and updated join_court_date.");
                                        }
                                    }
                                }
                            }

                            if (isSlain)
                            {
                                Program.Logger.Debug($"Character {char_id} was slain. Adding dead_data block and removing alive_data and landed_data blocks.");

                                // Remove landed_data
                                int landedIdx = charBlock.FindIndex(l => l.Trim() == "landed_data={");
                                if (landedIdx != -1)
                                {
                                    int bCount = 0;
                                    int endIdx = -1;
                                    for (int i = landedIdx; i < charBlock.Count; i++)
                                    {
                                        bCount += charBlock[i].Count(c => c == '{');
                                        bCount -= charBlock[i].Count(c => c == '}');
                                        if (bCount == 0) { endIdx = i; break; }
                                    }
                                    if (endIdx != -1) charBlock.RemoveRange(landedIdx, endIdx - landedIdx + 1);
                                }

                                // Remove court_data
                                int courtIdx = charBlock.FindIndex(l => l.Trim() == "court_data={");
                                if (courtIdx != -1)
                                {
                                    int bCount = 0;
                                    int endIdx = -1;
                                    for (int i = courtIdx; i < charBlock.Count; i++)
                                    {
                                        bCount += charBlock[i].Count(c => c == '{');
                                        bCount -= charBlock[i].Count(c => c == '}');
                                        if (bCount == 0) { endIdx = i; break; }
                                    }
                                    if (endIdx != -1) charBlock.RemoveRange(courtIdx, endIdx - courtIdx + 1);
                                }

                                // Remove playable_data
                                int playableIdx = charBlock.FindIndex(l => l.Trim() == "playable_data={");
                                if (playableIdx != -1)
                                {
                                    int bCount = 0;
                                    int endIdx = -1;
                                    for (int i = playableIdx; i < charBlock.Count; i++)
                                    {
                                        bCount += charBlock[i].Count(c => c == '{');
                                        bCount -= charBlock[i].Count(c => c == '}');
                                        if (bCount == 0) { endIdx = i; break; }
                                    }
                                    if (endIdx != -1) charBlock.RemoveRange(playableIdx, endIdx - playableIdx + 1);
                                }

                                int aliveDataStartIndex = charBlock.FindIndex(l => l.Trim() == "alive_data={");
                                if (aliveDataStartIndex != -1)
                                {
                                    int aliveDataEndIndex = -1;
                                    int aliveBraceCount = 0;
                                    for (int i = aliveDataStartIndex; i < charBlock.Count; i++)
                                    {
                                        aliveBraceCount += charBlock[i].Count(c => c == '{');
                                        aliveBraceCount -= charBlock[i].Count(c => c == '}');
                                        if (aliveBraceCount == 0)
                                        {
                                            aliveDataEndIndex = i;
                                            break;
                                        }
                                    }
                                    if (aliveDataEndIndex != -1)
                                    {
                                        charBlock.RemoveRange(aliveDataStartIndex, aliveDataEndIndex - aliveDataStartIndex + 1);
                                    }
                                }

                                int closingBraceIndex = charBlock.FindLastIndex(l => l.Trim() == "}");
                                if (closingBraceIndex != -1)
                                {
                                    charBlock.Insert(closingBraceIndex, "\tdead_data={");
                                    charBlock.Insert(closingBraceIndex + 1, $"\t\tdate={Date.Year}.{Date.Month}.{Date.Day}");
                                    charBlock.Insert(closingBraceIndex + 2, "\t\treason=death_battle");
                                    charBlock.Insert(closingBraceIndex + 3, "\t}");
                                }
                            }
                            else // Not slain, but could be wounded and/or captured
                            {
                                bool wasOnLosingSide = (searchData.army.CombatSide == "attacker" && !IsAttackerVictorious) ||
                                                       (searchData.army.CombatSide == "defender" && IsAttackerVictorious);

                                int traitsLineIndex = charBlock.FindIndex(l => l.Trim().StartsWith("traits={"));
                                if (traitsLineIndex != -1)
                                {
                                    (bool _, bool __, string newTraits) healthResult = (false, false, charBlock[traitsLineIndex]);
                                    if (searchData.isCommander && searchData.commander != null)
                                    {
                                        healthResult = searchData.commander.Health(charBlock[traitsLineIndex], wasOnLosingSide);
                                    }
                                    else if (searchData.isKnight && searchData.knight != null) // isKnight
                                    {
                                        healthResult = searchData.knight.Health(charBlock[traitsLineIndex], wasOnLosingSide);
                                    }
                                    charBlock[traitsLineIndex] = healthResult.newTraits;
                                }

                                if (isCaptured)
                                {
                                    string imprisonerId = "";
                                    bool isCharacterOnLeftSide = !string.IsNullOrEmpty(leftSideCombatRole) && searchData.army.CombatSide == leftSideCombatRole;

                                    if (isCharacterOnLeftSide)
                                    {
                                        imprisonerId = CK3LogData.RightSide.GetMainParticipant().id;
                                    }
                                    else
                                    {
                                        imprisonerId = CK3LogData.LeftSide.GetMainParticipant().id;
                                    }

                                    if (string.IsNullOrEmpty(imprisonerId))
                                    {
                                        if (isCharacterOnLeftSide)
                                        {
                                            imprisonerId = CK3LogData.RightSide.GetCommander().id;
                                        }
                                        else
                                        {
                                            imprisonerId = CK3LogData.LeftSide.GetCommander().id;
                                        }
                                        Program.Logger.Debug($"Could not find main participant for imprisoner. Falling back to main commander of winning side. Imprisoner ID: {imprisonerId}");
                                    }

                                    if (!string.IsNullOrEmpty(imprisonerId))
                                    {
                                        string dateString = $"{Date.Year}.{Date.Month}.{Date.Day}";
                                        var prisonBlock = new List<string>
                                        {
                                            "\t\tprison_data={",
                                            $"\t\t\timprisoner={imprisonerId}",
                                            $"\t\t\tdate={dateString}",
                                            $"\t\t\timprison_type_date={dateString}",
                                            "\t\t\ttype=house_arrest",
                                            "\t\t}"
                                        };
                                        int aliveDataIndex = charBlock.FindIndex(l => l.Trim() == "alive_data={");
                                        if (aliveDataIndex != -1)
                                        {
                                            charBlock.InsertRange(aliveDataIndex + 1, prisonBlock);
                                            Program.Logger.Debug($"Character {char_id} captured by {imprisonerId}. Adding prison_data block.");
                                        }
                                        else
                                        {
                                            Program.Logger.Debug($"Warning: Could not find alive_data block for captured character {char_id}.");
                                        }
                                    }
                                    else
                                    {
                                        Program.Logger.Debug($"Warning: Could not determine an imprisoner for captured character {char_id}.");
                                    }
                                }
                            }
                        }

                        if (playerIsSlain && playerHeirId != null && char_id == playerHeirId)
                        {
                            Program.Logger.Debug($"Player was slain. Adding 'was_player=yes' to heir {playerHeirId}.");
                            int playableDataIndex = charBlock.FindIndex(l => l.Trim() == "playable_data={");
                            if (playableDataIndex != -1)
                            {
                                charBlock.Insert(playableDataIndex + 1, "\t\twas_player=yes");
                            }
                            else
                            {
                                Program.Logger.Debug($"Warning: Could not find playable_data block for heir {playerHeirId}.");
                            }
                        }

                        if (PendingLandedData.ContainsKey(char_id))
                        {
                            ApplyLandedDataTransfer(char_id, charBlock);
                        }

                        // Update employer for courtiers if their liege was slain
                        foreach (var kvp in PendingLandedData)
                        {
                            string successorId = kvp.Key;
                            var transfer = kvp.Value;

                            int courtDataIdx = charBlock.FindIndex(l => l.Trim() == "court_data={");
                            if (courtDataIdx != -1)
                            {
                                int employerIdx = charBlock.FindIndex(courtDataIdx, l => l.Trim().StartsWith("employer="));
                                if (employerIdx != -1 && charBlock[employerIdx].Contains(transfer.SlainCharId))
                                {
                                    // If this character is a successor, they cannot be their own courtier or remain in the slain liege's court.
                                    // We empty the court_data block for all successors found in the slain liege's court.
                                    if (PendingLandedData.ContainsKey(char_id))
                                    {
                                        int courtDataEndIdx = -1;
                                        int courtBraceCount = 0;
                                        for (int i = courtDataIdx; i < charBlock.Count; i++)
                                        {
                                            courtBraceCount += charBlock[i].Count(c => c == '{');
                                            courtBraceCount -= charBlock[i].Count(c => c == '}');
                                            if (courtBraceCount == 0) { courtDataEndIdx = i; break; }
                                        }

                                        if (courtDataEndIdx != -1)
                                        {
                                            string indentation = charBlock[courtDataIdx].Substring(0, charBlock[courtDataIdx].IndexOf("court_data="));
                                            charBlock.RemoveRange(courtDataIdx, courtDataEndIdx - courtDataIdx + 1);
                                            charBlock.Insert(courtDataIdx, $"{indentation}court_data={{\n{indentation}}}");
                                            Program.Logger.Debug($"Emptied court_data for successor {char_id} as they were previously in the court of slain {transfer.SlainCharId}.");
                                        }
                                    }
                                    else
                                    {
                                        // This is a regular courtier, update their employer to the successor.
                                        string indentation = charBlock[employerIdx].Substring(0, charBlock[employerIdx].IndexOf("employer="));
                                        charBlock[employerIdx] = $"{indentation}employer={successorId}";

                                        // Update join_court_date to current date
                                        string currentDate = $"{Date.Year}.{Date.Month}.{Date.Day}";
                                        int courtDataEndIdx = -1;
                                        int courtBraceCount = 0;
                                        for (int i = courtDataIdx; i < charBlock.Count; i++)
                                        {
                                            courtBraceCount += charBlock[i].Count(c => c == '{');
                                            courtBraceCount -= charBlock[i].Count(c => c == '}');
                                            if (courtBraceCount == 0) { courtDataEndIdx = i; break; }
                                        }

                                        if (courtDataEndIdx != -1)
                                        {
                                            int joinDateIdx = charBlock.FindIndex(courtDataIdx, courtDataEndIdx - courtDataIdx + 1, l => l.Trim().StartsWith("join_court_date="));
                                            if (joinDateIdx != -1)
                                            {
                                                charBlock[joinDateIdx] = $"{indentation}join_court_date={currentDate}";
                                            }
                                            else
                                            {
                                                charBlock.Insert(employerIdx + 1, $"{indentation}join_court_date={currentDate}");
                                            }
                                        }

                                        Program.Logger.Debug($"Updated courtier {char_id} employer from {transfer.SlainCharId} to successor {successorId} and updated join_court_date.");
                                    }
                                }
                            }
                        }

                        foreach (var blockLine in charBlock)
                        {
                            streamWriter.WriteLine(blockLine);
                        }
                    }
                    else
                    {
                        streamWriter.WriteLine(line);
                    }
                }
            }
            Program.Logger.Debug("Finished editing Living file.");
        }

        private static List<string> RemoveCourtPositionsFromLandedData(List<string> landedBlock)
        {
            int cpIdx = landedBlock.FindIndex(l => l.Trim().StartsWith("court_positions={"));
            if (cpIdx == -1) return landedBlock;

            int braceCount = 0;
            int endIdx = -1;
            for (int i = cpIdx; i < landedBlock.Count; i++)
            {
                braceCount += landedBlock[i].Count(c => c == '{');
                braceCount -= landedBlock[i].Count(c => c == '}');
                if (braceCount == 0)
                {
                    endIdx = i;
                    break;
                }
            }

            if (endIdx != -1)
            {
                landedBlock.RemoveRange(cpIdx, endIdx - cpIdx + 1);
                Program.Logger.Debug("Removed court_positions from transferred landed_data block.");
            }

            return landedBlock;
        }

        private static void ApplyLandedDataTransfer(string successorId, List<string> charBlock)
        {
            var transferData = PendingLandedData[successorId];
            Program.Logger.Debug($"Applying landed_data transfer to successor {successorId}.");

            // Remove court_positions from the block being transferred to prevent duplicate/invalid entries
            transferData.LandedDataBlock = RemoveCourtPositionsFromLandedData(transferData.LandedDataBlock);

            // Copy missing culture/faith after ethnicity (or fallback fields)
            if (transferData.Culture != null || transferData.Faith != null)
            {
                bool hasCulture = charBlock.Any(l => l.Trim().StartsWith("culture="));
                bool hasFaith = charBlock.Any(l => l.Trim().StartsWith("faith="));

                if (!hasCulture || !hasFaith)
                {
                    int insertIdx = charBlock.FindIndex(l => l.Trim().StartsWith("ethnicity="));
                    if (insertIdx == -1) insertIdx = charBlock.FindIndex(l => l.Trim().StartsWith("nickname_text="));
                    if (insertIdx == -1) insertIdx = charBlock.FindIndex(l => l.Trim().StartsWith("birth="));
                    if (insertIdx == -1) insertIdx = 0; // Fallback to start of block if no markers found

                    // Insert Faith first, then Culture, so Culture ends up above Faith if both are inserted
                    if (!hasFaith && transferData.Faith != null)
                    {
                        charBlock.Insert(insertIdx + 1, $"\tfaith={transferData.Faith}");
                    }
                    if (!hasCulture && transferData.Culture != null)
                    {
                        charBlock.Insert(insertIdx + 1, $"\tculture={transferData.Culture}");
                    }
                }
            }

            int existingLandedIdx = charBlock.FindIndex(l => l.Trim() == "landed_data={");
            if (existingLandedIdx == -1)
            {
                // Ensure successor is not in their own succession list before inserting
                int succIdx = transferData.LandedDataBlock.FindIndex(l => l.Trim().StartsWith("succession={"));
                if (succIdx != -1)
                {
                    string line = transferData.LandedDataBlock[succIdx];
                    var ids = Regex.Match(line, @"succession=\{\s*(.*?)\s*\}").Groups[1].Value
                        .Split(' ', StringSplitOptions.RemoveEmptyEntries).ToList();
                    if (ids.Remove(successorId))
                    {
                        string indentation = line.Substring(0, line.IndexOf("succession="));
                        transferData.LandedDataBlock[succIdx] = $"{indentation}succession={{ {string.Join(" ", ids)} }}";
                        Program.Logger.Debug($"Removed successor {successorId} from their own succession list during transfer.");
                    }
                }

                // Remove invalidated vassal contracts
                int vcIdx = transferData.LandedDataBlock.FindIndex(l => l.Trim().StartsWith("vassal_contracts={"));
                if (vcIdx != -1)
                {
                    string line = transferData.LandedDataBlock[vcIdx];
                    var ids = Regex.Match(line, @"vassal_contracts=\{\s*(.*?)\s*\}").Groups[1].Value
                        .Split(' ', StringSplitOptions.RemoveEmptyEntries).ToList();
                    int originalCount = ids.Count;
                    ids = ids.Where(id => !InvalidatedVassalContracts.Contains(id)).ToList();
                    if (ids.Count != originalCount)
                    {
                        string indentation = line.Substring(0, line.IndexOf("vassal_contracts="));
                        transferData.LandedDataBlock[vcIdx] = $"{indentation}vassal_contracts={{ {string.Join(" ", ids)} }}";
                        Program.Logger.Debug($"Removed {originalCount - ids.Count} invalidated vassal contracts from transferred landed_data for {successorId}.");
                    }
                }
                // Update became_ruler_date
                int dateIdx = transferData.LandedDataBlock.FindIndex(l => l.Trim().StartsWith("became_ruler_date="));
                string newDateLine = $"\t\tbecame_ruler_date={Date.Year}.{Date.Month}.{Date.Day}";
                if (dateIdx != -1) transferData.LandedDataBlock[dateIdx] = newDateLine;
                else transferData.LandedDataBlock.Insert(1, newDateLine);

                int insertPos = charBlock.FindLastIndex(l => l.Trim() == "}");
                if (insertPos != -1) charBlock.InsertRange(insertPos, transferData.LandedDataBlock);
            }
            else
            {
                // Merge logic
                List<string> mergedLanded = transferData.LandedDataBlock;
                int bCount = 0;
                int endIdx = -1;
                List<string> successorLanded = new List<string>();
                for (int i = existingLandedIdx; i < charBlock.Count; i++)
                {
                    successorLanded.Add(charBlock[i]);
                    bCount += charBlock[i].Count(c => c == '{');
                    bCount -= charBlock[i].Count(c => c == '}');
                    if (bCount == 0) { endIdx = i; break; }
                }

                Func<List<string>, string, string> getField = (block, field) =>
                {
                    var line = block.FirstOrDefault(l => l.Trim().StartsWith(field + "={"));
                    return line != null ? Regex.Match(line, field + @"=\{\s*(.*?)\s*\}").Groups[1].Value : "";
                };

                Action<List<string>, string, string> setField = (block, field, val) =>
                {
                    int idx = block.FindIndex(l => l.Trim().StartsWith(field + "={"));
                    if (idx != -1) block[idx] = Regex.Replace(block[idx], field + @"=\{.*?\}", field + "={ " + val + " }");
                };

                foreach (string field in new[] { "domain", "vassal_contracts", "succession" })
                {
                    var slainVals = getField(mergedLanded, field).Split(' ', StringSplitOptions.RemoveEmptyEntries);
                    var succVals = getField(successorLanded, field).Split(' ', StringSplitOptions.RemoveEmptyEntries);
                    var combined = slainVals.Concat(succVals).Distinct().ToList();
                    if (field == "succession") combined.Remove(successorId);
                    if (field == "vassal_contracts") combined = combined.Where(id => !InvalidatedVassalContracts.Contains(id)).ToList();
                    setField(successorLanded, field, string.Join(" ", combined));
                }

                // Cleanup council
                var councilLineIdx = successorLanded.FindIndex(l => l.Trim().StartsWith("council={"));
                if (councilLineIdx != -1)
                {
                    var councilVals = Regex.Match(successorLanded[councilLineIdx], @"council=\{\s*(.*?)\s*\}").Groups[1].Value
                        .Split(' ', StringSplitOptions.RemoveEmptyEntries).ToList();
                    if (councilVals.Remove(successorId))
                        successorLanded[councilLineIdx] = "		council={ " + string.Join(" ", councilVals) + " }";
                }

                // Update became_ruler_date
                int dateIdx = successorLanded.FindIndex(l => l.Trim().StartsWith("became_ruler_date="));
                string newDateLine = $"\t\tbecame_ruler_date={Date.Year}.{Date.Month}.{Date.Day}";
                if (dateIdx != -1) successorLanded[dateIdx] = newDateLine;
                else successorLanded.Insert(1, newDateLine);

                charBlock.RemoveRange(existingLandedIdx, endIdx - existingLandedIdx + 1);
                charBlock.InsertRange(existingLandedIdx, successorLanded);
            }

            // Transfer Playable Data
            if (transferData.PlayableDataBlock.Any())
            {
                Program.Logger.Debug($"Applying playable_data transfer to successor {successorId}.");
                List<string> playableBlock = new List<string>(transferData.PlayableDataBlock);

                // Modify knights list
                int knightsIdx = playableBlock.FindIndex(l => l.Trim().StartsWith("knights={"));
                if (knightsIdx != -1)
                {
                    string line = playableBlock[knightsIdx];
                    var ids = Regex.Match(line, @"knights=\{\s*(.*?)\s*\}").Groups[1].Value
                        .Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).ToList();

                    if (ids.Remove(successorId))
                    {
                        string indentation = line.Substring(0, line.IndexOf("knights="));
                        playableBlock[knightsIdx] = $"{indentation}knights={{ {string.Join(" ", ids)} }}";
                        Program.Logger.Debug($"Removed successor {successorId} from transferred knights list.");
                    }
                }

                // Handle diarchy_successor
                string? successorSuccessorId = null;
                int succPlayableIdxInCharBlock = charBlock.FindIndex(l => l.Trim() == "playable_data={");
                if (succPlayableIdxInCharBlock != -1)
                {
                    int diarchyIdx = charBlock.FindIndex(succPlayableIdxInCharBlock, l => l.Trim().StartsWith("diarchy_successor="));
                    if (diarchyIdx != -1)
                    {
                        successorSuccessorId = Regex.Match(charBlock[diarchyIdx], @"diarchy_successor=(\d+)").Groups[1].Value;
                    }
                }

                int transferDiarchyIdx = playableBlock.FindIndex(l => l.Trim().StartsWith("diarchy_successor="));
                if (transferDiarchyIdx != -1)
                {
                    if (!string.IsNullOrEmpty(successorSuccessorId))
                    {
                        string indentation = playableBlock[transferDiarchyIdx].Substring(0, playableBlock[transferDiarchyIdx].IndexOf("diarchy_successor="));
                        playableBlock[transferDiarchyIdx] = $"{indentation}diarchy_successor={successorSuccessorId}";
                        Program.Logger.Debug($"Updated diarchy_successor in transferred playable_data to {successorSuccessorId}.");
                    }
                    else
                    {
                        playableBlock.RemoveAt(transferDiarchyIdx);
                        Program.Logger.Debug("Removed diarchy_successor from transferred playable_data as successor has no heir.");
                    }
                }

                // Insert the modified playable_data block into the successor's character block
                // It should replace any existing playable_data block the successor might have.
                if (succPlayableIdxInCharBlock != -1)
                {
                    // Remove existing block
                    int bCount = 0;
                    int endIdx = -1;
                    for (int i = succPlayableIdxInCharBlock; i < charBlock.Count; i++)
                    {
                        bCount += charBlock[i].Count(c => c == '{');
                        bCount -= charBlock[i].Count(c => c == '}');
                        if (bCount == 0) { endIdx = i; break; }
                    }
                    if (endIdx != -1)
                    {
                        charBlock.RemoveRange(succPlayableIdxInCharBlock, endIdx - succPlayableIdxInCharBlock + 1);
                        charBlock.InsertRange(succPlayableIdxInCharBlock, playableBlock);
                        Program.Logger.Debug($"Replaced existing playable_data for successor {successorId}.");
                    }
                }
                else
                {
                    // Insert new block
                    int insertPos = charBlock.FindLastIndex(l => l.Trim() == "}");
                    if (insertPos != -1)
                    {
                        charBlock.InsertRange(insertPos, playableBlock);
                        Program.Logger.Debug($"Inserted new playable_data for successor {successorId}.");
                    }
                }
            }

            // Transfer Gold and Income to successor's alive_data
            int succAliveIdx = charBlock.FindIndex(l => l.Trim() == "alive_data={");
            if (succAliveIdx != -1)
            {
                // Update Gold
                if (transferData.Gold != 0)
                {
                    int goldIdx = charBlock.FindIndex(succAliveIdx, l => l.Trim() == "gold={");
                    if (goldIdx != -1)
                    {
                        int valIdx = goldIdx + 1;
                        Match m = Regex.Match(charBlock[valIdx], @"value=([\d\.-]+)");
                        if (m.Success && double.TryParse(m.Groups[1].Value, NumberStyles.Any, CultureInfo.InvariantCulture, out double currentGold))
                        {
                            double newGold = currentGold + transferData.Gold;
                            string indentation = charBlock[valIdx].Substring(0, charBlock[valIdx].IndexOf("value="));
                            charBlock[valIdx] = $"{indentation}value={newGold.ToString("F3", CultureInfo.InvariantCulture)}";
                            Program.Logger.Debug($"Transferred {transferData.Gold} gold from slain {transferData.SlainCharId} to successor {successorId}. New total: {newGold}");
                        }
                    }
                    else
                    {
                        // Successor has no gold block, create one
                        charBlock.InsertRange(succAliveIdx + 1, new List<string> {
                            "\t\tgold={",
                            $"\t\t\tvalue={transferData.Gold.ToString("F3", CultureInfo.InvariantCulture)}",
                            "\t\t}"
                        });
                    }
                }

                // Copy Income if successor doesn't have it
                if (transferData.IncomeBlock.Any())
                {
                    int succIncomeIdx = charBlock.FindIndex(succAliveIdx, l => l.Trim() == "income={");
                    if (succIncomeIdx == -1)
                    {
                        charBlock.InsertRange(succAliveIdx + 1, transferData.IncomeBlock);
                        Program.Logger.Debug($"Copied income block from slain {transferData.SlainCharId} to successor {successorId}.");
                    }
                }
            }
        }


        public static void EditVassalContractsFile()
        {
            Program.Logger.Debug("Editing Vassal Contracts file...");
            string path = Writter.DataFilesPaths.VassalContracts_Path();
            string tempPath = Writter.DataTEMPFilesPaths.VassalContracts_Path();

            if (!File.Exists(path))
            {
                Program.Logger.Debug("VassalContracts.txt not found. Skipping.");
                return;
            }

            InvalidatedVassalContracts.Clear();
            string currentDate = $"{Date.Year}.{Date.Month}.{Date.Day}";
            var successorLookup = PendingLandedData.ToDictionary(kvp => kvp.Value.SlainCharId, kvp => kvp.Key);

            using (StreamReader sr = new StreamReader(path))
            using (StreamWriter sw = new StreamWriter(tempPath))
            {
                sw.NewLine = "\n";
                string? line;
                while ((line = sr.ReadLine()) != null)
                {
                    if (Regex.IsMatch(line, @"^\s*\d+={"))
                    {
                        string contractId = Regex.Match(line, @"^\s*(\d+)={").Groups[1].Value;
                        List<string> block = new List<string> { line };
                        int braceCount = line.Count(c => c == '{') - line.Count(c => c == '}');
                        while (braceCount > 0 && (line = sr.ReadLine()) != null)
                        {
                            block.Add(line);
                            braceCount += line.Count(c => c == '{');
                            braceCount -= line.Count(c => c == '}');
                        }

                        bool isModified = false;

                        int vassalIdx = block.FindIndex(l => l.Trim().StartsWith("vassal="));
                        int liegeIdx = block.FindIndex(l => l.Trim().StartsWith("liege="));

                        string? currentVassalId = (vassalIdx != -1) ? Regex.Match(block[vassalIdx], @"vassal=(\d+)").Groups[1].Value : null;
                        string? currentLiegeId = (liegeIdx != -1) ? Regex.Match(block[liegeIdx], @"liege=(\d+)").Groups[1].Value : null;

                        // Update Liege if slain
                        if (currentLiegeId != null && successorLookup.TryGetValue(currentLiegeId, out string? liegeSuccessorId))
                        {
                            string indent = block[liegeIdx].Substring(0, block[liegeIdx].IndexOf("liege="));
                            block[liegeIdx] = $"{indent}liege={liegeSuccessorId}";
                            currentLiegeId = liegeSuccessorId;
                            isModified = true;
                            Program.Logger.Debug($"Contract {contractId}: Updated liege from slain character to successor {liegeSuccessorId}.");
                        }

                        // Update Vassal if slain
                        if (currentVassalId != null && successorLookup.TryGetValue(currentVassalId, out string? vassalSuccessorId))
                        {
                            string indent = block[vassalIdx].Substring(0, block[vassalIdx].IndexOf("vassal="));
                            block[vassalIdx] = $"{indent}vassal={vassalSuccessorId}";
                            currentVassalId = vassalSuccessorId;
                            isModified = true;
                            Program.Logger.Debug($"Contract {contractId}: Updated vassal from slain character to successor {vassalSuccessorId}.");
                        }

                        // Self-contract check: if vassal and liege are the same after updates, invalidate the contract.
                        if (currentVassalId != null && currentLiegeId != null && currentVassalId == currentLiegeId)
                        {
                            sw.WriteLine($"\t{contractId}=none");
                            InvalidatedVassalContracts.Add(contractId);
                            Program.Logger.Debug($"Contract {contractId}: Vassal and Liege are the same ({currentVassalId}). Setting to none.");
                            continue;
                        }

                        // Update date if modified
                        if (isModified)
                        {
                            int dateIdx = block.FindIndex(l => l.Trim().StartsWith("date="));
                            if (dateIdx != -1)
                            {
                                string indent = block[dateIdx].Substring(0, block[dateIdx].IndexOf("date="));
                                block[dateIdx] = $"{indent}date={currentDate}";
                            }
                            else
                            {
                                int insertPosition = block.FindLastIndex(l => l.Trim() == "}") - 1;
                                if (insertPosition >= 0)
                                {
                                    string indent = block[insertPosition].Substring(0, block[insertPosition].TakeWhile(char.IsWhiteSpace).Count());
                                    block.Insert(insertPosition, $"{indent}\tdate={currentDate}");
                                }
                            }
                        }

                        foreach (var bLine in block) sw.WriteLine(bLine);
                    }
                    else
                    {
                        sw.WriteLine(line);
                    }
                }
            }
        }

        public static void EditCourtPositionsFile(List<Army> allArmies)
        {
            Program.Logger.Debug("Editing Court Positions file...");
            string path = Writter.DataFilesPaths.CourtPositions_Path();
            string tempPath = Writter.DataTEMPFilesPaths.CourtPositions_Path();

            if (!File.Exists(path))
            {
                Program.Logger.Debug("CourtPositions.txt not found. Skipping.");
                return;
            }

            var successorLookup = PendingLandedData.ToDictionary(kvp => kvp.Value.SlainCharId, kvp => kvp.Key);

            using (StreamReader sr = new StreamReader(path))
            using (StreamWriter sw = new StreamWriter(tempPath))
            {
                sw.NewLine = "\n";
                string? line;
                while ((line = sr.ReadLine()) != null)
                {
                    if (Regex.IsMatch(line, @"^\s*\d+={"))
                    {
                        string contractId = Regex.Match(line, @"^\s*(\d+)={").Groups[1].Value;
                        List<string> block = new List<string> { line };
                        int braceCount = line.Count(c => c == '{') - line.Count(c => c == '}');
                        while (braceCount > 0 && (line = sr.ReadLine()) != null)
                        {
                            block.Add(line);
                            braceCount += line.Count(c => c == '{');
                            braceCount -= line.Count(c => c == '}');
                        }

                        int employerIdx = block.FindIndex(l => l.Trim().StartsWith("employer="));
                        int employeeIdx = block.FindIndex(l => l.Trim().StartsWith("employee="));

                        string? originalEmployerId = (employerIdx != -1) ? Regex.Match(block[employerIdx], @"=(\d+)").Groups[1].Value : null;
                        string? originalEmployeeId = (employeeIdx != -1) ? Regex.Match(block[employeeIdx], @"=(\d+)").Groups[1].Value : null;

                        string? currentEmployerId = originalEmployerId;
                        string? currentEmployeeId = originalEmployeeId;

                        // Check and update employer
                        if (currentEmployerId != null && successorLookup.TryGetValue(currentEmployerId, out string? employerSuccessorId))
                        {
                            string indentation = block[employerIdx].Substring(0, block[employerIdx].IndexOf("employer="));
                            block[employerIdx] = $"{indentation}employer={employerSuccessorId}";
                            currentEmployerId = employerSuccessorId; // update for the self-check
                            Program.Logger.Debug($"Court Position {contractId}: Updated employer from slain {originalEmployerId} to successor {employerSuccessorId}.");
                        }

                        // Check and update employee
                        if (currentEmployeeId != null && successorLookup.TryGetValue(currentEmployeeId, out string? employeeSuccessorId))
                        {
                            string indentation = block[employeeIdx].Substring(0, block[employeeIdx].IndexOf("employee="));
                            block[employeeIdx] = $"{indentation}employee={employeeSuccessorId}";
                            currentEmployeeId = employeeSuccessorId; // update for the self-check
                            Program.Logger.Debug($"Court Position {contractId}: Updated employee from slain {originalEmployeeId} to successor {employeeSuccessorId}.");
                        }

                        // Self-employment check
                        if (currentEmployerId != null && currentEmployeeId != null && currentEmployerId == currentEmployeeId)
                        {
                            sw.WriteLine($"\t{contractId}=none");
                            Program.Logger.Debug($"Court Position {contractId}: Set to none because employer and employee are the same character ({currentEmployerId}).");
                            continue; // Skip writing the block
                        }

                        // Fallback: Original logic to remove if a character is slain and has no successor
                        bool employerSlain = originalEmployerId != null && allArmies.Any(a => (a.Commander?.ID == originalEmployerId && a.Commander.IsSlain) || (a.Knights?.GetKnightsList().Any(k => k.GetID() == originalEmployerId && k.IsSlain) ?? false));
                        bool employeeSlain = originalEmployeeId != null && allArmies.Any(a => (a.Commander?.ID == originalEmployeeId && a.Commander.IsSlain) || (a.Knights?.GetKnightsList().Any(k => k.GetID() == originalEmployeeId && k.IsSlain) ?? false));

                        bool employerReplaced = currentEmployerId != originalEmployerId;
                        bool employeeReplaced = currentEmployeeId != originalEmployeeId;

                        if ((employerSlain && !employerReplaced) || (employeeSlain && !employeeReplaced))
                        {
                            sw.WriteLine($"\t{contractId}=none");
                            Program.Logger.Debug($"Court Position {contractId}: Set to none because a participant was slain without a successor.");
                            continue;
                        }

                        // If we get here, write the block (modified or original)
                        foreach (var bLine in block)
                        {
                            sw.WriteLine(bLine);
                        }
                    }
                    else
                    {
                        sw.WriteLine(line);
                    }
                }
            }
        }

        public static void EditPlayerCharacterFiles(bool playerIsSlain, string? playerHeirId)
        {
            Program.Logger.Debug("Editing Player Character files...");
            string playedCharPath = Writter.DataFilesPaths.PlayedCharacter_Path();
            string playedCharTempPath = Writter.DataTEMPFilesPaths.PlayedCharacter_Path();
            string currentlyPlayedPath = Writter.DataFilesPaths.CurrentlyPlayedCharacters_Path();
            string currentlyPlayedTempPath = Writter.DataTEMPFilesPaths.CurrentlyPlayedCharacters_Path();

            if (!playerIsSlain || string.IsNullOrEmpty(playerHeirId))
            {
                Program.Logger.Debug("Player not slain or no heir. Copying original player character files to temp.");
                if (File.Exists(playedCharPath)) File.Copy(playedCharPath, playedCharTempPath, true);
                if (File.Exists(currentlyPlayedPath)) File.Copy(currentlyPlayedPath, currentlyPlayedTempPath, true);
                return;
            }

            Program.Logger.Debug($"Player slain, heir is {playerHeirId}. Modifying player character files.");

            // --- Edit PlayedCharacter.txt ---
            if (File.Exists(playedCharPath))
            {
                string content = File.ReadAllText(playedCharPath);

                // NEW: Update the main character ID to the heir, replacing only the first occurrence.
                Regex mainCharRegex = new Regex(@"(^\s*character=)\d+", RegexOptions.Multiline);
                content = mainCharRegex.Replace(content, $"${{1}}{playerHeirId}", 1);
                Program.Logger.Debug($"Updated main character ID to heir ID {playerHeirId}.");

                string newLegacyEntry = $"\t\t{{\n\t\t\tcharacter={playerHeirId}\n\t\t\tdate={Date.Year}.{Date.Month}.{Date.Day}\n\t\t\twars={{ 0 0 0 0 }}\n\t\t}}";

                // Corrected Regex: Use a lookahead to find the closing brace of the legacy block,
                // which is followed by another property. This is more robust than assuming it's at the end of the file.
                Regex legacyRegex = new Regex(@"(legacy\s*=\s*{[\s\S]*?)(?=\s*\}\s*\w+\s*=)", RegexOptions.Multiline);
                Match legacyMatch = legacyRegex.Match(content);

                if (legacyMatch.Success)
                {
                    // Check if the last non-whitespace character in the matched group is a closing brace.
                    // If so, we need to add a space. Otherwise, we add a newline and tab.
                    string separator = legacyMatch.Groups[1].Value.TrimEnd().EndsWith("}") ? " " : "\n\t\t";

                    // The lookahead in the regex ensures we don't consume the closing brace.
                    // We replace the matched part (everything up to the brace) with itself plus the new entry.
                    string replacement = $"{legacyMatch.Groups[1].Value}{separator}{newLegacyEntry}";
                    content = legacyRegex.Replace(content, replacement, 1);
                    Program.Logger.Debug("Added new legacy entry to played_character block.");
                }
                else
                {
                    Program.Logger.Debug("Warning: Could not find legacy block in PlayedCharacter.txt to add heir.");
                }
                File.WriteAllText(playedCharTempPath, content);
            }

            // --- Edit CurrentlyPlayedCharacters.txt ---
            if (File.Exists(currentlyPlayedPath))
            {
                string content = File.ReadAllText(currentlyPlayedPath);
                string updatedContent = Regex.Replace(content, @"(currently_played_characters={\s*)\d+", "${1}" + playerHeirId);
                File.WriteAllText(currentlyPlayedTempPath, updatedContent);
                Program.Logger.Debug($"Updated currently_played_characters to heir ID {playerHeirId}.");
            }
        }

        private static double CalculateWarScore(List<Army> attacker_armies, List<Army> defender_armies)
        {
            Program.Logger.Debug("Calculating dynamic war score with 'Battle Impact' algorithm...");

            var winningArmies = IsAttackerVictorious ? attacker_armies : defender_armies;
            var losingArmies = IsAttackerVictorious ? defender_armies : attacker_armies;

            // --- STAGE 1: Calculate Battle Impact Score (0-100) ---

            // 1.1: Calculate Casualty Rates
            double totalLosingStart = losingArmies.Where(a => a != null).SelectMany(a => a.CasualitiesReports ?? Enumerable.Empty<UnitCasualitiesReport>()).Sum(r => r.GetStarting());
            double totalLosingEnd = losingArmies.Where(a => a != null).SelectMany(a => a.CasualitiesReports ?? Enumerable.Empty<UnitCasualitiesReport>()).Sum(r => r.GetAliveAfterPursuit() != -1 ? r.GetAliveAfterPursuit() : r.GetAliveBeforePursuit());
            double loserCasualtyRate = (totalLosingStart > 0) ? (totalLosingStart - totalLosingEnd) / totalLosingStart : 0;

            double totalWinningStart = winningArmies.Where(a => a != null).SelectMany(a => a.CasualitiesReports ?? Enumerable.Empty<UnitCasualitiesReport>()).Sum(r => r.GetStarting());
            double totalWinningEnd = winningArmies.Where(a => a != null).SelectMany(a => a.CasualitiesReports ?? Enumerable.Empty<UnitCasualitiesReport>()).Sum(r => r.GetAliveAfterPursuit() != -1 ? r.GetAliveAfterPursuit() : r.GetAliveBeforePursuit());
            double winnerCasualtyRate = (totalWinningStart > 0) ? (totalWinningStart - totalWinningEnd) / totalWinningStart : 0;

            // 1.2: Calculate Impact Components
            double casualtyImpact = loserCasualtyRate * 40.0;
            double victoryMarginImpact = Math.Max(0, loserCasualtyRate - winnerCasualtyRate) * 30.0;
            double characterImpact = 0;

            foreach (var army in losingArmies.Where(a => a != null))
            {
                if (army.Commander != null)
                {
                    if (army.Commander.IsMainCommander())
                    {
                        if (army.Commander.IsSlain) characterImpact += 15.0;
                        else if (army.Commander.IsPrisoner) characterImpact += 10.0;
                    }
                    else // Other commanders
                    {
                        if (army.Commander.IsSlain) characterImpact += 1.5;
                        else if (army.Commander.IsPrisoner) characterImpact += 0.75;
                    }
                }

                if (army.Knights != null)
                {
                    foreach (var knight in army.Knights.GetKnightsList())
                    {
                        if (knight.IsSlain) characterImpact += 1.5;
                        else if (knight.IsPrisoner) characterImpact += 0.75;
                    }
                }
            }

            double totalImpactScore = Math.Clamp(casualtyImpact + victoryMarginImpact + characterImpact, 0, 100);

            Program.Logger.Debug($"Battle Impact Score: Casualty({casualtyImpact:F2}/40) + Margin({victoryMarginImpact:F2}/30) + Character({characterImpact:F2}) = {totalImpactScore:F2}");

            // --- STAGE 2: Convert Impact Score to Final War Score ---
            double normalizedImpact = totalImpactScore / 100.0;
            double finalWarScore = Math.Pow(normalizedImpact, 1.5) * 75.0;

            // Ensure a minimum score for any victory, but don't give points for a loss.
            if (finalWarScore < 1.0 && totalImpactScore > 0) finalWarScore = 1.0;

            finalWarScore = Math.Clamp(finalWarScore, 0, 75.0); // Clamp to a max of 75

            Program.Logger.Debug($"Final Calculated War Score: {finalWarScore:F4}");

            return Math.Round(finalWarScore, 4);
        }

        private static double CalculatePrestige(double warScore, List<Army> losingArmies)
        {
            // Calculate total size of losing armies from their starting casualties
            double totalLosingArmySize = losingArmies.Where(a => a != null).SelectMany(a => a.CasualitiesReports ?? Enumerable.Empty<UnitCasualitiesReport>())
                                                     .Sum(r => (double)r.GetStarting());

            // Calculate prestige based on war score and size of defeated force
            double prestige = (warScore * 5.0) + (totalLosingArmySize / 200.0);

            // Clamp prestige to reasonable values
            prestige = Math.Max(5.0, Math.Min(500.0, prestige));

            Program.Logger.Debug($"Calculated prestige award: {prestige:F2} (War Score: {warScore:F2}, Losing Army Size: {totalLosingArmySize:F0})");
            return prestige;
        }

        public static void EditCombatResultsFile(List<Army> attacker_armies, List<Army> defender_armies)
        {
            Program.Logger.Debug("Editing Combat Results file...");

            // Use pre-calculated war score if available, otherwise calculate it
            double newWarScore;
            if (WarScoreValue.HasValue)
            {
                newWarScore = WarScoreValue.Value;
                Program.Logger.Debug($"Using pre-calculated war score: {newWarScore}");
            }
            else
            {
                // Fallback calculation if somehow WarScoreValue is null
                newWarScore = CalculateWarScore(attacker_armies, defender_armies);
                WarScoreValue = newWarScore;
                Program.Logger.Debug($"Calculated war score (fallback): {newWarScore}");
            }

            // Determine winning side value (0 for attacker, 1 for defender)
            string winningSideValue = IsAttackerVictorious ? "0" : "1";

            // Determine the winning participant ID
            string winningParticipantId = "";
            var left_side_armies = ArmiesReader.GetSideArmies("left", attacker_armies, defender_armies);
            if (IsAttackerVictorious)
            {
                // Attacker won - check if player was on attacker side
                if (left_side_armies == attacker_armies)
                {
                    winningParticipantId = CK3LogData.LeftSide.GetMainParticipant().id;
                }
                else
                {
                    winningParticipantId = CK3LogData.RightSide.GetMainParticipant().id;
                }
            }
            else
            {
                // Defender won - check if player was on defender side
                if (left_side_armies == defender_armies)
                {
                    winningParticipantId = CK3LogData.LeftSide.GetMainParticipant().id;
                }
                else
                {
                    winningParticipantId = CK3LogData.RightSide.GetMainParticipant().id;
                }
            }

            // Determine losing armies for prestige calculation
            var losingArmies = IsAttackerVictorious ? defender_armies : attacker_armies;

            // Calculate prestige to award
            double prestigeAward = CalculatePrestige(newWarScore, losingArmies);

            bool inPlayerCombatResultBlock = false; // NEW: State flag to track if we are in the player's block
            bool warScoreUpdated = false; // Track if war_score was updated

            // The original line-by-line logic is stateful and complex to convert to Regex.
            // We will keep it, but ensure it reads from the full, uncorrupted file and writes to the temp file.
            // The bug was the file being overwritten before this method was called. By removing the overwrites,
            // this method will now function correctly. No changes to its internal logic are needed.
            using (StreamReader streamReader = new StreamReader(Writter.DataFilesPaths.CombatResults_Path()))
            using (StreamWriter streamWriter = new StreamWriter(Writter.DataTEMPFilesPaths.CombatResults_Path()))
            {
                streamWriter.NewLine = "\n";

                bool isAttacker = false;
                bool isDefender = false;

                bool isMAA = false;
                bool isKnight = false;

                string? regimentType = ""; // Changed to nullable
                string knightID = "";

                string? currentParticipantId = null;
                Army? currentArmy = null;

                string? line;
                while ((line = streamReader.ReadLine()) != null)
                {
                    // 1. Check if we should START processing the player's block
                    if (!inPlayerCombatResultBlock)
                    {
                        Match blockStartMatch = Regex.Match(line, @"^\t\t(\d+)={");
                        if (blockStartMatch.Success && blockStartMatch.Groups[1].Value == BattleResult.ResultID)
                        {
                            inPlayerCombatResultBlock = true;
                            Program.Logger.Debug($"Entering player combat result block ID: {BattleResult.ResultID}");
                        }
                    }

                    // 2. If we are inside the player's block, apply the modification logic
                    if (inPlayerCombatResultBlock)
                    {
                        // 2a. Check if we should STOP processing (end of block)
                        if (line == "\t\t}")
                        {
                            // Inject new summary fields before closing the block
                            if (!warScoreUpdated)
                            {
                                streamWriter.WriteLine($"\t\t\twar_score={newWarScore.ToString("F4", CultureInfo.InvariantCulture)}");
                                Program.Logger.Debug($"Added war_score: {newWarScore:F4}");
                            }

                            streamWriter.WriteLine($"\t\t\twinning_side={winningSideValue}");
                            streamWriter.WriteLine($"\t\t\tend_date={Date.Year}.{Date.Month}.{Date.Day}");

                            // Write the prestige result block
                            streamWriter.WriteLine("\t\t\tresult={");
                            streamWriter.WriteLine($"\t\t\t\tprestige={prestigeAward:F2}");
                            streamWriter.WriteLine("\t\t\t}");

                            streamWriter.WriteLine($"\t\t\twin={winningParticipantId}");
                            streamWriter.WriteLine($"\t\t\tleader={winningParticipantId}");

                            inPlayerCombatResultBlock = false;
                            Program.Logger.Debug($"Exiting player combat result block ID: {BattleResult.ResultID}");

                            // Reset all state variables to prevent them from affecting other parts of the file
                            isAttacker = false;
                            isDefender = false;
                            isMAA = false;
                            isKnight = false;
                            regimentType = "";
                            knightID = "";
                            currentParticipantId = null;
                            currentArmy = null;
                            warScoreUpdated = false;
                        }
                        // 2b. If not the end of the block, run the original modification logic
                        else
                        {
                            if (line.Trim().StartsWith("war_score="))
                            {
                                string edited_line = $"\t\t\twar_score={newWarScore.ToString("F4", CultureInfo.InvariantCulture)}";
                                streamWriter.WriteLine(edited_line);
                                Program.Logger.Debug($"Updated war_score to: {newWarScore:F4}");
                                warScoreUpdated = true;
                                continue;
                            }
                            // Skip writing old summary fields to prevent duplicates
                            else if (line.Trim().StartsWith("end_date=") ||
                                     line.Trim().StartsWith("winning_side=") ||
                                     line.Trim().StartsWith("win=") ||
                                     line.Trim().StartsWith("leader="))
                            {
                                continue; // Skip writing the old line
                            }
                            else if (line.Trim().StartsWith("result={"))
                            {
                                // This block skips a multi-line result block
                                int braceCount = 1;
                                while (braceCount > 0 && (line = streamReader.ReadLine()) != null)
                                {
                                    braceCount += line.Count(c => c == '{');
                                    braceCount -= line.Count(c => c == '}');
                                }
                                continue; // Skip to the line after the result block
                            }
                            else if (line == "\t\t\tattacker={")
                            {
                                isAttacker = true;
                                isDefender = false;
                                currentParticipantId = null; // Reset participant for new block
                                currentArmy = null; // Reset army for new block
                                Program.Logger.Debug("Processing attacker results in CombatResults file.");
                            }
                            else if (line == "\t\t\tdefender={")
                            {
                                isDefender = true;
                                isAttacker = false;
                                currentParticipantId = null; // Reset participant for new block
                                currentArmy = null; // Reset army for new block
                                Program.Logger.Debug("Processing defender results in CombatResults file.");
                            }
                            else if ((isAttacker || isDefender) && (line.Contains("\t\t\tmain_participant=") || line.Contains("\t\t\tcommander=")))
                            {
                                currentParticipantId = Regex.Match(line, @"\d+").Groups[0].Value;
                                List<Army> targetArmies = isAttacker ? attacker_armies : defender_armies;

                                if (line.Contains("main_participant"))
                                {
                                    // The main_participant is the owner of the army/regiments in this block.
                                    currentArmy = targetArmies.FirstOrDefault(a => a.Owner?.GetID() == currentParticipantId);

                                    // If not found, check if it's an owner of a merged army within one of the main armies
                                    if (currentArmy == null)
                                    {
                                        foreach (var mainArmy in targetArmies)
                                        {
                                            if (mainArmy.MergedArmies != null && mainArmy.MergedArmies.Any(ma => ma.Owner?.GetID() == currentParticipantId))
                                            {
                                                currentArmy = mainArmy; // The main army is the one we're interested in for reporting
                                                break;
                                            }
                                        }
                                    }
                                    Program.Logger.Debug($"Detected main_participant: {currentParticipantId}. Current Army found: {currentArmy?.ID ?? "None"}");
                                }
                                else // It's a commander line
                                {
                                    // The commander is the commander of the army/regiments in this block.
                                    currentArmy = targetArmies.FirstOrDefault(a => a.Commander?.ID == currentParticipantId);

                                    // If not found, check if it's a commander of a merged army within one of the main armies
                                    if (currentArmy == null)
                                    {
                                        foreach (var mainArmy in targetArmies)
                                        {
                                            if (mainArmy.MergedArmies != null && mainArmy.MergedArmies.Any(ma => ma.Commander?.GetID() == currentParticipantId))
                                            {
                                                currentArmy = mainArmy; // The main army is the one we're interested in for reporting
                                                break;
                                            }
                                        }
                                    }
                                    Program.Logger.Debug($"Detected commander: {currentParticipantId}. Current Army found: {currentArmy?.ID ?? "None"}");
                                }
                            }
                            else if (isAttacker)
                            {
                                if (line.Contains("\t\t\t\tsurviving_soldiers="))
                                {
                                    int totalFightingMen;
                                    if (twbattle.BattleState.IsSiegeBattle)
                                    {
                                        // For sieges, sum only mobile armies (attackers are the besiegers).
                                        totalFightingMen = attacker_armies.Where(a => !a.IsGarrison()).Sum(a => a.ArmyRegiments.Sum(ar => ar.CurrentNum));
                                    }
                                    else
                                    {
                                        // For field battles, sum all armies.
                                        totalFightingMen = attacker_armies.Sum(a => a.ArmyRegiments.Sum(ar => ar.CurrentNum));
                                    }
                                    string edited_line = "\t\t\t\tsurviving_soldiers=" + totalFightingMen;
                                    streamWriter.WriteLine(edited_line);
                                    Program.Logger.Debug($"Attacker side: surviving_soldiers={totalFightingMen}");
                                    continue;
                                }
                                else if (line.Contains("\t\t\t\t\t\ttype="))
                                {
                                    isMAA = true;
                                    regimentType = Regex.Match(line, "\"(.+)\"").Groups[1].Value;
                                    Program.Logger.Debug($"Attacker: Detected Men-at-Arms regiment type: {regimentType}");
                                }
                                else if (line.Contains("\t\t\t\t\t\tknight="))
                                {
                                    string id = Regex.Match(line, @"\d+").Value;
                                    if (id == "4294967295" && !isMAA)
                                    {
                                        regimentType = "Levy";
                                        Program.Logger.Debug($"Attacker: Detected Levy regiment (ID: {id}).");
                                    }
                                    else if (id == "4294967295" && isMAA)
                                    {
                                        isMAA = true;
                                        string logMessage = string.Format("Attacker: Detected Men-at-Arms regiment (ID: {0}).", id);
                                        Program.Logger.Debug(logMessage);
                                    }
                                    else
                                    {
                                        isKnight = true;
                                        knightID = id;
                                        Program.Logger.Debug($"Attacker: Detected Knight (ID: {knightID}).");
                                    }
                                }
                                else if (!isKnight && line.Contains("\t\t\t\t\t\tmain_kills="))
                                {
                                    int main_kills = 0;
                                    if (currentArmy != null && !string.IsNullOrEmpty(regimentType))
                                    {
                                        var results = currentArmy.UnitsResults;
                                        if (results != null)
                                        {
                                            main_kills = results.GetKillsAmountOfMainPhase(regimentType);
                                        }
                                    }
                                    string edited_line = "\t\t\t\t\t\tmain_kills=" + main_kills;
                                    streamWriter.WriteLine(edited_line);
                                    Program.Logger.Debug($"Attacker: {regimentType} main_kills={main_kills}");
                                    continue;
                                }
                                else if (isKnight && line.Contains("\t\t\t\t\t\tmain_kills="))
                                {
                                    int main_kills = 0;
                                    foreach (Army army in attacker_armies)
                                    {
                                        if (army == null) continue;
                                        var knightsList = army.Knights?.GetKnightsList();
                                        if (knightsList != null)
                                        {
                                            var knight = knightsList.FirstOrDefault(k => k != null && k.GetID() == knightID);
                                            if (knight != null)
                                            {
                                                main_kills = knight.GetKills();
                                                break;
                                            }
                                        }
                                    }
                                    string edited_line = "\t\t\t\t\t\tmain_kills=" + main_kills;
                                    streamWriter.WriteLine(edited_line);
                                    Program.Logger.Debug($"Attacker: Knight {knightID} main_kills={main_kills}");
                                    continue;
                                }
                                else if (!isKnight && line.Contains("\t\t\t\t\t\tpursuit_kills="))
                                {
                                    int pursuit_kills = 0;
                                    if (currentArmy != null && !string.IsNullOrEmpty(regimentType))
                                    {
                                        var results = currentArmy.UnitsResults;
                                        if (results != null)
                                        {
                                            pursuit_kills = results.GetKillsAmountOfPursuitPhase(regimentType);
                                        }
                                    }
                                    string edited_line = "\t\t\t\t\t\tpursuit_kills=" + pursuit_kills;
                                    streamWriter.WriteLine(edited_line);
                                    Program.Logger.Debug($"Attacker: {regimentType} pursuit_kills={pursuit_kills}");
                                    continue;
                                }
                                else if (!isKnight && line.Contains("\t\t\t\t\t\tmain_losses="))
                                {
                                    int main_losses = 0;
                                    if (currentArmy != null && !string.IsNullOrEmpty(regimentType))
                                    {
                                        var results = currentArmy.UnitsResults;
                                        if (results != null)
                                        {
                                            main_losses = results.GetDeathAmountOfMainPhase(currentArmy.CasualitiesReports, regimentType);
                                        }
                                    }
                                    string edited_line = "\t\t\t\t\t\tmain_losses=" + main_losses;
                                    streamWriter.WriteLine(edited_line);
                                    Program.Logger.Debug($"Attacker: {regimentType} main_losses={main_losses}");
                                    continue;
                                }
                                else if (!isKnight && line.Contains("\t\t\t\t\t\tpursuit_losses_maa="))
                                {
                                    int pursuit_losses = 0;
                                    if (currentArmy != null && !string.IsNullOrEmpty(regimentType))
                                    {
                                        var results = currentArmy.UnitsResults;
                                        if (results != null)
                                        {
                                            pursuit_losses = results.GetDeathAmountOfPursuitPhase(currentArmy.CasualitiesReports, regimentType);
                                        }
                                    }
                                    string edited_line = "\t\t\t\t\t\tpursuit_losses_maa=" + pursuit_losses;
                                    streamWriter.WriteLine(edited_line);
                                    Program.Logger.Debug($"Attacker: {regimentType} pursuit_losses_maa={pursuit_losses}");
                                    continue;
                                }
                                else if (line == "\t\t\t\t\t}")
                                {
                                    isKnight = false;
                                    isMAA = false;
                                    knightID = "";
                                    regimentType = "";
                                    Program.Logger.Debug("Attacker: End of regiment block.");
                                }
                            }
                            else if (isDefender)
                            {
                                if (line.Contains("\t\t\t\tsurviving_soldiers="))
                                {
                                    int totalFightingMen;
                                    if (twbattle.BattleState.IsSiegeBattle)
                                    {
                                        // For sieges, sum only mobile armies (defenders can be garrison + relief).
                                        totalFightingMen = defender_armies.Where(a => !a.IsGarrison()).Sum(a => a.ArmyRegiments.Sum(ar => ar.CurrentNum));
                                    }
                                    else
                                    {
                                        // For field battles, sum all armies.
                                        totalFightingMen = defender_armies.Sum(a => a.ArmyRegiments.Sum(ar => ar.CurrentNum));
                                    }
                                    string edited_line = "\t\t\t\tsurviving_soldiers=" + totalFightingMen;
                                    streamWriter.WriteLine(edited_line);
                                    Program.Logger.Debug($"Defender side: surviving_soldiers={totalFightingMen}");
                                    continue;
                                }
                                else if (line.Contains("\t\t\t\t\t\ttype="))
                                {
                                    isMAA = true;
                                    regimentType = Regex.Match(line, "\"(.+)\"").Groups[1].Value;
                                    Program.Logger.Debug($"Defender: Detected regiment type: {regimentType}");
                                }
                                else if (line.Contains("\t\t\t\t\t\tknight="))
                                {
                                    string id = Regex.Match(line, @"\d+").Value;
                                    if (id == "4294967295" && !isMAA)
                                    {
                                        regimentType = "Levy";
                                        Program.Logger.Debug($"Defender: Detected Levy regiment (ID: {id}).");
                                    }
                                    else
                                    {
                                        isKnight = true;
                                        knightID = id;
                                        Program.Logger.Debug($"Defender: Detected Knight (ID: {knightID}).");
                                    }
                                }
                                else if (!isKnight && line.Contains("\t\t\t\t\t\tmain_kills="))
                                {
                                    int main_kills = 0;
                                    if (currentArmy != null && !string.IsNullOrEmpty(regimentType))
                                    {
                                        var results = currentArmy.UnitsResults;
                                        if (results != null)
                                        {
                                            main_kills = results.GetKillsAmountOfMainPhase(regimentType);
                                        }
                                    }
                                    string edited_line = "\t\t\t\t\t\tmain_kills=" + main_kills;
                                    streamWriter.WriteLine(edited_line);
                                    Program.Logger.Debug($"Defender: {regimentType} main_kills={main_kills}");
                                    continue;
                                }
                                else if (isKnight && line.Contains("\t\t\t\t\t\tmain_kills="))
                                {
                                    int main_kills = 0;
                                    foreach (Army army in defender_armies)
                                    {
                                        if (army == null) continue;
                                        var knightsList = army.Knights?.GetKnightsList();
                                        if (knightsList != null)
                                        {
                                            var knight = knightsList.FirstOrDefault(k => k != null && k.GetID() == knightID);
                                            if (knight != null)
                                            {
                                                main_kills = knight.GetKills();
                                                break;
                                            }
                                        }
                                    }
                                    string edited_line = "\t\t\t\t\t\tmain_kills=" + main_kills;
                                    streamWriter.WriteLine(edited_line);
                                    Program.Logger.Debug($"Defender: Knight {knightID} main_kills={main_kills}");
                                    continue;
                                }
                                else if (!isKnight && line.Contains("\t\t\t\t\t\tpursuit_kills="))
                                {
                                    int pursuit_kills = 0;
                                    if (currentArmy != null && !string.IsNullOrEmpty(regimentType))
                                    {
                                        var results = currentArmy.UnitsResults;
                                        if (results != null)
                                        {
                                            pursuit_kills = results.GetKillsAmountOfPursuitPhase(regimentType);
                                        }
                                    }
                                    string edited_line = "\t\t\t\t\t\tpursuit_kills=" + pursuit_kills;
                                    streamWriter.WriteLine(edited_line);
                                    Program.Logger.Debug($"Defender: {regimentType} pursuit_kills={pursuit_kills}");
                                    continue;
                                }
                                else if (!isKnight && line.Contains("\t\t\t\t\t\tmain_losses="))
                                {
                                    int main_losses = 0;
                                    if (currentArmy != null && !string.IsNullOrEmpty(regimentType))
                                    {
                                        var results = currentArmy.UnitsResults;
                                        if (results != null)
                                        {
                                            main_losses = results.GetDeathAmountOfMainPhase(currentArmy.CasualitiesReports, regimentType);
                                        }
                                    }
                                    string edited_line = "\t\t\t\t\t\tmain_losses=" + main_losses;
                                    streamWriter.WriteLine(edited_line);
                                    Program.Logger.Debug($"Defender: {regimentType} main_losses={main_losses}");
                                    continue;
                                }
                                else if (!isKnight && line.Contains("\t\t\t\t\t\tpursuit_losses_maa="))
                                {
                                    int pursuit_losses = 0;
                                    if (currentArmy != null && !string.IsNullOrEmpty(regimentType))
                                    {
                                        var results = currentArmy.UnitsResults;
                                        if (results != null)
                                        {
                                            pursuit_losses = results.GetDeathAmountOfPursuitPhase(currentArmy.CasualitiesReports, regimentType);
                                        }
                                    }
                                    string edited_line = "\t\t\t\t\t\tpursuit_losses_maa=" + pursuit_losses;
                                    streamWriter.WriteLine(edited_line);
                                    Program.Logger.Debug($"Defender: {regimentType} pursuit_losses_maa={pursuit_losses}");
                                    continue;
                                }
                                else if (line == "\t\t\t\t\t}")
                                {
                                    isKnight = false;
                                    isMAA = false;
                                    knightID = "";
                                    regimentType = "";
                                    Program.Logger.Debug("Defender: End of regiment block.");
                                }
                            }
                            else if (line == "\t\t\t}") // End of an attacker or defender block
                            {
                                isAttacker = false;
                                isDefender = false;
                                currentParticipantId = null;
                                currentArmy = null;
                                Program.Logger.Debug("Resetting participant state at end of alliance block.");
                                streamWriter.WriteLine(line); // Write the closing brace
                                continue; // Continue to next line, preventing default write
                            }
                            streamWriter.WriteLine(line);
                            continue; // Ensure the line is not written again by the outer block
                        }
                    }

                    // 3. Write the line (either original or from a non-player block)
                    streamWriter.WriteLine(line);
                }
            }
            Program.Logger.Debug("Finished editing Combat Results file.");
        }


        public static void EditCombatFile(List<Army> attacker_armies, List<Army> defender_armies)
        {
            Program.Logger.Debug("Editing Combat file using block replacement...");

            if (string.IsNullOrEmpty(Player_Combat) || string.IsNullOrEmpty(Original_Player_Combat))
            {
                Program.Logger.Debug("No player combat block found. Copying original Combats.txt to temp.");
                File.Copy(Writter.DataFilesPaths.Combats_Path(), Writter.DataTEMPFilesPaths.Combats_Path(), true);
                return;
            }

            // 1. Set winner and phase changes on the main Player_Combat string
            string winner = IsAttackerVictorious ? "attacker" : "defender";
            SetWinner(winner); // This modifies Player_Combat in memory

            // 2. Isolate Attacker and Defender blocks to prevent regex cross-contamination
            Match attackerMatch = Regex.Match(Player_Combat!, @"(attacker={[\s\S]*?^\t\t\t})", RegexOptions.Multiline);
            Match defenderMatch = Regex.Match(Player_Combat!, @"(defender={[\s\S]*?^\t\t\t})", RegexOptions.Multiline);

            if (!attackerMatch.Success || !defenderMatch.Success)
            {
                Program.Logger.Debug("CRITICAL: Could not isolate attacker or defender block from Player_Combat. Aborting modification.");
                // Fallback: write the partially modified (winner only) combat block to temp
                string fullContent = File.ReadAllText(Writter.DataFilesPaths.Combats_Path());
                string updatedContent = fullContent.Replace(Original_Player_Combat, Player_Combat);
                File.WriteAllText(Writter.DataTEMPFilesPaths.Combats_Path(), updatedContent);
                return;
            }

            string originalAttackerBlock = attackerMatch.Value;
            string originalDefenderBlock = defenderMatch.Value;
            string modifiedAttackerBlock = originalAttackerBlock;
            string modifiedDefenderBlock = originalDefenderBlock;

            // 3. Apply casualty updates to the ISOLATED blocks
            // --- Attacker modifications ---
            int attackerTotalFightingMen = GetArmiesTotalFightingMen(attacker_armies);
            modifiedAttackerBlock = Regex.Replace(modifiedAttackerBlock, @"(total_fighting_men=)[\d\.]+", $"${{1}}{attackerTotalFightingMen}");
            int attackerTotalLevyMen = GetArmiesTotalLevyMen(attacker_armies);
            modifiedAttackerBlock = Regex.Replace(modifiedAttackerBlock, @"(total_levy_men=)[\d\.]+", $"${{1}}{attackerTotalLevyMen}");

            foreach (var army in attacker_armies)
            {
                if (army.ArmyRegiments == null) continue;
                foreach (var armyRegiment in army.ArmyRegiments)
                {
                    if (armyRegiment == null || armyRegiment.Type == RegimentType.Knight) continue;
                    string currentNum = armyRegiment.CurrentNum.ToString();
                    // BUG FIX: Changed `\d+` to `[\d\.]+` to handle decimals. Added support for top-level current= for Levies.
                    modifiedAttackerBlock = Regex.Replace(modifiedAttackerBlock, $@"(regiment={armyRegiment.ID}(?:(?!regiment=)[\s\S])*?current=)[\d\.]+", $"${{1}}{currentNum}");
                }
            }

            // --- Defender modifications ---
            int defenderTotalFightingMen = GetArmiesTotalFightingMen(defender_armies);
            modifiedDefenderBlock = Regex.Replace(modifiedDefenderBlock, @"(total_fighting_men=)[\d\.]+", $"${{1}}{defenderTotalFightingMen}");
            int defenderTotalLevyMen = GetArmiesTotalLevyMen(defender_armies);
            modifiedDefenderBlock = Regex.Replace(modifiedDefenderBlock, @"(total_levy_men=)[\d\.]+", $"${{1}}{defenderTotalLevyMen}");

            foreach (var army in defender_armies)
            {
                if (army.ArmyRegiments == null) continue;
                foreach (var armyRegiment in army.ArmyRegiments)
                {
                    if (armyRegiment == null || armyRegiment.Type == RegimentType.Knight) continue;
                    string currentNum = armyRegiment.CurrentNum.ToString();
                    // BUG FIX: Changed `\d+` to `[\d\.]+` to handle decimals. Added support for top-level current= for Levies.
                    modifiedDefenderBlock = Regex.Replace(modifiedDefenderBlock, $@"(regiment={armyRegiment.ID}(?:(?!regiment=)[\s\S])*?current=)[\d\.]+", $"${{1}}{currentNum}");
                }
            }

            // 4. Replace the original blocks in Player_Combat with the modified ones
            Player_Combat = Player_Combat!.Replace(originalAttackerBlock, modifiedAttackerBlock);
            Player_Combat = Player_Combat.Replace(originalDefenderBlock, modifiedDefenderBlock);

            // 5. Perform final block replacement into the full Combats.txt content
            string fullFileContent = File.ReadAllText(Writter.DataFilesPaths.Combats_Path());
            string updatedFileContent = fullFileContent.Replace(Original_Player_Combat!, Player_Combat);
            File.WriteAllText(Writter.DataTEMPFilesPaths.Combats_Path(), updatedFileContent);
            Program.Logger.Debug("Finished editing Combat file.");
        }

        static int GetArmiesTotalFightingMen(List<Army> armies)
        {
            int total = armies.Where(army => army != null)
                .Sum(army => army.GetTotalSoldiers()); // Use the updated GetTotalSoldiers

            string logMessage = string.Format("Calculated total fighting men for armies: {0}", total);
            Program.Logger.Debug(logMessage);
            return total;
        }

        static int GetArmiesTotalLevyMen(List<Army> armies)
        {
            int total = armies.Where(army => army?.ArmyRegiments != null)
                              .SelectMany(army => army.ArmyRegiments)
                              .Where(ar => ar != null && ar.Type == RegimentType.Levy)
                              .Sum(ar => ar.CurrentNum);

            Program.Logger.Debug($"Calculated total levy men for armies (from ArmyRegiments): {total}");
            return total;
        }

        static ArmyRegiment? SearchArmyRegiment(List<Army> armies, string army_regiment_id)
        {
            Program.Logger.Debug($"Searching for ArmyRegiment ID: {army_regiment_id}");
            foreach (Army army in armies)
            {
                if (army.ArmyRegiments != null)
                {
                    foreach (ArmyRegiment armyRegiment in army.ArmyRegiments)
                    {
                        if (armyRegiment == null) continue;

                        if (armyRegiment.Type == RegimentType.Knight) continue;
                        if (armyRegiment.ID == army_regiment_id)
                        {
                            Program.Logger.Debug($"Found ArmyRegiment {army.ID}.{armyRegiment.ID}.");
                            return armyRegiment;
                        }
                    }
                }
            }

            Program.Logger.Debug($"ArmyRegiment ID: {army_regiment_id} not found.");
            return null;
        }

        public static string GetAttilaWinner(string path_attila_log, string player_armies_combat_side,
            string enemy_armies_combat_side)
        {
            Program.Logger.Debug($"Entering GetAttilaWinner for log file: {path_attila_log}");
            string winner = enemy_armies_combat_side; // Default to a loss

            try
            {
                if (!File.Exists(path_attila_log))
                {
                    Program.Logger.Debug($"Attila log file not found at: {path_attila_log}. Returning default winner.");
                    return winner;
                }

                string logContent;
                using (FileStream logFile =
                       File.Open(path_attila_log, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                using (StreamReader reader = new StreamReader(logFile))
                {
                    logContent = reader.ReadToEnd();
                }

                // Normalize line endings for consistent searching
                logContent = logContent.Replace("\r\n", "\n");

                // Define the multi-line header for a battle report
                const string battleReportHeader =
                    "--------------------------------------------------------\n" +
                    "--------------------------------------------------------\n" +
                    "--\n" +
                    "--\t                    CRUSADER CONFLICTS               \n" +
                    "--\n" +
                    "--------------------------------------------------------\n" +
                    "--------------------------------------------------------";

                string normalizedHeader = battleReportHeader.Replace("\r\n", "\n");

                string relevantLogSection;
                int lastHeaderIndex = logContent.LastIndexOf(normalizedHeader);

                if (lastHeaderIndex != -1)
                {
                    relevantLogSection = logContent.Substring(lastHeaderIndex);
                    Program.Logger.Debug("Isolated final battle report section from Attila log.");
                }
                else
                {
                    relevantLogSection = logContent; // Fallback to entire log if header not found
                    Program.Logger.Debug("Battle report header not found. Analyzing entire Attila log content.");
                }

                // Search for "Victory" only within the isolated log section
                if (relevantLogSection.Contains("Victory"))
                {
                    winner = player_armies_combat_side;
                    Program.Logger.Debug($"'Victory' keyword found in relevant log section. Winner set to: {winner}");
                }
                else
                {
                    Program.Logger.Debug(
                        $"'Victory' keyword not found in relevant log section. Winner remains default: {winner}");
                }
            }
            catch (Exception ex)
            {
                Program.Logger.Debug(
                    $"Error determining Attila winner: {ex.Message}. Returning default winner ({winner}).");
                // The 'winner' variable is already initialized to enemy_armies_combat_side, so no need to re-assign.
            }

            Program.Logger.Debug($"Determined Attila winner: {winner}");
            return winner;
        }

        static void SetWinner(string winner)
        {
            Program.Logger.Debug($"Setting battle winner to: {winner}");
            try
            {
                // IsAttackerVictorious is now set authoritatively in BattleProcessor before any file edits.
                // This method now only modifies the Player_Combat string.

                //Set pursuit phase
                Player_Combat = Regex.Replace(Player_Combat ?? string.Empty, @"(phase=)\w+", "$1" + "pursuit");

                //Set last day of phase
                Player_Combat = Regex.Replace(Player_Combat ?? string.Empty, @"(days=\d+)", "days=3\n\t\t\twiped=no");

                //Set winner
                Player_Combat = Regex.Replace(Player_Combat ?? string.Empty, @"(base_combat_width=\d+)",
                    "$1\n\t\t\twinning_side=" + winner);

                Player_Combat = Player_Combat?.Replace("\r", "");

                Program.Logger.Debug("Winner of battle set successfully");
            }
            catch (Exception ex)
            {
                Program.Logger.Debug($"Error setting winner of battle: {ex.Message}");
            }

        }

        static string GetChunksText(string size, string owner, string current, string origin, bool isMercenary)
        {
            StringBuilder sb = new StringBuilder();

            if (!string.IsNullOrEmpty(origin))
            {
                sb.Append($"\t\t\torigin={origin}\n");
            }

            sb.Append($"\t\t\tmax={size}\n");

            if (!string.IsNullOrEmpty(owner))
            {
                sb.Append($"\t\t\towner={owner}\n");
            }

            sb.Append("\t\t\tchunks={\n");
            sb.Append("\t\t\t\t{\n");
            sb.Append($"\t\t\t\t\tmax={size}\n");
            sb.Append($"\t\t\t\t\tcurrent={current}\n");
            sb.Append("\t\t\t\t}\n");
            sb.Append("\t\t\t}\n");

            if (isMercenary)
            {
                sb.Append("\t\t\tsource=hired\n");
            }

            return sb.ToString();
        }

        public static void EditRegimentsFile(List<Army> attacker_armies, List<Army> defender_armies)
        {
            Program.Logger.Debug("Editing Regiments file...");
            bool editStarted = false;
            bool editIndex = false;
            Regiment? editRegiment = null;
            ArmyRegiment? parentArmyRegiment = null;

            int index = -1;

            using (StreamReader streamReader = new StreamReader(Writter.DataFilesPaths.Regiments_Path()))
            using (StreamWriter streamWriter = new StreamWriter(Writter.DataTEMPFilesPaths.Regiments_Path()))
            {
                streamWriter.NewLine = "\n";

                string? line;
                while ((line = streamReader.ReadLine()) != null)
                {
                    // Regiment ID line
                    if (!editStarted && Regex.IsMatch(line, @"\t\t\d+={"))
                    {
                        string regiment_id = Regex.Match(line, @"\d+").Value;

                        var searchingData = SearchRegimentsFile(attacker_armies, regiment_id);
                        if (!searchingData.editStarted)
                        {
                            searchingData = SearchRegimentsFile(defender_armies, regiment_id);
                        }

                        if (searchingData.editStarted)
                        {
                            editStarted = true;
                            editRegiment = searchingData.foundRegiment;
                            parentArmyRegiment = searchingData.parentArmyRegiment;
                            Program.Logger.Debug($"Found Regiment {regiment_id} for editing.");

                            // For Levy and Garrison, we always rewrite the block to ensure consistency
                            if (parentArmyRegiment?.Type == RegimentType.Levy || parentArmyRegiment?.Type == RegimentType.Garrison)
                            {
                                streamWriter.WriteLine(line); // Write the ID line
                                string max = editRegiment?.Max ?? "0";
                                string owner = editRegiment?.Owner ?? "";
                                string current = editRegiment?.CurrentNum ?? "0";
                                string origin = editRegiment?.Origin ?? "";
                                bool isMerc = editRegiment?.isMercenary() ?? false;
                                streamWriter.Write(GetChunksText(max, owner, current, origin, isMerc));

                                // Skip the original block until the closing brace
                                int braceCount = 1;
                                while (braceCount > 0 && (line = streamReader.ReadLine()) != null)
                                {
                                    braceCount += line.Count(c => c == '{');
                                    braceCount -= line.Count(c => c == '}');
                                }
                                streamWriter.WriteLine("\t\t}"); // Write the closing brace
                                editStarted = false;
                                continue;
                            }
                        }
                    }
                    else if (editStarted && line.Contains("\t\t\tsize="))
                    {
                        if (editRegiment != null)
                        {
                            string max = editRegiment.Max ?? "0";
                            string owner = editRegiment.Owner ?? "";
                            string current = editRegiment.CurrentNum ?? "0";
                            string origin = editRegiment.Origin ?? "";
                            bool isMerc = editRegiment.isMercenary();
                            streamWriter.Write(GetChunksText(max, owner, current, origin, isMerc));

                            // Skip the rest of the original block until the closing brace
                            int braceCount = 1; // We are already inside the block
                            while (braceCount > 0 && (line = streamReader.ReadLine()) != null)
                            {
                                braceCount += line.Count(c => c == '{');
                                braceCount -= line.Count(c => c == '}');
                            }
                            streamWriter.WriteLine("\t\t}");
                            editStarted = false;
                            continue;
                        }
                    }
                    // Index Counter for old format
                    else if (editStarted && line == "\t\t\t\t{")
                    {
                        index++;
                        if (editRegiment != null && string.IsNullOrEmpty(editRegiment.Index))
                            editRegiment.ChangeIndex("0");

                        if (editRegiment != null && index.ToString() == editRegiment.Index)
                        {
                            editIndex = true;
                        }
                    }
                    else if (editStarted && editIndex && line.Contains("\t\t\t\t\tcurrent="))
                    {
                        if (editRegiment != null)
                        {
                            string currentNum = editRegiment.CurrentNum ?? "0";
                            streamWriter.WriteLine("\t\t\t\t\tcurrent=" + currentNum);
                            continue;
                        }
                    }
                    // End Line
                    else if (editStarted && line == "\t\t}")
                    {
                        editStarted = false;
                        editRegiment = null;
                        editIndex = false;
                        index = -1;
                        parentArmyRegiment = null;
                    }

                    streamWriter.WriteLine(line);
                }
            }
            Program.Logger.Debug("Finished editing Regiments file.");
        }

        static (bool editStarted, Regiment? foundRegiment, ArmyRegiment? parentArmyRegiment) SearchRegimentsFile(List<Army> armies, string regiment_id)
        {
            // Program.Logger.Debug($"Searching for Regiment ID: {regiment_id} in Regiments file.");
            bool editStarted = false;
            Regiment? foundRegiment = null;
            ArmyRegiment? parentArmyRegiment = null;

            foreach (Army army in armies)
            {
                if (army == null) continue;
                if (army.ArmyRegiments == null) continue;
                foreach (ArmyRegiment armyRegiment in army.ArmyRegiments)
                {
                    if (armyRegiment == null) continue;
                    if (armyRegiment.Regiments == null) continue;
                    foreach (Regiment regiment in armyRegiment.Regiments)
                    {
                        if (regiment == null) continue; // Added null check
                        if (regiment.ID == regiment_id)
                        {
                            editStarted = true;
                            foundRegiment = regiment;
                            parentArmyRegiment = armyRegiment;
                            Program.Logger.Debug($"Found Regiment {regiment_id} with parent ArmyRegiment {armyRegiment.ID}.");
                            return (editStarted, foundRegiment, parentArmyRegiment);
                        }
                    }
                }
            }
            // Program.Logger.Debug($"Regiment ID: {regiment_id} not found in Regiments file.");
            return (false, null, null);
        }

        public static void EditSiegesFile(string path_log_attila, string attacker_side, string defender_side,
            List<Army> attacker_armies, List<Army> defender_armies)
        {
            Program.Logger.Debug("Entering EditSiegesFile method.");

            if (!BattleState.IsSiegeBattle)
            {
                Program.Logger.Debug("Not a siege battle. Skipping EditSiegesFile.");
                return;
            }

            Program.Logger.Debug($"Using pre-determined battle winner. IsAttackerVictorious: {IsAttackerVictorious}");


            if (string.IsNullOrEmpty(SiegeID))
            {
                Program.Logger.Debug("SiegeID is null or empty. Cannot edit Sieges.txt.");
                return;
            }

            string siegesFilePath = Writter.DataFilesPaths.Sieges_Path();
            if (!File.Exists(siegesFilePath))
            {
                Program.Logger.Debug($"Sieges file not found at {siegesFilePath}. Cannot edit siege progress.");
                return;
            }

            // 1. Calculate Breach Increment and check for settlement capture from the LATEST battle log
            int breachIncrement = 0;
            bool settlementCaptured = false;
            if (File.Exists(path_log_attila))
            {
                string attilaLogContent = File.ReadAllText(path_log_attila);

                // Normalize line endings for consistent searching
                attilaLogContent = attilaLogContent.Replace("\r\n", "\n");

                // Isolate the log for the last battle to avoid reading old data
                string relevantLogSection;
                const string battleReportHeader =
                    "--------------------------------------------------------\n" +
                    "--------------------------------------------------------\n" +
                    "--\n" +
                    "--\t                    CRUSADER CONFLICTS               \n" +
                    "--\n" +
                    "--------------------------------------------------------\n" +
                    "--------------------------------------------------------";

                int lastHeaderIndex = attilaLogContent.LastIndexOf(battleReportHeader);

                if (lastHeaderIndex != -1)
                {
                    relevantLogSection = attilaLogContent.Substring(lastHeaderIndex);
                    Program.Logger.Debug("Isolated final battle report section from Attila log for siege analysis.");
                }
                else
                {
                    relevantLogSection = attilaLogContent; // Fallback to entire log if header not found
                    Program.Logger.Debug("Battle report header not found. Analyzing entire Attila log content for siege analysis.");
                }

                settlementCaptured = relevantLogSection.Contains("SETTLEMENT_CAPTURED");
                if (settlementCaptured)
                {
                    Program.Logger.Debug("Attila log: SETTLEMENT_CAPTURED event found in last battle report.");
                }

                int wallsAttackedCount = Regex.Matches(relevantLogSection, "WALLS_ATTACKED").Count;
                int wallsDestroyedCount = Regex.Matches(relevantLogSection, "WALLS_DESTROYED").Count;

                if (wallsDestroyedCount > 1)
                {
                    breachIncrement = 3;
                    Program.Logger.Debug(
                        $"Attila log: Multiple WALLS_DESTROYED events ({wallsDestroyedCount}). Setting breachIncrement to 3.");
                }
                else if (wallsDestroyedCount == 1)
                {
                    breachIncrement = 2;
                    Program.Logger.Debug($"Attila log: One WALLS_DESTROYED event. Setting breachIncrement to 2.");
                }
                else if (wallsAttackedCount > 0)
                {
                    breachIncrement = 1;
                    Program.Logger.Debug(
                        $"Attila log: WALLS_ATTACKED event(s) found ({wallsAttackedCount}). Setting breachIncrement to 1.");
                }
                else
                {
                    Program.Logger.Debug("Attila log: No wall attack/destruction events found. breachIncrement remains 0.");
                }
            }
            else
            {
                Program.Logger.Debug($"Attila log file not found at {path_log_attila}. Cannot calculate breach increment or check for capture.");
            }


            List<string> fileLines = File.ReadAllLines(siegesFilePath).ToList();
            StringBuilder updatedContent = new StringBuilder();
            bool inTargetSiegeBlock = false;
            bool targetSiegeBlockFound = false; // Track if we entered the target siege block at all
            bool breachLineHandled = false; // NEW: Track if breach= line was found/handled

            for (int i = 0; i < fileLines.Count; i++)
            {
                string line = fileLines[i];
                string trimmedLine = line.Trim();

                if (trimmedLine == $"{SiegeID}={{")
                {
                    inTargetSiegeBlock = true;
                    targetSiegeBlockFound = true;
                    breachLineHandled = false; // NEW: Reset for each siege block
                    updatedContent.AppendLine(line);
                }
                else if (inTargetSiegeBlock && trimmedLine == "}")
                {
                    // NEW: Add missing breach line before closing brace if applicable
                    if (!breachLineHandled && breachIncrement > 0)
                    {
                        int newBreach = Math.Min(3, breachIncrement);
                        updatedContent.AppendLine($"\t\t\tbreach={newBreach}");
                        Program.Logger.Debug($"Added missing breach line with value: {newBreach}");
                    }

                    inTargetSiegeBlock = false;
                    updatedContent.AppendLine(line);
                }
                else if (inTargetSiegeBlock && trimmedLine.StartsWith("progress="))
                {
                    if (settlementCaptured)
                    {
                        // Settlement was captured, siege is won by besieger.
                        int fortLevel = twbattle.Sieges.GetFortLevel();
                        double newProgress = 100 + (fortLevel * 75);
                        Program.Logger.Debug($"Settlement captured. Updating siege progress for SiegeID {SiegeID} to {newProgress} (based on fort level {fortLevel}).");
                        updatedContent.AppendLine($"{line.Substring(0, line.IndexOf("progress="))}progress={newProgress.ToString("F2", CultureInfo.InvariantCulture)}");
                    }
                    else
                    {
                        // Settlement not captured, use existing logic based on routing or casualties.
                        bool isPlayerBesieged = attacker_armies.Concat(defender_armies).Any(a => a.IsGarrison() && a.IsPlayer());
                        bool siegeWonByBesieger = !isPlayerBesieged && IsAttackerVictorious;

                        if (siegeWonByBesieger)
                        {
                            // Attacker won a standard assault by routing defender: set progress to 100%
                            int fortLevel = twbattle.Sieges.GetFortLevel();
                            double newProgress = 100 + (fortLevel * 75);
                            Program.Logger.Debug(
                                $"Attacker won standard assault by routing defender. Updating siege progress for SiegeID {SiegeID} to {newProgress} (based on fort level {fortLevel}).");
                            updatedContent.AppendLine(
                                $"{line.Substring(0, line.IndexOf("progress="))}progress={newProgress.ToString("F2", CultureInfo.InvariantCulture)}");
                        }
                        else
                        {
                            // All other outcomes: calculate progress based on garrison casualties.
                            // This includes:
                            // - Besieger loses a standard assault.
                            // - Besieger wins a sally-out (garrison loses).
                            // - Besieger loses a sally-out (garrison wins).

                            int initialGarrisonSize = twbattle.Sieges.GetGarrisonSize();
                            var garrisonArmies = attacker_armies.Where(a => a.IsGarrison()).Concat(defender_armies.Where(a => a.IsGarrison()));
                            int finalGarrisonSize = garrisonArmies.Sum(a => a.GetTotalSoldiers());

                            double casualtyPercentage = 0;
                            if (initialGarrisonSize > 0)
                            {
                                int casualties = initialGarrisonSize - finalGarrisonSize;
                                if (casualties > 0)
                                {
                                    casualtyPercentage = (double)casualties / initialGarrisonSize;
                                }
                            }

                            string outcomeLog = "";
                            if (isPlayerBesieged)
                            {
                                // In a sally-out, the garrison is the attacker. We know the player is the garrison.
                                outcomeLog = IsAttackerVictorious ? "Player (garrison) won sally-out." : "Besieger won against player's sally-out.";
                            }
                            else
                            {
                                outcomeLog = "Besieger lost assault.";
                            }
                            Program.Logger.Debug($"{outcomeLog} Garrison casualties: {initialGarrisonSize - finalGarrisonSize} ({casualtyPercentage:P2}). Calculating siege progress gain.");

                            if (casualtyPercentage > 0)
                            {
                                int fortLevel = twbattle.Sieges.GetFortLevel();
                                double totalRequiredProgress = 100 + (fortLevel * 75);
                                double currentProgress = twbattle.Sieges.GetSiegeProgress();
                                double remainingProgress = totalRequiredProgress - currentProgress;

                                if (remainingProgress < 0) remainingProgress = 0;

                                double progressToAdd = casualtyPercentage * remainingProgress;
                                double newProgress = currentProgress + progressToAdd;

                                Program.Logger.Debug(
                                    $"Adding {progressToAdd:F2} to siege progress. New progress: {newProgress:F2}");

                                // Append the new progress line, preserving indentation
                                updatedContent.AppendLine(
                                    $"{line.Substring(0, line.IndexOf("progress="))}progress={newProgress.ToString("F2", CultureInfo.InvariantCulture)}");
                            }
                            else
                            {
                                Program.Logger.Debug("No garrison casualties. Siege progress remains unchanged.");
                                updatedContent.AppendLine(line); // Append original line
                            }
                        }
                    }
                }
                else if (inTargetSiegeBlock && trimmedLine.StartsWith("breach=")) // NEW BLOCK: Update breach value
                {
                    breachLineHandled = true; // NEW: Mark that breach line was handled
                    if (breachIncrement > 0)
                    {
                        int currentBreach = 0;
                        Match breachMatch = Regex.Match(trimmedLine, @"breach=(\d+)");
                        if (breachMatch.Success && int.TryParse(breachMatch.Groups[1].Value, out currentBreach))
                        {
                            int newBreach = Math.Min(3, currentBreach + breachIncrement); // Cap at max 3
                            Program.Logger.Debug(
                                $"Updating breach from {currentBreach} to {newBreach} (increment: {breachIncrement}).");
                            updatedContent.AppendLine($"{line.Substring(0, line.IndexOf("breach="))}breach={newBreach}");
                        }
                        else
                        {
                            Program.Logger.Debug(
                                $"Warning: Could not parse current breach value from line: '{line}'. Appending original line.");
                            updatedContent.AppendLine(line);
                        }
                    }
                    else
                    {
                        updatedContent.AppendLine(line); // No increment, append original line
                    }
                }
                else if (inTargetSiegeBlock &&
                         trimmedLine.StartsWith("action_history={")) // MODIFIED BLOCK: Update action_history
                {
                    if (breachIncrement > 0 &&
                        i + 2 < fileLines.Count) // Ensure there are enough lines to read (opening, tokens, closing)
                    {
                        string tokensLineContent = fileLines[i + 1].Trim(); // e.g., "none none none starvation"
                        string tokensLineIndentation =
                            fileLines[i + 1]
                                .Substring(0,
                                    fileLines[i + 1].IndexOf(tokensLineContent)); // Get indentation of tokens line
                        string closingBraceIndentation =
                            fileLines[i + 2]
                                .Substring(0, fileLines[i + 2].IndexOf('}')); // Get indentation of closing brace line

                        List<string> tokens = tokensLineContent.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries)
                            .ToList();
                        string originalTokensString = string.Join(" ", tokens); // For logging

                        for (int k = 0; k < breachIncrement; k++)
                        {
                            int noneIndex = tokens.IndexOf("none");
                            if (noneIndex != -1)
                            {
                                tokens[noneIndex] = "breach";
                            }
                            else if (tokens.Any())
                            {
                                // If no "none" tokens, remove the oldest and add "breach"
                                tokens.RemoveAt(0);
                                tokens.Add("breach");
                            }
                            else
                            {
                                // If history is empty, just add "breach"
                                tokens.Add("breach");
                            }
                        }

                        string newTokensString = string.Join(" ", tokens);
                        Program.Logger.Debug(
                            $"Updating action_history from '{{ {originalTokensString} }}' to '{{ {newTokensString} }}' (increment: {breachIncrement}).");

                        updatedContent.AppendLine(line); // Append "action_history={"
                        updatedContent.AppendLine(
                            $"{tokensLineIndentation}{newTokensString}"); // Append modified tokens line
                        updatedContent.AppendLine($"{closingBraceIndentation}}}"); // Append "}"

                        i += 2; // Skip the next two lines as they have been processed
                    }
                    else
                    {
                        updatedContent.AppendLine(line); // No increment or not enough lines, append original line
                    }
                }
                else
                {
                    // For all other lines, just append them
                    updatedContent.AppendLine(line);
                }
            }

            if (targetSiegeBlockFound) // Only write if we actually found the target siege block
            {
                File.WriteAllText(Writter.DataTEMPFilesPaths.Sieges_Path(), updatedContent.ToString());
                Program.Logger.Debug($"Sieges.txt updated for siege ID {SiegeID}.");
            }
            else
            {
                Program.Logger.Debug(
                    $"Sieges.txt for siege ID {SiegeID} was read, but the target siege block was not found.");
            }
        }

        public static (string outcome, string wall_damage) GetSiegeOutcome(string path_attila_log, string left_side_combat_side, string right_side_combat_side)
        {
            Program.Logger.Debug($"Entering GetSiegeOutcome for log file: {path_attila_log}");
            string outcome = "Successfully Defended"; // Default for defender
            string wall_damage = "No Damage";

            try
            {
                if (!File.Exists(path_attila_log))
                {
                    Program.Logger.Debug($"Attila log file not found at: {path_attila_log}. Returning default siege outcome.");
                    return (outcome, wall_damage);
                }

                string logContent;
                using (FileStream logFile = File.Open(path_attila_log, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                using (StreamReader reader = new StreamReader(logFile))
                {
                    logContent = reader.ReadToEnd();
                }

                logContent = logContent.Replace("\r\n", "\n");

                const string battleReportHeader =
                    "--------------------------------------------------------\n" +
                    "--------------------------------------------------------\n" +
                    "--\n" +
                    "--\t                    CRUSADER CONFLICTS               \n" +
                    "--\n" +
                    "--------------------------------------------------------\n" +
                    "--------------------------------------------------------";
                string normalizedHeader = battleReportHeader.Replace("\r\n", "\n");

                string relevantLogSection;
                int lastHeaderIndex = logContent.LastIndexOf(normalizedHeader);

                if (lastHeaderIndex != -1)
                {
                    relevantLogSection = logContent.Substring(lastHeaderIndex);
                }
                else
                {
                    relevantLogSection = logContent;
                }

                // Determine outcome
                bool settlementCaptured = relevantLogSection.Contains("SETTLEMENT_CAPTURED");
                if (settlementCaptured)
                {
                    outcome = "Settlement Captured";
                }
                else if (relevantLogSection.Contains("Victory")) // Fallback to "Victory" if SETTLEMENT_CAPTURED not found
                {
                    outcome = "Settlement Captured"; // Treat as captured if "Victory" is present in a siege context
                }

                // Determine wall damage using event counting logic from EditSiegesFile
                int wallsAttackedCount = Regex.Matches(relevantLogSection, "WALLS_ATTACKED").Count;
                int wallsDestroyedCount = Regex.Matches(relevantLogSection, "WALLS_DESTROYED").Count;

                if (wallsDestroyedCount > 1)
                {
                    wall_damage = "Breached";
                }
                else if (wallsDestroyedCount == 1)
                {
                    wall_damage = "Breached"; // Changed from "Damaged" to "Breached" for consistency with EditSiegesFile
                }
                else if (wallsAttackedCount > 0)
                {
                    wall_damage = "Damaged"; // Changed from "No Damage" to "Damaged" for consistency with EditSiegesFile
                }
                else
                {
                    wall_damage = "No Damage";
                }
            }
            catch (Exception ex)
            {
                Program.Logger.Debug($"Error determining siege outcome: {ex.Message}. Returning default values.");
            }

            Program.Logger.Debug($"Determined Siege Outcome: {outcome}, Wall Damage: {wall_damage}");
            return (outcome, wall_damage);
        }


        public static bool HasBattleEnded(string path_attila_log)
        {
            Program.Logger.Debug($"Checking if battle has ended in log file: {path_attila_log}");
            using (FileStream logFile = File.Open(path_attila_log, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            using (StreamReader reader = new StreamReader(logFile))
            {
                string str = reader.ReadToEnd();

                if (str.Contains("Battle has finished"))
                {
                    reader.Close();
                    logFile.Close();
                    Program.Logger.Debug("Battle has finished marker found. Battle ended.");
                    return true;
                }
                else
                {
                    Program.Logger.Debug("Battle has finished marker not found. Battle still in progress.");
                    return false;
                }

            }
        }


        public static void ClearAttilaLog()
        {
            Program.Logger.Debug("Entering ClearAttilaLog method.");
            // Resolve the log path for whichever Total War game this battle uses
            // (Attila or Rome 2) via the game service instead of hardcoding Attila.
            string gameType = CrusaderWars.unit_mapper.UnitMappers_BETA.ResolvedBattleGameType;
            var gameService = CrusaderWars.games.GameServiceFactory.GetGameService(gameType);
            string logPath = gameService.GetLogPath();

            // Persist the resolved path into the matching setting so ModOptions.GetLogPath
            // and other readers observe the same value for the active game.
            if (gameType == "rome_2")
                Properties.Settings.Default.VAR_log_rome2 = logPath;
            else
                Properties.Settings.Default.VAR_log_attila = logPath;
            Properties.Settings.Default.Save();

            Program.Logger.Debug($"{gameType} log file path to clear: {logPath}");

            if (string.IsNullOrEmpty(logPath))
            {
                Program.Logger.Debug($"{gameType} log path is not configured. Skipping log clear.");
                return;
            }

            using (FileStream logFile = File.Open(logPath, FileMode.Create, FileAccess.Write, FileShare.ReadWrite))
            {
                logFile.Close();
            }
            Program.Logger.Debug($"{gameType} log file cleared successfully.");
        }

        public static void EditWarsFile(List<Army> attacker_armies, List<Army> defender_armies, double warScoreChange)
        {
            Program.Logger.Debug("Editing Wars file...");
            if (string.IsNullOrEmpty(WarID))
            {
                Program.Logger.Debug("WarID is not set. Skipping Wars file edit and copying original to temp.");
                if (File.Exists(Writter.DataFilesPaths.Wars_Path()))
                {
                    File.Copy(Writter.DataFilesPaths.Wars_Path(), Writter.DataTEMPFilesPaths.Wars_Path(), true);
                }
                return;
            }

            try
            {
                string warsContent = File.ReadAllText(Writter.DataFilesPaths.Wars_Path());

                string warBlockPattern = $@"^\t\t{WarID}={{([\s\S]*?)^\t\t}}";
                Match warBlockMatch = Regex.Match(warsContent, warBlockPattern, RegexOptions.Multiline);

                if (!warBlockMatch.Success)
                {
                    Program.Logger.Debug($"Could not find war block for WarID: {WarID}. Skipping edit.");
                    File.Copy(Writter.DataFilesPaths.Wars_Path(), Writter.DataTEMPFilesPaths.Wars_Path(), true);
                    return;
                }

                string originalWarBlock = warBlockMatch.Value;
                string warBlockContent = originalWarBlock;

                // Determine if the battle winner is on the war attacker's side
                // Improved regex to capture the full attacker block content
                var warAttackersBlockMatch = Regex.Match(warBlockContent, @"attacker\s*=\s*({[\s\S]*?})\s*defender\s*=\s*{", RegexOptions.Multiline);
                if (!warAttackersBlockMatch.Success)
                {
                    Program.Logger.Debug($"Could not find or parse the attacker block in war block for WarID: {WarID}. Skipping edit.");
                    File.Copy(Writter.DataFilesPaths.Wars_Path(), Writter.DataTEMPFilesPaths.Wars_Path(), true);
                    return;
                }
                string attackerBlockContent = warAttackersBlockMatch.Groups[1].Value;

                // Extract character IDs from the attacker block content
                var warAttackerIds = new HashSet<string>();
                foreach (Match charMatch in Regex.Matches(attackerBlockContent, @"character=(\d+)"))
                {
                    warAttackerIds.Add(charMatch.Groups[1].Value);
                }

                // Check if any attackers were found
                if (!warAttackerIds.Any())
                {
                    Program.Logger.Debug($"No attacker participants found in parsed attacker block for WarID: {WarID}. Skipping edit.");
                    File.Copy(Writter.DataFilesPaths.Wars_Path(), Writter.DataTEMPFilesPaths.Wars_Path(), true);
                    return;
                }

                string leftSideParticipantId = CK3LogData.LeftSide.GetMainParticipant().id;
                bool isLeftSideWarAttacker = warAttackerIds.Contains(leftSideParticipantId);

                var left_side_armies = ArmiesReader.GetSideArmies("left", attacker_armies, defender_armies);
                bool isBattleAttackerLeftSide = (left_side_armies == attacker_armies);

                bool isWinnerLeftSide = (IsAttackerVictorious && isBattleAttackerLeftSide) || (!IsAttackerVictorious && !isBattleAttackerLeftSide);

                bool winnerIsWarAttacker = (isWinnerLeftSide && isLeftSideWarAttacker) || (!isWinnerLeftSide && !isLeftSideWarAttacker);

                // Gather participant information for the battle results entry
                string warAttackerOwnerId = isLeftSideWarAttacker ? CK3LogData.LeftSide.GetMainParticipant().id : CK3LogData.RightSide.GetMainParticipant().id;
                string warAttackerCommanderId = isLeftSideWarAttacker ? CK3LogData.LeftSide.GetCommander().id : CK3LogData.RightSide.GetCommander().id;
                string warDefenderOwnerId = !isLeftSideWarAttacker ? CK3LogData.LeftSide.GetMainParticipant().id : CK3LogData.RightSide.GetMainParticipant().id;
                string warDefenderCommanderId = !isLeftSideWarAttacker ? CK3LogData.LeftSide.GetCommander().id : CK3LogData.RightSide.GetCommander().id;

                // Construct the new battle result entry with proper formatting
                string attackerWon = winnerIsWarAttacker ? "yes" : "no";
                string attackerInitiated = isLeftSideWarAttacker ? "yes" : "no";

                var newBattleResultEntry = new StringBuilder();
                newBattleResultEntry.AppendLine("\t\t\t\t{");
                newBattleResultEntry.AppendLine($"\t\t\t\t\tattacker={{ commander={warAttackerCommanderId} owner={warAttackerOwnerId} size=0 }}");
                newBattleResultEntry.AppendLine($"\t\t\t\t\tdefender={{ commander={warDefenderCommanderId} owner={warDefenderOwnerId} size=0 }}");
                newBattleResultEntry.AppendLine($"\t\t\t\t\tprovince={ProvinceID}");
                newBattleResultEntry.AppendLine($"\t\t\t\t\twar_score={warScoreChange:F4}");
                newBattleResultEntry.AppendLine($"\t\t\t\t\tattacker_won={attackerWon}");
                newBattleResultEntry.AppendLine($"\t\t\t\t\tattacker_initiated={attackerInitiated}");
                newBattleResultEntry.Append("\t\t\t\t}");

                // Find and update the battle_results block using brace counting
                int battleResultsStartIndex = warBlockContent.IndexOf("battle_results={");
                if (battleResultsStartIndex != -1)
                {
                    int braceCount = 0;
                    int currentIndex = battleResultsStartIndex;
                    bool foundEnd = false;

                    while (currentIndex < warBlockContent.Length)
                    {
                        if (warBlockContent[currentIndex] == '{')
                        {
                            braceCount++;
                        }
                        else if (warBlockContent[currentIndex] == '}')
                        {
                            braceCount--;
                            if (braceCount == 0)
                            {
                                // Found the matching closing brace for battle_results={
                                // Insert the new entry just before this closing brace
                                string beforeInsert = warBlockContent.Substring(0, currentIndex);
                                string afterInsert = warBlockContent.Substring(currentIndex);
                                warBlockContent = beforeInsert + " " + newBattleResultEntry.ToString().Trim() + afterInsert;
                                foundEnd = true;
                                Program.Logger.Debug($"Appended new battle result entry to existing battle_results list for WarID {WarID} using brace counting.");
                                break;
                            }
                        }
                        currentIndex++;
                    }

                    if (!foundEnd)
                    {
                        Program.Logger.Debug($"Warning: Could not find end of battle_results block for WarID {WarID} using brace counting. Appending using fallback method.");
                        // Fallback: try regex again if brace counting somehow failed
                        var battleResultsMatch = Regex.Match(warBlockContent, @"(battle_results\s*=\s*{)([\s\S]*?)\s*}");
                        if (battleResultsMatch.Success)
                        {
                            string openingPart = battleResultsMatch.Groups[1].Value;
                            string existingContent = battleResultsMatch.Groups[2].Value;
                            string newBattleResultsBlock = $"{openingPart}{existingContent.TrimEnd()} {newBattleResultEntry} }}";
                            warBlockContent = warBlockContent.Replace(battleResultsMatch.Value, newBattleResultsBlock);
                            Program.Logger.Debug($"Appended new battle result entry to existing battle_results list for WarID {WarID} using fallback regex.");
                        }
                        else
                        {
                            Program.Logger.Debug($"Fallback regex also failed for WarID {WarID}. Skipping battle_results update.");
                        }
                    }
                }
                else // battle_results block does not exist, create it
                {
                    // Find the attacker block to insert before it
                    int attackerBlockIndex = warBlockContent.IndexOf("\t\t\tattacker={");
                    if (attackerBlockIndex != -1)
                    {
                        var newBattleResultsBlock = new StringBuilder();
                        newBattleResultsBlock.AppendLine("\t\t\tbattle_results={");
                        newBattleResultsBlock.AppendLine(newBattleResultEntry.ToString()); // Use pre-formatted entry
                        newBattleResultsBlock.Append("\t\t\t}");

                        warBlockContent = warBlockContent.Insert(attackerBlockIndex, newBattleResultsBlock.ToString());
                        Program.Logger.Debug($"Created new battle_results list and added entry for WarID {WarID}.");
                    }
                    else
                    {
                        Program.Logger.Debug($"Could not find attacker block to insert battle_results for WarID {WarID}. Appending to end of war block.");
                        // As a fallback, insert before the closing brace of the war block
                        var newBattleResultsBlock = new StringBuilder();
                        newBattleResultsBlock.AppendLine("\t\t\tbattle_results={");
                        newBattleResultsBlock.AppendLine(newBattleResultEntry.ToString()); // Use pre-formatted entry
                        newBattleResultsBlock.Append("\t\t\t}");

                        warBlockContent = warBlockContent.Insert(warBlockContent.LastIndexOf('}'), newBattleResultsBlock.ToString());
                    }
                }

                string updatedWarsContent = warsContent.Replace(originalWarBlock, warBlockContent);
                File.WriteAllText(Writter.DataTEMPFilesPaths.Wars_Path(), updatedWarsContent);
                Program.Logger.Debug($"Successfully appended battle result entry for WarID {WarID}. Entry: {newBattleResultEntry}");
            }
            catch (Exception ex)
            {
                Program.Logger.Debug($"Error editing Wars file: {ex.Message}. Copying original to temp.");
                File.Copy(Writter.DataFilesPaths.Wars_Path(), Writter.DataTEMPFilesPaths.Wars_Path(), true);
            }
        }

        public static void EditOpinionsFile(List<Army> allArmies)
        {
            Program.Logger.Debug("Editing Opinions file...");
            string path = Writter.DataFilesPaths.Opinions_Path();
            string tempPath = Writter.DataTEMPFilesPaths.Opinions_Path();

            if (!File.Exists(path) || new FileInfo(path).Length == 0)
            {
                Program.Logger.Debug("Opinions.txt not found or is empty. Skipping.");
                return;
            }

            var slainCharIds = allArmies
                .SelectMany(a =>
                    (a.Commander != null && a.Commander.IsSlain ? new[] { a.Commander.ID } : Enumerable.Empty<string>())
                    .Concat(a.Knights?.GetKnightsList().Where(k => k.IsSlain).Select(k => k.GetID()) ?? Enumerable.Empty<string>())
                    .Concat(a.MergedArmies?.SelectMany(ma =>
                        (ma.Commander != null && ma.Commander.IsSlain ? new[] { ma.Commander.ID } : Enumerable.Empty<string>())
                        .Concat(ma.Knights?.GetKnightsList().Where(k => k.IsSlain).Select(k => k.GetID()) ?? Enumerable.Empty<string>())
                    ) ?? Enumerable.Empty<string>())
                )
                .ToHashSet();

            if (!slainCharIds.Any())
            {
                Program.Logger.Debug("No slain characters to process for opinions. Copying original file.");
                File.Copy(path, tempPath, true);
                return;
            }

            string content = File.ReadAllText(path);
            int activeOpinionsStartIndex = content.IndexOf("active_opinions={");

            if (activeOpinionsStartIndex == -1)
            {
                Program.Logger.Debug("Could not find active_opinions block. Skipping opinion edits.");
                File.Copy(path, tempPath, true);
                return;
            }

            int bodyStartIndex = content.IndexOf('{', activeOpinionsStartIndex) + 1;
            int braceCount = 1;
            int bodyEndIndex = -1;

            for (int i = bodyStartIndex; i < content.Length; i++)
            {
                if (content[i] == '{') braceCount++;
                else if (content[i] == '}') braceCount--;

                if (braceCount == 0)
                {
                    bodyEndIndex = i;
                    break;
                }
            }

            if (bodyEndIndex == -1)
            {
                Program.Logger.Debug("Warning: Could not find matching closing brace for active_opinions. Skipping opinion edits.");
                File.Copy(path, tempPath, true);
                return;
            }

            string opinionsBody = content.Substring(bodyStartIndex, bodyEndIndex - bodyStartIndex);

            StringBuilder newOpinionsBody = new StringBuilder();
            int cursor = 0;
            while (cursor < opinionsBody.Length)
            {
                int blockStart = opinionsBody.IndexOf('{', cursor);
                if (blockStart == -1)
                {
                    newOpinionsBody.Append(opinionsBody.Substring(cursor));
                    break;
                }
                newOpinionsBody.Append(opinionsBody.Substring(cursor, blockStart - cursor));

                int innerBraceCount = 0;
                int blockEnd = -1;
                for (int i = blockStart; i < opinionsBody.Length; i++)
                {
                    if (opinionsBody[i] == '{') innerBraceCount++;
                    else if (opinionsBody[i] == '}') innerBraceCount--;
                    if (innerBraceCount == 0)
                    {
                        blockEnd = i;
                        break;
                    }
                }

                if (blockEnd == -1)
                {
                    newOpinionsBody.Append(opinionsBody.Substring(blockStart));
                    Program.Logger.Debug("Warning: Unmatched brace in an inner opinion block. Appending rest of content as is.");
                    break;
                }

                string opinionBlock = opinionsBody.Substring(blockStart, blockEnd - blockStart + 1);

                bool needsDeletion = slainCharIds.Any(id =>
                    Regex.IsMatch(opinionBlock, $@"owner\s*=\s*{id}") ||
                    Regex.IsMatch(opinionBlock, $@"target\s*=\s*{id}")
                );

                if (needsDeletion)
                {
                    int lastBraceIndex = opinionBlock.LastIndexOf('}');
                    if (lastBraceIndex != -1)
                    {
                        int insertIndex = opinionBlock.LastIndexOf('\n', lastBraceIndex);
                        if (insertIndex != -1)
                        {
                            // We are inserting before the newline of the last brace
                            opinionBlock = opinionBlock.Insert(insertIndex, "\n\t\t\tdelete=yes\n");
                            Program.Logger.Debug("Marked an opinion for deletion.");
                        }
                        else
                        {
                            // Fallback for single-line blocks
                            opinionBlock = opinionBlock.Insert(lastBraceIndex, "\n\t\t\tdelete=yes\n\n\t\t");
                        }
                    }
                }

                newOpinionsBody.Append(opinionBlock);
                cursor = blockEnd + 1;
            }

            string finalContent = content.Substring(0, bodyStartIndex) + newOpinionsBody.ToString() + content.Substring(bodyEndIndex);
            File.WriteAllText(tempPath, finalContent);
            Program.Logger.Debug("Finished editing Opinions file.");
        }
    }
}

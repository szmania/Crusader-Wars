using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Runtime.Versioning;
using System.Windows.Forms;
using CrusaderWars.armies;
using CrusaderWars.client;
using CrusaderWars.data.attila_settings;
using CrusaderWars.data.battle_results;
using CrusaderWars.data.save_file;
using CrusaderWars.locs;
using CrusaderWars.mod_manager;
using CrusaderWars.sieges;
using CrusaderWars.terrain;
using CrusaderWars.unit_mapper;
using static CrusaderWars.HomePage; // To access nested static classes like Games, ProcessCommands
using System.Globalization; // Added for CultureInfo
using System.Text.RegularExpressions; // Added for Regex
using CrusaderWars.data.battle_results.editors;

namespace CrusaderWars.twbattle
{
    public static class BattleProcessor
    {
        private static readonly Random _random = new Random();
        public static Dictionary<string, (string replacementKey, bool isSiege)> AutofixReplacements { get; private set; } = new Dictionary<string, (string, bool)>();

        // Phase 2 (task 2.3): original (pre-scale) total soldiers for both sides, captured
        // once per ProcessBattle entry. Lets the autofix map-size logic reuse it instead
        // of re-reading and re-parsing the whole CK3 save file for a soldier count.
        private static int _originalBattleTotalSoldiers;

        // Set once the backend-unreachable warning popup has been shown, so the user is
        // never popup-spammed when the telemetry backend stays unreachable across battles.
        private static bool _backendUnreachablePopupShown = false;

        /// <summary>Display name of the Total War game for the current battle
        /// ("Total War: Rome 2" | "Total War: Attila" | "Total War: Attila Enhanced Edition"),
        /// used in user-facing messages. Resolved via the game service so the Attila
        /// Enhanced Edition drop-in (ATTILA_EE.exe) is reported correctly.</summary>
        private static string CurrentGameDisplayName =>
            games.GameServiceFactory.GetGameService(UnitMappers_BETA.ResolvedBattleGameType).GetDisplayName();

        /// <summary>Process name of the Total War game for the current battle
        /// ("Rome2" | "Attila" | "ATTILA_EE"), used for process checks.</summary>
        private static string CurrentGameProcessName =>
            games.GameServiceFactory.GetGameService(UnitMappers_BETA.ResolvedBattleGameType).GetProcessName();

        /// <summary>Battle results log path for the current battle's game.</summary>
        private static string CurrentGameLogPath =>
            ModOptions.GetLogPath(UnitMappers_BETA.ResolvedBattleGameType);

        public class AutofixState
        {
            public List<string> ProblematicUnitKeys { get; set; } = new List<string>();
            public List<string> RemainingSuspects { get; set; } = new List<string>();
            public List<List<string>> ReplacedBatches { get; set; } = new List<List<string>>();
            public Dictionary<string, string> SuspectKeyFactions { get; set; } = new Dictionary<string, string>();
            public string LastReplacementDetails { get; set; } = "";
            public int FailureCount { get; set; } = 0;
            public string LastAppliedFixDescription { get; set; } = "";
            public int MapVariantOffset { get; set; } = 0;
            public bool HasTriedSwitchingToGeneric { get; set; } = false;
            public string OriginalMapDescription { get; set; } = "";
            public string OriginalFieldMapDescription { get; set; } = "";

            // New properties for strategy-based autofix
            public enum AutofixStrategy { MapSize, Deployment, Units, MapVariant, ManualUnitReplacement, DeploymentZoneEditor }

            public AutofixStrategy? CurrentStrategy { get; set; } = null;
            public HashSet<AutofixStrategy> TriedStrategies { get; set; } = new HashSet<AutofixStrategy>();


            // State for individual strategies
            public int MapSizeFixAttempts { get; set; } = 0;
            public string? OriginalMapSize { get; set; }
            public bool DeploymentRotationTried { get; set; } = false;
            public int SiegeDirectionFixAttempts { get; set; } = 0;

            // Golden copy of armies for unit replacement strategy
            public List<Army> OriginalAttackerArmies { get; set; } = new List<Army>();
            public List<Army> OriginalDefenderArmies { get; set; } = new List<Army>();
        }

        [SupportedOSPlatform("windows")]
        public static async Task<bool> ProcessBattle(HomePage form, List<Army> attacker_armies, List<Army> defender_armies, CancellationToken token, bool regenerateAndRestart = true, AutofixState? autofixState = null)
        {
            BattleResult.WarID = ArmiesReader.FindWarID();

            // Phase 2 (task 2.1): [PERF] checkpoints identify slow battle-processing phases.
            Stopwatch battleProcessingStopwatch = Stopwatch.StartNew();
            long battleCheckpointMs = 0;
            Program.Logger.Debug("--- BattleProcessor: Checking for Deployment Zone Overrides ---");
            if (BattleState.DeploymentZoneOverrideAttacker != null)
            {
                var ov = BattleState.DeploymentZoneOverrideAttacker;
                Program.Logger.Debug($"Attacker Override FOUND: X={ov.X}, Y={ov.Y}, W={ov.Width}, H={ov.Height}");
            }
            else
            {
                Program.Logger.Debug("Attacker Override NOT FOUND.");
            }

            if (BattleState.DeploymentZoneOverrideDefender != null)
            {
                var ov = BattleState.DeploymentZoneOverrideDefender;
                Program.Logger.Debug($"Defender Override FOUND: X={ov.X}, Y={ov.Y}, W={ov.Width}, H={ov.Height}");
            }
            else
            {
                Program.Logger.Debug("Defender Override NOT FOUND.");
            }
            Program.Logger.Debug("----------------------------------------------------------");

            if (autofixState == null)
            {
                AutofixReplacements.Clear(); // Clear fixes for a new battle
                CharacterDataManager.ClearCache(); // Clear dynasty name cache
                UnitMappers_BETA.ClearFactionCache();
                BattleStateBridge.Clear();
                // BattleState.ClearAutofixOverrides(); // Moved to end of successful battle processing
                // Culture-mapping overrides/failures are reset by BattleState.ClearBattleState()
                // at battle start/end — not here. Clearing here would wipe the current battle's
                // failures (registered during ReadBattleArmies) before the popup check below.
            }
            UnitsFile.ResetProcessedArmies(); // Reset tracker for each battle processing attempt.
            var left_side = ArmiesReader.GetSideArmies("left", attacker_armies, defender_armies);
            var right_side = ArmiesReader.GetSideArmies("right", attacker_armies, defender_armies);

            if (left_side is null || !left_side.Any() || right_side is null || !right_side.Any())
            {
                Program.Logger.Debug("Could not determine battle sides or one side is empty. Aborting battle processing.");
                MessageBox.Show(form, client.LocalizationService.GetString("BattleSideError"), client.LocalizationService.GetString("BattleSideErrorTitle"), MessageBoxButtons.OK, MessageBoxIcon.Error);
                return false; // break
            }

            BattleFile.SetArmiesSides(attacker_armies, defender_armies);

            // CC-171: resolve the ambush outcome once per battle (autofix re-runs must not re-roll).
            ResolveAmbush(attacker_armies, defender_armies);

            // Culture mapping: if any CK3 culture/heritage failed to resolve to a Total War
            // faction, prompt the user to pick a mapper culture before battle files are written.
            // The popup writes its choices into CultureMappingOverrideStore, which
            // UnitMappers_BETA.GetAttilaFaction consults on the next lookup.
            if (client.ModOptions.GetHybridCulturePopup())
            {
                var cultureFailures = CultureMappingService.GetPendingFailures();
                if (cultureFailures.Any())
                {
                    Program.Logger.Debug($"BattleProcessor: {cultureFailures.Count} culture mapping failure(s) pending. Showing CultureMappingPopup.");
                    string mapperPath = UnitMappers_BETA.GetLoadedUnitMapperPath() ?? string.Empty;
                    if (form != null && !form.IsDisposed)
                    {
                        form.Invoke((MethodInvoker)delegate
                        {
                            CultureMappingPopup.ShowDialog(cultureFailures, mapperPath);
                        });
                    }
                    else
                    {
                        CultureMappingPopup.ShowDialog(cultureFailures, mapperPath);
                    }

                    // Phase 2 (task 2.4): warm the culture->faction cache for every overridden
                    // (culture, heritage) pair in parallel BEFORE the per-unit re-apply below.
                    // Each distinct pair is an independent mapper resolution (fresh XML loads +
                    // lock-guarded memoized store), so the pairs parallelize cleanly; the
                    // per-unit application afterwards is pure cache hits and stays sequential.
                    // ponytail: mapper cache sites not on this parallel path (GetMax,
                    // GetSubculture, Titles/Dynasties caches) remain sequential-only; parallelize
                    // them only together with shared-XmlDocument read safety.
                    var overriddenPairs = attacker_armies.Concat(defender_armies)
                        .Where(a => a?.Units != null)
                        .SelectMany(a => a.Units)
                        .Where(u => u != null)
                        .Select(u => (u.GetCulture(), u.GetHeritage()))
                        .Where(p => (CultureMappingOverrideStore.TryGet(p.Item1, p.Item2, out var ovFaction) && !string.IsNullOrEmpty(ovFaction))
                                 || (CultureMappingOverrideStore.TryGetHeritage(p.Item2, out var ovHeritage) && !string.IsNullOrEmpty(ovHeritage)))
                        .Distinct()
                        .ToList();
                    if (overriddenPairs.Count > 1)
                    {
                        try
                        {
                            Parallel.ForEach(overriddenPairs, pair =>
                                UnitMappers_BETA.GetAttilaFaction(pair.Item1, pair.Item2));
                            Program.Logger.Debug($"Culture mapping override: warmed {overriddenPairs.Count} (culture, heritage) resolutions in parallel.");
                        }
                        catch (Exception warmupEx)
                        {
                            // The sequential re-apply below is authoritative: it resolves any pair
                            // the warmup missed (or failed on) and reports the same error it always did.
                            Program.Logger.Debug($"Culture mapping override parallel warmup skipped: {warmupEx.Message}");
                        }
                    }

                    // The popup has closed: apply any chosen overrides to units that already
                    // carry a faction from read time (levies/MAA), then clear the surfaced
                    // failures so the post-crash Battle Tools path does not re-prompt.
                    foreach (var army in attacker_armies.Concat(defender_armies))
                    {
                        if (army?.Units == null) continue;
                        foreach (var unit in army.Units)
                        {
                            if (unit == null) continue;
                            if (CultureMappingOverrideStore.TryGet(unit.GetCulture(), unit.GetHeritage(), out var overrideFaction)
                                && !string.IsNullOrEmpty(overrideFaction))
                            {
                                unit.SetAttilaFaction(UnitMappers_BETA.GetAttilaFaction(unit.GetCulture(), unit.GetHeritage()));
                            }
                        }
                    }
                    // Re-run unit key resolution for MAA units (levies are resolved at write time
                    // in UnitsFile, so they already use the updated faction).
                    var maaUnits = attacker_armies.Concat(defender_armies)
                        .SelectMany(a => a.Units)
                        .Where(u => u.GetRegimentType() == RegimentType.MenAtArms)
                        .ToList();
                    Armies_Functions.GetAllUnits_UnitKeys(maaUnits);
                    // Re-generate garrison units with the updated faction. After
                    // ExpandGarrisonArmies the army holds N distributed units all named
                    // "Garrison", so sum them all and replace the whole set.
                    foreach (var army in attacker_armies.Concat(defender_armies).Where(a => a.IsGarrisonArmy))
                    {
                        var garrisonUnits = army.Units.Where(u => u.GetName() == "Garrison").ToList();
                        if (garrisonUnits.Any())
                        {
                            int totalSoldiers = garrisonUnits.Sum(u => u.GetSoldiers());
                            Culture? culture = garrisonUnits.First().GetObjCulture();
                            string heritage = garrisonUnits.First().GetHeritage();
                            if (culture != null)
                            {
                                var newUnits = sieges.GarrisonGenerator.GenerateDistributedGarrisonUnits(totalSoldiers, culture, heritage);
                                army.Units.RemoveAll(u => u.GetName() == "Garrison");
                                army.Units.AddRange(newUnits);
                            }
                        }
                    }
                    CultureMappingService.ClearFailures();
                }
            }

            // Check the "Combine Knights" option. If it's disabled, process prominent knights to lead MAA units.
            // If it's enabled, skip this step so all knights are grouped into the combined bodyguard unit.
            bool combineKnightsEnabled = client.ModOptions.optionsValuesCollection.TryGetValue("CombineKnights", out string? combineKnightsOption) && combineKnightsOption == "Enabled";

            if (!combineKnightsEnabled)
            {
                ProcessProminentKnights(attacker_armies, defender_armies);
            }
            else
            {
                Program.Logger.Debug("'Combine Knights' option is enabled. All knights will be in a combined unit, and none will lead MAA units.");
            }

            if (!BattleState.IsSiegeBattle)
            {
                TerrainGenerator.CheckForSpecialCrossingBattle(attacker_armies, defender_armies);
            }

            int left_side_total = left_side.Sum(army => army.GetTotalSoldiers());
            int right_side_total = right_side.Sum(army => army.GetTotalSoldiers());
            string left_side_combat_side = left_side[0].CombatSide;
            Program.Logger.Debug($"******************** BATTLE SIDES (Original CK3 Sizes) ********************");
            Program.Logger.Debug($"LEFT SIDE ({left_side_combat_side}) TOTAL SOLDIERS: {left_side_total}");
            Program.Logger.Debug($"RIGHT SIDE ({right_side[0].CombatSide}) TOTAL SOLDIERS: {right_side_total}");
            // Phase 2 (task 2.3): snapshot original totals BEFORE units are scaled.
            _originalBattleTotalSoldiers = left_side_total + right_side_total;
            Program.Logger.Debug($"*************************************************************************");

            if (regenerateAndRestart)
            {
                try
                {
                    Program.Logger.Debug("Clearing previous battle files before regeneration...");
                    BattleFile.ClearFile();
                    DeclarationsFile.Erase();
                    BattleScript.EraseScript(twbattle.BattleState.IsSiegeBattle);
                    Data.units_scripts.Clear();
                    BattleResultReader.ClearAttilaLog();
                    UnitsCardsNames.RemoveFiles();
                    Program.Logger.Debug("Previous battle files cleared.");

                    Program.Logger.Debug(string.Format("[PERF] ProcessBattle setup (sides/cultures/knights/terrain): {0} ms", battleProcessingStopwatch.ElapsedMilliseconds - battleCheckpointMs));
                    battleCheckpointMs = battleProcessingStopwatch.ElapsedMilliseconds;
                    Program.Logger.Debug("Creating TW:Attila battle files.");
                    BattleDetails.ChangeBattleDetails(left_side_total, right_side_total, left_side_combat_side, right_side[0].CombatSide);

                    await Games.CloseTotalWarProcess();
                    form.UpdateLoadingScreenMessage($"Creating battle in {CurrentGameDisplayName}...");

                    //Create Remaining Soldiers Script
                    Program.Logger.Debug("Creating battle script...");
                    BattleScript.CreateScript();

                    // Set Battle Scale
                    int total_soldiers = attacker_armies.SelectMany(army => army.Units).Sum(unit => unit.GetSoldiers()) +
                                         defender_armies.SelectMany(army => army.Units).Sum(unit => unit.GetSoldiers());
                    Program.Logger.Debug($"Total soldiers for battle scale calculation: {total_soldiers}");
                    ArmyProportions.AutoSizeUnits(total_soldiers);
                    Program.Logger.Debug($"Applying battle scale: {ArmyProportions.BattleScale}");
                    foreach (var army in attacker_armies) army.ScaleUnits(ArmyProportions.BattleScale);
                    foreach (var army in defender_armies) army.ScaleUnits(ArmyProportions.BattleScale);

                    BattleLog.Reset();
                    // Add battle log header
                    try
                    {
                        var header = new StringBuilder();
                        header.AppendLine();
                        header.AppendLine("=========================================================================");
                        header.AppendLine($"BATTLE LOG ENTRY: {DateTime.Now}");
                        header.AppendLine("=========================================================================");

                        string battleYear = Date.Year.ToString();
                        string leftRealm = CK3LogData.LeftSide.GetRealmName();
                        string rightRealm = CK3LogData.RightSide.GetRealmName();
                        string battleType = BattleState.IsSiegeBattle ? "Siege Battle" : "Field Battle";
                        string province = BattleResult.ProvinceName ?? "Unknown Province";
                        string terrain = TerrainGenerator.TerrainType ?? "Unknown Terrain";

                        header.AppendLine($"Year: {battleYear}");
                        header.AppendLine($"Battle Type: {battleType}");
                        header.AppendLine($"Location: {province} ({terrain})");
                        header.AppendLine($"Belligerents: {leftRealm} (Attackers in log) vs. {rightRealm} (Defenders in log)");
                        header.AppendLine($"Initial Strength: {left_side_total} vs. {right_side_total}");
                        if (BattleState.AmbushSide != AmbushSide.None)
                        {
                            header.AppendLine($"{AmbushResolver.DescribeSide(BattleState.AmbushSide)}");
                        }
                        header.AppendLine("-------------------------------------------------------------------------");
                        header.AppendLine($"--- PRE-BATTLE ARMY COMPOSITION (Scaled for {CurrentGameDisplayName}) ---");
                        header.AppendLine("-------------------------------------------------------------------------");
                        File.AppendAllText(@".\data\battle.log", header.ToString());
                    }
                    catch (Exception ex)
                    {
                        Program.Logger.Debug($"Failed to write battle log header: {ex.Message}");
                    }
                    //Create Battle
                    Program.Logger.Debug("Creating battle file...");
                    BattleFile.BETA_CreateBattle(attacker_armies, defender_armies);

                    // NEW: Check for unmapped units and show alert
                    if (BattleLog.HasUnmappedUnits())
                    {
                        var unmappedUnits = BattleLog.GetUnmappedUnits();

                        bool siegeEnginesInFieldBattles = !ModOptions.optionsValuesCollection.TryGetValue("SiegeEnginesInFieldBattles", out string? siegeEnginesOption) || siegeEnginesOption == "Enabled";

                        var displayableUnmappedUnits = unmappedUnits.Distinct().ToList();

                        if (!BattleState.IsSiegeBattle && !siegeEnginesInFieldBattles)
                        {
                            displayableUnmappedUnits = displayableUnmappedUnits
                                .Where(u => !UnitMappers_BETA.IsUnitTypeSiege((RegimentType)Enum.Parse(typeof(RegimentType), u.RegimentType), u.UnitName, u.AttilaFaction))
                                .ToList();
                        }

                        if (displayableUnmappedUnits.Any())
                        {
                            var sb = new System.Text.StringBuilder();
                            sb.AppendLine($"Warning: Some CK3 units could not be mapped to {CurrentGameDisplayName} units and were dropped from the battle.");
                            sb.AppendLine("This usually means a unit from a CK3 mod is not supported by the active Unit Mapper playthrough.");
                            sb.AppendLine();
                            sb.AppendLine("Unmapped Units:");
                            foreach (var u in displayableUnmappedUnits)
                            {
                                sb.AppendLine($" - Type: {u.RegimentType}, Name: {u.UnitName}, Faction: {u.AttilaFaction} (Culture: {u.Culture})");
                            }
                            sb.AppendLine();
                            sb.AppendLine("Please report this bug to the Crusader Conflicts Development Team on our Discord server.");
                            sb.AppendLine();
                            sb.AppendLine("The battle will proceed without these units.");

                            if (form != null && !form.IsDisposed)
                            {
                                form.Invoke((System.Windows.Forms.MethodInvoker)delegate
                                {
                                    string messageText = sb.ToString();
                                    string discordUrl = "https://discord.gg/eFZTprHh3j";

                                    var report = new StringBuilder();
                                    report.AppendLine("--- Unmapped Units Report ---");
                                    report.AppendLine($"Date: {DateTime.Now}");
                                    report.AppendLine($"Playthrough: {ModOptions.GetSelectedPlaythrough()}");
                                    report.AppendLine($"Loaded Mapper: {UnitMappers_BETA.GetLoadedUnitMapperName()}");
                                    report.AppendLine();
                                    report.AppendLine("Unmapped Units:");
                                    foreach (var u in displayableUnmappedUnits)
                                    {
                                        report.AppendLine($" - Type: {u.RegimentType}, Name: {u.UnitName}, Faction: {u.AttilaFaction} (Culture: {u.Culture})");
                                    }

                                    ShowClickableLinkMessageBox(form, messageText, "Crusader Conflicts: Unit Mapping Warning", "Report on Discord: " + discordUrl, discordUrl, report.ToString());
                                });
                            }
                        }
                    }

                    //Close Script
                    BattleScript.CloseScript();

                    //Set Commanders Script
                    Program.Logger.Debug("Setting commanders in script...");
                    BattleScript.SetCommandersLocals();

                    //Set Units Kills Script
                    Program.Logger.Debug("Setting unit kill trackers in script...");
                    BattleScript.SetLocalsKills(Data.units_scripts);

                    //Close Script
                    BattleScript.CloseScript();

                    Program.Logger.Debug($"--- FINAL ATTACKER ARMY COMPOSITION FOR {CurrentGameDisplayName} ---");
                    foreach (var army in attacker_armies)
                    {
                        Program.Logger.Debug($"Army ID: {army.ID}, Total Soldiers: {army.GetTotalSoldiers()}");
                        if (army.Units != null)
                        {
                            bool leviesLogged = false;
                            bool knightsLogged = false;

                            foreach (var unit in army.Units)
                            {
                                string ownerTitle = unit.GetOwner()?.GetPrimaryTitleKey() ?? string.Empty;
                                string titleInfo = (unit.GetRegimentType() == RegimentType.MenAtArms || unit.GetRegimentType() == RegimentType.Commander || unit.GetRegimentType() == RegimentType.Knight) && !string.IsNullOrEmpty(ownerTitle) ? $", Title: {ownerTitle}" : string.Empty;
                                string ownerDynasty = unit.GetOwner()?.GetDynastyId() ?? string.Empty;
                                string dynastyInfo = !string.IsNullOrEmpty(ownerDynasty) && (unit.GetRegimentType() == RegimentType.MenAtArms || unit.GetRegimentType() == RegimentType.Commander || unit.GetRegimentType() == RegimentType.Knight) && UnitMappers_BETA.GetDynastyOverrideForUnit(unit) == ownerDynasty ? $", Dynasty: {ownerDynasty}" : string.Empty;
                                string unitDetails = $", Culture: {unit.GetCulture()}, Heritage: {unit.GetHeritage()}, Faction: {unit.GetAttilaFaction()}{titleInfo}{dynastyInfo}";

                                if (unit.GetRegimentType() == RegimentType.Knight)
                                {
                                    if (!knightsLogged)
                                    {
                                        // This block will now execute only once when it sees the combined "Knight" unit.
                                        if (army.Knights != null && army.Knights.HasKnights())
                                        {
                                            var bodyguardKnights = army.Knights.GetKnightsList();
                                            int totalBodyguardSoldiers = army.Knights.GetKnightsSoldiers();
                                            string attilaKey = unit.GetAttilaUnitKey();
                                            string faction = unit.GetAttilaFaction();

                                            Program.Logger.Debug($"  - Knight Bodyguard Unit (Total Soldiers: {totalBodyguardSoldiers})");

                                            if (!string.IsNullOrEmpty(attilaKey) && attilaKey != UnitMappers_BETA.NOT_FOUND_KEY)
                                            {
                                                foreach (var knight in bodyguardKnights.OrderByDescending(k => k.GetProwess()))
                                                {
                                                    string knightUnitDetails = $", Culture: {knight.GetCultureName()}, Heritage: {knight.GetHeritageName()}, Faction: {faction}" + (!string.IsNullOrEmpty(unit.GetOwner()?.GetPrimaryTitleKey()) ? $", Title: {unit.GetOwner()!.GetPrimaryTitleKey()}" : string.Empty) + dynastyInfo;
                                                    Program.Logger.Debug($"    - Knight: {knight.GetName()}, Attila Unit: {attilaKey}, Soldiers: {knight.GetSoldiers()}{knightUnitDetails}, Prowess: {knight.GetProwess()}");
                                                }
                                            }
                                        }
                                        knightsLogged = true;
                                    }
                                    continue;
                                }
                                else if (unit.GetRegimentType() == RegimentType.Levy)
                                {
                                    if (!leviesLogged)
                                    {
                                        int totalLevySoldiers = army.Units.Where(u => u.GetRegimentType() == RegimentType.Levy).Sum(u => u.GetSoldiers());
                                        Program.Logger.Debug($"  - Unit: (All Levies), CK3 Type: Levy, Total Soldiers: {totalLevySoldiers}");
                                        var levyDetails = BattleLog.GetLevyBreakdown(army.ID);
                                        foreach (var detail in levyDetails)
                                        {
                                            Program.Logger.Debug(detail);
                                        }
                                        leviesLogged = true;
                                    }
                                }
                                else // Commander and MenAtArms
                                {
                                    string attilaKey = unit.GetAttilaUnitKey();
                                    if (string.IsNullOrEmpty(attilaKey) || attilaKey == UnitMappers_BETA.NOT_FOUND_KEY)
                                    {
                                        Program.Logger.Debug($"  - DROPPED: Could not map CK3 Unit '{unit.GetName()}' (Type: {unit.GetRegimentType()}). All mapping attempts failed.{unitDetails}");
                                    }
                                    else
                                    {
                                        if (unit.GetRegimentType() == RegimentType.Commander)
                                        {
                                            if (unit.GetName() == "General")
                                            {
                                                string commanderName = army.Commander?.Name ?? "Unknown Commander";
                                                string rankInfo = $", Rank: {unit.CharacterRank}";
                                                Program.Logger.Debug($"  - CK3 Unit: General ({commanderName}), Type: Commander, Attila Unit: {attilaKey}, Soldiers: {unit.GetSoldiers()}{unitDetails}{rankInfo}");
                                            }
                                        }
                                        else // MenAtArms
                                        {
                                            string rankInfo = "";
                                            string knightCommanderInfo = "";
                                            if (unit.KnightCommander != null)
                                            {
                                                knightCommanderInfo = $", Led by: {unit.KnightCommander.GetName()} (Prowess: {unit.KnightCommander.GetProwess()})";
                                            }
                                            Program.Logger.Debug($"  - CK3 Unit: {unit.GetName()}, Type: {unit.GetRegimentType()}, Attila Unit: {attilaKey}, Soldiers: {unit.GetSoldiers()}{unitDetails}{rankInfo}{knightCommanderInfo}");
                                        }
                                    }
                                }
                            }
                        }
                    }
                    if (twbattle.BattleState.IsSiegeBattle)
                    {
                        int attackerArmySize = attacker_armies.Sum(a => a.GetTotalSoldiers());
                        var siegeEngines = SiegeEngineGenerator.Generate(attacker_armies); // Pass attacker_armies
                        if (siegeEngines != null && siegeEngines.Any())
                        {
                            Program.Logger.Debug("  --- Siege Engines ---");
                            foreach (var engine in siegeEngines)
                            {
                                Program.Logger.Debug($"  - Type: {engine.Key}, Quantity: {engine.Value}");
                            }
                        }
                    }
                    Program.Logger.Debug($"TOTAL ATTACKER SOLDIERS: {attacker_armies.Sum(a => a.GetTotalSoldiers())}");
                    Program.Logger.Debug("--------------------------------------------------");

                    Program.Logger.Debug($"--- FINAL DEFENDER ARMY COMPOSITION FOR {CurrentGameDisplayName} ---");
                    foreach (var army in defender_armies)
                    {
                        Program.Logger.Debug($"Army ID: {army.ID}, Total Soldiers: {army.GetTotalSoldiers()}");
                        if (army.Units != null)
                        {
                            bool leviesLogged = false;
                            bool knightsLogged = false;

                            foreach (var unit in army.Units)
                            {
                                string ownerTitle = unit.GetOwner()?.GetPrimaryTitleKey() ?? string.Empty;
                                string titleInfo = (unit.GetRegimentType() == RegimentType.MenAtArms || unit.GetRegimentType() == RegimentType.Commander || unit.GetRegimentType() == RegimentType.Knight) && !string.IsNullOrEmpty(ownerTitle) ? $", Title: {ownerTitle}" : string.Empty;
                                string ownerDynasty = unit.GetOwner()?.GetDynastyId() ?? string.Empty;
                                string dynastyInfo = !string.IsNullOrEmpty(ownerDynasty) && (unit.GetRegimentType() == RegimentType.MenAtArms || unit.GetRegimentType() == RegimentType.Commander || unit.GetRegimentType() == RegimentType.Knight) && UnitMappers_BETA.GetDynastyOverrideForUnit(unit) == ownerDynasty ? $", Dynasty: {ownerDynasty}" : string.Empty;
                                string unitDetails = $", Culture: {unit.GetCulture()}, Heritage: {unit.GetHeritage()}, Faction: {unit.GetAttilaFaction()}{titleInfo}{dynastyInfo}";

                                if (unit.GetRegimentType() == RegimentType.Knight)
                                {
                                    if (!knightsLogged)
                                    {
                                        // This block will now execute only once when it sees the combined "Knight" unit.
                                        if (army.Knights != null && army.Knights.HasKnights())
                                        {
                                            var bodyguardKnights = army.Knights.GetKnightsList();
                                            int totalBodyguardSoldiers = army.Knights.GetKnightsSoldiers();
                                            string attilaKey = unit.GetAttilaUnitKey();
                                            string faction = unit.GetAttilaFaction();

                                            Program.Logger.Debug($"  - Knight Bodyguard Unit (Total Soldiers: {totalBodyguardSoldiers})");

                                            if (!string.IsNullOrEmpty(attilaKey) && attilaKey != UnitMappers_BETA.NOT_FOUND_KEY)
                                            {
                                                foreach (var knight in bodyguardKnights.OrderByDescending(k => k.GetProwess()))
                                                {
                                                    string knightUnitDetails = $", Culture: {knight.GetCultureName()}, Heritage: {knight.GetHeritageName()}, Faction: {faction}" + (!string.IsNullOrEmpty(unit.GetOwner()?.GetPrimaryTitleKey()) ? $", Title: {unit.GetOwner()!.GetPrimaryTitleKey()}" : string.Empty) + dynastyInfo;
                                                    Program.Logger.Debug($"    - Knight: {knight.GetName()}, Attila Unit: {attilaKey}, Soldiers: {knight.GetSoldiers()}{knightUnitDetails}, Prowess: {knight.GetProwess()}");
                                                }
                                            }
                                        }
                                        knightsLogged = true;
                                    }
                                    continue;
                                }
                                else if (unit.GetRegimentType() == RegimentType.Levy)
                                {
                                    if (!leviesLogged)
                                    {
                                        int totalLevySoldiers = army.Units.Where(u => u.GetRegimentType() == RegimentType.Levy).Sum(u => u.GetSoldiers());
                                        Program.Logger.Debug($"  - Unit: (All Levies), CK3 Type: Levy, Total Soldiers: {totalLevySoldiers}");
                                        var levyDetails = BattleLog.GetLevyBreakdown(army.ID);
                                        foreach (var detail in levyDetails)
                                        {
                                            Program.Logger.Debug(detail);
                                        }
                                        leviesLogged = true;
                                    }
                                }
                                else // Commander and MenAtArms
                                {
                                    string attilaKey = unit.GetAttilaUnitKey();
                                    if (string.IsNullOrEmpty(attilaKey) || attilaKey == UnitMappers_BETA.NOT_FOUND_KEY)
                                    {
                                        Program.Logger.Debug($"  - DROPPED: Could not map CK3 Unit '{unit.GetName()}' (Type: {unit.GetRegimentType()}). All mapping attempts failed.{unitDetails}");
                                    }
                                    else
                                    {
                                        if (unit.GetRegimentType() == RegimentType.Commander)
                                        {
                                            if (unit.GetName() == "General")
                                            {
                                                string commanderName = army.Commander?.Name ?? "Unknown Commander";
                                                string rankInfo = $", Rank: {unit.CharacterRank}";
                                                Program.Logger.Debug($"  - CK3- Unit: General ({commanderName}), Type: Commander, Attila Unit: {attilaKey}, Soldiers: {unit.GetSoldiers()}{unitDetails}{rankInfo}");
                                            }
                                        }
                                        else // MenAtArms
                                        {
                                            string rankInfo = "";
                                            string knightCommanderInfo = "";
                                            if (unit.KnightCommander != null)
                                            {
                                                knightCommanderInfo = $", Led by: {unit.KnightCommander.GetName()} (Prowess: {unit.KnightCommander.GetProwess()})";
                                            }
                                            Program.Logger.Debug($"  - CK3 Unit: {unit.GetName()}, Type: {unit.GetRegimentType()}, Attila Unit: {attilaKey}, Soldiers: {unit.GetSoldiers()}{unitDetails}{rankInfo}{knightCommanderInfo}");
                                        }
                                    }
                                }
                            }
                        }
                    }
                    Program.Logger.Debug($"TOTAL DEFENDER SOLDIERS: {defender_armies.Sum(a => a.GetTotalSoldiers())}");
                    Program.Logger.Debug("--------------------------------------------------");
                    //Creates .pack mod file
                    Program.Logger.Debug("Creating .pack file...");
                    Program.Logger.Debug(string.Format("[PERF] ProcessBattle battle file + scripts: {0} ms", battleProcessingStopwatch.ElapsedMilliseconds - battleCheckpointMs));
                    battleCheckpointMs = battleProcessingStopwatch.ElapsedMilliseconds;
                    Program.Logger.Debug(string.Format("[PERF] ProcessBattle file generation TOTAL: {0} ms", battleProcessingStopwatch.ElapsedMilliseconds));
                    PackFile.PackFileCreator();
                }
                catch (Exception ex)
                {
                    Program.Logger.Debug($"Error creating Total War battle: {ex.Message}");
                    form.Show();
                    form.CloseLoadingScreen();
                    MessageBox.Show(form, client.LocalizationService.GetString("BattleCreateError", ex.Message), client.LocalizationService.GetString("DataErrorTitle"),
                    MessageBoxButtons.OK, MessageBoxIcon.Error, MessageBoxDefaultButton.Button1);
                    if (ModOptions.CloseCK3DuringBattle())
                    {
                        Games.StartCrusaderKingsProcess();
                    }
                    else
                    {
                        ProcessCommands.ResumeProcess();
                    }
                    form.infoLabel.Text = client.LocalizationService.GetString("WaitingForCK3Battle");
                    form.Text = client.LocalizationService.GetString("AppTitleWaitingBattle");

                    //Data Clear
                    Data.Reset();

                    return true; // Continue
                }

                if (token.IsCancellationRequested)
                {
                    Program.Logger.Debug("Skipping Attila launch due to cancellation.");
                    return false;
                }

                try
                {
                    // Check for user.script.txt conflict before launching Attila
                    if (!AttilaPreferences.ValidateBeforeLaunch())
                    {
                        Program.Logger.Debug("Aborting Attila launch due to user script conflict.");
                        form.Show();
                        form.CloseLoadingScreen();
                        ProcessCommands.ResumeProcess();
                        form.infoLabel.Text = client.LocalizationService.GetString("WaitingForCK3Battle");
                        form.Text = client.LocalizationService.GetString("AppTitleWaitingBattle");
                        Data.Reset();
                        return true; // Continue
                    }

                    // Suspend CK3 (when "keep CK3 running" is enabled) only now,
                    // right before Attila launches, so CK3 stays responsive through
                    // save processing and .pack generation.
                    if (!ModOptions.CloseCK3DuringBattle())
                    {
                        ProcessCommands.SuspendProcess();
                    }
                    //Open Total War Attila
                    Program.Logger.Debug("Starting Total War: Attila process via shortcut...");
                    HomePage.Games.StartTotalWarProcess(form.GameType);
                }
                catch (Exception ex)
                {
                    Program.Logger.Debug($"Error starting Attila: {ex.Message}");
                    form.Show();
                    form.CloseLoadingScreen();
                    MessageBox.Show(form, client.LocalizationService.GetString("PathError", CurrentGameDisplayName, CurrentGameDisplayName), client.LocalizationService.GetString("PathErrorTitle"),
                    MessageBoxButtons.OK, MessageBoxIcon.Error, MessageBoxDefaultButton.Button1);
                    form.infoLabel.Text = client.LocalizationService.GetString("ReadyToStart");
                    if (ModOptions.CloseCK3DuringBattle())
                    {
                        Games.StartCrusaderKingsProcess();
                    }
                    else
                    {
                        ProcessCommands.ResumeProcess();
                    }
                    form.ExecuteButton.Enabled = true;
                    form.Text = client.LocalizationService.GetString("AppTitle");
                    return false; // Break
                }
            }
            else
            {
                Program.Logger.Debug("Skipping battle file regeneration and Attila restart. Using current session.");
            }


            try
            {
                // Wait and retry clearing files in case they are locked by another process (e.g. CK3 still writing).
                int maxRetries = 5;
                for (int attempt = 0; attempt < maxRetries; attempt++)
                {
                    try
                    {
                        DataSearch.ClearLogFile();
                        DeclarationsFile.Erase();
                        BattleScript.EraseScript(twbattle.BattleState.IsSiegeBattle);
                        BattleResultReader.ClearAttilaLog();
                        break; // Success
                    }
                    catch (IOException ex)
                    {
                        Program.Logger.Debug($"Attempt {attempt + 1}/{maxRetries} to clear battle files failed due to file lock: {ex.Message}. Retrying in 500ms...");
                        if (attempt == maxRetries - 1)
                        {
                            throw; // Give up after all retries
                        }
                        await Task.Delay(500);
                    }
                }

                form.CloseLoadingScreen();
                form.Show();

            }
            catch (Exception ex)
            {
                Program.Logger.Debug($"Error during cleanup before battle: {ex.Message}");
                MessageBox.Show(form, client.LocalizationService.GetString("ApplicationError", ex.Message), client.LocalizationService.GetString("ApplicationErrorTitle"),
                MessageBoxButtons.OK, MessageBoxIcon.Error, MessageBoxDefaultButton.Button1);
                await Games.CloseTotalWarProcess();
                if (ModOptions.CloseCK3DuringBattle())
                {
                    Games.StartCrusaderKingsProcess();
                }
                else
                {
                    ProcessCommands.ResumeProcess();
                }
                form.infoLabel.Text = client.LocalizationService.GetString("WaitingForCK3Battle");
                form.Text = client.LocalizationService.GetString("AppTitleWaitingBattle");

                //Data Clear
                Data.Reset();
                return true; // Continue
            }


            if (ModOptions.CloseCK3DuringBattle())
            {
                Games.CloseCrusaderKingsProcess();
            }
            else if (MultiplayerBattle.IsActive)
            {
                // The loop below takes a game that is still starting for a crash. That takes longer while CK3 is running.
                for (int i = 0; i < 60 && Process.GetProcessesByName(CurrentGameProcessName).Length == 0; i++)
                    await Task.Delay(500);
            }

            Program.Logger.Debug("TW:Attila battle created successfully");

            //               Retrieve battle result to ck3
            //-----------------------------------------------------------
            //                       Battle Results                     |
            //-----------------------------------------------------------

            string attilaLogPath = CurrentGameLogPath;

            bool battleEnded = false;
            bool badUnitsSubmitted = false; // Send bad-units telemetry only once, on the first crash before any autofix.

            form.infoLabel.Text = $"Waiting for {CurrentGameDisplayName} battle to end...";
            form.Text = $"Crusader Conflicts (Waiting for {CurrentGameDisplayName} battle to end...)";
            Program.Logger.Debug("Waiting for TW:Attila battle to end...");

            form.ExecuteButton.Enabled = false;
            form.ContinueBattleButton.Enabled = false;
            form.LaunchAutoFixerButton.Enabled = false;

            //  Waiting for TW:Attila battle to end...
            while (battleEnded == false)
            {
                if (token.IsCancellationRequested)
                {
                    Program.Logger.Debug("Battle monitoring cancelled by user action.");
                    return false; // Indicate cancellation
                }
                // Check if Attila process is still running
                if (Process.GetProcessesByName(CurrentGameProcessName).Length == 0)
                {
                    Program.Logger.Debug("Attila process not found. Checking if it was a crash.");

                    // If battle ended normally, it's not a crash.
                    if (BattleResultReader.HasBattleEnded(attilaLogPath))
                    {
                        Program.Logger.Debug("Battle log indicates a normal exit. Proceeding with results.");
                        battleEnded = true;
                        continue; // Continue to the result processing part of the loop
                    }

                    Program.Logger.Debug("Attila process terminated without a complete battle log. Presumed crash.");
                    BattleState.BattleCrashedAtLeastOnce = true; // Gate post-battle popups behind an actual crash

                    // Resume CK3 if it was suspended (i.e., not closed) so the user can interact while deciding next steps.
                    if (!ModOptions.CloseCK3DuringBattle())
                    {
                        ProcessCommands.ResumeProcess();
                        Program.Logger.Debug("CK3 process resumed after Attila crash.");
                    }

                    // Report all battle units to the telemetry backend as bad-units (crash),
                    // but only after confirming with the user that Attila actually crashed.
                    if (client.ModOptions.GetSendAnonymousTelemetry() && !badUnitsSubmitted)
                    {
                        bool userConfirmedCrash = false;
                        if (form != null && !form.IsDisposed)
                        {
                            form.Invoke((MethodInvoker)delegate
                            {
                                userConfirmedCrash = MessageBox.Show(form,
                                    client.LocalizationService.GetString("CrashReportPrompt", CurrentGameDisplayName),
                                    client.LocalizationService.GetString("CrashReportTitle"),
                                    MessageBoxButtons.YesNo,
                                    MessageBoxIcon.Question) == DialogResult.Yes;
                            });
                        }

                        if (userConfirmedCrash)
                        {
                            try { client.TelemetryClient.SubmitUnits("bad", attacker_armies, defender_armies); }
                            catch (Exception telemetryEx) { Program.Logger.Debug($"Telemetry: bad-units submission error: {telemetryEx.Message}"); }
                            badUnitsSubmitted = true;
                        }
                        else
                        {
                            Program.Logger.Debug("Telemetry: user did not confirm an Attila crash. Skipping bad-units submission.");
                        }
                    }

                    // --- Autofix Logic ---
                    if (autofixState == null) // First crash
                    {
                        Program.Logger.Debug("First crash detected. Initializing autofix state.");
                        autofixState = new AutofixState();
                        autofixState.OriginalAttackerArmies = new List<Army>(attacker_armies);
                        autofixState.OriginalDefenderArmies = new List<Army>(defender_armies);

                        // Build a comprehensive list of all possible custom unit keys in the battle.
                        var allArmiesForKeys = attacker_armies.Concat(defender_armies);
                        var allUnitKeys = new HashSet<string>();
                        var allFactions = new HashSet<string>();

                        foreach (var army in allArmiesForKeys)
                        {
                            if (army.Units == null) continue;
                            foreach (var unit in army.Units)
                            {
                                string faction = unit.GetAttilaFaction();
                                if (!string.IsNullOrEmpty(faction) && faction != UnitMappers_BETA.NOT_FOUND_KEY)
                                {
                                    allFactions.Add(faction);
                                }
                                var unitType = unit.GetRegimentType();
                                if (unitType == RegimentType.Commander || unitType == RegimentType.Knight || unitType == RegimentType.MenAtArms)
                                {
                                    string key = unit.GetAttilaUnitKey();
                                    if (!string.IsNullOrEmpty(key) && key != UnitMappers_BETA.NOT_FOUND_KEY)
                                    {
                                        allUnitKeys.Add(key);
                                        if (!string.IsNullOrEmpty(faction) && faction != UnitMappers_BETA.NOT_FOUND_KEY && !autofixState.SuspectKeyFactions.ContainsKey(key))
                                        {
                                            autofixState.SuspectKeyFactions[key] = faction;
                                        }
                                    }
                                }
                            }
                        }
                        foreach (var faction in allFactions)
                        {
                            var (levy_porcentages, _) = UnitMappers_BETA.GetFactionLevies(faction);
                            if (levy_porcentages != null)
                            {
                                foreach (var levyData in levy_porcentages)
                                {
                                    allUnitKeys.Add(levyData.unit_key);
                                    if (!string.IsNullOrEmpty(faction) && !autofixState.SuspectKeyFactions.ContainsKey(levyData.unit_key))
                                    {
                                        autofixState.SuspectKeyFactions[levyData.unit_key] = faction;
                                    }
                                }
                            }
                            for (int level = 1; level <= 20; level++)
                            {
                                var garrison_porcentages = UnitMappers_BETA.GetFactionGarrison(faction, level);
                                if (garrison_porcentages != null)
                                {
                                    foreach (var garrisonData in garrison_porcentages)
                                    {
                                        allUnitKeys.Add(garrisonData.unit_key);
                                        if (!string.IsNullOrEmpty(faction) && faction != UnitMappers_BETA.NOT_FOUND_KEY && !autofixState.SuspectKeyFactions.ContainsKey(garrisonData.unit_key))
                                        {
                                            autofixState.SuspectKeyFactions[garrisonData.unit_key] = faction;
                                        }
                                    }
                                }
                            }
                        }

                        var fullSuspectList = allUnitKeys
                            .Where(key => !string.IsNullOrEmpty(key) && key != UnitMappers_BETA.NOT_FOUND_KEY)
                            .Distinct()
                            .OrderBy(key => _random.Next())
                            .ToList();

                        // Seed/prioritize from backend known-bad units: keys reported bad by
                        // telemetry that are present in this battle are ordered first, so the
                        // first autofix batch targets them before random bisection continues.
                        var (badUnits, backendReachable) = await TelemetryClient.GetBadUnitsWithStatusAsync();
                        // Popup only when telemetry is deliberately enabled (opt-in) and the backend
                        // still could not be reached. When telemetry is disabled, reachable=false is a
                        // deliberate opt-out — never popup for that.
                        if (ModOptions.GetSendAnonymousTelemetry() && !backendReachable && !_backendUnreachablePopupShown && form != null && !form.IsDisposed)
                        {
                            // One-time notice (first crash only): the backend could not be reached
                            // while telemetry is enabled. Never blocks the battle - the standard
                            // suspect list is used below.
                            _backendUnreachablePopupShown = true;
                            form.Invoke((MethodInvoker)delegate
                            {
                                MessageBox.Show(form,
                                    client.LocalizationService.GetString("BackendUnreachable"),
                                    client.LocalizationService.GetString("BackendUnreachableTitle"),
                                    MessageBoxButtons.OK,
                                    MessageBoxIcon.Warning);
                            });
                        }
                        var badSet = new HashSet<string>(badUnits, StringComparer.Ordinal);
                        var badInBattle = fullSuspectList.Where(k => badSet.Contains(k)).ToList();
                        if (badInBattle.Any())
                        {
                            Program.Logger.Debug($"Autofix: {badInBattle.Count} backend bad unit key(s) matched this battle and were prioritized first: {string.Join(", ", badInBattle)}");
                            autofixState.ProblematicUnitKeys = badInBattle.Concat(fullSuspectList.Except(badInBattle)).ToList();
                        }
                        else
                        {
                            Program.Logger.Debug("Autofix: no backend bad unit keys matched this battle; using the standard randomized suspect list.");
                            autofixState.ProblematicUnitKeys = fullSuspectList;
                        }

                        if (!autofixState.ProblematicUnitKeys.Any())
                        {
                            Program.Logger.Debug("Autofix initiated, but no potentially problematic custom units were found to replace.");
                            if (form != null && !form.IsDisposed)
                            {
                                form.Invoke((MethodInvoker)delegate
                                {
                                    MessageBox.Show(form,
                                        client.LocalizationService.GetString("AutofixNoUnits"),
                                        client.LocalizationService.GetString("AutofixFailedTitle"),
                                        MessageBoxButtons.OK,
                                        MessageBoxIcon.Information);
                                });
                            }
                            return false;
                        }
                        Program.Logger.Debug($"Found {autofixState.ProblematicUnitKeys.Count} unique unit keys to test: {string.Join(", ", autofixState.ProblematicUnitKeys)}");

                        // Batch-bisection mode: every key starts as a suspect; each crash cycle
                        // replaces half of the remaining suspects with generic alternatives.
                        autofixState.RemainingSuspects = new List<string>(autofixState.ProblematicUnitKeys);
                        autofixState.ReplacedBatches = new List<List<string>>();
                        Program.Logger.Debug("Autofix unit strategy initialized in batch-bisection mode.");
                    }

                    autofixState.FailureCount++;
                    Program.Logger.Debug($"Crash detected. Failure count: {autofixState.FailureCount}.");

                    // --- Main Autofix Control Flow ---

                    // 1. If no strategy is active, get one from the user.
                    if (autofixState.CurrentStrategy == null)
                    {
                        Program.Logger.Debug("No active autofix strategy. Prompting user.");

                        var allStrategies = new List<AutofixState.AutofixStrategy>
                        {
                            AutofixState.AutofixStrategy.Units,
                            AutofixState.AutofixStrategy.MapSize,
                            AutofixState.AutofixStrategy.Deployment,
                            AutofixState.AutofixStrategy.MapVariant,
                            AutofixState.AutofixStrategy.ManualUnitReplacement,
                            AutofixState.AutofixStrategy.DeploymentZoneEditor
                        };

                        if (BattleState.IsSiegeBattle)
                        {
                            allStrategies.Remove(AutofixState.AutofixStrategy.MapSize);
                        }

                        var availableStrategies = allStrategies.Except(autofixState.TriedStrategies).ToList();

                        if (!availableStrategies.Any())
                        {
                            Program.Logger.Debug("Autofix failed. All strategies have been attempted.");
                            if (form != null && !form.IsDisposed)
                            {
                                form.Invoke((MethodInvoker)delegate
                                {
                                    MessageBox.Show(form,
                                        client.LocalizationService.GetString("AutofixExhausted"),
                                        client.LocalizationService.GetString("AutofixFailedTitle"),
                                        MessageBoxButtons.OK,
                                        MessageBoxIcon.Error);
                                });
                            }
                            return false; // All strategies exhausted
                        }

                        DialogResult userResponse = DialogResult.No;
                        AutofixState.AutofixStrategy? chosenStrategy = null;

                        if (form is null || form.IsDisposed)
                        {
                            Program.Logger.Debug("Autofix Error: Form is null or disposed. Cannot show strategy choice prompt.");
                            return false; // Abort battle
                        }
                        form.Invoke((MethodInvoker)delegate
                        {
                            (userResponse, chosenStrategy) = ShowPostCrashAutofixPrompt(form, availableStrategies);
                        });

                        if (userResponse == DialogResult.No || chosenStrategy == null)
                        {
                            Program.Logger.Debug("User declined autofix. Aborting battle.");
                            return false; // User cancelled
                        }

                        autofixState.CurrentStrategy = chosenStrategy;
                        Program.Logger.Debug($"User chose autofix strategy: {chosenStrategy.Value}.");
                    }

                    if (form != null && !form.IsDisposed)
                    {
                        form.Invoke((MethodInvoker)delegate
                        {
                            if (autofixState.CurrentStrategy.HasValue)
                            {
                                switch (autofixState.CurrentStrategy.Value)
                                {
                                    case AutofixState.AutofixStrategy.Units:
                                        form.infoLabel.Text = LocalizationService.GetString(client.LocalizationService.GetString("ProcessingAnalyzingUnits"));
                                        break;
                                    case AutofixState.AutofixStrategy.MapSize:
                                        form.infoLabel.Text = LocalizationService.GetString(client.LocalizationService.GetString("ProcessingChangingMapSize"));
                                        break;
                                    case AutofixState.AutofixStrategy.Deployment:
                                        form.infoLabel.Text = LocalizationService.GetString(client.LocalizationService.GetString("ProcessingChangingDeployment"));
                                        break;
                                    case AutofixState.AutofixStrategy.MapVariant:
                                        form.infoLabel.Text = LocalizationService.GetString(client.LocalizationService.GetString("ProcessingChangingMapVariant"));
                                        break;
                                    case AutofixState.AutofixStrategy.ManualUnitReplacement:
                                        form.infoLabel.Text = LocalizationService.GetString(client.LocalizationService.GetString("LoadingUnitReplacer"));
                                        break;
                                    case AutofixState.AutofixStrategy.DeploymentZoneEditor:
                                        form.infoLabel.Text = LocalizationService.GetString(client.LocalizationService.GetString("LoadingDeploymentEditor"));
                                        break;
                                }
                            }
                        });
                    }

                    // 2. A strategy is active. Try to apply a fix.
                    bool fixApplied = false;
                    string fixDescription = "";

                    // --- Determine Original Map Size (needed for MapSize fix) ---
                    string originalMapSize;
                    string option_map_size = ModOptions.DeploymentsZones();
                    if (option_map_size == "Dynamic")
                    {
                        // Phase 2 (task 2.3): reuse the original pre-scale side totals captured at ProcessBattle
                        // entry instead of re-reading and re-parsing the whole CK3 save file just for a count.
                        int total_soldiers = _originalBattleTotalSoldiers;

                        if (twbattle.BattleState.IsSiegeBattle)
                        {
                            int holdingLevel = Sieges.GetHoldingLevel();
                            if (holdingLevel <= 2) { originalMapSize = "Medium"; }
                            else if (holdingLevel <= 4) { originalMapSize = "Big"; }
                            else { originalMapSize = "Huge"; }
                        }
                        else // Field battle
                        {
                            if (total_soldiers <= 5000) { originalMapSize = "Medium"; }
                            else if (total_soldiers > 5000 && total_soldiers < 20000) { originalMapSize = "Big"; }
                            else if (total_soldiers >= 20000) { originalMapSize = "Huge"; }
                            else { originalMapSize = "Medium"; }
                        }
                    }
                    else
                    {
                        originalMapSize = option_map_size;
                    }
                    Program.Logger.Debug($"Autofix: Original map size determined as '{originalMapSize}'.");


                    switch (autofixState.CurrentStrategy)
                    {
                        case AutofixState.AutofixStrategy.MapSize:
                            (fixApplied, fixDescription) = TryMapSizeFix(autofixState, originalMapSize);
                            break;
                        case AutofixState.AutofixStrategy.Deployment:
                            (fixApplied, fixDescription) = TryDeploymentFix(autofixState);
                            break;
                        case AutofixState.AutofixStrategy.Units:
                            (fixApplied, fixDescription) = await TryUnitFix(autofixState, form);
                            break;
                        case AutofixState.AutofixStrategy.MapVariant:
                            (fixApplied, fixDescription) = TryMapVariantFix(autofixState);
                            break;
                        case AutofixState.AutofixStrategy.ManualUnitReplacement:
                            Program.Logger.Debug("User selected Manual Unit Replacement. Launching tool.");
                            if (form != null && !form.IsDisposed)
                            {
                                form.Invoke((MethodInvoker)delegate
                                {
                                    form.LaunchUnitReplacerTool();
                                    form.UpdateInfoLabel("Unit Replacer closed. Click 'Continue Battle' to try again.");
                                    form.SetBattleButtonsEnabled(true);
                                });
                            }
                            // Do not restart automatically. Exit ProcessBattle and wait for user.
                            return false;

                        case AutofixState.AutofixStrategy.DeploymentZoneEditor:
                            Program.Logger.Debug("User selected Deployment Zone Editor. Launching tool.");
                            if (form != null && !form.IsDisposed)
                            {
                                form.Invoke((MethodInvoker)delegate
                                {
                                    form.LaunchDeploymentZoneEditor();
                                    form.UpdateInfoLabel("Deployment Editor closed. Click 'Continue Battle' to try again.");
                                    form.SetBattleButtonsEnabled(true);
                                });
                            }
                            // Do not restart automatically. Exit ProcessBattle and wait for user.
                            return false;
                    }

                    // 3. Handle the result of the fix attempt.
                    if (fixApplied)
                    {
                        autofixState.LastAppliedFixDescription = fixDescription;
                        if (form != null && !form.IsDisposed)
                        {
                            form.Invoke((MethodInvoker)delegate
                            {
                                form.infoLabel.Text = $"Attila crashed. Attempting fix #{autofixState.FailureCount}...";
                                form.Text = $"Crusader Conflicts (Attempting fix #{autofixState.FailureCount})";
                            });

                            form.Invoke((MethodInvoker)delegate
                            {
                                string replacementsInfo = string.IsNullOrEmpty(autofixState.LastReplacementDetails) ? "" : $"\n\nReplacements for this attempt (bad key -> replacement key):\n{autofixState.LastReplacementDetails}";
                                string messageText = $"Attempting fix #{autofixState.FailureCount}.\n\nThe application will now try {fixDescription} and restart the battle.{replacementsInfo}\n\nPlease note this information if you plan to report a bug on our Discord server:";
                                string discordUrl = "https://discord.gg/eFZTprHh3j";
                                string reportContentWithReplacements = string.IsNullOrEmpty(autofixState.LastReplacementDetails) ? fixDescription : fixDescription + "\n\nReplacements this attempt (bad key -> replacement key):\n" + autofixState.LastReplacementDetails;
                                ShowClickableLinkMessageBox(form, messageText, "Crusader Conflicts: Applying Autofix", "Report on Discord: " + discordUrl, discordUrl, reportContentWithReplacements);
                            });
                        }

                        // Mark the current strategy as tried and clear it for the next attempt.
                        // Units is exempt: batch replacement needs repeat runs until RemainingSuspects is empty
                        // (exhaustion is handled by the fixApplied == false branch below).
                        if (autofixState.CurrentStrategy.HasValue
                            && autofixState.CurrentStrategy.Value != AutofixState.AutofixStrategy.ManualUnitReplacement
                            && autofixState.CurrentStrategy.Value != AutofixState.AutofixStrategy.DeploymentZoneEditor
                            && autofixState.CurrentStrategy.Value != AutofixState.AutofixStrategy.Units)
                        {
                            autofixState.TriedStrategies.Add(autofixState.CurrentStrategy.Value);
                        }
                        autofixState.CurrentStrategy = null;

                        Program.Logger.Debug($"Relaunching battle after autofix ({fixDescription}). Re-reading army data from save files to apply changes.");
                        var (fresh_attackers, fresh_defenders) = ArmiesReader.ReadBattleArmies();
                        return await ProcessBattle(form, fresh_attackers, fresh_defenders, token, true, autofixState);
                    }
                    else
                    {
                        // The current strategy is exhausted or cancelled.
                        Program.Logger.Debug($"--- Autofix: Strategy {autofixState.CurrentStrategy} is complete for this attempt. ---");
                        if (autofixState.CurrentStrategy.HasValue && autofixState.CurrentStrategy.Value != AutofixState.AutofixStrategy.ManualUnitReplacement && autofixState.CurrentStrategy.Value != AutofixState.AutofixStrategy.DeploymentZoneEditor)
                        {
                            autofixState.TriedStrategies.Add(autofixState.CurrentStrategy.Value);
                        }
                        autofixState.CurrentStrategy = null;
                        // The `while(battleEnded == false)` loop will continue. Since the process is still dead,
                        // it will re-enter this entire `if` block on the next iteration.
                        // Because `CurrentStrategy` is now null, it will re-prompt the user.
                    }
                }

                battleEnded = BattleResultReader.HasBattleEnded(attilaLogPath);
                await Task.Delay(1000); // Check every second
            }

            Program.Logger.Debug("Total War battle ended.");
            // Rome 2 needs a grace period after "Battle has finished" before the process is
            // closed, otherwise the results screen may not flush to the log. Wait up to 20s,
            // but proceed immediately if Rome 2 exits on its own. Attila is unaffected.
            if (UnitMappers_BETA.ResolvedBattleGameType == "rome_2")
            {
                Program.Logger.Debug("Rome 2 battle ended. Waiting up to 12 seconds before closing Rome 2 (or until it exits on its own)...");
                var rome2DelayStopwatch = Stopwatch.StartNew();
                while (rome2DelayStopwatch.Elapsed.TotalSeconds < 12)
                {
                    if (token.IsCancellationRequested)
                    {
                        Program.Logger.Debug("Rome 2 post-battle delay cancelled by user action.");
                        return false;
                    }
                    if (Process.GetProcessesByName(CurrentGameProcessName).Length == 0)
                    {
                        Program.Logger.Debug("Rome 2 process exited on its own during post-battle delay. Proceeding immediately.");
                        break;
                    }
                    await Task.Delay(1000, token);
                }
                Program.Logger.Debug($"Rome 2 post-battle delay finished after {rome2DelayStopwatch.Elapsed.TotalSeconds:F1}s.");
            }


            try
            {
                if (battleEnded)
                {
                    Program.Logger.Debug("Processing TW:Attila battle results.");
                    ModOptions.CloseTotalWarGame();

                    form.infoLabel.Text = client.LocalizationService.GetString("ProcessingBattleResults", CurrentGameDisplayName);
                    form.Text = client.LocalizationService.GetString("AppTitleProcessingResults");

                    string path_log_attila = CurrentGameLogPath;

                    // --- START: Capture pre-battle state for report ---
                    // Removed deployedCounts as it will be derived from UnitCasualitiesReport
                    // --- END: Capture pre-battle state for report ---


                    // --- START: Capture pre-battle state for logging ---
                    Dictionary<string, int> originalAttackerSizes = new Dictionary<string, int>();
                    foreach (var army in attacker_armies)
                    {
                        if (army.ArmyRegiments != null)
                        {
                            foreach (var armyRegiment in army.ArmyRegiments)
                            {
                                if (armyRegiment == null || armyRegiment.Type == RegimentType.Commander || armyRegiment.Type == RegimentType.Knight) continue;
                                if (armyRegiment.Regiments != null)
                                {
                                    foreach (var regiment in armyRegiment.Regiments)
                                    {
                                        if (regiment == null || string.IsNullOrEmpty(regiment.CurrentNum)) continue;
                                        string key = $"{army.ID}_{regiment.ID}";
                                        if (!originalAttackerSizes.ContainsKey(key))
                                        {
                                            originalAttackerSizes.Add(key, Int32.Parse(regiment.CurrentNum));
                                        }
                                    }
                                }
                            }
                        }
                    }

                    Dictionary<string, int> originalDefenderSizes = new Dictionary<string, int>();
                    foreach (var army in defender_armies)
                    {
                        if (army.ArmyRegiments != null)
                        {
                            foreach (var armyRegiment in army.ArmyRegiments)
                            {
                                if (armyRegiment == null || armyRegiment.Type == RegimentType.Commander || armyRegiment.Type == RegimentType.Knight) continue;
                                if (armyRegiment.Regiments != null)
                                {
                                    foreach (var regiment in armyRegiment.Regiments)
                                    {
                                        if (regiment == null || string.IsNullOrEmpty(regiment.CurrentNum)) continue;
                                        string key = $"{army.ID}_{regiment.ID}";
                                        if (!originalDefenderSizes.ContainsKey(key))
                                        {
                                            originalDefenderSizes.Add(key, Int32.Parse(regiment.CurrentNum));
                                        }
                                    }
                                }
                            }
                        }
                    }
                    // --- END: Capture pre-battle state for logging ---
                    int originalTotalAttackerSoldiers = attacker_armies.Sum(a => a.GetTotalSoldiers());

                    //  SET CASUALITIES
                    Program.Logger.Debug("Setting casualties for attacker armies...");
                    foreach (var army in attacker_armies)
                    {
                        Program.Logger.Debug($"Processing army ID: {army.ID}");
                        CasualtyProcessor.ReadAttilaResults(army, path_log_attila);
                        CasualtyProcessor.CheckForSlainCommanders(army, path_log_attila);
                        CasualtyProcessor.CheckKnightsKills(army);
                        CasualtyProcessor.CheckForSlainKnights(army);
                    }
                    Program.Logger.Debug("Setting casualties for defender armies...");
                    foreach (var army in defender_armies)
                    {
                        Program.Logger.Debug($"Processing army ID: {army.ID}");
                        CasualtyProcessor.ReadAttilaResults(army, path_log_attila);
                        CasualtyProcessor.CheckForSlainCommanders(army, path_log_attila);
                        CasualtyProcessor.CheckKnightsKills(army);
                        CasualtyProcessor.CheckForSlainKnights(army);

                    }

                    // --- START: Call new logging method ---
                    CasualtyProcessor.LogPostBattleReport(attacker_armies, originalAttackerSizes, "ATTACKER");
                    if (twbattle.BattleState.IsSiegeBattle)
                    {
                        var siegeEngines = SiegeEngineGenerator.Generate(attacker_armies); // Pass attacker_armies
                        if (siegeEngines != null && siegeEngines.Any())
                        {
                            Program.Logger.Debug("  --- Siege Engines ---");
                            foreach (var engine in siegeEngines)
                            {
                                Program.Logger.Debug($"  - Type: {engine.Key}, Quantity: {engine.Value}");
                            }
                        }
                    }
                    CasualtyProcessor.LogPostBattleReport(defender_armies, originalDefenderSizes, "DEFENDER");
                    // --- END: Call new logging method ---

                    // DETERMINE WINNER FIRST so EditLivingFile can correctly calculate prisoner chances
                    string winner = BattleResultReader.GetAttilaWinner(path_log_attila, left_side[0].CombatSide, right_side[0].CombatSide);
                    BattleResult.IsAttackerVictorious = (winner == "attacker");
                    Program.Logger.Debug($"Battle winner determined: {winner}. IsAttackerVictorious set to: {BattleResult.IsAttackerVictorious}");

                    // DETERMINE CHARACTER FATES BEFORE WAR SCORE CALCULATION
                    BattleResult.DetermineCharacterFates(attacker_armies.Concat(defender_armies).ToList());

                    if (MultiplayerBattle.IsActive)
                    {
                        // CK3 is still running, so the result goes into the running game. CK3 calculates the war score itself.
                        await MultiplayerBattle.ApplyResult(form, attacker_armies, defender_armies, BattleResult.IsAttackerVictorious, token);
                        if (token.IsCancellationRequested) return false; // The battle can be continued
                        if (!MultiplayerBattle.WasCancelled) ShowPostBattleReport(form, attacker_armies, defender_armies, winner);
                        Data.Reset();
                        BattleResult.Player_Combat = "";
                        BattleResult.ProvinceName = null;
                        SaveFile.DeleteOlderFiles();
                    }
                    else
                    {
                        // CALCULATE WAR SCORE BEFORE GENERATING REPORT
                        BattleResult.CalculateAndSetWarScore(attacker_armies, defender_armies);


                        //  EDIT VASSAL CONTRACTS FILE
                        BattleResult.EditVassalContractsFile();

                        //  EDIT LIVING FILE
                        Program.Logger.Debug("Editing Living.txt file...");
                        BattleResult.EditLivingFile(attacker_armies, defender_armies);

                        //  EDIT AMBUSH FLAGS (CC-171 Phase 5)
                        //  Writes cc_ambush_flag into the ambusher side's commander/knight
                        //  character blocks so the CK3 on_action can apply the ambush modifier.
                        //  Must run AFTER EditLivingFile: it reads the edited temp living file
                        //  and layers the flag on top of the already-applied changes.
                        BattleResult.EditAmbushFlags(attacker_armies, defender_armies);

                        //  EDIT COURT POSITIONS FILE
                        //  Note: This is now called internally by EditLivingFile to ensure correct sequence

                        //  EDIT COURT POSITIONS FILE
                        //  Note: This is now called internally by EditLivingFile to ensure correct sequence

                        // SHOW POST-BATTLE REPORT
                        ShowPostBattleReport(form, attacker_armies, defender_armies, winner);

                        if (!twbattle.BattleState.IsSiegeBattle || (twbattle.BattleState.IsSiegeBattle && twbattle.BattleState.HasReliefArmy))
                        {
                            // Field Battle OR Siege with Relief Army: Edit files as normal
                            Program.Logger.Debug("Field battle or siege with relief army detected. Editing combat files...");

                            var mobile_attacker_armies = attacker_armies.Where(a => !a.IsGarrison()).ToList();
                            var mobile_defender_armies = defender_armies.Where(a => !a.IsGarrison()).ToList();

                            //  EDIT COMBATS FILE
                            BattleResult.EditCombatFile(mobile_attacker_armies, mobile_defender_armies);
                            //  EDIT COMBATS RESULTS FILE
                            BattleResult.EditCombatResultsFile(mobile_attacker_armies, mobile_defender_armies);
                        }
                        else
                        {
                            // Standard Siege Battle (no relief army): Skip editing and copy original files to temp to prevent corruption
                            Program.Logger.Debug("Standard siege battle (no relief army) detected. Skipping modification of Combats.txt and CombatResults.txt.");

                            string combatsSourcePath = CrusaderWars.data.save_file.Writter.DataFilesPaths.Combats_Path();
                            string combatsDestPath = CrusaderWars.data.save_file.Writter.DataTEMPFilesPaths.Combats_Path();
                            if (File.Exists(combatsSourcePath))
                            {
                                File.Copy(combatsSourcePath, combatsDestPath, true);
                                Program.Logger.Debug("Copied original Combats.txt to temp folder.");
                            }

                            string combatResultsSourcePath = CrusaderWars.data.save_file.Writter.DataFilesPaths.CombatResults_Path();
                            string combatResultsDestPath = CrusaderWars.data.save_file.Writter.DataTEMPFilesPaths.CombatResults_Path();
                            if (File.Exists(combatResultsSourcePath))
                            {
                                File.Copy(combatResultsSourcePath, combatResultsDestPath, true);
                                Program.Logger.Debug("Copied original CombatResults.txt to temp folder.");
                            }
                        }

                        //  EDIT REGIMENTS FILE
                        Program.Logger.Debug("Editing Regiments.txt file...");
                        BattleResult.EditRegimentsFile(attacker_armies, defender_armies);

                        //  EDIT ARMY REGIMENTS FILE
                        Program.Logger.Debug("Editing ArmyRegiments.txt file...");
                        ArmyRegimentsFileEditor.EditArmyRegimentsFile(attacker_armies, defender_armies);

                        //  EDIT SIEGES FILE
                        if (twbattle.BattleState.IsSiegeBattle)
                        {
                            Program.Logger.Debug("Editing Sieges.txt file...");
                            BattleResult.EditSiegesFile(path_log_attila, left_side[0].CombatSide, right_side[0].CombatSide, attacker_armies, defender_armies);
                        }
                        else
                        {
                            // For non-siege battles, copy the original sieges data to the temp file
                            // to ensure it's written back to the save file unmodified.
                            string sourcePath = CrusaderWars.data.save_file.Writter.DataFilesPaths.Sieges_Path();
                            string destPath = CrusaderWars.data.save_file.Writter.DataTEMPFilesPaths.Sieges_Path();
                            if (File.Exists(sourcePath))
                            {
                                File.Copy(sourcePath, destPath, true);
                                Program.Logger.Debug("Copied original Sieges.txt to temp folder for non-siege battle.");
                            }
                        }

                        // EDIT WARS FILE
                        if (BattleResult.WarScoreValue.HasValue)
                        {
                            Program.Logger.Debug("Editing Wars.txt file...");
                            BattleResult.EditWarsFile(attacker_armies, defender_armies, BattleResult.WarScoreValue.Value);
                        }

                        //  WRITE TO CK3 SAVE FILE
                        Program.Logger.Debug("Writing results to gamestate file...");
                        BattleResult.SendToSaveFile(form.path_editedSave);

                        //  COMPRESS CK3 SAVE FILE AND SEND TO CK3 SAVE FILE FOLDER
                        Program.Logger.Debug("Compressing new save file...");
                        SaveFile.Compress();
                        Program.Logger.Debug("Finalizing save file...");
                        SaveFile.Finish();
                    }

                    // Add battle log footer
                    try
                    {
                        var footer = new StringBuilder();
                        footer.AppendLine("-------------------------------------------------------------------------");
                        footer.AppendLine("--- BATTLE COMPLETE ---");
                        footer.AppendLine("=========================================================================");
                        footer.AppendLine();
                        File.AppendAllText(@".\data\battle.log", footer.ToString());
                    }
                    catch (Exception ex)
                    {
                        Program.Logger.Debug($"Failed to write battle log footer: {ex.Message}");
                    }
                    twbattle.BattleState.ClearBattleState();
                    Unit.ResetUniqueIDCounter();
                    Program.Logger.Debug("Battle finished. Clearing battle state.");

                    // Report all battle units to the telemetry backend as good-units (successful battle).
                    try { client.TelemetryClient.SubmitUnits("good", attacker_armies, defender_armies); }
                    catch (Exception telemetryEx) { Program.Logger.Debug($"Telemetry: good-units submission error: {telemetryEx.Message}"); }

                    // Show successful autofix/manual tool message if applicable
                    bool wasAutofixSuccess = autofixState != null && !string.IsNullOrEmpty(autofixState.LastAppliedFixDescription);
                    // Only report manual tool settings when the battle actually crashed at least once;
                    // without a crash the tools were not needed to fix anything.
                    bool wasManualToolUsed = BattleState.BattleCrashedAtLeastOnce && (BattleState.DeploymentZoneOverrideAttacker != null || BattleState.ManualUnitReplacements.Any());

                    if (wasAutofixSuccess || wasManualToolUsed)
                    {
                        string messageText;
                        string originalMapInfo = "";
                        string discordUrl = "https://discord.gg/eFZTprHh3j";
                        string title = "Crusader Conflicts: Battle Report";

                        if (wasAutofixSuccess)
                        {
                            title = "Crusader Conflicts: Autofix Successful";
                            messageText = $"The battle was successful after an automatic fix.\n\nThe fix that worked was: {autofixState.LastAppliedFixDescription}.\n\n";
                            if (!string.IsNullOrEmpty(autofixState.OriginalMapDescription))
                            {
                                messageText += $"The original map ({autofixState.OriginalMapDescription}) is likely buggy. ";
                                originalMapInfo = autofixState.OriginalMapDescription;
                            }
                            else if (!string.IsNullOrEmpty(autofixState.OriginalFieldMapDescription))
                            {
                                messageText += $"The original map ({autofixState.OriginalFieldMapDescription}) is likely buggy. ";
                                originalMapInfo = autofixState.OriginalFieldMapDescription;
                            }

                            var allReplacedKeys = autofixState.ReplacedBatches.SelectMany(b => b).Distinct().ToList();
                            if (allReplacedKeys.Any())
                            {
                                messageText += "\n\nReplaced unit keys (potential bad unit keys):\n" + string.Join("\n", allReplacedKeys) + "\n\n";
                            }

                            messageText += "Please report this on the Crusader Conflicts Discord server so it can be fixed in future updates.";
                        }
                        else // wasManualToolUsed
                        {
                            messageText = "The battle was successful after applying manual tool settings.\n\nBelow are the settings that were used. Please consider reporting them on Discord if they fixed a crash, so the issue can be resolved in a future update.";
                        }


                        if (form != null && !form.IsDisposed)
                        {
                            form.Invoke((MethodInvoker)delegate
                            {
                                var report = new StringBuilder();
                                report.AppendLine("--- Crusader Conflicts Battle Report ---");
                                report.AppendLine($"Date: {DateTime.Now}");
                                report.AppendLine();

                                if (wasAutofixSuccess)
                                {
                                    report.AppendLine($"[Applied Fix]: {autofixState.LastAppliedFixDescription}");
                                    if (!string.IsNullOrEmpty(originalMapInfo))
                                    {
                                        report.AppendLine($"[Original Buggy Map]: {originalMapInfo}");
                                    }

                                    var allReplacedKeysForReport = autofixState.ReplacedBatches.SelectMany(b => b).Distinct().ToList();
                                    if (allReplacedKeysForReport.Any())
                                    {
                                        report.AppendLine("[Replaced Unit Keys (potential bad unit keys)]:");
                                        foreach (var replacedKey in allReplacedKeysForReport)
                                        {
                                            report.AppendLine($" - {replacedKey}");
                                        }
                                    }
                                    report.AppendLine();
                                }

                                // Manual Unit Replacements
                                if (BattleState.ManualUnitReplacements.Any())
                                {
                                    report.AppendLine("--- Manual Unit Replacements ---");
                                    foreach (var rep in BattleState.ManualUnitReplacements)
                                    {
                                        report.AppendLine($"Replaced '{rep.Key.originalKey}' with '{rep.Value.replacementKey}' for {(rep.Key.isPlayerAlliance ? "Player" : "Enemy")}");
                                    }
                                    report.AppendLine();
                                }

                                // Deployment Zone Overrides
                                if (BattleState.DeploymentZoneOverrideAttacker != null && BattleState.DeploymentZoneOverrideDefender != null)
                                {
                                    report.AppendLine("--- Manual Deployment Zones ---");
                                    var att = BattleState.DeploymentZoneOverrideAttacker;
                                    var def = BattleState.DeploymentZoneOverrideDefender;
                                    report.AppendLine($"Attacker Zone: Center=({att.X:F2}, {att.Y:F2}), Size=({att.Width:F2} x {att.Height:F2})");
                                    report.AppendLine($"Defender Zone: Center=({def.X:F2}, {def.Y:F2}), Size=({def.Width:F2} x {def.Height:F2})");
                                    report.AppendLine();
                                }

                                // Battle Map Info
                                var (mapX, mapY, _, _) = TerrainGenerator.GetBattleMap();
                                string provinceName = BattleResult.ProvinceName ?? "Unknown";
                                report.AppendLine("--- Battle Details ---");
                                report.AppendLine($"Location: {provinceName}");
                                report.AppendLine($"Map Coordinates: ({mapX}, {mapY})");

                                ShowClickableLinkMessageBox(form, messageText, title, "Report on Discord: " + discordUrl, discordUrl, report.ToString(), true);
                            });
                        }
                    }

                    //  OPEN CK3 WITH BATTLE RESULTS
                    if (ModOptions.CloseCK3DuringBattle())
                    {
                        Games.LoadBattleResults();
                    }
                    else
                    {
                        ProcessCommands.ResumeProcess();
                    }
                }
            }
            catch (Exception ex)
            {
                Program.Logger.Debug($"Error retrieving TW:Attila battle results: {ex.Message}");
                MessageBox.Show(form, client.LocalizationService.GetString("BattleResultsError", CurrentGameDisplayName, ex.Message), client.LocalizationService.GetString("BattleResultsErrorTitle", CurrentGameDisplayName),
                MessageBoxButtons.OK, MessageBoxIcon.Error, MessageBoxDefaultButton.Button1);
                await Games.CloseTotalWarProcess();
                if (ModOptions.CloseCK3DuringBattle())
                {
                    Games.StartCrusaderKingsProcess();
                }
                else
                {
                    ProcessCommands.ResumeProcess();
                }
                form.infoLabel.Text = client.LocalizationService.GetString("WaitingForCK3Battle");
                form.Text = client.LocalizationService.GetString("AppTitleWaitingBattle");

                //Data Clearas
                Data.Reset();
                return true; // Continue
            }


            return true; // Success
        }

        private static void ShowPostBattleReport(HomePage form, List<Army> attacker_armies, List<Army> defender_armies, string winner)
        {
            if (client.ModOptions.optionsValuesCollection != null && client.ModOptions.optionsValuesCollection.TryGetValue("ShowPostBattleReport", out var showReport) && showReport == "Enabled")
            {
                var report = GenerateBattleReportData(attacker_armies, defender_armies, winner); // Removed deployedCounts
                if (form != null && !form.IsDisposed)
                {
                    form.Invoke((MethodInvoker)delegate
                    {
                        using (var reportForm = new PostBattleReportForm(report))
                        {
                            reportForm.ShowDialog(form);
                        }
                    });
                }
            }
        }

        /// <summary>
        /// CC-171 Phase 7: finalizes the modifier-based ambush detection for this battle.
        /// DataSearch.IdentifyAmbushSide (run during log parsing) already set AmbushSide for
        /// the simple cases (no modifier / exactly one side carrying cc_ambush_advantage).
        /// This pass breaks the both-sides tie where army sizes are known, maps the ambusher
        /// side onto the combat sides used by the deployment-zone logic, and writes the
        /// side-identification line to the debug log (the battle.log header is emitted
        /// separately during file generation).
        /// </summary>
        private static void ResolveAmbush(List<Army> attacker_armies, List<Army> defender_armies)
        {
            if (BattleState.AmbushResolved) return;
            BattleState.AmbushResolved = true;
            // Ambush is a field-battle mechanic only (sieges have their own battle type).
            if (BattleState.IsSiegeBattle)
            {
                BattleState.AmbushSide = AmbushSide.None;
                BattleState.AmbushAmbusherCombatSide = null;
                return;
            }

            // CC-171: ambushes only happen on forest/taiga/jungle terrain (stakeholder rule).
            // Gating here cascades everywhere: BattleFile never builds ambush deployment zones
            // and BattleResult.EditAmbushFlags never writes cc_ambush_flag, so the CK3
            // cc_ambush_advantage modifier cannot trigger on any other terrain.
            if (!BattleState.IsAmbushTerrain(TerrainGenerator.TerrainType))
            {
                BattleState.AmbushSide = AmbushSide.None;
                BattleState.AmbushAmbusherCombatSide = null;
                Program.Logger.Debug($"No ambush this battle (terrain '{TerrainGenerator.TerrainType}' is not forest/taiga/jungle).");
                return;
            }

            var playerArmies = attacker_armies.Concat(defender_armies).Where(a => a.IsPlayer()).ToList();
            var enemyArmies = attacker_armies.Concat(defender_armies).Where(a => a.IsEnemy()).ToList();

            // CC-171 Phase 7/9: DataSearch.IdentifyAmbushSide already resolved the simple cases
            // (no modifier / exactly one side carrying cc_ambush_advantage). When BOTH sides
            // carry it, break the tie with a 50/50 coin flip - the stakeholder's 50% absolute
            // maximum means both sides' effective chances are equal at the cap, so neither
            // side can be favoured by a percentage comparison anymore.
            bool leftHasAmbush = CK3LogData.LeftSide.GetModifiers()?.IsAmbushAdvantage() ?? false;
            bool rightHasAmbush = CK3LogData.RightSide.GetModifiers()?.IsAmbushAdvantage() ?? false;
            if (leftHasAmbush && rightHasAmbush)
            {
                BattleState.AmbushSide = _random.Next(2) == 0 ? AmbushSide.Player : AmbushSide.Ai;
                Program.Logger.Debug($"Both sides have cc_ambush_advantage; 50/50 tie-break selected: {BattleState.AmbushSide}.");
            }
            else if (!leftHasAmbush && !rightHasAmbush)
            {
                // CC-171 Phase 7: no ambush modifier on either side - no ambush this battle.
                BattleState.AmbushSide = AmbushSide.None;
                Program.Logger.Debug("No ambush this battle (no cc_ambush_advantage on either side).");
            }

            // CC-171 Phase 4: record which combat side is the ambusher so the deployment
            // zone logic can give it the two flank zones and the ambushee the middle column.
            if (BattleState.AmbushSide == AmbushSide.None)
            {
                BattleState.AmbushAmbusherCombatSide = null;
                Program.Logger.Debug("No ambush this battle (no cc_ambush_advantage on either side).");
            }
            else
            {
                var ambusherArmies = BattleState.AmbushSide == AmbushSide.Player ? playerArmies : enemyArmies;
                BattleState.AmbushAmbusherCombatSide = ambusherArmies.FirstOrDefault()?.CombatSide;
                Program.Logger.Debug(AmbushResolver.DescribeSide(BattleState.AmbushSide));
            }
        }

        private static CharacterReport GetCharacterReport(dynamic character)
        {
            string characterName;

            // Handle different character types
            try
            {
                // Try to access as CommanderSystem (has Name property)
                characterName = character.Name;
            }
            catch
            {
                try
                {
                    // Try to access as Knight (has GetName() method)
                    characterName = character.GetName();
                }
                catch
                {
                    characterName = "Unknown Character";
                }
            }

            var report = new CharacterReport { Name = characterName, Status = "Unharmed", Details = "Survived the battle without any negative effects." };

            if (character.IsPrisoner)
            {
                report.Status = "Captured";
                report.Details = "Taken prisoner by the enemy.";
                return report;
            }
            if (character.IsSlain)
            {
                report.Status = "Slain";
                report.Details = "Killed in action.";
                return report;
            }

            // Check for wound traits
            List<(int, string)> traits = character.GetTraits();
            if (traits.Any(t => t.Item1 == WoundedTraits.Brutally_Mauled())) { report.Status = "Wounded"; report.Details = "Brutally Mauled"; }
            else if (traits.Any(t => t.Item1 == WoundedTraits.Severely_Injured())) { report.Status = "Wounded"; report.Details = "Severely Injured"; }
            else if (traits.Any(t => t.Item1 == WoundedTraits.Wounded())) { report.Status = "Wounded"; report.Details = "Wounded"; }

            // Check for physical traits (these can be combined with a wound)
            string physicalTraits = "";
            if (traits.Any(t => t.Item1 == WoundedTraits.Maimed())) { physicalTraits += "Maimed, "; }
            if (traits.Any(t => t.Item1 == WoundedTraits.One_Legged())) { physicalTraits += "One-Legged, "; }
            if (traits.Any(t => t.Item1 == WoundedTraits.One_Eyed())) { physicalTraits += "One-Eyed, "; }
            if (traits.Any(t => t.Item1 == WoundedTraits.Disfigured())) { physicalTraits += "Disfigured, "; }

            if (!string.IsNullOrEmpty(physicalTraits))
            {
                if (report.Status == "Unharmed") // Only has a physical trait, not a fresh wound
                {
                    report.Status = "Wounded";
                    report.Details = physicalTraits.TrimEnd(' ', ',');
                }
                else // Has a wound AND a physical trait
                {
                    report.Details += " and became " + physicalTraits.TrimEnd(' ', ',');
                }
            }

            return report;
        }

        // Add the missing methods that were referenced but not implemented
        private static void ProcessProminentKnights(List<Army> attacker_armies, List<Army> defender_armies)
        {
            Program.Logger.Debug("Processing prominent knights for MAA leadership...");

            var allArmies = attacker_armies.Concat(defender_armies);

            foreach (var army in allArmies)
            {
                if (army.Units == null || !army.Units.Any()) continue;

                // Get all knights from this army
                var armyKnights = new List<Knight>();
                if (army.Knights != null && army.Knights.HasKnights())
                {
                    armyKnights.AddRange(army.Knights.GetKnightsList());
                }

                // Also check merged armies for knights
                if (army.MergedArmies != null)
                {
                    foreach (var mergedArmy in army.MergedArmies)
                    {
                        if (mergedArmy.Knights != null && mergedArmy.Knights.HasKnights())
                        {
                            armyKnights.AddRange(mergedArmy.Knights.GetKnightsList());
                        }
                    }
                }

                if (!armyKnights.Any()) continue;

                // Sort knights by prowess (highest first) to assign best knights to MAA
                // CW-331 (AGOT Kingsguard): filter Kingsguard OUT of MAA-command candidates.
                // Kingsguard are identified from the CK3 save via knight.IsKingsguard (not unit-key
                // matching) and always remain in the combined knights unit — they never lead MAA.
                var sortedKnights = armyKnights.Where(k => !k.IsKingsguard).OrderByDescending(k => k.GetProwess()).ToList();

                // Find MAA units that could be led by knights
                var maaUnits = army.Units.Where(u => u.GetRegimentType() == RegimentType.MenAtArms).ToList();

                // Also check merged armies for MAA units
                if (army.MergedArmies != null)
                {
                    foreach (var mergedArmy in army.MergedArmies)
                    {
                        if (mergedArmy.Units != null)
                        {
                            maaUnits.AddRange(mergedArmy.Units.Where(u => u.GetRegimentType() == RegimentType.MenAtArms));
                        }
                    }
                }

                // Assign knights to lead MAA units
                int knightIndex = 0;
                foreach (var maaUnit in maaUnits)
                {
                    if (knightIndex >= sortedKnights.Count) break;

                    var knight = sortedKnights[knightIndex];
                    // CW-331 (AGOT Kingsguard): identified from the CK3 save (KingsguardScanner)
                    // via knight.IsKingsguard — never unit-key pattern matching.
                    bool isKingsguard = knight.IsKingsguard;
                    if (!isKingsguard)
                    {
                        maaUnit.KnightCommander = knight;
                        // Remove the knight from its original KnightSystem so it doesn't appear in the combined bodyguard unit.
                        army.Knights?.RemoveKnight(knight);
                        if (army.MergedArmies != null)
                        {
                            foreach (var mergedArmy in army.MergedArmies)
                            {
                                mergedArmy.Knights?.RemoveKnight(knight);
                            }
                        }
                        // Find the combined knights unit and subtract this knight's soldiers.
                        var combinedKnightsUnit = army.Units.FirstOrDefault(u => u.GetRegimentType() == RegimentType.Knight);
                        if (combinedKnightsUnit != null)
                        {
                            int soldiersToRemove = knight.GetSoldiers();
                            combinedKnightsUnit.AddSoldiers(-soldiersToRemove);
                            Program.Logger.Debug($"Removed {soldiersToRemove} soldiers from combined knights unit for knight {knight.GetName()}.");
                        }
                    }
                    else
                    {
                        // Kingsguard stays in the combined knights unit — it is NOT removed from the
                        // KnightSystem and its soldiers are NOT subtracted, so it still exists as a unit.
                        Program.Logger.Debug($"  - SKIPPING Kingsguard '{knight.GetName()}' from MAA command - remains in the combined knights unit.");
                    }
                    knightIndex++;
                }
            }
            Program.Logger.Debug("Finished processing prominent knights.");
        }

        [SupportedOSPlatform("windows")]
        private static void ShowClickableLinkMessageBox(Form parentForm, string messageText, string title, string linkText, string url, string reportContent, bool showCopyToClipboardButton = false)
        {
            // Create a custom form with clickable link
            using (Form messageForm = new Form())
            {
                messageForm.Text = title;
                messageForm.Width = 500;
                messageForm.Height = 450;
                messageForm.StartPosition = FormStartPosition.CenterParent;
                messageForm.FormBorderStyle = FormBorderStyle.FixedDialog;
                messageForm.MaximizeBox = false;
                messageForm.MinimizeBox = false;

                Panel panel = new Panel();
                panel.Dock = DockStyle.Fill;
                panel.Padding = new Padding(10);
                panel.AutoScroll = true;
                messageForm.Controls.Add(panel);

                RichTextBox messageTextBox = new RichTextBox();
                messageTextBox.Text = messageText;
                // Red-color every case-exact "Buggy Unit?" label in the message pane.
                int searchStart = 0;
                while (messageTextBox.Find("Buggy Unit?", searchStart, RichTextBoxFinds.MatchCase) >= 0)
                {
                    messageTextBox.SelectionColor = Color.Red;
                    searchStart = messageTextBox.SelectionStart + messageTextBox.SelectionLength;
                }
                // Drop the leftover selection so the pane opens unscrolled/unhighlighted.
                messageTextBox.SelectionLength = 0;
                messageTextBox.ReadOnly = true;
                messageTextBox.BorderStyle = BorderStyle.None;
                messageTextBox.BackColor = SystemColors.Control;
                messageTextBox.Font = new System.Drawing.Font("Segoe UI", 9F);
                messageTextBox.WordWrap = true;
                messageTextBox.ScrollBars = RichTextBoxScrollBars.Vertical;
                messageTextBox.Size = new Size(460, 160);
                messageTextBox.Location = new Point(10, 10);
                panel.Controls.Add(messageTextBox);

                LinkLabel linkLabel = new LinkLabel();
                linkLabel.Text = linkText;
                linkLabel.AutoSize = true;
                linkLabel.Location = new Point(10, messageTextBox.Bottom + 10);
                linkLabel.LinkClicked += (sender, e) =>
                {
                    try
                    {
                        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(url) { UseShellExecute = true });
                    }
                    catch (Exception ex)
                    {
                        MessageBox.Show(client.LocalizationService.GetString("LinkOpenError", ex.Message), client.LocalizationService.GetString("Error"), MessageBoxButtons.OK, MessageBoxIcon.Error);
                    }
                };
                panel.Controls.Add(linkLabel);

                TextBox reportBox = new TextBox();
                reportBox.Text = LocalizationService.GetString(reportContent);
                reportBox.Multiline = true;
                reportBox.ScrollBars = ScrollBars.Vertical;
                reportBox.ReadOnly = true;
                reportBox.Size = new Size(460, 100);
                reportBox.Location = new Point(10, linkLabel.Bottom + 10);
                panel.Controls.Add(reportBox);

                Button okButton = new Button();
                okButton.Text = LocalizationService.GetString("OK");
                okButton.DialogResult = DialogResult.OK;
                okButton.Size = new Size(75, 25);
                okButton.Location = new Point((messageForm.ClientSize.Width - 75) / 2, reportBox.Bottom + 10);
                okButton.Anchor = AnchorStyles.Top;
                panel.Controls.Add(okButton);

                if (showCopyToClipboardButton)
                {
                    Button copyButton = new Button();
                    copyButton.Text = client.LocalizationService.GetString("CopyToClipboard");
                    copyButton.Size = new Size(120, 25);
                    copyButton.Location = new Point(okButton.Left - copyButton.Width - 5, okButton.Top);
                    copyButton.Anchor = AnchorStyles.Top;
                    copyButton.Click += (sender, e) =>
                    {
                        try
                        {
                            Clipboard.SetText(reportContent);
                            MessageBox.Show(client.LocalizationService.GetString("ReportCopied"), client.LocalizationService.GetString("ReportCopiedTitle"), MessageBoxButtons.OK, MessageBoxIcon.Information);
                        }
                        catch (Exception ex)
                        {
                            MessageBox.Show(client.LocalizationService.GetString("ReportCopyFailed", ex.Message), client.LocalizationService.GetString("Error"), MessageBoxButtons.OK, MessageBoxIcon.Error);
                        }
                    };
                    panel.Controls.Add(copyButton);
                }

                messageForm.AcceptButton = okButton;
                messageForm.ResumeLayout();
                messageForm.ShowDialog(parentForm);

            }
        }

        [SupportedOSPlatform("windows")]
        internal static (DialogResult, AutofixState.AutofixStrategy?) ShowPostCrashAutofixPrompt(Form? parentForm, List<AutofixState.AutofixStrategy> availableStrategies, bool isCrash = true)
        {
            AutofixState.AutofixStrategy? selectedStrategy = null;
            DialogResult result = DialogResult.None;

            // Create a custom form for strategy selection
            using (Form strategyForm = new Form())
            {
                strategyForm.Text = isCrash ? client.LocalizationService.GetString("AutofixOptionsTitle") : client.LocalizationService.GetString("BattleToolsTitle");
                strategyForm.Width = 500;
                strategyForm.Height = 400;
                strategyForm.StartPosition = FormStartPosition.CenterParent;
                strategyForm.FormBorderStyle = FormBorderStyle.FixedDialog;
                strategyForm.MaximizeBox = false;
                strategyForm.MinimizeBox = false;

                Panel panel = new Panel();
                panel.Dock = DockStyle.Fill;
                panel.Padding = new Padding(10);
                strategyForm.Controls.Add(panel);

                Label headerLabel = new Label();
                headerLabel.Text = isCrash ? client.LocalizationService.GetString("AutofixCrashHeader") : client.LocalizationService.GetString("SelectTool");
                headerLabel.AutoSize = true;
                headerLabel.Font = new Font(headerLabel.Font, FontStyle.Bold);
                headerLabel.Location = new Point(10, 10);
                panel.Controls.Add(headerLabel);

                var firstAvailable = availableStrategies.FirstOrDefault();
                Control lastControl = headerLabel;

                Button okButton = new Button();

                // Autofixer Tools
                var autoFixerStrategies = new[] { AutofixState.AutofixStrategy.Units, AutofixState.AutofixStrategy.MapSize, AutofixState.AutofixStrategy.Deployment, AutofixState.AutofixStrategy.MapVariant };
                if (isCrash && availableStrategies.Any(s => autoFixerStrategies.Contains(s)))
                {
                    Label autoFixerToolsLabel = new Label();
                    autoFixerToolsLabel.Text = client.LocalizationService.GetString("AutofixerTools");
                    autoFixerToolsLabel.AutoSize = true;
                    autoFixerToolsLabel.Font = new Font(autoFixerToolsLabel.Font, FontStyle.Bold | FontStyle.Underline);
                    autoFixerToolsLabel.Location = new Point(10, lastControl.Bottom + 10);
                    panel.Controls.Add(autoFixerToolsLabel);
                    lastControl = autoFixerToolsLabel;

                    RadioButton unitsButton = new RadioButton();
                    unitsButton.Text = client.LocalizationService.GetString("FixUnits");
                    unitsButton.AutoSize = true;
                    unitsButton.Location = new Point(10, lastControl.Bottom + 5);
                    unitsButton.Enabled = availableStrategies.Contains(AutofixState.AutofixStrategy.Units);
                    unitsButton.Checked = firstAvailable == AutofixState.AutofixStrategy.Units;
                    panel.Controls.Add(unitsButton);
                    lastControl = unitsButton;

                    unitsButton.CheckedChanged += (s, ev) =>
                    {
                        if (unitsButton.Checked) okButton.Text = client.LocalizationService.GetString("ApplyFix");
                    };

                    RadioButton mapSizeButton = new RadioButton();
                    mapSizeButton.Text = client.LocalizationService.GetString("FixMapSize");
                    mapSizeButton.AutoSize = true;
                    mapSizeButton.Location = new Point(10, lastControl.Bottom + 5);
                    mapSizeButton.Enabled = availableStrategies.Contains(AutofixState.AutofixStrategy.MapSize);
                    mapSizeButton.Checked = firstAvailable == AutofixState.AutofixStrategy.MapSize;
                    panel.Controls.Add(mapSizeButton);
                    lastControl = mapSizeButton;

                    mapSizeButton.CheckedChanged += (s, ev) =>
                    {
                        if (mapSizeButton.Checked) okButton.Text = client.LocalizationService.GetString("ApplyFix");
                    };

                    RadioButton deploymentButton = new RadioButton();
                    deploymentButton.Text = client.LocalizationService.GetString("FixDeployment");
                    deploymentButton.AutoSize = true;
                    deploymentButton.Location = new Point(10, lastControl.Bottom + 5);
                    deploymentButton.Enabled = availableStrategies.Contains(AutofixState.AutofixStrategy.Deployment);
                    deploymentButton.Checked = firstAvailable == AutofixState.AutofixStrategy.Deployment;
                    panel.Controls.Add(deploymentButton);
                    lastControl = deploymentButton;

                    deploymentButton.CheckedChanged += (s, ev) =>
                    {
                        if (deploymentButton.Checked) okButton.Text = client.LocalizationService.GetString("ApplyFix");
                    };

                    RadioButton mapVariantButton = new RadioButton();
                    mapVariantButton.Text = client.LocalizationService.GetString("FixMapVariant");
                    mapVariantButton.AutoSize = true;
                    mapVariantButton.Location = new Point(10, lastControl.Bottom + 5);
                    mapVariantButton.Enabled = availableStrategies.Contains(AutofixState.AutofixStrategy.MapVariant);
                    mapVariantButton.Checked = firstAvailable == AutofixState.AutofixStrategy.MapVariant;
                    panel.Controls.Add(mapVariantButton);
                    lastControl = mapVariantButton;

                    mapVariantButton.CheckedChanged += (s, ev) =>
                    {
                        if (mapVariantButton.Checked) okButton.Text = client.LocalizationService.GetString("ApplyFix");
                    };
                }

                // Manual Tools
                var manualStrategies = new[] { AutofixState.AutofixStrategy.ManualUnitReplacement, AutofixState.AutofixStrategy.DeploymentZoneEditor };
                if (availableStrategies.Any(s => manualStrategies.Contains(s)))
                {
                    Label manualToolsLabel = new Label();
                    manualToolsLabel.Text = client.LocalizationService.GetString("ManualTools");
                    manualToolsLabel.AutoSize = true;
                    manualToolsLabel.Font = new Font(manualToolsLabel.Font, FontStyle.Bold | FontStyle.Underline);
                    manualToolsLabel.Location = new Point(10, lastControl.Bottom + 15);
                    panel.Controls.Add(manualToolsLabel);
                    lastControl = manualToolsLabel;

                    RadioButton manualUnitButton = new RadioButton();
                    manualUnitButton.Text = client.LocalizationService.GetString("ToolUnitReplacement");
                    manualUnitButton.AutoSize = true;
                    manualUnitButton.Location = new Point(10, lastControl.Bottom + 5);
                    manualUnitButton.Enabled = availableStrategies.Contains(AutofixState.AutofixStrategy.ManualUnitReplacement);
                    manualUnitButton.Checked = firstAvailable == AutofixState.AutofixStrategy.ManualUnitReplacement;
                    panel.Controls.Add(manualUnitButton);
                    lastControl = manualUnitButton;

                    manualUnitButton.CheckedChanged += (s, ev) =>
                    {
                        if (manualUnitButton.Checked) okButton.Text = client.LocalizationService.GetString("Next");
                        else okButton.Text = client.LocalizationService.GetString("ApplyFix");
                    };

                    RadioButton deploymentZoneButton = new RadioButton();
                    deploymentZoneButton.Text = client.LocalizationService.GetString("ToolDeploymentZone");
                    deploymentZoneButton.AutoSize = true;
                    deploymentZoneButton.Location = new Point(10, lastControl.Bottom + 5);
                    deploymentZoneButton.Enabled = availableStrategies.Contains(AutofixState.AutofixStrategy.DeploymentZoneEditor);
                    deploymentZoneButton.Checked = firstAvailable == AutofixState.AutofixStrategy.DeploymentZoneEditor;
                    panel.Controls.Add(deploymentZoneButton);
                    lastControl = deploymentZoneButton;

                    deploymentZoneButton.CheckedChanged += (s, ev) =>
                    {
                        if (deploymentZoneButton.Checked) okButton.Text = client.LocalizationService.GetString("Next");
                        else okButton.Text = client.LocalizationService.GetString("ApplyFix");
                    };
                }


                Label warningLabel = new Label();
                warningLabel.Text = client.LocalizationService.GetString("AutofixWarning");
                warningLabel.AutoSize = true;
                warningLabel.MaximumSize = new Size(460, 0);
                warningLabel.ForeColor = Color.Gray;
                warningLabel.Location = new Point(10, lastControl.Bottom + 15);
                panel.Controls.Add(warningLabel);

                // Set initial button text based on whether the first available strategy is a manual tool
                bool isManualToolFirst = manualStrategies.Contains(firstAvailable);
                okButton.Text = isManualToolFirst ? client.LocalizationService.GetString("Next") : client.LocalizationService.GetString("ApplyFix");
                okButton.Size = new Size(75, 25);
                okButton.Location = new Point(strategyForm.ClientSize.Width - 170, warningLabel.Bottom + 10);
                okButton.Anchor = AnchorStyles.Top | AnchorStyles.Right;
                okButton.Click += (s, ev) =>
                                {
                                    if (parentForm is HomePage homePage)
                                    {
                                        var unitsButton = panel.Controls.OfType<RadioButton>().FirstOrDefault(rb => rb.Text.StartsWith("Change Units"));
                                        var mapSizeButton = panel.Controls.OfType<RadioButton>().FirstOrDefault(rb => rb.Text.StartsWith("Change Map Size"));
                                        var deploymentButton = panel.Controls.OfType<RadioButton>().FirstOrDefault(rb => rb.Text.StartsWith("Change Deployment"));
                                        var mapVariantButton = panel.Controls.OfType<RadioButton>().FirstOrDefault(rb => rb.Text.StartsWith("Change Map Variant"));
                                        var manualUnitButton = panel.Controls.OfType<RadioButton>().FirstOrDefault(rb => rb.Text.StartsWith("Manual Unit Replacement"));
                                        var deploymentZoneButton = panel.Controls.OfType<RadioButton>().FirstOrDefault(rb => rb.Text.StartsWith("Deployment Zone Editor"));

                                        if (unitsButton != null && unitsButton.Checked) homePage.UpdateInfoLabel(client.LocalizationService.GetString("ProcessingAnalyzingUnits"));
                                        else if (mapSizeButton != null && mapSizeButton.Checked) homePage.UpdateInfoLabel(client.LocalizationService.GetString("ProcessingChangingMapSize"));
                                        else if (deploymentButton != null && deploymentButton.Checked) homePage.UpdateInfoLabel(client.LocalizationService.GetString("ProcessingChangingDeployment"));
                                        else if (mapVariantButton != null && mapVariantButton.Checked) homePage.UpdateInfoLabel(client.LocalizationService.GetString("ProcessingChangingMapVariant"));
                                        else if (manualUnitButton != null && manualUnitButton.Checked) homePage.UpdateInfoLabel(client.LocalizationService.GetString("LoadingUnitReplacer"));
                                        else if (deploymentZoneButton != null && deploymentZoneButton.Checked) homePage.UpdateInfoLabel(client.LocalizationService.GetString("LoadingDeploymentEditor"));
                                    }
                                };

                okButton.Click += (sender, e) =>
                {
                    // This is a bit ugly, but it's how the original code was structured.
                    var unitsButton = panel.Controls.OfType<RadioButton>().FirstOrDefault(rb => rb.Text.StartsWith("Change Units"));
                    var mapSizeButton = panel.Controls.OfType<RadioButton>().FirstOrDefault(rb => rb.Text.StartsWith("Change Map Size"));
                    var deploymentButton = panel.Controls.OfType<RadioButton>().FirstOrDefault(rb => rb.Text.StartsWith("Change Deployment"));
                    var mapVariantButton = panel.Controls.OfType<RadioButton>().FirstOrDefault(rb => rb.Text.StartsWith("Change Map Variant"));
                    var manualUnitButton = panel.Controls.OfType<RadioButton>().FirstOrDefault(rb => rb.Text.StartsWith("Manual Unit Replacement"));
                    var deploymentZoneButton = panel.Controls.OfType<RadioButton>().FirstOrDefault(rb => rb.Text.StartsWith("Deployment Zone Editor"));

                    if (unitsButton != null && unitsButton.Checked) selectedStrategy = AutofixState.AutofixStrategy.Units;
                    else if (mapSizeButton != null && mapSizeButton.Checked) selectedStrategy = AutofixState.AutofixStrategy.MapSize;
                    else if (deploymentButton != null && deploymentButton.Checked) selectedStrategy = AutofixState.AutofixStrategy.Deployment;
                    else if (mapVariantButton != null && mapVariantButton.Checked) selectedStrategy = AutofixState.AutofixStrategy.MapVariant;
                    else if (manualUnitButton != null && manualUnitButton.Checked) selectedStrategy = AutofixState.AutofixStrategy.ManualUnitReplacement;
                    else if (deploymentZoneButton != null && deploymentZoneButton.Checked) selectedStrategy = AutofixState.AutofixStrategy.DeploymentZoneEditor;

                    if (selectedStrategy.HasValue)
                    {
                        result = DialogResult.OK;
                        strategyForm.Close();
                    }
                    else
                    {
                        MessageBox.Show(client.LocalizationService.GetString("SelectStrategyPrompt"), client.LocalizationService.GetString("NoSelectionTitle"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    }
                };
                panel.Controls.Add(okButton);

                Button cancelButton = new Button();
                cancelButton.Text = client.LocalizationService.GetString("Cancel");
                cancelButton.Size = new Size(75, 25);
                cancelButton.Location = new Point(strategyForm.ClientSize.Width - 85, warningLabel.Bottom + 10);
                cancelButton.Anchor = AnchorStyles.Top | AnchorStyles.Right;
                cancelButton.Click += (sender, e) =>
                {
                    result = DialogResult.Cancel;
                    strategyForm.Close();
                };
                panel.Controls.Add(cancelButton);

                strategyForm.ResumeLayout();
                strategyForm.ShowDialog(parentForm);
            }

            return (result, selectedStrategy);
        }

        [SupportedOSPlatform("windows")]
        private static BattleReport GenerateBattleReportData(List<Army> attacker_armies, List<Army> defender_armies, string winner)
        {
            var report = new BattleReport();

            // Battle modifiers (snapshot from the CK3 log at battle start)
            report.AttackerModifiers = CK3LogData.LeftSide.GetModifiers()?.GetModifierDescriptions() ?? new List<string>();
            report.DefenderModifiers = CK3LogData.RightSide.GetModifiers()?.GetModifierDescriptions() ?? new List<string>();

            // Basic battle info
            report.BattleName = BattleResult.ProvinceName ?? "Unknown Battle";
            report.BattleDate = $"{Date.Day}/{Date.Month}/{Date.Year}";
            report.LocationDetails = TerrainGenerator.TerrainType ?? "Unknown Terrain";
            report.ProvinceName = BattleResult.ProvinceName ?? "Unknown Province";
            report.TimeOfDay = "Day"; // Default value
            report.Season = "Spring"; // Default value
            report.Weather = "Clear"; // Default value

            // Battle result
            var left_side = ArmiesReader.GetSideArmies("left", attacker_armies, defender_armies);
            if (left_side != null && left_side.Any())
            {
                string player_combat_side = left_side[0].CombatSide;
                report.BattleResult = winner == player_combat_side ? "Victory" : "Defeat";
            }
            else
            {
                // Fallback to old logic if player side can't be determined
                report.BattleResult = winner == "attacker" ? "Victory" : "Defeat";
                Program.Logger.Debug("WARNING: Could not determine player side in GenerateBattleReportData. BattleResult may be from attacker's perspective.");
            }
            report.WarScoreValue = BattleResult.WarScoreValue;

            // Siege info
            if (BattleState.IsSiegeBattle)
            {
                report.SiegeResult = "N/A";
                report.WallDamage = "N/A";

                // Try to get actual siege results
                string path_log_attila = CurrentGameLogPath;
                var (siegeOutcome, wallDamage) = BattleResultReader.GetSiegeOutcome(path_log_attila, "attacker", "defender");
                report.SiegeResult = siegeOutcome;
                report.WallDamage = wallDamage;
            }
            else
            {
                report.SiegeResult = "N/A";
                report.WallDamage = "N/A";
            }

            // Attacker side
            report.AttackerSide = GenerateSideReport(attacker_armies, "Attackers", report.AttackerModifiers);

            // Defender side
            report.DefenderSide = GenerateSideReport(defender_armies, "Defenders", report.DefenderModifiers);

            return report;
        }

        private static SideReport GenerateSideReport(List<Army> armies, string sideName, List<string>? sideModifiers = null)
        {
            var sideReport = new SideReport
            {
                SideName = sideName,
                Armies = new List<ArmyReport>()
            };

            int totalSideDeployed = 0;
            int totalSideLosses = 0;
            int totalSideRemaining = 0;
            int totalSideKills = 0;

            foreach (var army in armies)
            {
                var armyReport = new ArmyReport
                {
                    ArmyName = $"Army {army.ID}",
                    CommanderName = army.Commander?.Name ?? "Unknown Commander",
                    Units = new List<UnitReport>(),
                    SiegeEngines = new List<SiegeEngineReport>()
                };

                int armyTotalDeployed = 0;
                int armyTotalLosses = 0;
                int armyTotalRemaining = 0;
                int armyTotalKills = 0;

                if (army.CasualitiesReports != null)
                {
                    foreach (var unitReportData in army.CasualitiesReports)
                    {
                        var unit = new UnitReport();

                        // Get the corresponding Unit object to access additional data
                        var correspondingUnit = army.Units.FirstOrDefault(u =>
                        {
                            // For knight units, match only by type and culture since GetTypeName() returns "Knight"
                            if (u.GetRegimentType() == RegimentType.Knight && unitReportData.GetUnitType() == RegimentType.Knight)
                            {
                                return u.GetRegimentType() == unitReportData.GetUnitType() &&
                                       u.GetObjCulture()?.ID == unitReportData.GetCulture()?.ID;
                            }
                            // For levy and garrison units, match by Attila unit key instead of name
                            else if ((u.GetRegimentType() == RegimentType.Levy && unitReportData.GetUnitType() == RegimentType.Levy) ||
                                     (u.GetRegimentType() == RegimentType.Garrison && unitReportData.GetUnitType() == RegimentType.Garrison))
                            {
                                return u.GetRegimentType() == unitReportData.GetUnitType() &&
                                       u.GetAttilaUnitKey() == unitReportData.Type &&
                                       u.GetObjCulture()?.ID == unitReportData.GetCulture()?.ID;
                            }
                            else
                            {
                                // Original matching logic for other unit types
                                return u.GetRegimentType() == unitReportData.GetUnitType() &&
                                       u.GetName() == unitReportData.GetTypeName() &&
                                       u.GetObjCulture()?.ID == unitReportData.GetCulture()?.ID;
                            }
                        });

                        // Set basic casualty data
                        unit.AttilaUnitName = unitReportData.GetTypeName();
                        unit.Deployed = unitReportData.GetStarting();
                        unit.Remaining = unitReportData.GetAliveAfterPursuit() != -1 ? unitReportData.GetAliveAfterPursuit() : unitReportData.GetAliveBeforePursuit();
                        unit.Kills = unitReportData.GetKills();
                        unit.Losses = Math.Max(0, unit.Deployed - unit.Remaining); // Prevent negative losses

                        // Set CK3 and Attila specific data
                        if (correspondingUnit != null)
                        {
                            unit.Ck3UnitType = correspondingUnit.GetRegimentType().ToString();
                            unit.AttilaUnitKey = correspondingUnit.GetAttilaUnitKey() ?? "N/A";
                            unit.Ck3Heritage = correspondingUnit.GetHeritage() ?? "N/A";
                            unit.Ck3Culture = correspondingUnit.GetCulture() ?? "N/A";
                            unit.AttilaFaction = correspondingUnit.GetAttilaFaction() ?? "N/A";
                            unit.Script = unitReportData.Script;

                            // Get formatted unit name using the same logic as UnitsCardsNames
                            string formattedName = UnitsCardsNames.GetFormattedUnitName(correspondingUnit, army);
                            unit.AttilaUnitName = formattedName; // Use the formatted name

                            // Set rank for Commander and Knight units
                            if (correspondingUnit.GetRegimentType() == RegimentType.Commander ||
                                correspondingUnit.GetRegimentType() == RegimentType.Knight)
                            {
                                unit.Rank = correspondingUnit.CharacterRank;
                            }

                            // Set garrison level for Garrison units
                            if (correspondingUnit.GetRegimentType() == RegimentType.Garrison)
                            {
                                unit.GarrisonLevel = correspondingUnit.GarrisonLevel;
                            }

                            // Set siege engine data
                            if (correspondingUnit.IsSiege())
                            {
                                unit.IsSiegeUnit = true;
                                unit.DeployedMachines = unitReportData.GetStartingMachines();

                                // Calculate remaining machines based on soldier survival rate
                                double survivalRate = (unit.Deployed > 0) ? (double)unit.Remaining / unit.Deployed : 0;
                                unit.RemainingMachines = (int)Math.Round(unit.DeployedMachines * survivalRate);
                                unit.MachineLosses = unit.DeployedMachines - unit.RemainingMachines;
                            }
                            else
                            {
                                unit.IsSiegeUnit = false;
                                unit.DeployedMachines = 0;
                                unit.RemainingMachines = 0;
                                unit.MachineLosses = 0;
                            }
                        }
                        else
                        {
                            // Fallback if no corresponding unit found
                            unit.Ck3UnitType = unitReportData.GetUnitType().ToString();
                            unit.AttilaUnitKey = "N/A";
                            unit.Ck3Heritage = "N/A";
                            unit.Ck3Culture = "N/A";
                            unit.AttilaFaction = "N/A";
                            unit.IsSiegeUnit = false;
                            unit.DeployedMachines = 0;
                            unit.RemainingMachines = 0;
                            unit.MachineLosses = 0;
                        }

                        // Add character info if available
                        unit.Characters = new List<CharacterReport>();

                        // Add commander character info if this is a commander unit
                        if (correspondingUnit?.GetRegimentType() == RegimentType.Commander && army.Commander != null)
                        {
                            var commanderReport = GetCharacterReport(army.Commander);
                            commanderReport.Modifiers = sideModifiers ?? new List<string>();
                            unit.Characters.Add(commanderReport);
                        }
                        // Add knight commander info if this is an MAA unit with a knight commander
                        else if (correspondingUnit?.GetRegimentType() == RegimentType.MenAtArms && correspondingUnit.KnightCommander != null)
                        {
                            var knightCommanderReport = GetCharacterReport(correspondingUnit.KnightCommander);
                            knightCommanderReport.Modifiers = sideModifiers ?? new List<string>();
                            unit.Characters.Add(knightCommanderReport);
                        }
                        // Add knight details if this is a knight unit
                        else if (correspondingUnit?.GetRegimentType() == RegimentType.Knight && army.Knights != null)
                        {
                            var knightDetails = new List<KnightDetailReport>();
                            foreach (var knight in army.Knights.GetKnightsList())
                            {
                                knightDetails.Add(new KnightDetailReport
                                {
                                    Name = knight.GetName(),
                                    BodyguardSize = knight.GetSoldiers(),
                                    Kills = knight.GetKills(),
                                    Fallen = knight.HasFallen(),
                                    Status = knight.HasFallen() ? "Slain" : "Unharmed",
                                    Modifiers = sideModifiers ?? new List<string>()
                                });
                            }
                            unit.KnightDetails = knightDetails;
                        }

                        armyReport.Units.Add(unit);

                        armyTotalDeployed += unit.Deployed;
                        armyTotalLosses += unit.Losses;
                        armyTotalRemaining += unit.Remaining;
                        armyTotalKills += unit.Kills;
                    }
                }

                armyReport.TotalDeployed = armyTotalDeployed;
                armyReport.TotalLosses = armyTotalLosses;
                armyReport.TotalRemaining = armyTotalRemaining;
                armyReport.TotalKills = armyTotalKills;

                sideReport.Armies.Add(armyReport);

                totalSideDeployed += armyTotalDeployed;
                totalSideLosses += armyTotalLosses;
                totalSideRemaining += armyTotalRemaining;
                totalSideKills += armyTotalKills;
            }

            sideReport.TotalDeployed = totalSideDeployed;
            sideReport.TotalLosses = totalSideLosses;
            sideReport.TotalRemaining = totalSideRemaining;
            sideReport.TotalKills = totalSideKills;

            return sideReport;
        }

        // Autofix strategy implementations
        private static (bool, string) TryMapSizeFix(AutofixState autofixState, string originalMapSize)
        {
            autofixState.MapSizeFixAttempts++;

            string nextMapSize;
            switch (autofixState.MapSizeFixAttempts)
            {
                case 1:
                    nextMapSize = originalMapSize == "Medium" ? "Big" :
                                 originalMapSize == "Big" ? "Huge" : "Huge";
                    break;
                case 2:
                    nextMapSize = "Huge";
                    break;
                default:
                    return (false, ""); // No more map size options
            }

            BattleState.AutofixDeploymentSizeOverride = nextMapSize;
            autofixState.OriginalMapDescription = $"Map Size: {originalMapSize}";

            return (true, $"changing map size from {originalMapSize} to {nextMapSize}");
        }

        private static (bool, string) TryDeploymentFix(AutofixState autofixState)
        {
            if (autofixState.DeploymentRotationTried)
                return (false, ""); // Already tried deployment rotation

            BattleState.AutofixDeploymentRotationOverride = !(BattleState.AutofixDeploymentRotationOverride ?? false);
            autofixState.DeploymentRotationTried = true;

            string rotationState = BattleState.AutofixDeploymentRotationOverride == true ? "enabled" : "disabled";
            return (true, $"changing deployment rotation to {rotationState}");
        }

        private static async Task<(bool, string)> TryUnitFix(AutofixState autofixState, Form? form)
        {
            if (!autofixState.RemainingSuspects.Any())
                return (false, ""); // All suspects replaced and the battle still crashes - strategy exhausted

            // Fixed batch: replace up to 5 remaining suspects per crash cycle.
            int totalSuspects = autofixState.ReplacedBatches.Sum(b => b.Count) + autofixState.RemainingSuspects.Count;
            const int MaxBatchSize = 5;
            int batchSize = Math.Min(MaxBatchSize, autofixState.RemainingSuspects.Count);
            List<string> batch = autofixState.RemainingSuspects.Take(batchSize).ToList();
            autofixState.RemainingSuspects.RemoveRange(0, batch.Count);
            autofixState.ReplacedBatches.Add(batch);

            // Resolve a safe replacement for each suspect key and register it in
            // AutofixReplacements; UnitMappers_BETA.ProcessUnitKeyResult applies these at unit-write time.
            // Candidate faction pool per suspect: own faction -> heritage-sibling factions ->
            // same-subculture factions -> random same-type draw from any faction.
            List<AvailableUnit> availableUnits = UnitMappers_BETA.GetAllAvailableUnits();
            HashSet<string> goodUnitKeys = new HashSet<string>(await TelemetryClient.GetGoodUnitsAsync(), StringComparer.Ordinal);
            var availableByKey = availableUnits
                .Where(u => !string.IsNullOrEmpty(u.AttilaUnitKey))
                .GroupBy(u => u.AttilaUnitKey, StringComparer.Ordinal)
                .ToDictionary(g => g.Key, g => g.ToList(), StringComparer.Ordinal);
            var replacementDetails = new System.Text.StringBuilder();

            // Per-call cache so the <=5-suspect batch does not rescan the mapper files for the
            // same faction repeatedly (heritage/subculture lookups each walk the XML folders).
            var factionPoolCache = new Dictionary<string, (List<string> heritageFactions, List<string> subcultureFactions)>(StringComparer.OrdinalIgnoreCase);

            foreach (string suspectKey in batch)
            {
                string faction = autofixState.SuspectKeyFactions.TryGetValue(suspectKey, out string? f) ? f : string.Empty;

                // Build the ordered faction pool: own faction, then heritage siblings, then
                // same-subculture factions (heritage siblings excluded to avoid double visits).
                var factionPool = new List<string>();
                if (!string.IsNullOrEmpty(faction))
                {
                    factionPool.Add(faction);

                    if (!factionPoolCache.TryGetValue(faction, out var pools))
                    {
                        var heritageFactions = new List<string>();
                        string heritage = UnitMappers_BETA.GetHeritageByFaction(faction);
                        if (!string.IsNullOrEmpty(heritage))
                        {
                            heritageFactions = UnitMappers_BETA.GetFactionsByHeritage(heritage)
                                .Where(x => !x.Equals(faction, StringComparison.OrdinalIgnoreCase))
                                .Distinct(StringComparer.OrdinalIgnoreCase)
                                .OrderBy(x => x, StringComparer.Ordinal)
                                .ToList();
                        }

                        var subcultureFactions = new List<string>();
                        string subculture = UnitMappers_BETA.GetSubculture(faction);
                        if (!string.IsNullOrEmpty(subculture))
                        {
                            var heritageSet = new HashSet<string>(heritageFactions, StringComparer.OrdinalIgnoreCase);
                            subcultureFactions = UnitMappers_BETA.GetFactionsBySubculture(subculture)
                                .Where(x => !x.Equals(faction, StringComparison.OrdinalIgnoreCase) && !heritageSet.Contains(x))
                                .Distinct(StringComparer.OrdinalIgnoreCase)
                                .OrderBy(x => x, StringComparer.Ordinal)
                                .ToList();
                        }

                        pools = (heritageFactions, subcultureFactions);
                        factionPoolCache[faction] = pools;
                    }

                    factionPool.AddRange(pools.heritageFactions);
                    factionPool.AddRange(pools.subcultureFactions);
                }

                // In-kind known-good replacement first (own faction -> heritage -> subculture).
                AvailableUnit? inKindUnit = FindInKindGoodReplacement(suspectKey, factionPool, goodUnitKeys, availableByKey);
                if (inKindUnit != null)
                {
                    AutofixReplacements[suspectKey] = (inKindUnit.AttilaUnitKey, UnitMappers_BETA.IsUnitKeySiege(inKindUnit.AttilaUnitKey));
                    replacementDetails.AppendLine($" - {suspectKey} (Buggy Unit?) -> {inKindUnit.AttilaUnitKey}");
                    Program.Logger.Debug($"Autofix: Registered in-kind good replacement '{suspectKey}' -> '{inKindUnit.AttilaUnitKey}' (faction '{faction}').");
                    continue;
                }

                // Terminal fallback: random same-type draw from any faction.
                AvailableUnit? randomUnit = PickRandomSameTypeReplacement(suspectKey, availableByKey);
                if (randomUnit == null)
                {
                    replacementDetails.AppendLine($" - {suspectKey} (Buggy Unit?) -> (no safe replacement found — key will remain unchanged)");
                    Program.Logger.Debug($"Autofix: No available unit of the suspect's type found for key '{suspectKey}' (faction '{faction}'). Skipping this key.");
                    continue;
                }

                AutofixReplacements[suspectKey] = (randomUnit.AttilaUnitKey, UnitMappers_BETA.IsUnitKeySiege(randomUnit.AttilaUnitKey));
                replacementDetails.AppendLine($" - {suspectKey} (Buggy Unit?) -> {randomUnit.AttilaUnitKey}");
                Program.Logger.Debug($"Autofix: Registered random same-type replacement '{suspectKey}' -> '{randomUnit.AttilaUnitKey}' (faction '{faction}').");
            }

            autofixState.LastReplacementDetails = replacementDetails.ToString().TrimEnd();

            Program.Logger.Debug($"Autofix batch {autofixState.ReplacedBatches.Count}: replacing [{string.Join(", ", batch)}]. {autofixState.RemainingSuspects.Count} suspects remaining.");

            return (true, $"replacing {batch.Count} of {totalSuspects} suspect units with known-good or generic alternatives (batch {autofixState.ReplacedBatches.Count})");
        }

        /// <summary>
        /// Finds an in-kind known-good replacement for a suspect unit key: a key from the
        /// telemetry good-units list whose available unit matches the suspect's unit type
        /// (levy with levy, garrison with garrison, general with general, knight with knight,
        /// men-at-arms with men-at-arms) and one of the factions in the ordered pool
        /// (own faction, then heritage siblings, then same-subculture factions).
        /// Men-at-arms prefer non-siege units of the same max category.
        /// </summary>
        /// <param name="suspectKey">The suspect Attila unit key to replace.</param>
        /// <param name="factionPool">Ordered candidate factions; the first pool that yields a match wins.</param>
        /// <param name="goodUnitKeys">Known-good unit keys fetched from telemetry.</param>
        /// <param name="availableByKey">All available units grouped by Attila unit key.</param>
        /// <returns>AvailableUnit: An in-kind good replacement, or null when none exists.</returns>
        private static AvailableUnit? FindInKindGoodReplacement(
            string suspectKey,
            List<string> factionPool,
            HashSet<string> goodUnitKeys,
            Dictionary<string, List<AvailableUnit>> availableByKey)
        {
            if (factionPool == null || !factionPool.Any() || !availableByKey.TryGetValue(suspectKey, out var suspectUnits))
                return null; // Unknown suspect or no candidate factions: no in-kind match possible.

            var suspectTypes = new HashSet<string>(suspectUnits.Select(u => u.UnitType), StringComparer.OrdinalIgnoreCase);

            var goodCandidates = goodUnitKeys
                .Where(key => !string.Equals(key, suspectKey, StringComparison.Ordinal) && availableByKey.ContainsKey(key))
                .SelectMany(key => availableByKey[key])
                .Where(u => suspectTypes.Contains(u.UnitType))
                .ToList();

            if (!goodCandidates.Any())
                return null;

            var suspectMaa = suspectUnits.FirstOrDefault(u => u.UnitType.Equals("MenAtArm", StringComparison.OrdinalIgnoreCase));

            // First faction in the pool that yields a same-type known-good candidate wins.
            foreach (string poolFaction in factionPool)
            {
                var candidates = goodCandidates
                    .Where(u => u.FactionName.Equals(poolFaction, StringComparison.OrdinalIgnoreCase))
                    .ToList();

                if (!candidates.Any())
                    continue;

                if (suspectMaa != null)
                {
                    // Men-at-arms: prefer non-siege units with the same max category.
                    return candidates
                        .OrderBy(u => u.IsSiege)
                        .ThenBy(u => string.Equals(u.MaxCategory, suspectMaa.MaxCategory, StringComparison.OrdinalIgnoreCase) ? 0 : 1)
                        .ThenBy(u => u.AttilaUnitKey)
                        .First();
                }

                return candidates.OrderBy(u => u.AttilaUnitKey).First();
            }

            return null;
        }

        /// <summary>
        /// Terminal autofix fallback: draws a random available unit of the suspect's own unit
        /// type from any faction (no known-good requirement). Men-at-arms prefer non-siege
        /// units; garrisons prefer the suspect's holding level; other types are a plain draw.
        /// Returns null only when no available unit of the suspect's type exists anywhere.
        /// </summary>
        private static AvailableUnit? PickRandomSameTypeReplacement(
            string suspectKey,
            Dictionary<string, List<AvailableUnit>> availableByKey)
        {
            if (!availableByKey.TryGetValue(suspectKey, out var suspectUnits))
                return null;

            var suspectTypes = new HashSet<string>(suspectUnits.Select(u => u.UnitType), StringComparer.OrdinalIgnoreCase);

            var candidates = availableByKey.Values
                .SelectMany(units => units)
                .Where(u => !string.IsNullOrEmpty(u.AttilaUnitKey)
                            && !string.Equals(u.AttilaUnitKey, suspectKey, StringComparison.Ordinal)
                            && suspectTypes.Contains(u.UnitType))
                .ToList();

            if (!candidates.Any())
                return null;

            var suspectMaa = suspectUnits.FirstOrDefault(u => u.UnitType.Equals("MenAtArm", StringComparison.OrdinalIgnoreCase));
            if (suspectMaa != null)
            {
                var nonSiege = candidates.Where(u => !u.IsSiege).ToList();
                var maaPool = nonSiege.Any() ? nonSiege : candidates;
                return maaPool[_random.Next(maaPool.Count)];
            }

            var suspectGarrison = suspectUnits.FirstOrDefault(u => u.UnitType.Equals("Garrison", StringComparison.OrdinalIgnoreCase));
            if (suspectGarrison != null)
            {
                int level = GetGarrisonLevelFromUnitKey(suspectKey);
                var sameLevel = candidates.Where(u => u.Level == level).ToList();
                var garrisonPool = sameLevel.Any() ? sameLevel : candidates;
                return garrisonPool[_random.Next(garrisonPool.Count)];
            }

            return candidates[_random.Next(candidates.Count)];
        }

        private static (bool, string) TryMapVariantFix(AutofixState autofixState)
        {
            autofixState.MapVariantOffset++;
            BattleState.AutofixMapVariantOffset = autofixState.MapVariantOffset;

            return (true, $"changing map variant (offset +{autofixState.MapVariantOffset})");
        }


        private static int GetGarrisonLevelFromUnitKey(string unitKey)
        {
            if (string.IsNullOrEmpty(unitKey))
                return 0;

            // Try to extract level from unit key (e.g., "att_garrison_spearmen_level_3" -> level 3)
            var match = System.Text.RegularExpressions.Regex.Match(unitKey, @"level_(\d+)");
            if (match.Success && int.TryParse(match.Groups[1].Value, out int level))
            {
                return level;
            }

            // Alternative pattern for garrison units
            match = System.Text.RegularExpressions.Regex.Match(unitKey, @"garrison.*?(\d+)");
            if (match.Success && int.TryParse(match.Groups[1].Value, out level))
            {
                return level;
            }

            // Default to level 1 if no level can be determined
            return 1;
        }
    }
}

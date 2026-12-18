using System.IO;
using System.Collections.Generic; // Added for List<string>
using System.Text.Json; // Added for JSON serialization
using System.Linq; // Added for Enumerable.Any in legacy state migration

namespace CrusaderWars.twbattle
{
    public static class BattleState
    {
        private static string StateFolder => @".\data\tw_battle";
        private static string StateFile => Path.Combine(StateFolder, "battle_state.txt");
        private static string LogSnippetFile => Path.Combine(StateFolder, "battle_log_snippet.txt");
        public static bool IsSiegeBattle { get; set; }
        public static string? BattleType { get; set; }
        public static bool HasReliefArmy { get; set; }

        /// <summary>Resolved ambush outcome for this battle (None | Player | Ai).</summary>
        public static AmbushSide AmbushSide { get; set; } = AmbushSide.None;
        /// <summary>True once the ambush outcome has been resolved for this battle, so autofix
        /// re-runs of ProcessBattle do not re-roll the result.</summary>
        public static bool AmbushResolved { get; set; }
        /// <summary>Combat side ("attacker" | "defender") of the ambusher, used by the
        /// ambush deployment zone logic. Null when no ambush occurred.</summary>
        public static string? AmbushAmbusherCombatSide { get; set; } = null;
        /// <summary>True once the ambush deployment zones have been applied to battle-file
        /// generation (logging parity with AmbushResolved).</summary>
        public static bool AmbushDeploymentApplied { get; set; }

        // CC-171: terrain types where an ambush is possible (stakeholder rule: forest,
        // taiga, jungle). Values are the LOCALIZED terrain names the CK3 log emits
        // (TOOLTIP:TERRAIN,<name>), matching the case lists in
        // terrain/battle_maps/Rivers&Straits.cs. Non-ASCII names use \u escapes so the
        // file stays encoding-safe.
        public static readonly HashSet<string> AmbushTerrains = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            // forest
            "Forest", "Bosque", "For\u00eat", "Wald", "\u041B\u0435\u0441", "\uC0BC\uB9BC", "\u68EE\u6797",
            // taiga
            "Taiga", "Ta\u00efga", "\u0422\u0430\u0439\u0433\u0430", "\uCE68\uC5FD\uC218\uB9BC", "\u9488\u53F6\u6797",
            // jungle
            "Jungle", "Selva", "Dschungel", "\u0414\u0436\u0443\u043D\u0433\u043B\u0438", "\uBC00\uB9BC", "\u4E1B\u6797",
        };

        /// <summary>CC-171: true when the battle terrain allows an ambush (forest/taiga/jungle).
        /// Unknown or empty terrain never allows one (fails safe: no ambush).</summary>
        public static bool IsAmbushTerrain(string? terrainType) =>
            !string.IsNullOrEmpty(terrainType) && AmbushTerrains.Contains(terrainType);

        /// <summary>CC-171: true when the given combat side is the ambushee (victim) of the
        /// current ambush battle - the side that may bring no siege engines and no
        /// deployables. Always false outside an ambush field battle.</summary>
        public static bool IsAmbusheeSide(string? combatSide) =>
            !IsSiegeBattle && AmbushSide != AmbushSide.None &&
            !string.IsNullOrEmpty(combatSide) &&
            !string.Equals(combatSide, AmbushAmbusherCombatSide, StringComparison.OrdinalIgnoreCase);
        public static string? AutofixDeploymentSizeOverride { get; set; } = null;
        public static bool? AutofixDeploymentRotationOverride { get; set; } = null;
        public static string? AutofixAttackerDirectionOverride { get; set; } = null;
        public static string? OriginalSiegeAttackerDirection { get; set; } = null;
        public static List<string>? SiegeBesiegerOrientations { get; set; } = null;
        public static bool AutofixForceGenericMap { get; set; } = false;
        public static int AutofixMapVariantOffset { get; set; } = 0;
        public static Dictionary<(string originalKey, bool isPlayerAlliance), (string replacementKey, bool isSiege)> ManualUnitReplacements { get; set; } = new Dictionary<(string, bool), (string, bool)>();
        /// <summary>Playthrough tag each replacement was made under, keyed like <see cref="ManualUnitReplacements"/>.
        /// The dictionary key cannot carry the tag, so it lives in this parallel map; it is persisted as
        /// ReplacementEntry.PlaythroughTag and used to sort persistent_settings.json by playthrough.</summary>
        public static Dictionary<(string originalKey, bool isPlayerAlliance), string> ReplacementPlaythroughTags { get; } = new Dictionary<(string, bool), string>();
        /// <summary>True once the Total War game has crashed at least once during the current battle.
        /// Used to gate post-battle popups (e.g. "manual tool settings" report) behind an actual crash.</summary>
        public static bool BattleCrashedAtLeastOnce { get; set; } = false;

        // Serializable classes for JSON persistence
        public class ReplacementEntry
        {
            public string OriginalKey { get; set; } = string.Empty;
            public bool IsPlayerAlliance { get; set; }
            public string ReplacementKey { get; set; } = string.Empty;
            public bool IsSiege { get; set; }
            /// <summary>Playthrough tag the replacement was made under. Empty for entries written by
            /// older versions (they load fine and are treated as untagged).</summary>
            public string PlaythroughTag { get; set; } = string.Empty;
        }

        public class PersistentSettings
        {
            public List<ReplacementEntry> ManualUnitReplacements { get; set; } = new List<ReplacementEntry>();
            public ZoneOverride? DeploymentZoneOverrideAttacker { get; set; }
            public ZoneOverride? DeploymentZoneOverrideDefender { get; set; }
        }

        public class ZoneOverride
        {
            public float X { get; set; }
            public float Y { get; set; }
            public float Width { get; set; }
            public float Height { get; set; }
        }
        public static ZoneOverride? DeploymentZoneOverrideAttacker { get; set; } = null;
        public static ZoneOverride? DeploymentZoneOverrideDefender { get; set; } = null;

        private const string SETTINGS_FILE = @"persistent_settings.json";

        static BattleState()
        {
            // One-time migration: the state folder was previously named 'attila_battle'.
            // Move any existing state files into the new 'tw_battle' folder so an in-progress
            // battle (or saved manual replacements) survives the rename.
            MigrateLegacyStateFolder();

            // Ensure directory exists
            if (!Directory.Exists(StateFolder))
            {
                Program.Logger.Debug($"BattleState: State folder not found at '{StateFolder}'. Creating it.");
                Directory.CreateDirectory(StateFolder);
            }

            // Load persistent settings on startup
            LoadPersistentBattleSettings();
        }

        /// <summary>Moves the legacy 'data\attila_battle' folder contents into 'data\tw_battle'.
        /// No-op when the legacy folder is absent. Existing files in the new folder are kept
        /// (the legacy file is only moved when the destination does not already exist).</summary>
        private static void MigrateLegacyStateFolder()
        {
            const string legacyFolder = @".\data\attila_battle";
            if (!Directory.Exists(legacyFolder)) return;

            try
            {
                Directory.CreateDirectory(StateFolder);
                foreach (var file in Directory.GetFiles(legacyFolder))
                {
                    string dest = Path.Combine(StateFolder, Path.GetFileName(file));
                    if (File.Exists(dest)) continue; // never clobber newer state
                    File.Move(file, dest);
                }
                // Remove the legacy folder if it is now empty.
                if (!Directory.EnumerateFileSystemEntries(legacyFolder).Any())
                    Directory.Delete(legacyFolder);
                Program.Logger.Debug("BattleState: migrated legacy 'attila_battle' state folder to 'tw_battle'.");
            }
            catch (Exception ex)
            {
                // Migration failure must never block startup; the new folder is created below.
                Program.Logger.Debug($"BattleState: legacy state folder migration failed: {ex.Message}");
            }
        }

        public static bool IsBattleInProgress()
        {
            bool battleInProgress = System.IO.File.Exists(StateFile);
            return battleInProgress;
        }

        public static void MarkBattleStarted()
        {
            if (!System.IO.File.Exists(StateFile))
            {
                Program.Logger.Debug($"Marking battle as started. Creating state file: '{StateFile}'");
                System.IO.File.WriteAllText(StateFile, "battle_in_progress");
            }
            else
            {
                Program.Logger.Debug($"Battle already marked as started. State file exists: '{StateFile}'");
            }
        }

        public static void ClearAutofixOverrides()
        {
            Program.Logger.Debug("Clearing autofix deployment overrides.");
            AutofixDeploymentSizeOverride = null;
            AutofixDeploymentRotationOverride = null;
            AutofixAttackerDirectionOverride = null;
            OriginalSiegeAttackerDirection = null;
            SiegeBesiegerOrientations = null;
            AutofixForceGenericMap = false;
            AutofixMapVariantOffset = 0;
            // Note: Not clearing ManualUnitReplacements or DeploymentZoneOverrides as they are persistent.
        }

        public static void ClearBattleState()
        {
            Program.Logger.Debug("Clearing battle state...");
            IsSiegeBattle = false;
            BattleType = null;
            HasReliefArmy = false;

            AmbushSide = AmbushSide.None;
            AmbushResolved = false;
            AmbushAmbusherCombatSide = null;
            AmbushDeploymentApplied = false;
            BattleCrashedAtLeastOnce = false; // Reset crash flag for the next battle
            ClearAutofixOverrides(); // Reset autofix overrides
            if (System.IO.File.Exists(StateFile))
            {
                Program.Logger.Debug($"Deleting battle state file: '{StateFile}'");
                System.IO.File.Delete(StateFile);
            }
            if (System.IO.File.Exists(LogSnippetFile))
            {
                string backupLogSnippetFile = LogSnippetFile + ".bak";
                Program.Logger.Debug($"Backing up battle log snippet to: '{backupLogSnippetFile}'");
                System.IO.File.Copy(LogSnippetFile, backupLogSnippetFile, true);
                Program.Logger.Debug($"Deleting battle log snippet file: '{LogSnippetFile}'");
                System.IO.File.Delete(LogSnippetFile);
            }
            // Culture-mapping overrides are battle-scoped: drop them so a later battle
            // re-prompts for the same unmapped culture instead of silently reusing them.
            CrusaderWars.unit_mapper.CultureMappingOverrideStore.Clear();
            CrusaderWars.unit_mapper.CultureMappingService.ClearFailures();
            Program.Logger.Debug("Battle state cleared.");
        }

        public static void SaveLogSnippet(string logContent)
        {
            Program.Logger.Debug($"Saving battle log snippet to: '{LogSnippetFile}'");
            System.IO.File.WriteAllText(LogSnippetFile, logContent);
            Program.Logger.Debug($"Saved battle log snippet.");
        }

        public static string? LoadLogSnippet()
        {
            if (System.IO.File.Exists(LogSnippetFile))
            {
                Program.Logger.Debug($"Loading battle log snippet from: '{LogSnippetFile}'");
                string content = System.IO.File.ReadAllText(LogSnippetFile);
                Program.Logger.Debug("Successfully loaded battle log snippet.");
                return content;
            }
            else
            {
                Program.Logger.Debug($"Battle log snippet not found at: '{LogSnippetFile}'");
                return null;
            }
        }

        // Methods for handling persistent battle settings
        public static void SavePersistentBattleSettings()
        {
            try
            {
                // Stamp each entry with the playthrough it was made under and sort by tag so
                // persistent_settings.json groups replacements per playthrough (stable, readable).
                string currentTag = CrusaderWars.unit_mapper.UnitMappers_BETA.ActivePlaythroughTag ?? string.Empty;
                var serializableReplacements = ManualUnitReplacements.Select(kvp => new ReplacementEntry
                {
                    OriginalKey = kvp.Key.originalKey,
                    IsPlayerAlliance = kvp.Key.isPlayerAlliance,
                    ReplacementKey = kvp.Value.replacementKey,
                    IsSiege = kvp.Value.isSiege,
                    PlaythroughTag = ReplacementPlaythroughTags.TryGetValue(kvp.Key, out var tag) ? tag : currentTag
                })
                .OrderBy(e => e.PlaythroughTag, StringComparer.OrdinalIgnoreCase)
                .ThenBy(e => e.OriginalKey, StringComparer.OrdinalIgnoreCase)
                .ThenBy(e => e.IsPlayerAlliance)
                .ToList();

                var settings = new PersistentSettings
                {
                    ManualUnitReplacements = serializableReplacements,
                    DeploymentZoneOverrideAttacker = DeploymentZoneOverrideAttacker,
                    DeploymentZoneOverrideDefender = DeploymentZoneOverrideDefender
                };

                var options = new JsonSerializerOptions { WriteIndented = true };
                string jsonString = JsonSerializer.Serialize(settings, options);
                string settingsFilePath = Path.Combine(StateFolder, SETTINGS_FILE);
                File.WriteAllText(settingsFilePath, jsonString);
                Program.Logger.Debug($"Saved persistent battle settings to: '{settingsFilePath}'");
            }
            catch (Exception ex)
            {
                Program.Logger.Debug($"Error saving persistent battle settings: {ex.Message}");
            }
        }

        public static void LoadPersistentBattleSettings()
        {
            try
            {
                string settingsFilePath = Path.Combine(StateFolder, SETTINGS_FILE);
                if (File.Exists(settingsFilePath))
                {
                    string jsonString = File.ReadAllText(settingsFilePath);
                    var settings = JsonSerializer.Deserialize<PersistentSettings>(jsonString);

                    if (settings != null)
                    {
                        ManualUnitReplacements.Clear();
                        ReplacementPlaythroughTags.Clear();
                        if (settings.ManualUnitReplacements != null)
                        {
                            foreach (var entry in settings.ManualUnitReplacements)
                            {
                                var key = (entry.OriginalKey, entry.IsPlayerAlliance);
                                var value = (entry.ReplacementKey, entry.IsSiege);
                                ManualUnitReplacements[key] = value;
                                ReplacementPlaythroughTags[key] = entry.PlaythroughTag ?? string.Empty;
                            }
                        }

                        DeploymentZoneOverrideAttacker = settings.DeploymentZoneOverrideAttacker;
                        DeploymentZoneOverrideDefender = settings.DeploymentZoneOverrideDefender;

                        Program.Logger.Debug($"Loaded persistent battle settings from: '{settingsFilePath}'");
                    }
                }
            }
            catch (Exception ex)
            {
                Program.Logger.Debug($"Error loading persistent battle settings: {ex.Message}");
                ManualUnitReplacements.Clear();
                ReplacementPlaythroughTags.Clear();
                DeploymentZoneOverrideAttacker = null;
                DeploymentZoneOverrideDefender = null;
            }
        }

        public static void ClearManualUnitReplacements()
        {
            ManualUnitReplacements.Clear();
            ReplacementPlaythroughTags.Clear();
            SavePersistentBattleSettings();
            Program.Logger.Debug("Cleared manual unit replacements and saved settings.");
        }

        public static void ClearDeploymentZoneOverrides()
        {
            DeploymentZoneOverrideAttacker = null;
            DeploymentZoneOverrideDefender = null;
            SavePersistentBattleSettings();
            Program.Logger.Debug("Cleared deployment zone overrides and saved settings.");
        }
    }
}

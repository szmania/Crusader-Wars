using System;
using System.IO;
using CrusaderWars.Properties;

namespace CrusaderWars.games
{
    public class AttilaGameService : GameService
    {
        /// <summary>
        /// True when the configured Attila executable is the community Attila Enhanced
        /// Edition build (ATTILA_EE.exe). The edition is detected purely from the file
        /// name of the shared VAR_attila_path setting — both editions use the same
        /// install folder, data folder and Steam App ID.
        /// </summary>
        public static bool IsAttilaEnhancedEdition =>
            Path.GetFileName(Settings.Default.VAR_attila_path).Equals("ATTILA_EE.exe", StringComparison.OrdinalIgnoreCase);

        public override string GetProcessName() => IsAttilaEnhancedEdition ? "ATTILA_EE" : "Attila";
        public override string GetExecutableName() => IsAttilaEnhancedEdition ? "ATTILA_EE.exe" : "Attila.exe";
        public override string GetGameType() => "attila";

        public override string GetBattleFilesPath() => Path.Combine(Path.GetDirectoryName(GetGamePath())!, "data\\attila_battle_files");
        public override string GetScriptPath() => Path.Combine(Path.GetDirectoryName(GetGamePath())!, "data\\attila_battle_files\\script\\tut_tutorial_battle");
        public override string GetBattleTemplatePath() => Path.Combine(Path.GetDirectoryName(GetGamePath())!, "data\\attila_battle_files\\script");

        public override string GetLogPath()
        {
            string attilaPath = Settings.Default.VAR_attila_path;
            if (string.IsNullOrEmpty(attilaPath))
                return string.Empty;

            // Get the base directory (where the executable is located)
            string exeDirectory = Path.GetDirectoryName(attilaPath);
            if (string.IsNullOrEmpty(exeDirectory))
                return string.Empty;

            // Check if data folder exists at the executable directory level
            string dataPath = Path.Combine(exeDirectory, "data");
            if (!Directory.Exists(dataPath))
            {
                // For Attila EE, data folder is one level up from executable
                string parentDirectory = Path.GetDirectoryName(exeDirectory);
                if (!string.IsNullOrEmpty(parentDirectory))
                {
                    dataPath = Path.Combine(parentDirectory, "data");
                }
            }

            return Path.Combine(dataPath, "BattleResults_log.txt");
        }

        public override string GetModDataPath()
        {
            string attilaPath = Settings.Default.VAR_attila_path;
            if (string.IsNullOrEmpty(attilaPath))
                return string.Empty;

            // Get the base directory (where the executable is located)
            string exeDirectory = Path.GetDirectoryName(attilaPath);
            if (string.IsNullOrEmpty(exeDirectory))
                return string.Empty;

            // Check if data folder exists at the executable directory level
            string dataPath = Path.Combine(exeDirectory, "data");
            if (!Directory.Exists(dataPath))
            {
                // For Attila EE, data folder is one level up from executable
                string parentDirectory = Path.GetDirectoryName(exeDirectory);
                if (!string.IsNullOrEmpty(parentDirectory))
                {
                    dataPath = Path.Combine(parentDirectory, "data");
                }
            }

            return dataPath;
        }
        public override string GetWorkshopPath()
        {
            // Steam App ID for Attila is 325610
            string steamAppsPath = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
                "Steam", "steamapps");

            if (!Directory.Exists(steamAppsPath))
            {
                // Try alternate Steam library locations
                string attilaPath = Settings.Default.VAR_attila_path;
                if (!string.IsNullOrEmpty(attilaPath))
                {
                    // Walk up from the game directory to find steamapps
                    string? dir = Path.GetDirectoryName(attilaPath);
                    while (dir != null)
                    {
                        string potentialSteamApps = Path.Combine(dir, "steamapps");
                        if (Directory.Exists(potentialSteamApps))
                        {
                            steamAppsPath = potentialSteamApps;
                            break;
                        }
                        dir = Path.GetDirectoryName(dir);
                    }
                }
            }

            return Path.Combine(steamAppsPath, "workshop", "content", "325610");
        }

        public override string GetModActivationFileName() => "used_mods_cc.txt";

        public override string GetSteamAppId() => "325610";

        public override string GetShortcutArguments() => IsAttilaEnhancedEdition ? "--no-launcher --mod-list used_mods_cc.txt" : "used_mods_cc.txt";

        public override string GetShortcutName() => IsAttilaEnhancedEdition ? "CC Attila EE.lnk" : "CC Attila.lnk";

        public override string GetLinuxShortcutName() => IsAttilaEnhancedEdition ? "Attila EE CC.lnk" : "Attila CC.lnk";

        public override string GetDisplayName() => IsAttilaEnhancedEdition ? "Total War: Attila Enhanced Edition" : "Total War: Attila";

        public override string GetGamePath() => client.ModOptions.GetGamePath("attila");

    }
}

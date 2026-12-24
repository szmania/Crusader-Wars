using System;
using System.IO;
using CrusaderWars.Properties;

namespace CrusaderWars.games
{
    public class AttilaEEGameService : GameService
    {
        public override string GetProcessName() => "ATTILA_EE";
        public override string GetExecutableName() => "ATTILA_EE.exe";
        public override string GetGameType() => "attila_ee";

        public override string GetBattleFilesPath() => Path.Combine(Path.GetDirectoryName(GetGamePath())!, "data\\attila_battle_files");
        public override string GetScriptPath() => Path.Combine(Path.GetDirectoryName(GetGamePath())!, "data\\attila_battle_files\\script\\tut_tutorial_battle");
        public override string GetBattleTemplatePath() => Path.Combine(Path.GetDirectoryName(GetGamePath())!, "data\\attila_battle_files\\script");

        public override string GetLogPath()
        {
            string attilaEePath = Settings.Default.VAR_attila_ee_path;
            if (string.IsNullOrEmpty(attilaEePath) || !attilaEePath.Contains("ATTILA_EE.exe"))
                return string.Empty;

            return attilaEePath.Substring(0, attilaEePath.IndexOf("ATTILA_EE.exe")) + "data\\BattleResults_log.txt";
        }

        public override string GetModDataPath()
        {
            string attilaEePath = Settings.Default.VAR_attila_ee_path;
            if (string.IsNullOrEmpty(attilaEePath))
                return string.Empty;

            return attilaEePath.Replace(@"\ATTILA_EE.exe", @"\data");
        }

        public override string GetWorkshopPath()
        {
            // Steam App ID for Attila (and its Enhanced Edition drop-in) is 325610
            string steamAppsPath = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
                "Steam", "steamapps");

            if (!Directory.Exists(steamAppsPath))
            {
                string attilaEePath = Settings.Default.VAR_attila_ee_path;
                if (!string.IsNullOrEmpty(attilaEePath))
                {
                    string? dir = Path.GetDirectoryName(attilaEePath);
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

        public override string GetShortcutArguments() => "--no-launcher --mod-list used_mods_cc.txt";

        public override string GetGamePath() => client.ModOptions.GetGamePath("attila_ee");
    }
}

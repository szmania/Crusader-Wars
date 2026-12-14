namespace CrusaderWars.client.MacSetup.Models
{
    public class MacSetupConfig
    {
        public string WinePrefix { get; set; } = "~/.crusader-conflicts-net-pfx";
        public string? AttilaPath { get; set; }
        public string? SteamPath { get; set; }
        public string? WorkshopModsPath { get; set; }
        public string? CrusaderConflictsPath { get; set; }
        public WineDistribution WineDist { get; set; }
        public bool SetupCompleted { get; set; }

        /// <summary>
        /// True if the application is running under CrossOver (as opposed to native macOS or plain Wine).
        /// Populated from IMacEnvironmentDetector.IsRunningUnderCrossOver().
        /// </summary>
        public bool IsCrossOver { get; set; }

        /// <summary>
        /// The CrossOver bottle path (CX_BOTTLE env var, WINEPREFIX fallback) if running under CrossOver, otherwise null.
        /// Populated from IMacEnvironmentDetector.GetCrossOverBottle().
        /// </summary>
        public string? CrossOverBottle { get; set; }
    }
}

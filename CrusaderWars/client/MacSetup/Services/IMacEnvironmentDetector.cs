using CrusaderWars.client.MacSetup.Models;

namespace CrusaderWars.client.MacSetup.Services
{
    public interface IMacEnvironmentDetector
    {
        bool IsRunningOnMac();

        /// <summary>
        /// Returns true if the application is running under CrossOver (as opposed to native macOS or plain Wine).
        /// Checks for the CX_BOTTLE environment variable (set by CrossOver inside bottles),
        /// the presence of /Applications/CrossOver.app, or a WINEPREFIX pointing into a CrossOver bottle.
        /// </summary>
        bool IsRunningUnderCrossOver();

        /// <summary>
        /// Returns true if the application is running on native macOS (not under Wine/CrossOver).
        /// This is true when RuntimeInformation.IsOSPlatform(OSPlatform.OSX) returns true.
        /// </summary>
        bool IsRunningOnNativeMac();

        /// <summary>
        /// Returns the CrossOver bottle path if running under CrossOver, otherwise null.
        /// Primary source is the CX_BOTTLE environment variable (CrossOver's analog of Proton's
        /// STEAM_COMPAT_DATA_PATH); falls back to WINEPREFIX when it points into a CrossOver bottle.
        /// </summary>
        string? GetCrossOverBottle();

        string? GetWineVersion();
        string? GetHomeDirectory();
        string? GetSteamPath();
        WineDistribution GetWineDistribution();
    }
}

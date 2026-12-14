using CrusaderWars.client.MacSetup.Models;
using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;

namespace CrusaderWars.client.MacSetup.Services
{
    public class MacEnvironmentDetector : IMacEnvironmentDetector
    {
        public bool IsRunningOnMac()
        {
            // Priority 1: User-forced override via CC_MAC environment variable.
            // Critical because under Wine/CrossOver the app sees itself as Windows;
            // this is the primary in-Wine trigger (same role as CC_LINUX).
            if (Environment.GetEnvironmentVariable("CC_MAC") == "true")
            {
                return true;
            }

            // Priority 2: Native macOS detection via .NET runtime
            if (RuntimeInformation.IsOSPlatform(OSPlatform.OSX))
            {
                return true;
            }

            // Priority 3: Wine fallback — check if wine is available AND the host is macOS.
            // In-Wine case: OS reports Windows but the host kernel is Darwin.
            try
            {
                Process process = new Process();
                process.StartInfo.FileName = "wine";
                process.StartInfo.Arguments = "--version";
                process.StartInfo.UseShellExecute = false;
                process.StartInfo.RedirectStandardOutput = true;
                process.StartInfo.RedirectStandardError = true;
                process.StartInfo.CreateNoWindow = true;
                process.Start();
                process.WaitForExit(3000);

                if (process.ExitCode == 0 && IsDarwinHost())
                {
                    return true;
                }
            }
            catch (Exception)
            {
                // wine not available — not macOS
            }

            return false;
        }

        /// <summary>
        /// Returns true if the application is running under CrossOver.
        /// Detection chain (mirrors Proton detection):
        /// 1. CX_BOTTLE env var — CrossOver sets CX_* variables inside bottles,
        ///    exactly analogous to Proton's STEAM_COMPAT_* variables.
        /// 2. /Applications/CrossOver.app exists (host-side install).
        /// 3. WINEPREFIX points under ~/Library/Application Support/CrossOver/Bottles/.
        /// </summary>
        public bool IsRunningUnderCrossOver()
        {
            // 1. CrossOver environment variables (primary in-bottle signal)
            if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("CX_BOTTLE")))
            {
                return true;
            }

            // 2. CrossOver app installed on the host
            try
            {
                string? home = GetHomeDirectory();
                if (!string.IsNullOrEmpty(home))
                {
                    // When running under Wine, /Applications maps to the host path via the
                    // z: drive; the direct host path check works for native macOS.
                    string crossoverApp = "/Applications/CrossOver.app";
                    if (Directory.Exists(crossoverApp))
                    {
                        return true;
                    }

                    // 3. WINEPREFIX inside a CrossOver bottle
                    string? winePrefix = Environment.GetEnvironmentVariable("WINEPREFIX");
                    if (!string.IsNullOrEmpty(winePrefix) &&
                        winePrefix.Replace("\\", "/").Contains("Library/Application Support/CrossOver/Bottles", StringComparison.OrdinalIgnoreCase))
                    {
                        return true;
                    }
                }
            }
            catch (Exception)
            {
                // Path probing failed — fall through
            }

            return false;
        }

        /// <summary>
        /// Returns true if the application is running on native macOS (not under Wine/CrossOver).
        /// </summary>
        public bool IsRunningOnNativeMac()
        {
            return RuntimeInformation.IsOSPlatform(OSPlatform.OSX);
        }

        /// <summary>
        /// Returns the CrossOver bottle path if running under CrossOver, otherwise null.
        /// Primary: CX_BOTTLE env var. Fallback: WINEPREFIX when it points into a CrossOver bottle.
        /// </summary>
        public string? GetCrossOverBottle()
        {
            if (!IsRunningUnderCrossOver()) return null;

            string? bottle = Environment.GetEnvironmentVariable("CX_BOTTLE");
            if (!string.IsNullOrEmpty(bottle)) return bottle;

            string? winePrefix = Environment.GetEnvironmentVariable("WINEPREFIX");
            if (!string.IsNullOrEmpty(winePrefix) &&
                winePrefix.Replace("\\", "/").Contains("Library/Application Support/CrossOver/Bottles", StringComparison.OrdinalIgnoreCase))
            {
                return winePrefix;
            }

            return null;
        }

        /// <summary>
        /// Checks whether the host kernel is Darwin (macOS) by running 'uname -s'.
        /// Used as the in-Wine detection fallback: the OS API reports Windows under Wine,
        /// but uname reports the real host kernel.
        /// </summary>
        private bool IsDarwinHost()
        {
            try
            {
                Process process = new Process();
                process.StartInfo.FileName = "uname";
                process.StartInfo.Arguments = "-s";
                process.StartInfo.UseShellExecute = false;
                process.StartInfo.RedirectStandardOutput = true;
                process.StartInfo.CreateNoWindow = true;
                process.Start();
                string output = process.StandardOutput.ReadToEnd().Trim();
                process.WaitForExit(3000);
                return output == "Darwin";
            }
            catch (Exception)
            {
                // uname not available — assume not macOS
                return false;
            }
        }

        public string? GetWineVersion()
        {
            if (!IsRunningOnMac()) return null;

            try
            {
                Process process = new Process();
                process.StartInfo.FileName = ResolveWineBinary();
                process.StartInfo.Arguments = "--version";
                process.StartInfo.UseShellExecute = false;
                process.StartInfo.RedirectStandardOutput = true;
                process.StartInfo.CreateNoWindow = true;
                process.Start();
                string output = process.StandardOutput.ReadToEnd();
                process.WaitForExit();
                return output.Trim();
            }
            catch (Exception ex)
            {
                Program.Logger.Debug($"Could not get wine version: {ex.Message}");
                return null;
            }
        }

        public string? GetHomeDirectory()
        {
            if (!IsRunningOnMac()) return null;
            return Environment.GetEnvironmentVariable("HOME");
        }

        public string? GetSteamPath()
        {
            if (!IsRunningOnMac()) return null;

            string? home = GetHomeDirectory();
            if (string.IsNullOrEmpty(home)) return null;

            // Steam path on macOS
            string steamPath = Path.Combine(home, "Library", "Application Support", "Steam");
            if (Directory.Exists(steamPath))
            {
                return steamPath;
            }

            return null;
        }

        /// <summary>
        /// Detects which Wine distribution is in use on macOS.
        /// CrossOver: CX_BOTTLE set, /Applications/CrossOver.app exists, or WINEPREFIX in a bottle.
        /// Homebrew: /opt/homebrew/bin/wine (Apple Silicon) or /usr/local/bin/wine (Intel).
        /// WineHQ: /Applications/Wine Stable.app (or Devel/Staging) present.
        /// Unknown: wine resolvable on PATH only.
        /// </summary>
        public WineDistribution GetWineDistribution()
        {
            if (!IsRunningOnMac()) return WineDistribution.Unknown;

            if (IsRunningUnderCrossOver()) return WineDistribution.CrossOver;

            try
            {
                if (File.Exists("/opt/homebrew/bin/wine") || File.Exists("/usr/local/bin/wine"))
                {
                    return WineDistribution.Homebrew;
                }

                if (Directory.Exists("/Applications/Wine Stable.app") ||
                    Directory.Exists("/Applications/Wine Devel.app") ||
                    Directory.Exists("/Applications/Wine Staging.app"))
                {
                    return WineDistribution.WineHQ;
                }
            }
            catch (Exception)
            {
                // Path probing failed — fall through to Unknown
            }

            return WineDistribution.Unknown;
        }

        /// <summary>
        /// Resolves the wine binary path by distribution:
        /// CrossOver bundled wine → Homebrew → PATH (plain "wine").
        /// </summary>
        public string ResolveWineBinary()
        {
            if (GetWineDistribution() == WineDistribution.CrossOver)
            {
                string crossoverWine = "/Applications/CrossOver.app/Contents/SharedSupport/CrossOver/bin/wine";
                if (File.Exists(crossoverWine)) return crossoverWine;
            }

            if (File.Exists("/opt/homebrew/bin/wine")) return "/opt/homebrew/bin/wine";
            if (File.Exists("/usr/local/bin/wine")) return "/usr/local/bin/wine";

            return "wine"; // PATH fallback
        }
    }
}

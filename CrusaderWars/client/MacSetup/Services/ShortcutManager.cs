using System;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;

namespace CrusaderWars.client.MacSetup.Services
{
    public class ShortcutManager : IShortcutManager
    {
        private readonly IWineManager _wineManager;
        private readonly IMacEnvironmentDetector _macEnv;

        public ShortcutManager(IWineManager wineManager, IMacEnvironmentDetector macEnv)
        {
            _wineManager = wineManager;
            _macEnv = macEnv;
        }

        public async Task<bool> CreateAttilaLauncherShortcut(string attilaPath, string outputPath)
        {
            Program.Logger.Debug("Skipping legacy shortcut creation. The new method uses start-mac.command with Steam.");
            // This function is now obsolete as we are instructing the user to add
            // start-mac.command to Steam directly.
            // We will return true to not break the wizard flow.
            return await Task.FromResult(true);
        }

        public async Task<bool> CreateShortcut(string shortcutPath, string targetPath, string workingDirectory, string arguments, string description)
        {
            Program.Logger.Debug("Skipping legacy shortcut creation. The new method uses start-mac.command with Steam.");
            return await Task.FromResult(true);
        }

        private async Task<bool> ExecuteBashCommand(string command)
        {
            var process = new Process
            {
                StartInfo = new ProcessStartInfo
                {
                    FileName = "/bin/bash",
                    Arguments = $"-c \"{command}\"",
                    UseShellExecute = false,
                    CreateNoWindow = true,
                }
            };
            process.Start();
            await process.WaitForExitAsync();
            return process.ExitCode == 0;
        }
    }
}

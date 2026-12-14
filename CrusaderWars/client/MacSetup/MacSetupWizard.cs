using System;
using System.ComponentModel;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using System.Xml;
using CrusaderWars.client.MacSetup.Models;
using CrusaderWars.client.MacSetup.Services;
using CrusaderWars.client.MacSetup.Steps;
  using CrusaderWars.client;

namespace CrusaderWars.client.MacSetup
{
    public partial class MacSetupWizard : Form
    {
        private readonly IMacEnvironmentDetector _macEnvDetector;
        private readonly IWineManager _wineManager;
        private readonly ISteamManager _steamManager;
        private readonly ISymlinkManager _symlinkManager;
        private readonly IShortcutManager _shortcutManager;
        private readonly DetectionStepControl _detectionStep;
        private readonly WinePrefixStepControl _winePrefixStep;
        private readonly DotNetInstallStepControl _dotNetInstallStep;
        private readonly ModSymlinkStepControl _modSymlinkStep;
        private readonly ShortcutCreationStepControl _shortcutCreationStep;
        private readonly SteamConfigStepControl _steamConfigStep;
        private readonly CompletionStepControl _completionStep;
        private readonly MacSetupConfig _config;
        private bool _wizardComplete = false;
        private int _currentStep = 0;

        public MacSetupWizard()
        {
            InitializeComponent();
            _config = new MacSetupConfig();
            _macEnvDetector = new MacEnvironmentDetector();
            _wineManager = new WineManager(_macEnvDetector);
            _steamManager = new SteamManager(_macEnvDetector);
            _symlinkManager = new SymlinkManager();
            _shortcutManager = new ShortcutManager(_wineManager, _macEnvDetector);
            _detectionStep = new DetectionStepControl();
            _winePrefixStep = new WinePrefixStepControl();
            _dotNetInstallStep = new DotNetInstallStepControl();
            _modSymlinkStep = new ModSymlinkStepControl();
            _shortcutCreationStep = new ShortcutCreationStepControl();
            _steamConfigStep = new SteamConfigStepControl();
            _completionStep = new CompletionStepControl();
        }

        private void MacSetupWizard_Load(object sender, EventArgs e)
        {
            StartWizard();
        }

        public async void StartWizard()
        {
            _detectionStep.Visible = true;
            _winePrefixStep.Visible = false;
            _dotNetInstallStep.Visible = false;
            _modSymlinkStep.Visible = false;
            _shortcutCreationStep.Visible = false;
            _steamConfigStep.Visible = false;
            _completionStep.Visible = false;
            progressBar.Value = 0;
            lblStatus.Text = "Starting macOS Setup Wizard...";
            _currentStep = 0;
            
            if (!await RunDetectionStep())
            {
                btnNext.Enabled = false;
                btnBack.Enabled = false;
                return;
            }
        }

        private async Task<bool> RunDetectionStep()
        {
            lblStatus.Text = "Step 1: Detecting macOS environment...";
            progressBar.Value = 5;

            // Is macOS?
            bool isMac = _macEnvDetector.IsRunningOnMac();
            bool isCrossOver = _macEnvDetector.IsRunningUnderCrossOver();

            // Determine macOS display string based on environment type
            string macDisplay;
            if (!isMac)
            {
                macDisplay = "Not Detected (Windows mode)";
            }
            else if (isCrossOver)
            {
                macDisplay = "Detected (CrossOver)";
            }
            else
            {
                macDisplay = "Detected (Wine)";
            }

            _detectionStep.SetDetectionResult("macOS", macDisplay, isMac);
            await Task.Delay(200);
            if (!isMac)
            {
                lblStatus.Text = "Error: Not running on macOS. This wizard is for macOS users.";
                MessageBox.Show("macOS was not detected on this system.\n\n" +
                                "The Mac Setup Wizard configures Crusader Conflicts for macOS (Wine/CrossOver) and cannot run on Windows or Linux.\n\n" +
                                "For testing on a non-macOS development machine, set the environment variable CC_MAC=true before launching the application.",
                                "macOS Not Detected", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }
            progressBar.Value = 10;

            // CrossOver bottle detection
            string? crossOverBottle = _macEnvDetector.GetCrossOverBottle();
            string crossOverDisplay = isCrossOver && !string.IsNullOrEmpty(crossOverBottle)
                ? $"Detected ({crossOverBottle})"
                : (isCrossOver ? "Detected (bottle unknown)" : "Not Detected");
            _detectionStep.SetDetectionResult("CrossOver", crossOverDisplay, isCrossOver);
            await Task.Delay(200);
            progressBar.Value = 12;

            // Wine version
            string? wineVersion = _macEnvDetector.GetWineVersion() ?? "Not Found";
            bool wineFound = wineVersion != "Not Found";
            _detectionStep.SetDetectionResult("Wine", wineVersion, wineFound);
            await Task.Delay(200);
            progressBar.Value = 15;

            // Wine Distribution
            var wineDist = _macEnvDetector.GetWineDistribution();
            _detectionStep.SetDetectionResult("Wine Distribution", wineDist.ToString(), wineDist != WineDistribution.Unknown);
            await Task.Delay(200);
            progressBar.Value = 20;

            // Steam Path
            string? steamPath = _steamManager.GetSteamPath() ?? "Not Found";
            bool steamFound = steamPath != "Not Found";
            _detectionStep.SetDetectionResult("Steam", steamPath, steamFound);
            await Task.Delay(200);
            progressBar.Value = 25;

            // Attila Path
            string? attilaPath = _steamManager.GetAttilaPath() ?? "Not Found";
            bool attilaFound = attilaPath != "Not Found";
            _detectionStep.SetDetectionResult("Attila", attilaPath, attilaFound);
            progressBar.Value = 30;

            // Populate MacSetupConfig with detection results
            _config.IsCrossOver = isCrossOver;
            _config.CrossOverBottle = crossOverBottle;

            if (!wineFound && !isCrossOver)
            {
                lblStatus.Text = "Error: Wine was not found and not running under CrossOver. Cannot proceed.";
                return false;
            }

            if (!steamFound || !attilaFound)
            {
                lblStatus.Text = "Warning: Steam/Attila not found. Manual path configuration will be required in the main launcher.";
            }
            else
            {
                lblStatus.Text = "Environment detection complete.";
            }

            return true;
        }

        private async Task<bool> RunWinePrefixStep()
        {
            lblStatus.Text = "Step 2: Configuring Wine Prefix...";
            _detectionStep.Visible = false;
            _winePrefixStep.Visible = true;
            progressBar.Value = 35;

            // If running under CrossOver with a known bottle, reuse it
            if (_config.IsCrossOver && !string.IsNullOrEmpty(_config.CrossOverBottle))
            {
                string crossOverBottle = _config.CrossOverBottle!;
                _winePrefixStep.SetStatus($"Using existing CrossOver bottle: {crossOverBottle}", true);
                Program.Logger.Debug($"Reusing existing CrossOver bottle at {crossOverBottle}");

                // Verify the bottle directory exists
                if (System.IO.Directory.Exists(crossOverBottle))
                {
                    _config.WinePrefix = crossOverBottle;
                    progressBar.Value = 40;
                    lblStatus.Text = "CrossOver bottle detected and will be used.";
                    return true;
                }
                else
                {
                    Program.Logger.Debug($"CrossOver bottle path {crossOverBottle} does not exist on disk. Falling back to creating dedicated prefix.");
                    _winePrefixStep.SetStatus($"CrossOver bottle path not found: {crossOverBottle}. Creating dedicated prefix instead.", true);
                }
            }

            // Create dedicated prefix (either native macOS/Wine or CrossOver without known bottle)
            string prefixPath = _config.WinePrefix;
            _winePrefixStep.SetStatus($"Creating Wine prefix at {prefixPath}...", true);
            bool success = await _wineManager.CreatePrefix(prefixPath);

            if (success)
            {
                _winePrefixStep.SetStatus($"Wine prefix created successfully at {prefixPath}.", true);
                progressBar.Value = 40;
                lblStatus.Text = "Wine prefix step complete.";
                return true;
            }
            else
            {
                _winePrefixStep.SetStatus("Failed to create Wine prefix. See logs for details.", false);
                lblStatus.Text = "Error: Could not create Wine prefix.";
                return false;
            }
        }

        private async Task RunDotNetInstallStep()
        {
            lblStatus.Text = "Step 3: Checking .NET Framework...";
            _winePrefixStep.Visible = false;
            _dotNetInstallStep.Visible = true;
            progressBar.Value = 45;

            string prefixPath = _config.WinePrefix;

            // Pre-check: See if .NET is already installed in the prefix
            _dotNetInstallStep.UpdateStatus("Checking if .NET is already installed...");
            bool dotNetAlreadyInstalled = await CheckDotNetInstalled(prefixPath);

            if (dotNetAlreadyInstalled)
            {
                _dotNetInstallStep.UpdateStatus(".NET Framework is already installed in the prefix. Skipping installation.");
                _dotNetInstallStep.SetSuccess();
                progressBar.Value = 60;
                lblStatus.Text = ".NET already installed — skipping.";
                return;
            }

            // .NET not found — proceed with installation
            lblStatus.Text = "Step 3: Installing .NET Framework...";
            _dotNetInstallStep.UpdateStatus(".NET not detected. Installing .NET 4.7.2 via winetricks (this may take several minutes)...");

            var progress = new Progress<string>(status =>
            {
                _dotNetInstallStep.UpdateStatus(status);
            });

            bool success = await _wineManager.InstallDotNet472(prefixPath, progress);

            if (success)
            {
                _dotNetInstallStep.UpdateStatus(".NET 4.7.2 installed successfully.");
                _dotNetInstallStep.SetSuccess();
                progressBar.Value = 60;
                lblStatus.Text = ".NET installation complete.";
            }
            else
            {
                _dotNetInstallStep.UpdateStatus("Failed to install .NET 4.7.2. See logs for details.");
                _dotNetInstallStep.SetError();
                lblStatus.Text = "Error: .NET installation failed.";
                btnNext.Enabled = false;
            }
        }

        private async Task<bool> CheckDotNetInstalled(string prefixPath)
        {
            try
            {
                string? home = _macEnvDetector.GetHomeDirectory();
                if (string.IsNullOrEmpty(home)) return false;

                string fullPrefixPath = prefixPath.Replace("~", home);

                // Strategy 1: Check for .NET Framework directories in drive_c
                string driveC = System.IO.Path.Combine(fullPrefixPath, "drive_c");
                if (System.IO.Directory.Exists(driveC))
                {
                    // Check for Microsoft.NET directory
                    string dotNetFrameworkDir = System.IO.Path.Combine(driveC, "windows", "Microsoft.NET", "Framework");
                    if (System.IO.Directory.Exists(dotNetFrameworkDir))
                    {
                        // Look for v4.0.* directories (indicating .NET 4.x is installed)
                        var dirs = System.IO.Directory.GetDirectories(dotNetFrameworkDir, "v4.0.*");
                        if (dirs.Length > 0)
                        {
                            Program.Logger.Debug($".NET Framework detected via directory check: {dirs[0]}");
                            return true;
                        }
                    }

                    // Check for mscoree.dll in system32 (core .NET runtime DLL)
                    string mscoreePath = System.IO.Path.Combine(driveC, "windows", "system32", "mscoree.dll");
                    if (System.IO.File.Exists(mscoreePath))
                    {
                        Program.Logger.Debug(".NET Framework detected via mscoree.dll presence.");
                        return true;
                    }

                    // Check for .NET assemblies in the GAC or assembly directory
                    string assemblyDir = System.IO.Path.Combine(driveC, "windows", "assembly");
                    if (System.IO.Directory.Exists(assemblyDir))
                    {
                        // Check for any System.* DLLs that indicate .NET is present
                        string gacDir = System.IO.Path.Combine(driveC, "windows", "Microsoft.NET", "assembly", "GAC_MSIL");
                        if (System.IO.Directory.Exists(gacDir))
                        {
                            Program.Logger.Debug(".NET Framework detected via GAC directory presence.");
                            return true;
                        }
                    }
                }

                // Strategy 2: Try wine reg query to check for .NET registry keys
                try
                {
                    var process = new System.Diagnostics.Process
                    {
                        StartInfo = new System.Diagnostics.ProcessStartInfo
                        {
                            FileName = "/bin/bash",
                            Arguments = $"-c \"WINEPREFIX='{fullPrefixPath}' wine reg query 'HKLM\\\\Software\\\\Microsoft\\\\NET Framework Setup\\\\NDP\\\\v4\\\\Full' 2>/dev/null\"",
                            RedirectStandardOutput = true,
                            RedirectStandardError = true,
                            UseShellExecute = false,
                            CreateNoWindow = true,
                        }
                    };
                    process.Start();
                    string output = await process.StandardOutput.ReadToEndAsync();
                    await process.WaitForExitAsync();

                    if (!string.IsNullOrWhiteSpace(output) && output.Contains("Install") && output.Contains("REG_DWORD"))
                    {
                        Program.Logger.Debug(".NET Framework v4 detected via registry query.");
                        return true;
                    }
                }
                catch (Exception ex)
                {
                    Program.Logger.Debug($"Registry check for .NET failed (non-fatal): {ex.Message}");
                }

                // Strategy 3: Try running a simple .NET check via wine
                try
                {
                    var process = new System.Diagnostics.Process
                    {
                        StartInfo = new System.Diagnostics.ProcessStartInfo
                        {
                            FileName = "/bin/bash",
                            Arguments = $"-c \"WINEPREFIX='{fullPrefixPath}' wine dotnet --version 2>/dev/null || wine dotnet --info 2>/dev/null\"",
                            RedirectStandardOutput = true,
                            RedirectStandardError = true,
                            UseShellExecute = false,
                            CreateNoWindow = true,
                        }
                    };
                    process.Start();
                    string output = await process.StandardOutput.ReadToEndAsync();
                    await process.WaitForExitAsync();

                    if (!string.IsNullOrWhiteSpace(output) && !output.Contains("error", StringComparison.OrdinalIgnoreCase))
                    {
                        Program.Logger.Debug($".NET detected via 'wine dotnet --version': {output.Trim()}");
                        return true;
                    }
                }
                catch (Exception ex)
                {
                    Program.Logger.Debug($"dotnet version check failed (non-fatal): {ex.Message}");
                }

                Program.Logger.Debug("No .NET Framework installation detected in prefix.");
                return false;
            }
            catch (Exception ex)
            {
                Program.Logger.Debug($"Error during .NET pre-check: {ex.Message}");
                // If the check itself fails, assume .NET is not installed and proceed with installation
                return false;
            }
        }

        private async Task RunModSymlinkStep()
        {
            lblStatus.Text = "Step 4: Creating Mod Symlinks...";
            _dotNetInstallStep.Visible = false;
            _modSymlinkStep.Visible = true;
            progressBar.Value = 65;

            string? workshopPath = _steamManager.GetWorkshopModsPath();
            string? attilaDataPath = _steamManager.GetAttilaPath() != null ? System.IO.Path.Combine(_steamManager.GetAttilaPath(), "data") : null;

            if (string.IsNullOrEmpty(workshopPath) || string.IsNullOrEmpty(attilaDataPath))
            {
                _modSymlinkStep.SetStatus("Skipping: Could not find Attila's Steam workshop or data paths.\nYou may need to configure mods manually if you use a non-Steam version.", true);
                lblStatus.Text = "Mod symlinking skipped.";
                progressBar.Value = 75;
                await Task.Delay(2000); // Give user time to read
                return;
            }

            _modSymlinkStep.SetStatus($"Creating symlinks from {workshopPath} to {attilaDataPath}...", true);
            int symlinksCreated = await _symlinkManager.CreateModSymlinks(workshopPath, attilaDataPath);

            _modSymlinkStep.SetStatus($"Created {symlinksCreated} mod symlinks.", true);
            progressBar.Value = 75;
            lblStatus.Text = "Mod symlinking complete.";
        }

        private async Task RunShortcutCreationStep()
        {
            lblStatus.Text = "Step 5: Add to Steam";
            _modSymlinkStep.Visible = false;
            _shortcutCreationStep.Visible = true;
            progressBar.Value = 85;

            string scriptPath = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "start-mac.command");

            string instructions = "Please add the game to Steam:\n\n" +
                                  "1. In Steam: Games -> 'Add a Non-Steam Game to My Library...'\n" +
                                  $"2. Click 'Browse...' and select:\n{scriptPath}\n" +
                                  "3. Click 'Add Selected Programs'.\n" +
                                  "4. Find 'start-mac.command' in your library, right-click -> Properties.\n" +
                                  "5. Optional: Rename it to 'Crusader Conflicts'.\n\n" +
                                  "You do NOT need to enable Proton for this entry.";

            _shortcutCreationStep.SetStatus(instructions, true);

            lblStatus.Text = "Awaiting user action...";
            progressBar.Value = 90;

            // This step is now instructional, so we assume success and allow the user to proceed.
            await Task.CompletedTask;
        }

        private async Task RunSteamConfigStep()
        {
            lblStatus.Text = "Step 6: Attila Configuration...";
            _shortcutCreationStep.Visible = false;
            _steamConfigStep.Visible = true;
            progressBar.Value = 95;

            _steamConfigStep.SetStatus("Final step! Please configure Total War: Attila in Steam.\n\n" +
                                     "Under Properties -> General -> Launch Options, set the following:\n\n" +
                                     "%command% used_mods_cc.txt\n\n" +
                                     "This allows Crusader Conflicts to manage which mods are active for battles.", true);
            await _steamManager.SetLaunchOptions("325610", "%command% used_mods_cc.txt");

            lblStatus.Text = "Attila configuration instructions provided.";
        }

        private void RunCompletionStep()
        {
            lblStatus.Text = "Setup Complete!";
            _steamConfigStep.Visible = false;
            _completionStep.Visible = true;
            progressBar.Value = 100;

            _completionStep.SetMessage("macOS setup is complete! You can now close this wizard.");
            btnNext.Text = "Finish";
            btnBack.Enabled = false;
            btnNext.Click += FinishButton_Click;
        }

        private void FinishButton_Click(object sender, EventArgs e)
        {
            SetMacSetupCompleted(true);
            this.Close();
        }

        private void SetMacSetupCompleted(bool completed)
        {
            try
            {
                string file = @".\settings\Options.xml";
                XmlDocument xmlDoc = new XmlDocument();
                xmlDoc.Load(file);

                var node = xmlDoc.SelectSingleNode("//Option [@name='MacSetupCompleted']");
                if (node != null)
                {
                    node.InnerText = completed.ToString();
                }
                else
                {
                    XmlElement newOption = xmlDoc.CreateElement("Option");
                    newOption.SetAttribute("name", "MacSetupCompleted");
                    newOption.InnerText = completed.ToString();
                    xmlDoc.DocumentElement?.AppendChild(newOption);
                }
                xmlDoc.Save(file);

                if (ModOptions.optionsValuesCollection.ContainsKey("MacSetupCompleted"))
                {
                    ModOptions.optionsValuesCollection["MacSetupCompleted"] = completed.ToString();
                }
                else
                {
                    ModOptions.optionsValuesCollection.Add("MacSetupCompleted", completed.ToString());
                }
            }
            catch (Exception ex)
            {
                Program.Logger.Debug($"Failed to save MacSetupCompleted setting: {ex.Message}");
            }
        }

        private async void btnNext_Click(object sender, EventArgs e)
        {
            switch (_currentStep)
            {
                case 0:
                    if (await RunWinePrefixStep()) _currentStep = 1;
                    else return;
                    break;
                case 1:
                    await RunDotNetInstallStep();
                    _currentStep = 2;
                    break;
                case 2:
                    await RunModSymlinkStep();
                    _currentStep = 3;
                    break;
                case 3:
                    await RunShortcutCreationStep();
                    _currentStep = 4;
                    break;
                case 4:
                    await RunSteamConfigStep();
                    _currentStep = 5;
                    break;
                case 5:
                    RunCompletionStep();
                    _currentStep = 6;
                    break;
            }
        }

        private void btnBack_Click(object sender, EventArgs e)
        {
            switch (_currentStep)
            {
                case 1:
                    _winePrefixStep.Visible = false;
                    _detectionStep.Visible = true;
                    _currentStep = 0;
                    break;
                case 2:
                    _dotNetInstallStep.Visible = false;
                    _winePrefixStep.Visible = true;
                    _currentStep = 1;
                    break;
                case 3:
                    _modSymlinkStep.Visible = false;
                    _dotNetInstallStep.Visible = true;
                    _currentStep = 2;
                    break;
                case 4:
                    _shortcutCreationStep.Visible = false;
                    _modSymlinkStep.Visible = true;
                    _currentStep = 3;
                    break;
                case 5:
                    _steamConfigStep.Visible = false;
                    _shortcutCreationStep.Visible = true;
                    _currentStep = 4;
                    break;
            }
        }
    }
}
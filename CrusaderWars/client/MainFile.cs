using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Text;
using System.IO;
using System.Linq;
using System.Media;
using System.Reflection;
using System.Runtime.Versioning;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Xml;
using CrusaderWars.client;
using CrusaderWars.data.attila_settings;
using CrusaderWars.data.battle_results; // Added for BattleResult class
using CrusaderWars.data; // Added for MigrationService
using CrusaderWars.data.save_file;
using CrusaderWars.locs;
using CrusaderWars.mod_manager;
using CrusaderWars.Properties;
using CrusaderWars.sieges; // Added for SiegeEngineGenerator
using CrusaderWars.terrain;
using CrusaderWars.twbattle; // Added for BattleProcessor
using CrusaderWars.unit_mapper;
using CrusaderWars.process;

namespace CrusaderWars
{
    [SupportedOSPlatform("windows")]
    public partial class HomePage : Form, CrusaderWars.client.ILocalizableForm
    {
        /// <summary>Workshop copy of the mod for testing battles in multiplayer games</summary>
        private const string MultiplayerTestMod = "ugc_3863858691.mod";

        private LoadingScreen? loadingScreen;
        private Thread? loadingThread;
        private string log = null!;  // For CK3 log content
        private bool _programmaticClick = false;
        public bool battleJustCompleted = false; // Changed to public for BattleProcessor access
        private string _appVersion = null!;
        private string? _umVersion = null; // Made nullable
        Updater _updater = null!;
        private System.Windows.Forms.Timer _pulseTimer = null!;
        private bool _isPulsing = false;
        private int _pulseStep = 0;
        private Color _originalInfoLabelBackColor;
        private CancellationTokenSource? _battleMonitoringCts; // Added cancellation token source
        // Playthrough Display UI Elements
        private Panel playthroughPanel = null!;
        private PictureBox playthroughPictureBox = null!;
        private Label playthroughTitleLabel = null!;
        private Label playthroughNameLabel = null!;
        private Label playthroughSubmodsTitleLabel = null!;
        private Label playthroughSubmodsListLabel = null!;
        private Label playthroughGameMappingTitleLabel = null!;
        private Label playthroughGameMappingListLabel = null!;

        // Language Selector UI Elements
        private ComboBox languageSelectorComboBox = null!;

        private int _myVariable = 0;
        private bool _lastUnitMappersEnabled = true;
        public string _gameType = "attila"; // Default to Attila; resolved from active playthrough

        /// <summary>Public accessor for the resolved battle game type ("attila" | "rome_2").
        /// Exposed so BattleProcessor can launch the correct Total War executable.</summary>
        public string GameType => _gameType;

        private void CreateRequiredDirectories()
        {
            Program.Logger.Debug("Creating required directories...");
            try
            {
                Directory.CreateDirectory(@".\data\save_file_data\gamestate_file");
                Directory.CreateDirectory(@".\data\save_file_data\temp");
                Directory.CreateDirectory(@".\data\dlls");
                Directory.CreateDirectory(@".\data\runtime");
                Directory.CreateDirectory(@".\data\sounds");
                Directory.CreateDirectory(@".\font");
                Directory.CreateDirectory(@".\settings");
                Directory.CreateDirectory(@".\unit_mappers");
                Directory.CreateDirectory(@".\unit_mappers\attila");
                Directory.CreateDirectory(@".\unit_mappers\rome_2");
                Directory.CreateDirectory(@".\unit_mappers\schemas");
                Directory.CreateDirectory(@".\data\units_cards_names\attila");
                Directory.CreateDirectory(@".\data\units_cards_names\rome_2");
                Program.Logger.Debug("Required directories created/verified.");
            }
            catch (Exception ex)
            {
                Program.Logger.Debug($"Error creating directories: {ex.Message}");
                MessageBox.Show(LocalizationService.GetString("DirectoryCreationError", ex.Message), LocalizationService.GetString("DirectoryErrorTitle"), MessageBoxButtons.OK, MessageBoxIcon.Error);
                Environment.Exit(1);
            }
        }

        public HomePage()
        {
            Options.ReadOptionsFile(); // Moved to the beginning of the constructor
            Program.Logger.Debug("HomePage initializing...");
            CreateRequiredDirectories();
            data.MigrationService.MigrateUnitMappersDirectory();
            data.MigrationService.MigrateUnitsCardsNamesDirectory();
            LoadFont();
            InitializeComponent();
            this.Font = new Font("Microsoft Sans Serif", 8.25f);

            // Set fonts programmatically
            ExecuteButton.Font = new Font("Yu Gothic UI", 16f, FontStyle.Bold);
            ContinueBattleButton.Font = new Font("Yu Gothic UI", 12f, FontStyle.Bold);
            LaunchAutoFixerButton.Font = new Font("Yu Gothic UI", 12f, FontStyle.Bold);
            LaunchAutoFixerButton.Text = LocalizationService.GetString("BattleTools");
            btt_debug.Font = new Font("Microsoft Sans Serif", 12f);
            infoLabel.Font = new Font("Microsoft Sans Serif", 12f, FontStyle.Bold);
            viewLogsLink.Font = new Font("Microsoft Sans Serif", 12f, FontStyle.Bold);
            labelVersion.Font = new Font("Microsoft Sans Serif", 12f, FontStyle.Bold);
            labelMappersVersion.Font = new Font("Microsoft Sans Serif", 12f, FontStyle.Bold);
            EA_Label.Font = new Font("Microsoft Sans Serif", 12f, FontStyle.Bold); // Programmatically set EA_Label font
            labelSeparatorLeft.Font = new Font("Microsoft Sans Serif", 16f, FontStyle.Bold);
            labelSeparatorRight.Font = new Font("Microsoft Sans Serif", 16f, FontStyle.Bold);

            // Set FlatStyle programmatically
            ExecuteButton.FlatStyle = FlatStyle.Flat;
            ContinueBattleButton.FlatStyle = FlatStyle.Flat;
            LaunchAutoFixerButton.FlatStyle = FlatStyle.Flat;
            btt_debug.FlatStyle = FlatStyle.Flat;
            SettingsBtn.FlatStyle = FlatStyle.Flat;
            viewLogsLink.FlatStyle = FlatStyle.Flat;
            WebsiteBTN.FlatStyle = FlatStyle.Flat;
            SteamBTN.FlatStyle = FlatStyle.Flat;
            discordLink.FlatStyle = FlatStyle.Flat;
            labelVersion.FlatStyle = FlatStyle.Flat;
            labelMappersVersion.FlatStyle = FlatStyle.Flat;

            // Add hover effects for links
            viewLogsLink.MouseEnter += (sender, e) => viewLogsLink.ForeColor = System.Drawing.Color.FromArgb(200, 200, 150);
            viewLogsLink.MouseLeave += (sender, e) => viewLogsLink.ForeColor = System.Drawing.Color.WhiteSmoke;
            discordLink.MouseEnter += (sender, e) => discordLink.ForeColor = System.Drawing.Color.FromArgb(200, 200, 150);
            discordLink.MouseLeave += (sender, e) => discordLink.ForeColor = System.Drawing.Color.WhiteSmoke;

            labelVersion.MouseEnter += (sender, e) => { labelVersion.ForeColor = System.Drawing.Color.FromArgb(200, 200, 150); };
            labelVersion.MouseLeave += (sender, e) => { labelVersion.ForeColor = System.Drawing.Color.WhiteSmoke; };
            labelMappersVersion.MouseEnter += (sender, e) => { labelMappersVersion.ForeColor = System.Drawing.Color.FromArgb(200, 200, 150); };
            labelMappersVersion.MouseLeave += (sender, e) => { labelMappersVersion.ForeColor = System.Drawing.Color.WhiteSmoke; };

            Thread.Sleep(1000);

            documentsPath = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            debugLog_Path = documentsPath + "\\Paradox Interactive\\Crusader Kings III\\console_history.txt";
            saveGames_Path = documentsPath + "\\Paradox Interactive\\Crusader Kings III\\save games";
            Program.Logger.Debug($"Documents Path: {documentsPath}");
            Program.Logger.Debug($"CK3 Log Path: {debugLog_Path}");
            Program.Logger.Debug($"Save Games Path: {saveGames_Path}");

            //Icon
            this.Icon = Properties.Resources.logo;

            Properties.Settings.Default.VAR_log_attila = string.Empty;
            Properties.Settings.Default.VAR_dir_save = string.Empty;
            Properties.Settings.Default.VAR_log_ck3 = string.Empty;


            Properties.Settings.Default.VAR_dir_save = saveGames_Path;
            Properties.Settings.Default.VAR_log_ck3 = debugLog_Path;
            Properties.Settings.Default.Save();

            _updater = new Updater();
            _updater.GetAppVersion();
            _updater.GetUnitMappersVersion();


            _appVersion = _updater.AppVersion;

            // Fallback for _appVersion if Updater fails
            if (string.IsNullOrEmpty(_appVersion))
            {
                try
                {
                    _appVersion = System.Reflection.Assembly.GetExecutingAssembly().GetName().Version?.ToString() ?? "1.0.0"; // Added null-coalescing
                    Program.Logger.Debug($"Fallback: Retrieved app version from assembly: {_appVersion}");
                }
                catch (Exception ex)
                {
                    _appVersion = "1.0.0"; // Hardcoded default if assembly version also fails
                    Program.Logger.Debug($"Fallback: Could not retrieve app version from assembly. Defaulting to {_appVersion}. Error: {ex.Message}");
                }
            }

            labelVersion.Text = $"v{_appVersion.TrimStart('v')}";

            // Line 175 - Add null check
            _umVersion = _updater?.UMVersion; // Make nullable
            if (!string.IsNullOrWhiteSpace(_umVersion))
            {
                labelMappersVersion.Text = $"(mappers v{_umVersion.TrimStart('v')})";
            }
            else
            {
                labelMappersVersion.Text = LocalizationService.GetString("MappersVersionUnknown"); // Default
            }
            Program.Logger.Debug($"Current App Version: {_updater?.AppVersion ?? "unknown"}");

            var _timer = new System.Windows.Forms.Timer();
            _timer.Interval = 1000; // check variable every second
            _timer.Tick += Timer_Tick;
            _timer.Start();
            Original_Color = infoLabel.ForeColor;
            Program.Logger.Debug("HomePage initialization complete.");

            _pulseTimer = new System.Windows.Forms.Timer();
            _pulseTimer.Interval = 100;
            _pulseTimer.Tick += PulseTimer_Tick;


            // LaunchAutoFixerButton is now initialized in the designer, its click event is also there.
        }

        private void PulseTimer_Tick(object? sender, EventArgs e)
        {
            _pulseStep = (_pulseStep + 1) % 20; // 20 steps for a full cycle (10 up, 10 down)
            int redComponent = 120 + (_pulseStep < 10 ? _pulseStep * 10 : (20 - _pulseStep) * 10);
            SettingsBtn.FlatAppearance.BorderColor = Color.FromArgb(redComponent, 30, 30);
            SettingsBtn.FlatAppearance.BorderSize = 2;
        }


        private PrivateFontCollection fonts = new PrivateFontCollection();
        private Font customFont = null!;

        void LoadFont()
        {
            string fontPath = @".\font\Paradox_King_Script.otf";
            if (System.IO.File.Exists(fontPath))
            {
                try
                {
                    fonts.AddFontFile(fontPath);
                }
                catch (Exception ex)
                {
                    Program.Logger.Debug($"Failed to load custom font '{fontPath}': {ex.Message}. Falling back to default font.");
                }
            }
            else
            {
                Program.Logger.Debug($"Custom font file not found at '{fontPath}'. Using default font.");
            }

            // Use the custom font only if it was loaded successfully; otherwise fall back to a default system font.
            if (fonts.Families.Length > 0)
            {
                customFont = new Font(fonts.Families[0], 12f);
            }
            else
            {
                customFont = new Font("Microsoft Sans Serif", 12f);
            }
        }


        System.Drawing.Color Original_Color;

        bool VerifyGamePaths()
        {
            string ck3Executable = Path.GetFileName(Properties.Settings.Default.VAR_ck3_path).ToLower();
            string attilaExecutable = Path.GetFileName(Properties.Settings.Default.VAR_attila_path).ToLower();

            // Strict matching to make sure the executable is given.
            string rome2Executable = Path.GetFileName(Properties.Settings.Default.VAR_rome2_path).ToLower();

            // The Attila Enhanced Edition drop-in (ATTILA_EE.exe) is a valid target too.
            bool ck3Valid = ck3Executable == "ck3" || ck3Executable == "ck3.exe";
            bool attilaValid = attilaExecutable == "attila" || attilaExecutable == "attila.exe" || attilaExecutable == "attila_ee.exe";
            bool rome2Valid = rome2Executable == "rome2" || rome2Executable == "rome2.exe";

            if (ck3Valid && (attilaValid || rome2Valid))
            {
                return true;
            }
            else
            {
                return false;
            }
        }

        private static readonly string UnitMappersXsdPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "settings", "schemas", "UnitMappers.xsd");

        private static List<string> ValidateUnitMapper(string unitMapperDirectory)
        {
            var allErrors = new List<string>();
            string schemasDir = UnitMappers_BETA.SchemasDir;

            // Validate Mods.xml
            string modsXml = Path.Combine(unitMapperDirectory, "Mods.xml");
            if (File.Exists(modsXml))
                allErrors.AddRange(mod_manager.XmlValidator.Validate(modsXml, Path.Combine(schemasDir, "mods.xsd")));

            // Validate Time Period.xml
            string timePeriodXml = Path.Combine(unitMapperDirectory, "Time Period.xml");
            if (!File.Exists(timePeriodXml))
            {
                timePeriodXml = Path.Combine(unitMapperDirectory, "TimePeriod.xml");
            }
            if (File.Exists(timePeriodXml))
                allErrors.AddRange(mod_manager.XmlValidator.Validate(timePeriodXml, Path.Combine(schemasDir, "timeperiod.xsd")));

            // Validate Cultures
            string culturesDir = Path.Combine(unitMapperDirectory, "Cultures");
            if (Directory.Exists(culturesDir))
            {
                foreach (var file in Directory.GetFiles(culturesDir, "*.xml"))
                {
                    allErrors.AddRange(mod_manager.XmlValidator.Validate(file, Path.Combine(schemasDir, "cultures.xsd")));
                }
            }

            // Validate Factions
            string factionsDir = Path.Combine(unitMapperDirectory, "Factions");
            if (Directory.Exists(factionsDir))
            {
                string factionsSchema = Path.Combine(schemasDir, "factions.xsd");
                string factionsAddonSchema = Path.Combine(schemasDir, "factions_addons.xsd");
                bool factionsAddonSchemaExists = File.Exists(factionsAddonSchema);

                foreach (var file in Directory.GetFiles(factionsDir, "*.xml"))
                {
                    string schemaToUse = factionsSchema; // Default schema

                    if (factionsAddonSchemaExists)
                    {
                        bool useAddonSchema = false;
                        string fileName = Path.GetFileName(file);

                        // Condition 1: check for submod_addon_tag attribute
                        try
                        {
                            using (var reader = XmlReader.Create(file))
                            {
                                reader.MoveToContent();
                                if (reader.GetAttribute("submod_addon_tag") != null)
                                {
                                    useAddonSchema = true;
                                }
                            }
                        }
                        catch (Exception ex)
                        {
                            allErrors.Add($"File: {file}, Error: Could not read XML to check for addon tag. {ex.Message}");
                        }

                        // Condition 2: check filename (if not already decided)
                        if (!useAddonSchema)
                        {
                            if (!fileName.StartsWith("OfficialCC_", StringComparison.OrdinalIgnoreCase) &&
                                !fileName.StartsWith("Submod_", StringComparison.OrdinalIgnoreCase))
                            {
                                useAddonSchema = true;
                            }
                        }

                        if (useAddonSchema)
                        {
                            schemaToUse = factionsAddonSchema;
                        }
                    }

                    allErrors.AddRange(mod_manager.XmlValidator.Validate(file, schemaToUse));
                }
            }

            // Validate Titles
            string titlesDir = Path.Combine(unitMapperDirectory, "Titles");
            if (Directory.Exists(titlesDir))
            {
                foreach (var file in Directory.GetFiles(titlesDir, "*.xml"))
                {
                    allErrors.AddRange(mod_manager.XmlValidator.Validate(file, Path.Combine(schemasDir, "titles.xsd")));
                }
            }

            // Validate Weather (optional subfolder; schema ships with the mappers download and
            // may be absent — skip gracefully in that case rather than erroring).
            string weatherDir = Path.Combine(unitMapperDirectory, "Weather");
            string weatherSchema = Path.Combine(schemasDir, "weather.xsd");
            if (Directory.Exists(weatherDir) && File.Exists(weatherSchema))
            {
                foreach (var file in Directory.GetFiles(weatherDir, "*.xml"))
                {
                    allErrors.AddRange(mod_manager.XmlValidator.Validate(file, weatherSchema));
                }
            }
            // Validate Dynasties (optional subfolder, CC-325; same graceful-skip pattern as Weather).
            string dynastiesDir = Path.Combine(unitMapperDirectory, "Dynasties");
            string dynastiesSchema = Path.Combine(schemasDir, "dynasties.xsd");
            if (Directory.Exists(dynastiesDir) && File.Exists(dynastiesSchema))
            {
                foreach (var file in Directory.GetFiles(dynastiesDir, "*.xml"))
                {
                    allErrors.AddRange(mod_manager.XmlValidator.Validate(file, dynastiesSchema));
                }
            }
            return allErrors;
        }

        bool VerifyEnabledUnitMappers()
        {
            // Validation is now handled in Options.cs within ReadUnitMappersOptions.
            // This method now only checks if any mapper is set to "True".
            try
            {
                string filePath = @".\settings\UnitMappers.xml";
                if (!File.Exists(filePath))
                {
                    return false;
                }

                XmlDocument xmlDoc = new XmlDocument();
                xmlDoc.Load(filePath);
                var root = xmlDoc.DocumentElement;
                if (root != null)
                {
                    foreach (XmlNode node in root.ChildNodes)
                    {
                        if (node is XmlComment) continue;
                        if (node.InnerText == "True")
                        {
                            return true;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Program.Logger.Debug($"Error reading UnitMappers.xml in VerifyEnabledUnitMappers: {ex.Message}");
                return false; // Treat errors as no mappers enabled
            }

            return false;
        }

        private async Task<bool> ValidateActiveUnitMapper()
        {
            string activePlaythroughTag = GetActivePlaythroughTag();
            if (string.IsNullOrEmpty(activePlaythroughTag))
            {
                MessageBox.Show(LocalizationService.GetString("NoPlaythroughSelected"), LocalizationService.GetString("NoPlaythroughSelectedTitle"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }

            if (activePlaythroughTag == "Custom")
            {
                string customMapperTag = client.ModOptions.GetSelectedCustomMapper();
                if (string.IsNullOrEmpty(customMapperTag))
                {
                    MessageBox.Show(LocalizationService.GetString("CustomMapperNotSelected"), LocalizationService.GetString("CustomMapperNotSelectedTitle"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return false;
                }
            }

            // Create and show a simple status form
            Form statusForm = new Form
            {
                Width = 300,
                Height = 100,
                FormBorderStyle = FormBorderStyle.FixedDialog,
                Text = "Verification in Progress",
                StartPosition = FormStartPosition.CenterParent,
                ControlBox = false
            };
            Label statusLabel = new Label
            {
                Text = "Validating Unit Mapper XML files...",
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleCenter
            };
            statusForm.Controls.Add(statusLabel);
            statusForm.Show(this);
            statusForm.Update();

            try
            {
                var allErrors = await Task.Run(() =>
                {
                    string unitMappersBaseDir = UnitMappers_BETA.AttilaMappersDir;
                    var unitMapperDirectories = new List<string>();
                    var errors = new List<string>();

                    if (activePlaythroughTag == "Custom")
                    {
                        string customMapperTag = client.ModOptions.GetSelectedCustomMapper();
                        if (Directory.Exists(unitMappersBaseDir))
                        {
                            unitMapperDirectories.AddRange(
                                Directory.GetDirectories(unitMappersBaseDir)
                                         .Where(dir =>
                                         {
                                             string tagFile = Path.Combine(dir, "tag.txt");
                                             return File.Exists(tagFile) && File.ReadAllText(tagFile).Trim().Equals(customMapperTag, StringComparison.OrdinalIgnoreCase);
                                         })
                            );
                        }
                    }
                    else
                    {
                        if (Directory.Exists(unitMappersBaseDir))
                        {
                            foreach (var dir in Directory.GetDirectories(unitMappersBaseDir))
                            {
                                string tagFile = Path.Combine(dir, "tag.txt");
                                if (File.Exists(tagFile) && File.ReadAllText(tagFile).Trim() == activePlaythroughTag)
                                {
                                    unitMapperDirectories.Add(dir);
                                }
                            }
                        }
                    }

                    if (unitMapperDirectories.Any())
                    {
                        foreach (var dir in unitMapperDirectories)
                        {
                            errors.AddRange(ValidateUnitMapper(dir));
                        }
                    }
                    else
                    {
                        Program.Logger.Debug($"Unit mapper directory not found for playthrough '{activePlaythroughTag}'. Skipping validation.");
                    }
                    return errors;
                });

                if (allErrors.Any())
                {
                    StringBuilder sb = new StringBuilder();
                    sb.AppendLine("The selected unit mapper has validation errors and cannot be used.");
                    sb.AppendLine("Please fix the following issues or select a different playthrough:");
                    sb.AppendLine();

                    var groupedErrors = allErrors
                        .Select(e =>
                        {
                            var parts = e.Split(new[] { ", Error: " }, 2, StringSplitOptions.None);
                            var filePart = parts[0].Replace("File: ", "").Trim();
                            var messagePart = parts.Length > 1 ? parts[1] : filePart;
                            return new { FilePath = filePart, Message = messagePart };
                        })
                        .GroupBy(e => e.FilePath)
                        .OrderBy(g => g.Key);

                    foreach (var group in groupedErrors)
                    {
                        sb.AppendLine($"File: {group.Key}");
                        foreach (var error in group)
                        {
                            sb.AppendLine($"  - {error.Message}");
                        }
                        sb.AppendLine();
                    }

                    MessageBox.Show(sb.ToString(), LocalizationService.GetString("UnitMapperValidationFailedTitle"), MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return false;
                }
            }
            finally
            {
                statusForm.Close();
            }

            return true;
        }

        private void Timer_Tick(object? sender, EventArgs e)
        {
            if (_myVariable == 0)
            {
                if (BattleState.IsBattleInProgress()) return;

                bool gamePaths = VerifyGamePaths();
                bool unitMappers = VerifyEnabledUnitMappers();
                // Refresh the top-right playthrough panel when the enabled-mappers state changes
                if (unitMappers != _lastUnitMappersEnabled)
                {
                    _lastUnitMappersEnabled = unitMappers;
                    UpdatePlaythroughDisplay();
                }


                if (!gamePaths || !unitMappers)
                {
                    if (!gamePaths) infoLabel.Text = LocalizationService.GetString("GamesPathsMissing");
                    else infoLabel.Text = LocalizationService.GetString("NoUnitMappersEnabled");
                    ExecuteButton.Enabled = false;
                    infoLabel.ForeColor = Color.White;
                    infoLabel.BackColor = Color.FromArgb(180, 74, 0, 0);

                    if (!_isPulsing)
                    {
                        _isPulsing = true;
                        _pulseTimer.Start();
                    }
                }
                else if (gamePaths && unitMappers)
                {
                    ExecuteButton.Enabled = true;
                    infoLabel.Text = LocalizationService.GetString("ReadyToStart");
                    infoLabel.ForeColor = Color.WhiteSmoke;
                    infoLabel.BackColor = _originalInfoLabelBackColor;
                    if (_isPulsing)
                    {
                        _isPulsing = false;
                        _pulseTimer.Stop();
                        SettingsBtn.FlatAppearance.BorderSize = 0;
                        SettingsBtn.Invalidate();
                    }
                }
            }

        }

        public string path_editedSave = null!; // Changed to public for BattleProcessor access

        static string documentsPath = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
        static string debugLog_Path = documentsPath + "\\Paradox Interactive\\Crusader Kings III\\console_history.txt";
        string saveGames_Path = documentsPath + "\\Paradox Interactive\\Crusader Kings III\\save games";
        private async void Form1_Load(object sender, EventArgs e)
        {
            // Linux Setup Wizard Check
            if (new client.LinuxSetup.Services.LinuxEnvironmentDetector().IsRunningOnLinux())
            {
                if (!client.ModOptions.GetLinuxSetupCompleted())
                {
                    var result = MessageBox.Show(LocalizationService.GetString("LinuxSetupPrompt"), LocalizationService.GetString("LinuxEnvironmentDetected"), MessageBoxButtons.YesNo, MessageBoxIcon.Question);
                    if (result == DialogResult.Yes)
                    {
                        using (var wizard = new client.LinuxSetup.LinuxSetupWizard())
                        {
                            wizard.ShowDialog();
                        }
                    }
                }
            }

            // Mac Setup Wizard Check
            if (new client.MacSetup.Services.MacEnvironmentDetector().IsRunningOnMac() && !client.ModOptions.GetMacSetupCompleted())
            {
                var result = MessageBox.Show("It looks like you are running on macOS. Would you like to run the Mac Setup Wizard to configure the game for Wine/CrossOver?", "macOS Environment Detected", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
                if (result == DialogResult.Yes)
                {
                    using (var wizard = new client.MacSetup.MacSetupWizard())
                    {
                        wizard.ShowDialog();
                    }
                }
            }

            // Initialize cross-platform process controller
            InitializeProcessController();


            Program.Logger.Debug("Form1_Load event triggered.");
            //Load Game Paths
            Options.ReadGamePaths();
            ApplyEnvironmentVariableOverrides();
            // Proactively create launcher shortcuts for every configured Total War game so
            // they exist before a battle needs them (fixes missing CC Attila.lnk / CC Rome2.lnk).
            EnsureGameShortcuts();
            ApplyLocalization();
            SubmodManager.LoadActiveSubmods();

            // Set locations programmatically
            btt_debug.Location = new Point(273, 16);
            infoLabel.Location = new Point(52, 493);
            pictureBox1.Location = new Point(4, 4);
            WebsiteBTN.Location = new Point(46, 353);
            SteamBTN.Location = new Point(46, 180); // Adjusted from 186
            SettingsBtn.Location = new Point(4, 4);
            EA_Label.Location = new Point(75, 0);
            discordLink.Location = new Point(378, 0);
            MainPanelLayout.Location = new Point(460, 0);
            BottomPanelLayout.Location = new Point(0, 668);
            tableLayoutPanel1.Location = new Point(0, 0);
            labelSeparatorLeft.Location = new Point(100, 0); // Example, adjust as needed
            labelSeparatorRight.Location = new Point(100, 0); // Example, adjust as needed
            // Positioning for FlowLayoutPanel is handled by the panel itself, no need to set here.


            // Set sizes programmatically
            btt_debug.Size = new Size(179, 39);
            // infoLabel.Size = new Size(199, 31); // REMOVED THIS LINE
            SettingsBtn.Size = new Size(248, 158);
            pictureBox1.Size = new Size(295, 300);
            discordLink.Size = new Size(32, 32);
            MainPanelLayout.Size = new Size(350, 705); // Programmatically set MainPanelLayout size
            tableLayoutPanel1.Size = new Size(256, 668); // Programmatically set tableLayoutPanel1 size
            this.ClientSize = new Size(1219, 705); // Programmatically set form ClientSize

            // Set anchors programmatically
            ExecuteButton.Anchor = AnchorStyles.None;
            ContinueBattleButton.Anchor = AnchorStyles.None;
            btt_debug.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
            infoLabel.Anchor = AnchorStyles.None;
            viewLogsLink.Anchor = AnchorStyles.None;
            labelVersion.Anchor = AnchorStyles.None;
            labelMappersVersion.Anchor = AnchorStyles.None;
            pictureBox1.Anchor = AnchorStyles.None;
            EA_Label.Anchor = AnchorStyles.None;
            discordLink.Anchor = AnchorStyles.None;
            labelSeparatorLeft.Anchor = AnchorStyles.None;
            labelSeparatorRight.Anchor = AnchorStyles.None;

            // Set DockStyle for buttons in tableLayoutPanel1 to make them fill the cell
            SettingsBtn.Dock = DockStyle.Fill;
            WebsiteBTN.Dock = DockStyle.Fill;
            SteamBTN.Dock = DockStyle.Fill;
            MainPanelLayout.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            BottomPanelLayout.Dock = DockStyle.Bottom;
            tableLayoutPanel1.Dock = DockStyle.Left;

            // Set RightToLeft property programmatically
            WebsiteBTN.RightToLeft = RightToLeft.No;

            // Set BackgroundImageLayout properties programmatically
            ExecuteButton.BackgroundImageLayout = ImageLayout.Zoom;
            ContinueBattleButton.BackgroundImageLayout = ImageLayout.Zoom;
            LaunchAutoFixerButton.BackgroundImageLayout = ImageLayout.Zoom;
            SettingsBtn.BackgroundImageLayout = ImageLayout.Zoom;
            WebsiteBTN.BackgroundImageLayout = ImageLayout.Zoom;
            SteamBTN.BackgroundImageLayout = ImageLayout.Zoom;
            pictureBox1.BackgroundImageLayout = ImageLayout.Center;
            this.BackgroundImageLayout = ImageLayout.Stretch;
            pictureBox1.SizeMode = PictureBoxSizeMode.Zoom;

            // Set TextAlign properties programmatically
            infoLabel.TextAlign = System.Drawing.ContentAlignment.MiddleCenter;
            labelVersion.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
            labelMappersVersion.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
            EA_Label.TextAlign = System.Drawing.ContentAlignment.TopCenter;
            viewLogsLink.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
            labelSeparatorLeft.TextAlign = ContentAlignment.MiddleCenter;
            labelSeparatorRight.TextAlign = ContentAlignment.MiddleCenter;

            // Set margins and paddings programmatically
            ExecuteButton.Margin = new Padding(4, 4, 4, 4);
            ContinueBattleButton.Margin = new Padding(4, 4, 4, 4);
            btt_debug.Margin = new Padding(4, 4, 4, 4);
            infoLabel.Margin = new Padding(4, 0, 4, 0);
            infoLabel.Padding = new Padding(3, 3, 3, 3);
            SettingsBtn.Margin = new Padding(4, 4, 4, 4);
            viewLogsLink.Margin = new Padding(2, 3, 2, 0); // tightened horizontal gap (was 4px each side)
            viewLogsLink.Padding = new Padding(2, 3, 2, 3);
            // GrowOnly default grows for the long ru/pl "View Logs" text but never shrinks
            // back for en (the grown size becomes the new floor); GrowAndShrink re-measures
            // on every language switch so the bottom-right row returns to its compact width.
            viewLogsLink.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            labelVersion.Margin = new Padding(0, 3, 4, 0);
            labelMappersVersion.Margin = new Padding(4, 3, 4, 0);
            pictureBox1.Margin = new Padding(4, 4, 4, 4);
            MainPanelLayout.Margin = new Padding(4, 4, 4, 4);
            EA_Label.Margin = new Padding(4, 0, 4, 0);
            EA_Label.Padding = new Padding(3, 3, 3, 3);
            discordLink.Margin = new Padding(2, 3, 0, 0); // tightened; no trailing margin (last in flow)
            BottomPanelLayout.Margin = new Padding(0, 4, 4, 4);
            BottomPanelLayout.Padding = new Padding(0); // Added this line
            WebsiteBTN.Margin = new Padding(4, 4, 4, 4);
            SteamBTN.Margin = new Padding(4, 4, 4, 4);
            tableLayoutPanel1.Margin = new Padding(4, 4, 4, 4);
            this.Margin = new Padding(4, 4, 4, 4); // For the form itself
            BottomLeftFlowPanel.Padding = new Padding(0, 5, 0, 0);
            BottomLeftFlowPanel.Margin = new Padding(0, 3, 3, 3); // Added this line
            BottomRightFlowPanel.Padding = new Padding(0, 5, 0, 0);
            labelSeparatorLeft.Margin = new Padding(4, 3, 4, 0);
            labelSeparatorRight.Margin = new Padding(2, 3, 2, 0); // tightened horizontal gap (was 4px each side)


            // Configure tableLayoutPanel1 layout settings programmatically
            this.tableLayoutPanel1.ColumnCount = 1;
            this.tableLayoutPanel1.ColumnStyles.Clear();
            this.tableLayoutPanel1.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 100F));
            this.tableLayoutPanel1.RowCount = 4;
            this.tableLayoutPanel1.RowStyles.Clear();
            this.tableLayoutPanel1.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Percent, 25F));
            this.tableLayoutPanel1.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Percent, 25F));
            this.tableLayoutPanel1.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Percent, 25F));
            this.tableLayoutPanel1.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Percent, 25F));

            //Hide debug button
            btt_debug.Visible = false;

            //Early Access label visibility
            EA_Label.Visible = false;

            System.Drawing.Color myColor = System.Drawing.Color.FromArgb(53, 25, 5, 5);
            _originalInfoLabelBackColor = myColor;
            infoLabel.BackColor = myColor;
            labelVersion.BackColor = myColor;
            labelMappersVersion.BackColor = myColor;
            VersionInfoFlowPanel.BackColor = Color.Transparent; // NEW

            // Initialize and configure Playthrough Display
            InitializePlaythroughDisplay();

            // Initialize Language Selector Dropdown
            InitializeLanguageSelector();

            // Localized text overlays for the neutral button images (CC-328 extension).
            // Text is drawn in the Paint event instead of child Label controls so it
            // never intercepts mouse input (hover/click image swaps and tooltips keep working).
            SettingsBtn.Paint += LocalizedButtonPaint;
            SteamBTN.Paint += LocalizedButtonPaint;
            WebsiteBTN.Paint += LocalizedButtonPaint;

            // Options.ReadOptionsFile(); // REMOVED: Moved to constructor
            // Removed the block:
            // if (Options.optionsValuesCollection != null)
            // {
            //     ModOptions.StoreOptionsValues(Options.optionsValuesCollection);
            // }
            AttilaPreferences.ChangeUnitSizes();
            AttilaPreferences.ValidateOnStartup();


            UpdateUIForBattleState();
            UpdatePlaythroughDisplay(); // Initial update

            // Set ToolTips
            InformationToolTip.SetToolTip(ExecuteButton, LocalizationService.GetString("TooltipExecuteButton"));
            InformationToolTip.SetToolTip(ContinueBattleButton, LocalizationService.GetString("TooltipContinueBattle"));
            InformationToolTip.SetToolTip(SettingsBtn, LocalizationService.GetString("TooltipSettings"));
            InformationToolTip.SetToolTip(WebsiteBTN, LocalizationService.GetString("TooltipWebsite"));
            InformationToolTip.SetToolTip(SteamBTN, LocalizationService.GetString("TooltipSteam"));
            InformationToolTip.SetToolTip(viewLogsLink, LocalizationService.GetString("TooltipViewLogs"));
            InformationToolTip.SetToolTip(discordLink, LocalizationService.GetString("TooltipDiscord"));

            InformationToolTip.SetToolTip(labelVersion, LocalizationService.GetString("TooltipAppVersion"));
            InformationToolTip.SetToolTip(labelMappersVersion, LocalizationService.GetString("TooltipMappersVersion"));

            infoLabel.ForeColor = Color.WhiteSmoke;
            infoLabel.MaximumSize = new Size(1000, 0);
            this.infoLabel.AutoSize = true;

            // Fire-and-forget telemetry registration (respects the telemetry opt-in setting internally).
            _ = TelemetryClient.RegisterIfNeeded();

            Program.Logger.Debug("Starting updater checks...");
            Program.Logger.Debug("Initiating app and unit mappers version checks.");
            await _updater.CheckAppVersion();
            // If an app update is found, the process will exit and the next line won't be reached.
            await _updater.CheckUnitMappersVersion();
            await CheckForUnitMapperUpdateAndRevalidate();
            await CheckForCK3ModUpdatesAsync(); // MOVED TO Form1_Load

            Program.Logger.Debug("Form1_Load complete.");

            await ShowOneTimeNotifications();
        }

        /// <summary>
        /// Initializes the cross-platform process controller (ProcessCommands) based on the detected
        /// operating environment. On Linux/Proton, uses LinuxProcessController (kill/pgrep).
        /// On Windows, uses WindowsProcessController (pssuspend64.exe).
        /// If Linux is detected but kill/pgrep are unavailable, falls back gracefully.
        /// </summary>
        private void InitializeProcessController()
        {
            Program.Logger.Debug("Initializing process controller...");

            var detector = new client.LinuxSetup.Services.LinuxEnvironmentDetector();
            IProcessController controller;

            if (detector.IsRunningOnLinux())
            {
                var linuxController = new LinuxProcessController();
                if (linuxController.IsSupported)
                {
                    controller = linuxController;
                    Program.Logger.Debug("Using LinuxProcessController (kill/pgrep) for process suspend/resume.");
                }
                else
                {
                    // Graceful degradation: Linux detected but kill/pgrep not available.
                    // Use LinuxProcessController anyway — its IsSupported=false will cause
                    // ProcessCommands to skip suspend/resume and log warnings.
                    // Also force CloseCK3DuringBattle mode so CK3 is closed instead of suspended.
                    controller = linuxController;
                    ModOptions.optionsValuesCollection["CloseCK3"] = "Enabled";
                    Program.Logger.Debug("WARNING: Linux detected but kill/pgrep commands not available. Process suspend/resume is NOT supported on this system. CK3 will be closed during battles instead of suspended. Please install 'procps' or 'procps-ng' package (provides kill/pgrep) for full functionality.");
                }
            }
            else
            {
                controller = new WindowsProcessController();
                Program.Logger.Debug("Using WindowsProcessController (pssuspend64.exe) for process suspend/resume.");
            }

            ProcessCommands.Initialize(controller);
        }

        private void ApplyEnvironmentVariableOverrides()
        {
            Program.Logger.Debug("Checking for game path environment variable overrides...");

            string ck3PathOverride = Environment.GetEnvironmentVariable("CC_CK3_PATH");
            if (!string.IsNullOrEmpty(ck3PathOverride))
            {
                Program.Logger.Debug($"Found CC_CK3_PATH environment variable: {ck3PathOverride}");
                if (File.Exists(ck3PathOverride))
                {
                    Properties.Settings.Default.VAR_ck3_path = ck3PathOverride;
                    Program.Logger.Debug($"Successfully overrode CK3 path to: {Properties.Settings.Default.VAR_ck3_path}");
                }
                else
                {
                    Program.Logger.Debug($"Warning: CC_CK3_PATH ('{ck3PathOverride}') points to a non-existent file. Ignoring override.");
                }
            }

            string attilaPathOverride = Environment.GetEnvironmentVariable("CC_ATTILA_PATH");
            if (!string.IsNullOrEmpty(attilaPathOverride))
            {
                Program.Logger.Debug($"Found CC_ATTILA_PATH environment variable: {attilaPathOverride}");
                if (File.Exists(attilaPathOverride))
                {
                    Properties.Settings.Default.VAR_attila_path = attilaPathOverride;
                    Program.Logger.Debug($"Successfully overrode Attila path to: {Properties.Settings.Default.VAR_attila_path}");
                }
                else
                {
                    Program.Logger.Debug($"Warning: CC_ATTILA_PATH ('{attilaPathOverride}') points to a non-existent file. Ignoring override.");
                }
            }
        }

        private async Task CheckForUnitMapperUpdateAndRevalidate()
        {
            Program.Logger.Debug("Checking for unit mapper update and revalidating if necessary...");

            // A mapper update may have extracted folders into the old top-level layout.
            // Relocate them before re-validating: the search below only looks in
            // UnitMappers_BETA.AttilaMappersDir, so a stranded folder would make the
            // active playthrough look missing and get deactivated.

            string versionFilePath = @".\settings\last_um_version.txt";
            string lastKnownVersion = "0.0.0";

            try
            {
                if (File.Exists(versionFilePath))
                {
                    lastKnownVersion = File.ReadAllText(versionFilePath).Trim();
                }
                else
                {
                    Program.Logger.Debug("last_um_version.txt not found. This is likely the first run with this feature. Creating file.");
                    Directory.CreateDirectory(Path.GetDirectoryName(versionFilePath));
                    File.WriteAllText(versionFilePath, _umVersion ?? "0.0.0");
                    return; // Nothing to compare against, so exit.
                }
            }
            catch (IOException ex)
            {
                Program.Logger.Debug($"Error accessing last_um_version.txt: {ex.Message}. Cannot check for unit mapper updates.");
                MessageBox.Show(LocalizationService.GetString("UnitMapperVersionFileError", ex.Message), LocalizationService.GetString("FileAccessErrorTitle"), MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }
            catch (Exception ex)
            {
                Program.Logger.Debug($"An unexpected error occurred while checking for unit mapper updates: {ex.Message}");
                MessageBox.Show(LocalizationService.GetString("UnexpectedErrorCheckingUpdates", ex.Message), LocalizationService.GetString("Error"), MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            if (_updater.IsNewerVersion(lastKnownVersion, _umVersion ?? "0.0.0"))
            {
                Program.Logger.Debug($"Newer unit mapper version detected. Old: {lastKnownVersion}, New: {_umVersion}. Re-validating active playthrough.");

                string activePlaythroughTag = GetActivePlaythroughTag();
                if (string.IsNullOrEmpty(activePlaythroughTag))
                {
                    Program.Logger.Debug("No active playthrough to re-validate.");
                    File.WriteAllText(versionFilePath, _umVersion ?? "0.0.0");
                    return;
                }

                // Only add the 'v' prefix if the version string doesn't already start with it
                string umVersionDisplay = _umVersion ?? "0.0.0";
                if (!umVersionDisplay.StartsWith("v", StringComparison.OrdinalIgnoreCase))
                {
                    umVersionDisplay = "v" + umVersionDisplay;
                }
                MessageBox.Show(this, LocalizationService.GetString("UnitMappersUpdated", umVersionDisplay, GetFriendlyPlaythroughName(activePlaythroughTag)),
                                      LocalizationService.GetString("UnitMappersUpdatedTitle"), MessageBoxButtons.OK, MessageBoxIcon.Information);

                var allErrors = new List<string>();
                string playthroughFolderPath = "";
                string unitMappersDir = UnitMappers_BETA.AttilaMappersDir;

                // Find playthrough directory
                if (Directory.Exists(unitMappersDir))
                {
                    string tagToFind = activePlaythroughTag == "Custom" ? ModOptions.GetSelectedCustomMapper() : activePlaythroughTag;
                    foreach (var dir in Directory.GetDirectories(unitMappersDir))
                    {
                        string tagFile = Path.Combine(dir, "tag.txt");
                        if (File.Exists(tagFile) && File.ReadAllText(tagFile).Trim().Equals(tagToFind, StringComparison.OrdinalIgnoreCase))
                        {
                            playthroughFolderPath = dir;
                            break;
                        }
                    }
                }

                if (string.IsNullOrEmpty(playthroughFolderPath))
                {
                    allErrors.Add("The directory for the active playthrough could not be found.");
                }
                else
                {
                    // 1. Schema Validation
                    allErrors.AddRange(ValidateUnitMapper(playthroughFolderPath));

                    // 2. Mod Validation
                    var modsCollection = UnitMappers_BETA.GetUnitMappersModsCollectionFromTag(activePlaythroughTag, _gameType);
                    var modsToVerify = modsCollection.requiredMods.Select(m => (m.FileName, m.Sha256, m.ScreenName, m.Url)).ToList();

                    // Create and show a simple status form for mod verification
                    Form statusForm = new Form
                    {
                        Width = 300,
                        Height = 100,
                        FormBorderStyle = FormBorderStyle.FixedDialog,
                        Text = "Verification in Progress",
                        StartPosition = FormStartPosition.CenterParent,
                        ControlBox = false
                    };
                    Label statusLabel = new Label
                    {
                        Text = "Validating TW:Attila mod files...",
                        Dock = DockStyle.Fill,
                        TextAlign = ContentAlignment.MiddleCenter
                    };
                    statusForm.Controls.Add(statusLabel);
                    statusForm.Show(this);
                    statusForm.Update();

                    var progress = new Progress<string>(update =>
                    {
                        statusLabel.Text = update;
                    });

                    VerificationResult verificationResult;
                    try
                    {
                        verificationResult = await Task.Run(() => AttilaModManager.VerifyModFiles(modsToVerify, progress, _gameType));
                    }
                    finally
                    {
                        statusForm.Close();
                    }

                    if (verificationResult.MissingFiles.Any())
                    {
                        allErrors.Add("Missing required mod files:");
                        foreach (var (fileName, screenName, url, game) in verificationResult.MissingFiles)
                        {
                            allErrors.Add($"  - {AttilaModManager.GetGameLabel(game)} {(string.IsNullOrEmpty(screenName) ? fileName : $"{screenName} ({fileName})")}" + (!string.IsNullOrEmpty(url) ? $" -> {url}" : ""));
                        }
                    }
                    if (verificationResult.MismatchedFiles.Any())
                    {
                        allErrors.Add("Mismatched mod file versions (please update from Steam Workshop):");
                        foreach (var (fileName, _, screenName, url) in verificationResult.MismatchedFiles)
                        {
                            allErrors.Add($"  - {(string.IsNullOrEmpty(screenName) ? fileName : $"{screenName} ({fileName})")}" + (!string.IsNullOrEmpty(url) ? $" -> {url}" : ""));
                        }
                    }
                }

                // 3. Handle Results
                if (allErrors.Any())
                {
                    var sb = new StringBuilder();
                    sb.AppendLine($"Your active playthrough '{GetFriendlyPlaythroughName(activePlaythroughTag)}' is no longer valid after the Unit Mapper update and has been disabled.");
                    sb.AppendLine("Please resolve the following issues and then re-enable it in the Mod Settings:");
                    sb.AppendLine();
                    sb.AppendLine(string.Join("\n", allErrors));

                    MessageBox.Show(this, sb.ToString(), LocalizationService.GetString("PlaythroughValidationFailedTitle"), MessageBoxButtons.OK, MessageBoxIcon.Warning);

                    // Deactivate playthrough
                    string um_file = @".\settings\UnitMappers.xml";
                    if (File.Exists(um_file))
                    {
                        XmlDocument xmlDoc = new XmlDocument();
                        xmlDoc.Load(um_file);
                        var node = xmlDoc.SelectSingleNode($"//UnitMappers[@name='{activePlaythroughTag}']");
                        if (node != null)
                        {
                            node.InnerText = "False";
                            xmlDoc.Save(um_file);
                            Program.Logger.Debug($"Deactivated playthrough '{activePlaythroughTag}' due to validation failure.");
                        }
                    }

                    // Deactivate submods
                    SubmodManager.SetActiveSubmodsForPlaythrough(activePlaythroughTag, new List<string>());
                    SubmodManager.SaveActiveSubmods();
                    Program.Logger.Debug($"Cleared active submods for '{activePlaythroughTag}'.");
                    // Refresh the top-right playthrough panel after deactivating a playthrough
                    UpdatePlaythroughDisplay();
                }
                else
                {
                    MessageBox.Show(this, LocalizationService.GetString("RevalidationSuccessful", GetFriendlyPlaythroughName(activePlaythroughTag)),
                                    LocalizationService.GetString("RevalidationSuccessfulTitle"), MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
            }

            // Always update the version file at the end
            File.WriteAllText(versionFilePath, _umVersion ?? "0.0.0");
        }



        /// <summary>
        /// Builds the language selector dropdown (bottom-right, leftmost of BottomRightFlowPanel)
        /// per the CC-328 design spec (.cecli.design.md §3/§9): owner-drawn ComboBox showing a
        /// flag (or placeholder chip) plus the language's native name. Selecting an item calls
        /// LocalizationService.SetLanguage, which persists the choice; visible strings re-apply
        /// via ILocalizableForm without an application restart.
        /// </summary>
        private void InitializeLanguageSelector()
        {
            languageSelectorComboBox = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList,
                DrawMode = DrawMode.OwnerDrawFixed,
                ItemHeight = 26,
                Width = 125,
                DropDownWidth = 125,
                Anchor = AnchorStyles.None,
                Font = new Font("Segoe UI", 9.75f),
                Margin = new Padding(0, 0, 2, 0), // tight gap to View Logs (was 8px right margin)
                Name = "languageSelectorComboBox",
                AccessibleName = "Language",
                TabStop = true,
            };

            // Stable display order (design spec §3.6): English first, then alphabetical by English name.
            string[] orderedCodes = { "en", "fr", "de", "ja", "ko", "pl", "pt", "ru", "zh-CN", "es", "tr" };
            foreach (var code in orderedCodes)
            {
                if (LocalizationService.SupportedLanguages.TryGetValue(code, out var info))
                    languageSelectorComboBox.Items.Add(info);
            }

            languageSelectorComboBox.DrawItem += LanguageSelector_DrawItem;
            languageSelectorComboBox.SelectedIndexChanged += LanguageSelector_SelectedIndexChanged;

            // Preselect the active language without firing a redundant re-apply: the handler
            // ignores events while _suppressLanguageSelection is set.
            _suppressLanguageSelection = true;
            int idx = languageSelectorComboBox.Items
                .Cast<LocalizationService.LanguageInfo>()
                .ToList()
                .FindIndex(l => l.Code.Equals(LocalizationService.CurrentCulture.Name, StringComparison.OrdinalIgnoreCase));
            languageSelectorComboBox.SelectedIndex = idx >= 0 ? idx : 0;
            _suppressLanguageSelection = false;

            InformationToolTip.SetToolTip(languageSelectorComboBox, LocalizationService.GetString("TooltipLanguage"));

            // Leftmost of the bottom-right group (design spec §3.1): Discord stays pinned to the corner.
            BottomRightFlowPanel.Controls.Add(languageSelectorComboBox);
            BottomRightFlowPanel.Controls.SetChildIndex(languageSelectorComboBox, 0);
        }

        private bool _suppressLanguageSelection = false;

        private void LanguageSelector_DrawItem(object? sender, DrawItemEventArgs e)
        {
            if (e.Index < 0 || e.Index >= languageSelectorComboBox.Items.Count) return;
            e.DrawBackground();

            var lang = (LocalizationService.LanguageInfo)languageSelectorComboBox.Items[e.Index];
            bool selected = (e.State & DrawItemState.Selected) != 0;
            bool focused = (e.State & DrawItemState.Focus) != 0;

            Color back = selected ? Color.FromArgb(128, 53, 0) : Color.FromArgb(37, 37, 37);
            Color fore = selected ? Color.White : Color.WhiteSmoke;
            using (var b = new SolidBrush(back))
                e.Graphics.FillRectangle(b, e.Bounds);

            // DPI-proportional flag: height = row height - 10, width = 3:2 ratio (design spec §3.3).
            int flagH = Math.Max(10, e.Bounds.Height - 10);
            int flagW = flagH * 3 / 2;
            var flagRect = new Rectangle(e.Bounds.X + 4,
                                         e.Bounds.Y + (e.Bounds.Height - flagH) / 2,
                                         flagW, flagH);

            DrawFlagOrPlaceholder(e.Graphics, flagRect, lang.FlagResource);

            TextRenderer.DrawText(e.Graphics, lang.NativeName, e.Font,
                new Point(e.Bounds.X + flagW + 12,
                          e.Bounds.Y + (e.Bounds.Height - e.Font!.Height) / 2),
                fore);

            if (focused) e.DrawFocusRectangle();
        }

        /// <summary>
        /// Draws the language flag from Properties.Resources when available; otherwise falls
        /// back to a muted placeholder chip with the 2-letter code (design spec §4.3). Real
        /// PNG flags can be added later with no code change — only new resources.
        /// </summary>
        private static void DrawFlagOrPlaceholder(Graphics g, Rectangle rect, string flagResource)
        {
            try
            {
                var bmp = Properties.Resources.ResourceManager.GetObject(flagResource) as Bitmap;
                if (bmp != null)
                {
                    g.DrawImage(bmp, rect);
                    return;
                }
            }
            catch
            {
                // Resource missing — fall through to the placeholder renderer.
            }

            // Placeholder chip: muted per-language fill + 1px border + centered 2-letter code.
            var placeholderColors = new Dictionary<string, Color>(StringComparer.OrdinalIgnoreCase)
            {
                { "en", Color.FromArgb(0x3A, 0x5A, 0x78) },
                { "fr", Color.FromArgb(0x4A, 0x5A, 0x78) },
                { "de", Color.FromArgb(0x55, 0x55, 0x55) },
                { "ja", Color.FromArgb(0x7A, 0x4A, 0x5A) },
                { "ko", Color.FromArgb(0x5A, 0x5A, 0x7A) },
                { "pl", Color.FromArgb(0x6E, 0x55, 0x60) },
                { "pt", Color.FromArgb(0x4A, 0x6E, 0x5A) },
                { "ru", Color.FromArgb(0x6E, 0x4A, 0x4A) },
                { "zh-CN", Color.FromArgb(0x8A, 0x3A, 0x3A) },
                { "es", Color.FromArgb(0x7A, 0x6A, 0x3A) },
                { "tr", Color.FromArgb(0x5A, 0x3A, 0x6E) },
            };
            Color fill = placeholderColors.TryGetValue(flagResource, out var c) ? c : Color.FromArgb(0x4D, 0x4D, 0x4D);
            using (var b = new SolidBrush(fill))
                g.FillRectangle(b, rect);
            using (var p = new Pen(Color.FromArgb(0x4D, 0x4D, 0x4D)))
                g.DrawRectangle(p, rect.X, rect.Y, rect.Width - 1, rect.Height - 1);

            string code = flagResource.Length >= 2 ? flagResource.Substring(flagResource.Length - 2).ToUpperInvariant() : "";
            TextRenderer.DrawText(g, code, new Font("Segoe UI", 7f),
                rect, Color.WhiteSmoke,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }

        private void LanguageSelector_SelectedIndexChanged(object? sender, EventArgs e)
        {
            if (_suppressLanguageSelection) return;
            if (languageSelectorComboBox.SelectedItem is not LocalizationService.LanguageInfo lang) return;

            if (LocalizationService.SetLanguage(lang.Code))
            {
                Program.Logger.Debug($"Language changed to '{lang.Code}'.");
                ApplyLocalization();
            }
        }

        /// <summary>
        /// Re-applies all localized strings on this form after a language change (ILocalizableForm).
        /// </summary>
        public void ApplyLocalization()
        {
            // Playthrough panel labels (created in InitializePlaythroughDisplay).
            if (playthroughTitleLabel != null) playthroughTitleLabel.Text = LocalizationService.GetString("ActivePlaythrough");
            if (playthroughSubmodsTitleLabel != null) playthroughSubmodsTitleLabel.Text = LocalizationService.GetString("OptionalSubMods");
            if (playthroughGameMappingTitleLabel != null) playthroughGameMappingTitleLabel.Text = LocalizationService.GetString("TotalWarGameByEra");


            // Update button texts for localized strings
            if (viewLogsLink != null) viewLogsLink.Text = LocalizationService.GetString("ViewLogs");
            if (LaunchAutoFixerButton != null) LaunchAutoFixerButton.Text = LocalizationService.GetString("BattleTools");

            // Localized button labels are drawn in the Paint event; force a repaint
            // so the new language is visible immediately.
            SettingsBtn?.Invalidate();
            SteamBTN?.Invalidate();
            WebsiteBTN?.Invalidate();

            // Battle-state dependent texts.
            UpdateUIForBattleState();
            UpdatePlaythroughDisplay();

            // The bottom-right flow row is AutoSize, and WinForms AutoSize grows but does not
            // SHRINK on a text change. After a wide label (ru/pl "View Logs") the row kept the
            // wide width when switching back to a narrow language, spreading the group apart
            // and leaving Discord detached from the corner. Force a re-layout from the current
            // (already updated) content so the row collapses back for narrow languages.
            RefreshBottomRightRow();
        }

        // Main-menu buttons whose neutral background images get a localized label
        // painted on top (resx keys already exist in all 11 culture files).
        private static readonly Dictionary<string, string> ButtonLabelKeys = new(StringComparer.Ordinal)
        {
            ["SettingsBtn"] = "Options",
            ["SteamBTN"] = "Steam",
            ["WebsiteBTN"] = "Website",
        };

        private Font? _buttonLabelFont;
        private string? _buttonLabelFontLang;

        /// <summary>
        /// Button label font: Paradox King Script matches the app's decorative style for
        /// Latin-script languages; Microsoft Sans Serif for CJK/Cyrillic, which the custom
        /// font does not cover (ru, ja, ko, zh-CN).
        /// </summary>
        private Font GetButtonLabelFont()
        {
            string lang = LocalizationService.CurrentCulture.Name;
            if (_buttonLabelFont == null || !string.Equals(_buttonLabelFontLang, lang, StringComparison.OrdinalIgnoreCase))
            {
                _buttonLabelFont?.Dispose();
                bool cjkCyrillic = lang.StartsWith("ru", StringComparison.OrdinalIgnoreCase)
                    || lang.StartsWith("zh", StringComparison.OrdinalIgnoreCase)
                    || lang.StartsWith("ko", StringComparison.OrdinalIgnoreCase)
                    || lang.StartsWith("ja", StringComparison.OrdinalIgnoreCase);
                _buttonLabelFont = cjkCyrillic
                    ? new Font("Microsoft Sans Serif", 12F, FontStyle.Bold)
                    : new Font("Paradox King Script", 12F, FontStyle.Bold);
                _buttonLabelFontLang = lang;
            }
            return _buttonLabelFont;
        }

        /// <summary>
        /// Re-lays-out the bottom-right row (language selector + View Logs + separator + Discord)
        /// from the current text. FlowLayoutPanel.AutoSize grows for wide labels but never
        /// shrinks on its own, so a language switch from ru/pl back to en left the row wide and
        /// the group spread out. Removing then re-adding the controls forces the layout engine
        /// to re-measure them at their new sizes.
        /// </summary>
        private void RefreshBottomRightRow()
        {
            if (BottomRightFlowPanel is null || BottomRightFlowPanel.IsDisposed) return;
            var controls = BottomRightFlowPanel.Controls
                .Cast<Control>()
                .OrderBy(c => c.Bounds.X)
                .ToArray();
            BottomRightFlowPanel.SuspendLayout();
            foreach (var c in controls)
                BottomRightFlowPanel.Controls.Remove(c);
            foreach (var c in controls)
                BottomRightFlowPanel.Controls.Add(c);
            BottomRightFlowPanel.ResumeLayout(true);
            BottomRightFlowPanel.PerformLayout();
        }

        /// <summary>White text on all button states (normal, hover, click).</summary>
        private static Color ButtonLabelColor(Button btn)
        {
            // User request: label text is WHITE in ALL button states.
            return Color.White;
        }

        /// <summary>
        /// Paints the localized label onto a main-menu button (CC-328 extension).
        /// Centered text maps to the image center (y≈68 of 136) under Zoom layout —
        /// above the old baked Steam text center (~y104), fulfilling the move-up request.
        /// A 1px dark drop-shadow keeps white text readable over the brown plate.
        /// </summary>
        private void LocalizedButtonPaint(object? sender, PaintEventArgs e)
        {
            if (sender is not Button btn || !ButtonLabelKeys.TryGetValue(btn.Name, out var key)) return;
            string text = LocalizationService.GetString(key);
            if (string.IsNullOrEmpty(text)) return;

            var flags = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine;
            var rect = btn.ClientRectangle;
            // NOTE: no `using` here — GetButtonLabelFont returns the CACHED font;
            // disposing it would crash the next Paint with a use-after-dispose.
            var font = GetButtonLabelFont();
            // Shadow pass (offset +1,+1), then the main pass.
            TextRenderer.DrawText(e.Graphics, text, font,
                new Rectangle(rect.X + 1, rect.Y + 1, rect.Width, rect.Height),
                Color.FromArgb(160, 0, 0, 0), flags);
            TextRenderer.DrawText(e.Graphics, text, font, rect, ButtonLabelColor(btn), flags);
        }

        private void InitializePlaythroughDisplay()
        {
            playthroughPanel = new Panel();
            playthroughPictureBox = new PictureBox();
            playthroughTitleLabel = new Label();
            playthroughNameLabel = new Label();
            playthroughSubmodsTitleLabel = new Label();
            playthroughSubmodsListLabel = new Label();
            playthroughGameMappingTitleLabel = new Label();
            playthroughGameMappingListLabel = new Label();

            // Panel
            playthroughPanel.SuspendLayout();
            playthroughPanel.Size = new Size(280, 80);
            playthroughPanel.Location = new Point(this.ClientSize.Width - playthroughPanel.Width - 10, 10);
            playthroughPanel.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            playthroughPanel.BackColor = Color.FromArgb(50, 0, 0, 0); // Semi-transparent black
            playthroughPanel.BorderStyle = BorderStyle.FixedSingle;

            // PictureBox
            playthroughPictureBox.Size = new Size(60, 60);
            playthroughPictureBox.Location = new Point(10, 10);
            playthroughPictureBox.SizeMode = PictureBoxSizeMode.Zoom;
            playthroughPictureBox.BackColor = Color.Transparent;

            // Title Label
            playthroughTitleLabel.Text = LocalizationService.GetString("ActivePlaythrough");
            playthroughTitleLabel.Font = new Font("Microsoft Sans Serif", 10f, FontStyle.Bold);
            playthroughTitleLabel.ForeColor = Color.WhiteSmoke;
            playthroughTitleLabel.Location = new Point(playthroughPictureBox.Right + 10, 10);
            playthroughTitleLabel.AutoSize = true;

            // Name Label
            playthroughNameLabel.Font = new Font("Microsoft Sans Serif", 12f, FontStyle.Italic);
            playthroughNameLabel.ForeColor = Color.WhiteSmoke;
            playthroughNameLabel.Location = new Point(playthroughPictureBox.Right + 10, playthroughTitleLabel.Bottom + 5);
            playthroughNameLabel.AutoSize = true;
            playthroughNameLabel.MaximumSize = new Size(190, 0); // 0 for unlimited height

            // Submods Title Label
            playthroughSubmodsTitleLabel.Text = LocalizationService.GetString("OptionalSubMods");
            playthroughSubmodsTitleLabel.Font = new Font("Microsoft Sans Serif", 9f, FontStyle.Bold | FontStyle.Underline);
            playthroughSubmodsTitleLabel.ForeColor = Color.WhiteSmoke;
            playthroughSubmodsTitleLabel.Location = new Point(playthroughPictureBox.Right + 10, playthroughNameLabel.Bottom + 5);
            playthroughSubmodsTitleLabel.AutoSize = true;
            playthroughSubmodsTitleLabel.Visible = false; // Initially hidden

            // Submods List Label
            playthroughSubmodsListLabel.Font = new Font("Microsoft Sans Serif", 8f, FontStyle.Italic);
            playthroughSubmodsListLabel.ForeColor = Color.WhiteSmoke;
            playthroughSubmodsListLabel.Location = new Point(playthroughPictureBox.Right + 10, playthroughSubmodsTitleLabel.Bottom + 2);
            playthroughSubmodsListLabel.AutoSize = true; // To control size and wrapping
            playthroughSubmodsListLabel.MaximumSize = new Size(190, 0); // Allow for multiple lines
            playthroughSubmodsListLabel.Visible = false; // Initially hidden

            // Total War Game by Era Title Label
            playthroughGameMappingTitleLabel.Text = LocalizationService.GetString("TotalWarGameByEra");
            playthroughGameMappingTitleLabel.Font = new Font("Microsoft Sans Serif", 9f, FontStyle.Bold | FontStyle.Underline);
            playthroughGameMappingTitleLabel.ForeColor = Color.WhiteSmoke;
            playthroughGameMappingTitleLabel.Location = new Point(playthroughPictureBox.Right + 10, playthroughSubmodsListLabel.Bottom + 5);
            playthroughGameMappingTitleLabel.AutoSize = true;
            playthroughGameMappingTitleLabel.Visible = false; // Initially hidden

            // Total War Game by Era List Label
            playthroughGameMappingListLabel.Font = new Font("Microsoft Sans Serif", 8f, FontStyle.Italic);
            playthroughGameMappingListLabel.ForeColor = Color.WhiteSmoke;
            playthroughGameMappingListLabel.Location = new Point(playthroughPictureBox.Right + 10, playthroughGameMappingTitleLabel.Bottom + 2);
            playthroughGameMappingListLabel.AutoSize = true;
            playthroughGameMappingListLabel.MaximumSize = new Size(190, 0);
            playthroughGameMappingListLabel.Visible = false; // Initially hidden
            // Add controls
            playthroughPanel.Controls.Add(playthroughPictureBox);
            playthroughPanel.Controls.Add(playthroughTitleLabel);
            playthroughPanel.Controls.Add(playthroughNameLabel);
            playthroughPanel.Controls.Add(playthroughSubmodsTitleLabel);
            playthroughPanel.Controls.Add(playthroughSubmodsListLabel);
            playthroughPanel.Controls.Add(playthroughGameMappingTitleLabel);
            playthroughPanel.Controls.Add(playthroughGameMappingListLabel);
            this.Controls.Add(playthroughPanel);
            playthroughPanel.BringToFront();
            playthroughPanel.ResumeLayout(false);
            playthroughPanel.PerformLayout();
        }

        private void UpdatePlaythroughDisplay()
        {
            // Guard: Timer_Tick (started in the constructor) can fire before Form1_Load runs
            // InitializePlaythroughDisplay(), leaving the panel fields null. Bail out instead
            // of throwing NullReferenceException.
            if (playthroughPanel == null) return;

            Program.Logger.Debug("Updating playthrough display on main screen.");
            string activePlaythroughTag = "";
            string userFriendlyName = "";

            // 1. Find active playthrough tag from UnitMappers.xml
            string um_file = @".\settings\UnitMappers.xml";
            if (File.Exists(um_file))
            {
                try
                {
                    XmlDocument xmlDoc = new XmlDocument();
                    xmlDoc.Load(um_file);
                    var root = xmlDoc.DocumentElement;
                    if (root != null)
                    {
                        foreach (XmlNode node in root.ChildNodes)
                        {
                            if (node is XmlComment) continue;
                            if (node.InnerText == "True")
                            {
                                activePlaythroughTag = node.Attributes?["name"]?.Value ?? "";
                                break;
                            }
                        }
                    }
                }
                catch (Exception ex)
                {
                    Program.Logger.Debug($"Error reading UnitMappers.xml for display: {ex.Message}");
                    activePlaythroughTag = ""; // Reset on error
                }
            }

            // 2. If a playthrough is active, find its folder and image
            if (!string.IsNullOrEmpty(activePlaythroughTag))
            {
                string playthroughFolderPath = "";
                if (Directory.Exists(UnitMappers_BETA.UnitMappersRootDir))
                {
                    string tagToFind = activePlaythroughTag;
                    if (activePlaythroughTag == "Custom")
                    {
                        tagToFind = ModOptions.GetSelectedCustomMapper();
                        Program.Logger.Debug($"Custom playthrough is active. Searching for folder with tag: '{tagToFind}'");
                    }

                    // Find the directory whose tag.txt matches the tagToFind
                    // Scan BOTH game subdirectories: a rome_2-only playthrough has no folder
                    // under attila/ and would otherwise be treated as "not selected".
                    foreach (var dir in UnitMappers_BETA.GetMapperDirectories("attila")
                        .Concat(UnitMappers_BETA.GetMapperDirectories("rome_2")))
                    {
                        string tagFile = Path.Combine(dir, "tag.txt");
                        if (File.Exists(tagFile))
                        {
                            if (File.ReadAllText(tagFile).Trim().Equals(tagToFind, StringComparison.OrdinalIgnoreCase))
                            {
                                playthroughFolderPath = dir;
                                break;
                            }
                        }
                    }
                }

                // 3. Update UI if folder was found
                if (!string.IsNullOrEmpty(playthroughFolderPath))
                {
                    Program.Logger.Debug($"Active playthrough found: {activePlaythroughTag}");
                    // Find and load image, avoiding file lock
                    var imagePath = Directory.GetFiles(playthroughFolderPath, "*.png").FirstOrDefault();
                    if (imagePath != null)
                    {
                        try
                        {
                            // Load image via a memory stream to prevent file locking.
                            byte[] imageBytes = File.ReadAllBytes(imagePath);
                            using (var ms = new MemoryStream(imageBytes))
                            {
                                // Dispose previous image if it exists
                                playthroughPictureBox.Image?.Dispose();
                                // Create a new Bitmap from the stream. This loads the data into memory.
                                playthroughPictureBox.Image = new Bitmap(ms);
                            }
                            playthroughPictureBox.Visible = true;
                        }
                        catch (Exception ex)
                        {
                            Program.Logger.Debug($"Error loading playthrough image from {imagePath}: {ex.Message}");
                            playthroughPictureBox.Image?.Dispose(); // Ensure clean state on error
                            playthroughPictureBox.Image = null;
                            playthroughPictureBox.Visible = false;
                        }
                    }
                    else
                    {
                        playthroughPictureBox.Image?.Dispose();
                        playthroughPictureBox.Image = null;
                        playthroughPictureBox.Visible = false;
                    }

                    // Format name and update label
                    if (activePlaythroughTag == "Custom")
                    {
                        userFriendlyName = $"Custom ({ModOptions.GetSelectedCustomMapper()})";
                    }
                    else
                    {
                        userFriendlyName = System.Text.RegularExpressions.Regex.Replace(activePlaythroughTag, "(\\B[A-Z])", " $1");
                    }
                    playthroughNameLabel.Text = userFriendlyName;
                    playthroughNameLabel.ForeColor = Color.WhiteSmoke;
                    playthroughPanel.Visible = true;
                }
                else
                {
                    Program.Logger.Debug($"Active playthrough '{activePlaythroughTag}' is set, but its folder was not found in '{UnitMappers_BETA.AttilaMappersDir}'.");
                    activePlaythroughTag = ""; // Folder not found, treat as no playthrough selected
                }
            }

            // 4. Handle case where no playthrough is selected
            if (string.IsNullOrEmpty(activePlaythroughTag))
            {
                Program.Logger.Debug("No active playthrough selected.");
                playthroughPictureBox.Image?.Dispose();
                playthroughPictureBox.Image = null;
                playthroughPictureBox.Visible = false;
                playthroughNameLabel.Text = LocalizationService.GetString("NoneSelected");
                playthroughNameLabel.ForeColor = Color.FromArgb(255, 128, 128); // Soft red
                playthroughPanel.Visible = true;
                playthroughSubmodsTitleLabel.Visible = false;
                playthroughSubmodsListLabel.Visible = false;
                playthroughGameMappingTitleLabel.Visible = false;
                playthroughGameMappingListLabel.Visible = false;
                playthroughPanel.Size = new Size(280, 80);
            }
            else
            {
                // Tracks the bottom-most visible row so the panel is sized once at the end.
                int lastBottom = playthroughNameLabel.Bottom;
                // Handle sub-mods display
                var activeSubmodTags = mod_manager.SubmodManager.GetActiveSubmodsForPlaythrough(activePlaythroughTag);
                if (activeSubmodTags.Any())
                {
                    var allAvailableSubmods = unit_mapper.UnitMappers_BETA.GetUnitMappersModsCollectionFromTag(activePlaythroughTag, _gameType).submods;
                    var activeSubmodScreenNames = allAvailableSubmods
                        .Where(s => activeSubmodTags.Contains(s.Tag))
                        .GroupBy(s => s.Tag) // Group by tag to handle duplicates
                        .Select(g => g.First()) // Select the first submod from each group
                        .Select(s => $"• {s.ScreenName}")
                        .ToList();

                    if (activeSubmodScreenNames.Any())
                    {
                        playthroughSubmodsTitleLabel.Location = new Point(playthroughPictureBox.Right + 10, playthroughNameLabel.Bottom + 5);
                        playthroughSubmodsTitleLabel.Visible = true;
                        playthroughSubmodsListLabel.Location = new Point(playthroughPictureBox.Right + 10, playthroughSubmodsTitleLabel.Bottom + 2);
                        playthroughSubmodsListLabel.Visible = true;
                        playthroughSubmodsListLabel.Text = string.Join("\n", activeSubmodScreenNames);

                        // Track the bottom of the last visible row; the panel is sized once below.
                        lastBottom = playthroughSubmodsListLabel.Bottom;
                    }
                    else
                    {
                        playthroughSubmodsTitleLabel.Visible = false;
                        playthroughSubmodsListLabel.Visible = false;
                        lastBottom = playthroughNameLabel.Bottom;
                    }
                }
                else
                {
                    playthroughSubmodsTitleLabel.Visible = false;
                    playthroughSubmodsListLabel.Visible = false;
                    lastBottom = playthroughNameLabel.Bottom;
                }

                // Total War game per era (year-range -> game mapping).
                try
                {
                    var gameRows = mod_manager.TwGameSelectionForm.BuildRows(activePlaythroughTag);
                    if (gameRows.Any())
                    {
                        var mappingLines = gameRows
                            .Select(r =>
                            {
                                // Left side: time period range (e.g. "769 - 1453"); "Any Year" when unbounded.
                                string range = (r.StartYear == 0 && r.EndYear >= 9999)
                                    ? "Any Year"
                                    : $"{r.StartYear} - {r.EndYear}";
                                // Right side: the game selected for that range (Attila, Rome 2, or none).
                                string game = r.AttilaSelected ? "TW: Attila"
                                    : r.Rome2Selected ? "TW: Rome 2"
                                    : "—";
                                return $"• {range}: {game}";
                            })
                            .ToList();

                        playthroughGameMappingTitleLabel.Location = new Point(playthroughPictureBox.Right + 10, lastBottom + 5);
                        playthroughGameMappingTitleLabel.Visible = true;
                        playthroughGameMappingListLabel.Location = new Point(playthroughPictureBox.Right + 10, playthroughGameMappingTitleLabel.Bottom + 2);
                        playthroughGameMappingListLabel.Text = string.Join("\n", mappingLines);
                        playthroughGameMappingListLabel.Visible = true;
                        lastBottom = playthroughGameMappingListLabel.Bottom;
                    }
                    else
                    {
                        playthroughGameMappingTitleLabel.Visible = false;
                        playthroughGameMappingListLabel.Visible = false;
                    }
                }
                catch (Exception ex)
                {
                    Program.Logger.Debug($"Error building Total War game mapping display: {ex.Message}");
                    playthroughGameMappingTitleLabel.Visible = false;
                    playthroughGameMappingListLabel.Visible = false;
                }

                playthroughPanel.Size = new Size(280, lastBottom + 10);
            }
        }

        private Version ParseVersionString(string? versionString, string versionType) // Made versionString nullable
        {
            if (string.IsNullOrEmpty(versionString))
            {
                Program.Logger.Debug($"Version string for '{versionType}' is null or empty. Defaulting to 0.0.0.");
                return new Version("0.0.0");
            }

            string sanitizedVersionString = versionString.TrimStart('v');
            int hyphenIndex = sanitizedVersionString.IndexOf('-');
            if (hyphenIndex >= 0)
            {
                sanitizedVersionString = sanitizedVersionString.Substring(0, hyphenIndex);
            }

            try
            {
                return new Version(sanitizedVersionString);
            }
            catch (FormatException ex)
            {
                Program.Logger.Debug($"Invalid {versionType} version format: {versionString}. Error: {ex.Message}. Defaulting to 0.0.0.");
                return new Version("0.0.0"); // Default if malformed
            }
        }

        /// <summary>
        /// Strips common markdown syntax (headers, bold, bullets) so raw markdown
        /// from GitHub release bodies reads cleanly in a plain WinForms Label.
        /// </summary>
        private static string CleanupMarkdown(string? text)
        {
            if (string.IsNullOrWhiteSpace(text)) return string.Empty;

            var sb = new StringBuilder();
            foreach (string rawLine in text.Replace("\r\n", "\n").Split('\n'))
            {
                string line = rawLine;
                // Strip leading header markers (##, ###, etc.)
                line = System.Text.RegularExpressions.Regex.Replace(line, @"^\s*#{1,6}\s*", "");
                // Strip leading bullet markers (*, -, +) but keep the text
                line = System.Text.RegularExpressions.Regex.Replace(line, @"^\s*[*\-+]\s+", "• ");
                // Strip bold/italic markers
                line = line.Replace("**", "").Replace("__", "");
                sb.AppendLine(line.TrimEnd());
            }
            return sb.ToString().Trim();
        }

        private async Task ShowOneTimeNotifications()
        {
            // Get current versions
            Version currentAppVersion = ParseVersionString(_appVersion, "Current App");
            Version currentUMVersion = ParseVersionString(_umVersion, "Current Unit Mapper");

            // Get last notified versions from settings
            Version lastNotifiedAppVersion = ParseVersionString(Properties.Settings.Default.LastNotifiedVersion, "Last Notified App");
            Version lastNotifiedUMVersion = ParseVersionString(Properties.Settings.Default.LastNotifiedUMVersion, "Last Notified Unit Mapper");

            bool newAppVersionDetected = currentAppVersion > lastNotifiedAppVersion;
            bool newUMVersionDetected = currentUMVersion > lastNotifiedUMVersion;

            if (!newAppVersionDetected && !newUMVersionDetected)
            {
                Program.Logger.Debug($"Application version ({currentAppVersion}) is not newer than last notified version ({lastNotifiedAppVersion}).");
                Program.Logger.Debug($"Unit mapper version ({currentUMVersion}) is not newer than last notified version ({lastNotifiedUMVersion}).");
                Program.Logger.Debug("Skipping update notification.");
                return;
            }

            if (newAppVersionDetected) Program.Logger.Debug($"New application version detected ({currentAppVersion} > {lastNotifiedAppVersion}).");
            if (newUMVersionDetected) Program.Logger.Debug($"New unit mapper version detected ({currentUMVersion} > {lastNotifiedUMVersion}).");
            Program.Logger.Debug("Displaying update notification.");

            // Fetch release notes from GitHub for each newly-installed version.
            string appReleaseUrl = "https://github.com/szmania/Crusader-Wars/releases/latest";
            string mappersReleaseUrl = "https://github.com/szmania/CC-Mappers/releases/latest";
            var messageParts = new List<string>();

            if (newAppVersionDetected)
            {
                var (body, htmlUrl, releaseName) = await _updater.GetReleaseNotesForVersion(_appVersion, isUnitMapper: false);
                if (!string.IsNullOrEmpty(htmlUrl)) appReleaseUrl = htmlUrl;

                string header = !string.IsNullOrEmpty(releaseName) ? releaseName : $"Crusader Conflicts v{_appVersion.TrimStart('v')}";
                string cleanedBody = CleanupMarkdown(body);
                if (!string.IsNullOrEmpty(cleanedBody))
                {
                    messageParts.Add($"{header}\n\n{cleanedBody}");
                }
                else
                {
                    messageParts.Add($"{header}\n\nA new version of Crusader Conflicts has been installed. See the release notes online for details.");
                }
            }

            if (newUMVersionDetected)
            {
                string umVer = _umVersion ?? "0.0.0";
                var (body, htmlUrl, releaseName) = await _updater.GetReleaseNotesForVersion(umVer, isUnitMapper: true);
                if (!string.IsNullOrEmpty(htmlUrl)) mappersReleaseUrl = htmlUrl;

                string header = !string.IsNullOrEmpty(releaseName) ? releaseName : $"Unit Mappers v{umVer.TrimStart('v')}";
                string cleanedBody = CleanupMarkdown(body);
                if (!string.IsNullOrEmpty(cleanedBody))
                {
                    messageParts.Add($"{header}\n\n{cleanedBody}");
                }
                else
                {
                    messageParts.Add($"{header}\n\nA new version of the Unit Mappers has been installed. See the release notes online for details.");
                }
            }

            string messageText = string.Join("\n\n----------------------------------------------------------\n\n", messageParts);

            // Create a custom form for the notification
            using (Form notificationForm = new Form())
            {
                notificationForm.Text = LocalizationService.GetString("LatestUpdates");
                notificationForm.ClientSize = new Size(550, 500);
                notificationForm.FormBorderStyle = FormBorderStyle.FixedDialog;
                notificationForm.StartPosition = FormStartPosition.CenterParent;
                notificationForm.MaximizeBox = false;
                notificationForm.MinimizeBox = false;
                notificationForm.ShowInTaskbar = false;
                notificationForm.Icon = this.Icon;

                // Panel for the button at the bottom
                Panel bottomPanel = new Panel
                {
                    Dock = DockStyle.Bottom,
                    Height = 50,
                };
                notificationForm.Controls.Add(bottomPanel);

                // Panel for the scrollable content, fills the rest of the space
                Panel scrollPanel = new Panel
                {
                    Dock = DockStyle.Fill,
                    AutoScroll = true,
                    Padding = new Padding(10)
                };
                notificationForm.Controls.Add(scrollPanel);

                Label messageLabel = new Label
                {
                    Text = messageText,
                    Font = new Font("Microsoft Sans Serif", 10f),
                    AutoSize = true,
                    MaximumSize = new Size(notificationForm.ClientSize.Width - 40, 0),
                    Location = new Point(0, 0)
                };
                scrollPanel.Controls.Add(messageLabel);

                LinkLabel appLink = new LinkLabel
                {
                    Text = "View App Release Notes",
                    Font = new Font("Microsoft Sans Serif", 10f),
                    AutoSize = true,
                    Location = new Point(0, messageLabel.Bottom + 20)
                };
                appLink.LinkClicked += (s, e) => Process.Start(new ProcessStartInfo(appReleaseUrl) { UseShellExecute = true });
                scrollPanel.Controls.Add(appLink);

                LinkLabel mappersLink = new LinkLabel
                {
                    Text = "View Mappers Release Notes",
                    Font = new Font("Microsoft Sans Serif", 10f),
                    AutoSize = true,
                    Location = new Point(0, appLink.Bottom + 10)
                };
                mappersLink.LinkClicked += (s, e) => Process.Start(new ProcessStartInfo(mappersReleaseUrl) { UseShellExecute = true });
                scrollPanel.Controls.Add(mappersLink);

                Button okButton = new Button
                {
                    Text = "OK",
                    DialogResult = DialogResult.OK,
                    Size = new Size(100, 30),
                    Location = new Point((bottomPanel.ClientSize.Width - 100) / 2, 10), // Centered in bottom panel
                    Anchor = AnchorStyles.None // Let the panel handle positioning
                };
                bottomPanel.Controls.Add(okButton);
                notificationForm.AcceptButton = okButton;

                notificationForm.ShowDialog(this);
            }

            // Update both settings to the current versions
            Properties.Settings.Default.LastNotifiedVersion = _appVersion.TrimStart('v');
            Properties.Settings.Default.LastNotifiedUMVersion = _umVersion?.TrimStart('v') ?? "0.0.0"; // Added null-coalescing
            Properties.Settings.Default.Save();
            Program.Logger.Debug($"LastNotifiedVersion updated to: {Properties.Settings.Default.LastNotifiedVersion}");
            Program.Logger.Debug($"LastNotifiedUMVersion updated to: {Properties.Settings.Default.LastNotifiedUMVersion}");
        }

        private void UpdateUIForBattleState()
        {
            bool battleInProgress = BattleState.IsBattleInProgress();

            ContinueBattleButton.Visible = battleInProgress;
            LaunchAutoFixerButton.Visible = battleInProgress;

            if (battleInProgress)
            {
                ExecuteButton.Text = LocalizationService.GetString("StartCK3");
                ContinueBattleButton.Text = LocalizationService.GetString("ContinueBattle");
                infoLabel.Text = LocalizationService.GetString("BattleInProgress");

                // Resize buttons to fit side-by-by
                ExecuteButton.Size = new Size(197, 115);
                ContinueBattleButton.Size = new Size(197, 115);
                LaunchAutoFixerButton.Size = new Size(197, 50);
            }
            else
            {
                ExecuteButton.Text = ""; // Use image text
                infoLabel.Text = LocalizationService.GetString("ReadyToStart");

                // Restore original button size
                ExecuteButton.Size = new Size(197, 115);
            }
        }

        //---------------------------------//
        //----------DEBUG BUTTON-----------//
        //---------------------------------//



        private void btt_debug_Click(object sender, EventArgs e)
        {
            Culture? culture = null;
            culture!.GetCultureName();
        }

        // This method creates a shortcut for Attila
        /// <summary>
        /// Creates or refreshes the Total War launcher shortcut (.lnk) for the given game type.
        /// </summary>
        private static void CreateGameShortcut(string gameType)
        {
            // Edition-aware values come from the resolved service: the Attila service
            // detects ATTILA_EE.exe from the shared VAR_attila_path and swaps the
            // shortcut name, exe, arguments and display name accordingly.
            var gameService = games.GameServiceFactory.GetGameService(gameType);
            string shortcutName = gameService.GetShortcutName();
            string shortcutPath = @".\" + shortcutName;

            // Resolve the target game executable based on the active battle game type
            string gameExe = gameService.GetExecutableName();
            string gamePath = gameService.GetGamePath();
            string gameDisplayName = gameService.GetDisplayName();

            // Nothing to point the shortcut at: skip creation so an empty path is never baked in.
            if (string.IsNullOrEmpty(gamePath))
            {
                Program.Logger.Debug($"CreateGameShortcut: {gameDisplayName} path is not configured. Skipping shortcut creation for '{shortcutName}'.");
                return;
            }

            string targetPath = gamePath;
            string workingDirectory = gamePath.Replace($@"\{gameExe}", "");
            string arguments = gameService.GetShortcutArguments();
            string description = $"Shortcut with all user enabled mods and required unit mappers mods for {gameDisplayName}";

            bool needsUpdate = true;

            if (System.IO.File.Exists(shortcutPath))
            {
                Program.Logger.Debug($"{shortcutName} found. Validating its properties...");
                try
                {
                    Type? t = Type.GetTypeFromProgID("WScript.Shell");
                    dynamic shell = Activator.CreateInstance(t!)!;
                    var shortcut = shell.CreateShortcut(shortcutPath);

                    if (shortcut.TargetPath == targetPath &&
                        shortcut.WorkingDirectory == workingDirectory &&
                        shortcut.Arguments == arguments)
                    {
                        needsUpdate = false;
                        Program.Logger.Debug($"{shortcutName} is up-to-date.");
                    }
                    else
                    {
                        Program.Logger.Debug($"{shortcutName} is outdated or incorrect. Recreating...");
                        Program.Logger.Debug($"  - Current TargetPath: {shortcut.TargetPath}, Expected: {targetPath}");
                        Program.Logger.Debug($"  - Current WorkingDirectory: {shortcut.WorkingDirectory}, Expected: {workingDirectory}");
                        Program.Logger.Debug($"  - Current Arguments: {shortcut.Arguments}, Expected: {arguments}");
                    }
                }
                catch (Exception ex)
                {
                    Program.Logger.Debug($"Error reading existing {shortcutName} properties: {ex.Message}. Shortcut will be recreated.");
                    needsUpdate = true;
                }
            }
            else
            {
                Program.Logger.Debug($"{shortcutName} not found. Creating...");
            }

            if (needsUpdate)
            {
                try
                {
                    CreateShortcut(shortcutPath, targetPath, workingDirectory, arguments, description);
                    if (System.IO.File.Exists(shortcutPath))
                    {
                        Program.Logger.Debug($"{shortcutName} created/updated successfully.");
                    }
                    else
                    {
                        // WSH reported success but no file appeared — write the .bat fallback now.
                        Program.Logger.Debug($"{shortcutName} was not created by WSH. Writing .bat fallback.");
                        CreateBatchFallback(shortcutPath, targetPath, workingDirectory, arguments);
                    }
                }
                catch (Exception ex)
                {
                    Program.Logger.Debug($"Error creating/updating {shortcutName}: {ex.Message}");
                    CreateBatchFallback(shortcutPath, targetPath, workingDirectory, arguments);
                }
            }
        }

        /// <summary>
        /// Proactively creates launcher shortcuts for every configured Total War game
        /// (Attila and/or Rome 2). Called at startup so the shortcuts exist before a
        /// battle needs them.
        /// </summary>
        public void EnsureGameShortcuts()
        {
            // Shortcut creation uses Windows Script Host; skip on Linux (the Linux Setup
            // wizard generates its own launchers under data/attila) and on Mac (the Mac
            // Setup wizard writes start-mac.command instead).
            if (new client.LinuxSetup.Services.LinuxEnvironmentDetector().IsRunningOnLinux())
            {
                Program.Logger.Debug("Running on Linux, skipping proactive Windows shortcut creation.");
                return;
            }

            // Shortcut creation uses Windows Script Host; skip on macOS too (the Mac Setup
            // wizard generates its own .command launchers).
            if (new client.MacSetup.Services.MacEnvironmentDetector().IsRunningOnMac())
            {
                Program.Logger.Debug("Running on macOS, skipping proactive Windows shortcut creation.");
                return;
            }

            if (!string.IsNullOrEmpty(Properties.Settings.Default.VAR_attila_path))
                CreateGameShortcut("attila");
            if (!string.IsNullOrEmpty(Properties.Settings.Default.VAR_rome2_path))
                CreateGameShortcut("rome_2");
        }

        private static void CreateShortcut(string shortcutPath, string targetPath, string workingDirectory, string arguments, string description)
        {
            try
            {
                Type? t = Type.GetTypeFromProgID("WScript.Shell");
                if (t == null)
                {
                    Program.Logger.Debug("WScript.Shell ProgID not available on this system.");
                    throw new InvalidOperationException("WScript.Shell COM object unavailable.");
                }
                dynamic shell = Activator.CreateInstance(t)!;
                var shortcut = shell.CreateShortcut(shortcutPath);
                shortcut.TargetPath = targetPath;
                shortcut.WorkingDirectory = workingDirectory;
                shortcut.Arguments = arguments;
                shortcut.Description = description;
                shortcut.Save();
                Program.Logger.Debug($"WSH saved shortcut '{shortcutPath}' -> '{targetPath}' (cwd '{workingDirectory}', args '{arguments}').");
            }
            catch (Exception ex)
            {
                // Log full details so silent COM failures are diagnosable.
                Program.Logger.Debug($"WSH shortcut creation failed for '{shortcutPath}': {ex.GetType().Name}: {ex.Message}");
                if (ex.HResult != 0)
                    Program.Logger.Debug($"  HRESULT: 0x{ex.HResult:X8}");
                throw; // caller writes the .bat fallback
            }
        }

        /// <summary>
        /// Writes a .bat launcher next to the .lnk path. StartTotalWarProcess falls
        /// back to this file when the .lnk is missing.
        /// </summary>
        private static void CreateBatchFallback(string shortcutPath, string targetPath, string workingDirectory, string arguments)
        {
            try
            {
                string batchPath = shortcutPath.Replace(".lnk", ".bat");
                string batchContent = $"@echo off\n" +
                                      $"cd /d \"{workingDirectory}\"\n" +
                                      $"start \"\" \"{targetPath}\" {arguments}\n";
                System.IO.File.WriteAllText(batchPath, batchContent);
                Program.Logger.Debug($"Created batch file fallback: {batchPath}");
            }
            catch (Exception batchEx)
            {
                Program.Logger.Debug($"Error creating batch file fallback: {batchEx.Message}");
            }
        }

        private void HomePage_Shown(object sender, EventArgs e)
        {
            // Empty event handler to satisfy designer
        }

        List<Army> attacker_armies = null!;
        List<Army> defender_armies = null!;
        private async void ExecuteButton_Click(object sender, EventArgs e)
        {
            SetBattleButtonsEnabled(false);
            if (await ValidateActiveUnitMapper() == false)
            {
                SetBattleButtonsEnabled(true);
                return;
            }
            Program.Logger.Debug("Execute button clicked.");

            // Check if Crusader Conflicts mod is enabled in the playset
            string? ck3SaveGameDir = Properties.Settings.Default.VAR_dir_save;
            if (!string.IsNullOrEmpty(ck3SaveGameDir))
            {
                string? parentDir = Path.GetDirectoryName(ck3SaveGameDir);
                if (parentDir != null && Directory.Exists(parentDir))
                {
                    string dlcLoadPath = Path.Combine(parentDir, "dlc_load.json");
                    if (File.Exists(dlcLoadPath))
                    {
                        try
                        {
                            string jsonContent = File.ReadAllText(dlcLoadPath);
                            var enabledMods = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                            using (JsonDocument doc = JsonDocument.Parse(jsonContent))
                            {
                                JsonElement root = doc.RootElement;
                                if (root.TryGetProperty("enabled_mods", out JsonElement enabledModsElement) && enabledModsElement.ValueKind == JsonValueKind.Array)
                                {
                                    foreach (JsonElement modEntry in enabledModsElement.EnumerateArray())
                                    {
                                        string? modPath = modEntry.GetString();
                                        if (modPath != null)
                                        {
                                            string? fileName = Path.GetFileName(modPath);
                                            if (fileName != null)
                                            {
                                                // The path is like "mod/crusader_conflicts.mod", GetFileName extracts the .mod file name
                                                enabledMods.Add(fileName);
                                            }
                                        }
                                    }
                                }
                            }

                            // NEW: Check for incompatible Paradox Plaza version
                            if (enabledMods.Contains("pdx_120158.mod"))
                            {
                                Program.Logger.Debug("Incompatible Paradox Plaza version of Crusader Conflicts mod found in enabled_mods.");
                                MessageBox.Show(LocalizationService.GetString("IncompatibleModVersion"),
                                                LocalizationService.GetString("IncompatibleModVersionTitle"),
                                                MessageBoxButtons.OK,
                                                MessageBoxIcon.Error);
                                return; // Stop execution
                            }

                            // Check for base mod
                            bool isBaseModEnabled = enabledMods.Contains("crusader_conflicts.mod") || enabledMods.Contains("ugc_3612451961.mod") || enabledMods.Contains(MultiplayerTestMod);
                            if (!isBaseModEnabled)
                            {
                                Program.Logger.Debug("Crusader Conflicts mod (local or steam) not found in enabled_mods in dlc_load.json.");
                                var result = MessageBox.Show(LocalizationService.GetString("ModNotEnabled"),
                                                             LocalizationService.GetString("ModNotEnabledTitle"),
                                                             MessageBoxButtons.YesNo,
                                                             MessageBoxIcon.Warning);
                                if (result == DialogResult.No)
                                {
                                    Program.Logger.Debug("User cancelled execution because mod is not enabled in current Paradox Launcher playset.");
                                    return; // Stop execution
                                }
                            }
                            else
                            {
                                Program.Logger.Debug("Crusader Conflicts mod is enabled in the current Paradox Launcher playset.");
                            }

                            // Check for compatibility patches based on playthrough
                            string activePlaythrough = GetActivePlaythroughTag();
                            string requiredPatch = "";
                            string playthroughName = "";

                            if (activePlaythrough == "AGOT")
                            {
                                requiredPatch = "crusader_conflicts_agot_compat_patch.mod";
                                playthroughName = "A Game of Thrones (AGOT)";
                                if (!enabledMods.Contains(requiredPatch) && !enabledMods.Contains("ugc_3612526842.mod"))
                                {
                                    Program.Logger.Debug($"Required AGOT compatibility patch (local or steam) not found in dlc_load.json.");
                                    var result = MessageBox.Show(LocalizationService.GetString("AGOTPatchNotEnabled", playthroughName, requiredPatch),
                                                                 LocalizationService.GetString("CompatibilityPatchNotEnabledTitle"),
                                                                 MessageBoxButtons.YesNo,
                                                                 MessageBoxIcon.Warning);
                                    if (result == DialogResult.No)
                                    {
                                        Program.Logger.Debug("User cancelled execution because AGOT compatibility patch is not enabled.");
                                        return; // Stop execution
                                    }
                                }
                                else
                                {
                                    Program.Logger.Debug($"Required AGOT compatibility patch is enabled.");
                                }
                            }
                            else if (activePlaythrough == "RealmsInExile")
                            {
                                requiredPatch = "crusader_conflicts_realms_in_exile_compat_patch.mod";
                                playthroughName = "Realms in Exile (LOTR)";
                                if (!enabledMods.Contains(requiredPatch) && !enabledMods.Contains("ugc_3612526762.mod"))
                                {
                                    Program.Logger.Debug($"Required Realms in Exile compatibility patch (local or steam) not found in dlc_load.json.");
                                    var result = MessageBox.Show(LocalizationService.GetString("AGOTPatchNotEnabled", playthroughName, requiredPatch),
                                                                 LocalizationService.GetString("CompatibilityPatchNotEnabledTitle"),
                                                                 MessageBoxButtons.YesNo,
                                                                 MessageBoxIcon.Warning);
                                    if (result == DialogResult.No)
                                    {
                                        Program.Logger.Debug("User cancelled execution because Realms in Exile compatibility patch is not enabled.");
                                        return; // Stop execution
                                    }
                                }
                                else
                                {
                                    Program.Logger.Debug($"Required Realms in Exile compatibility patch is enabled.");
                                }
                            }
                            else if (activePlaythrough == "TheFallenEagle")
                            {
                                requiredPatch = "crusader_conflicts_the_fallen_eagle_compat_patch.mod";
                                playthroughName = "The Fallen Eagle";
                                if (!enabledMods.Contains(requiredPatch) && !enabledMods.Contains("ugc_3774783030.mod"))
                                {
                                    Program.Logger.Debug($"Required The Fallen Eagle compatibility patch (local or steam) not found in dlc_load.json.");
                                    var result = MessageBox.Show(LocalizationService.GetString("AGOTPatchNotEnabled", playthroughName, requiredPatch),
                                                                 LocalizationService.GetString("CompatibilityPatchNotEnabledTitle"),
                                                                 MessageBoxButtons.YesNo,
                                                                 MessageBoxIcon.Warning);
                                    if (result == DialogResult.No)
                                    {
                                        Program.Logger.Debug("User cancelled execution because The Fallen Eagle compatibility patch is not enabled.");
                                        return; // Stop execution
                                    }
                                }
                                else
                                {
                                    Program.Logger.Debug($"Required The Fallen Eagle compatibility patch is enabled.");
                                }
                            }

                            // Check for incorrectly enabled compatibility patches
                            string agotPatch = "crusader_conflicts_agot_compat_patch.mod";
                            string lotrPatch = "crusader_conflicts_realms_in_exile_compat_patch.mod";
                            string tfePatch = "crusader_conflicts_the_fallen_eagle_compat_patch.mod";
                            string tfePatchSteam = "ugc_3774783030.mod";


                            if (activePlaythrough == "AGOT" && (enabledMods.Contains(lotrPatch) || enabledMods.Contains(tfePatch) || enabledMods.Contains(tfePatchSteam)))
                            {
                                Program.Logger.Debug("AGOT playthrough is active, but another compatibility patch is also enabled.");
                                MessageBox.Show(LocalizationService.GetString("IncorrectCompatPatch"),
                                                LocalizationService.GetString("IncorrectCompatPatchTitle"),
                                                MessageBoxButtons.OK,
                                                MessageBoxIcon.Warning);
                                return;
                            }

                            if (activePlaythrough == "RealmsInExile" && (enabledMods.Contains(agotPatch) ||
                                                                         enabledMods.Contains(tfePatch) ||
                                                                         enabledMods.Contains(tfePatchSteam)))
                            {
                                Program.Logger.Debug(
                                    "Realms in Exile playthrough is active, but another compatibility patch is also enabled.");
                                MessageBox.Show(
                                    LocalizationService.GetString("IncorrectCompatPatch"),
                                    LocalizationService.GetString("IncorrectCompatPatchTitle"),
                                    MessageBoxButtons.OK,
                                    MessageBoxIcon.Warning);
                                return;
                            }

                            if (activePlaythrough == "TheFallenEagle" && (enabledMods.Contains(agotPatch) || enabledMods.Contains(lotrPatch)))
                            {
                                Program.Logger.Debug("The Fallen Eagle playthrough is active, but another compatibility patch is also enabled.");
                                MessageBox.Show(LocalizationService.GetString("IncorrectCompatPatch"),
                                    LocalizationService.GetString("IncorrectCompatPatchTitle"),
                                    MessageBoxButtons.OK,
                                    MessageBoxIcon.Warning);
                                return;
                            }

                            if (activePlaythrough != "AGOT" && activePlaythrough != "RealmsInExile" && activePlaythrough != "TheFallenEagle")
                            {
                                if (enabledMods.Contains(agotPatch))
                                {
                                    Program.Logger.Debug($"'{activePlaythrough}' playthrough is active, but AGOT patch is also enabled.");
                                    MessageBox.Show(LocalizationService.GetString("IncorrectCompatPatchSpecific", GetFriendlyPlaythroughName(activePlaythrough), "A Game of Thrones"),
                                                    LocalizationService.GetString("IncorrectCompatPatchTitle"),
                                                    MessageBoxButtons.OK,
                                                    MessageBoxIcon.Warning);
                                    return;
                                }
                                if (enabledMods.Contains(lotrPatch))
                                {
                                    Program.Logger.Debug($"'{activePlaythrough}' playthrough is active, but Realms in Exile patch is also enabled.");
                                    MessageBox.Show(LocalizationService.GetString("IncorrectCompatPatchSpecific", GetFriendlyPlaythroughName(activePlaythrough), "Realms in Exile (LOTR)"),
                                                    LocalizationService.GetString("IncorrectCompatPatchTitle"),
                                                    MessageBoxButtons.OK,
                                                    MessageBoxIcon.Warning);
                                    return;
                                }
                                if (enabledMods.Contains(tfePatch) || enabledMods.Contains(tfePatchSteam))
                                {
                                    Program.Logger.Debug($"'{activePlaythrough}' playthrough is active, but The Fallen Eagle patch is also enabled.");
                                    MessageBox.Show(LocalizationService.GetString("IncorrectCompatPatchSpecific", GetFriendlyPlaythroughName(activePlaythrough), "The Fallen Eagle"),
                                                    LocalizationService.GetString("IncorrectCompatPatchTitle"),
                                                    MessageBoxButtons.OK,
                                                    MessageBoxIcon.Warning);
                                    return;
                                }
                            }

                            if (activePlaythrough == "BookmarksPlus" && enabledMods.Contains(agotPatch) || enabledMods.Contains(lotrPatch))
                            {
                                Program.Logger.Debug("Bookmarks+ playthrough is active, but AGOT patch is also enabled.");
                                MessageBox.Show(LocalizationService.GetString("IncorrectCompatPatch"),
                                    LocalizationService.GetString("IncorrectCompatPatchTitle"),
                                    MessageBoxButtons.OK,
                                    MessageBoxIcon.Warning);
                                return;
                            }

                            // Check for recommended load order
                            if (isBaseModEnabled)
                            {
                                var enabledModsList = new List<string>();
                                using (JsonDocument doc = JsonDocument.Parse(jsonContent))
                                {
                                    JsonElement root = doc.RootElement;
                                    if (root.TryGetProperty("enabled_mods", out JsonElement enabledModsElement) &&
                                        enabledModsElement.ValueKind == JsonValueKind.Array)
                                    {
                                        foreach (JsonElement modEntry in enabledModsElement.EnumerateArray())
                                        {
                                            string? modPath = modEntry.GetString();
                                            if (modPath != null)
                                            {
                                                enabledModsList.Add(Path.GetFileName(modPath));
                                            }
                                        }
                                    }
                                }


                                if (enabledModsList.Any())
                                {
                                    string mainModLocal = "crusader_conflicts.mod";
                                    string mainModSteam = "ugc_3612451961.mod";
                                    string agotPatchLocal = "crusader_conflicts_agot_compat_patch.mod";
                                    string agotPatchSteam = "ugc_3612526842.mod";
                                    string lotrPatchLocal = "crusader_conflicts_realms_in_exile_compat_patch.mod";
                                    string lotrPatchSteam = "ugc_3612526762.mod";

                                    int mainModIndex = enabledModsList.FindLastIndex(m =>
                                        m.Equals(mainModLocal, StringComparison.OrdinalIgnoreCase) ||
                                        m.Equals(mainModSteam, StringComparison.OrdinalIgnoreCase) ||
                                        m.Equals(MultiplayerTestMod, StringComparison.OrdinalIgnoreCase));

                                    bool loadOrderCorrect = true;
                                    string expectedOrderMessage = "";

                                    if (activePlaythrough == "AGOT")
                                    {
                                        int agotPatchIndex = enabledModsList.FindLastIndex(m =>
                                            m.Equals(agotPatchLocal, StringComparison.OrdinalIgnoreCase) ||
                                            m.Equals(agotPatchSteam, StringComparison.OrdinalIgnoreCase));
                                        if (mainModIndex == -1 || agotPatchIndex != enabledModsList.Count - 1 ||
                                            mainModIndex > agotPatchIndex)
                                        {
                                            loadOrderCorrect = false;
                                            expectedOrderMessage =
                                                "For the AGOT playthrough, it is recommended to have the 'Crusader Conflicts' mod loaded before the 'AGOT Compatibility Patch', and the patch should be last in your playset.";
                                        }
                                    }
                                    else if (activePlaythrough == "RealmsInExile")
                                    {
                                        int lotrPatchIndex = enabledModsList.FindLastIndex(m =>
                                            m.Equals(lotrPatchLocal, StringComparison.OrdinalIgnoreCase) ||
                                            m.Equals(lotrPatchSteam, StringComparison.OrdinalIgnoreCase));
                                        if (mainModIndex == -1 || lotrPatchIndex != enabledModsList.Count - 1 ||
                                            mainModIndex > lotrPatchIndex)
                                        {
                                            loadOrderCorrect = false;
                                            expectedOrderMessage =
                                                "For the Realms in Exile (LOTR) playthrough, it is recommended to have the 'Crusader Conflicts' mod loaded before the 'Realms in Exile Compatibility Patch', and the patch should be last in your playset.";
                                        }
                                    }
                                    else if (activePlaythrough == "TheFallenEagle")
                                    {
                                        string tfePatchLocal = "crusader_conflicts_the_fallen_eagle_compat_patch.mod";
                                        int tfePatchIndex = enabledModsList.FindLastIndex(m =>
                                            m.Equals(tfePatchLocal, StringComparison.OrdinalIgnoreCase) ||
                                            m.Equals(tfePatchSteam, StringComparison.OrdinalIgnoreCase));
                                        if (mainModIndex == -1 || tfePatchIndex != enabledModsList.Count - 1 ||
                                            mainModIndex > tfePatchIndex)
                                        {
                                            loadOrderCorrect = false;
                                            expectedOrderMessage =
                                                "For The Fallen Eagle playthrough, it is recommended to have the 'Crusader Conflicts' mod loaded before the 'The Fallen Eagle Compatibility Patch', and the patch should be last in your playset.";
                                        }
                                    }
                                    else // Default case
                                    {
                                        if (mainModIndex != enabledModsList.Count - 1)
                                        {
                                            loadOrderCorrect = false;
                                            expectedOrderMessage =
                                                "For maximum compatibility, it is recommended to place the 'Crusader Conflicts' mod at the very end of your playset's load order.";
                                        }
                                    }

                                    if (!loadOrderCorrect)
                                    {
                                        Program.Logger.Debug("Incorrect mod load order detected.");
                                        var result = MessageBox.Show(
                                            LocalizationService.GetString("LoadOrderWarning", expectedOrderMessage),
                                            LocalizationService.GetString("ModLoadOrderWarningTitle"),
                                            MessageBoxButtons.YesNo,
                                            MessageBoxIcon.Warning);
                                        if (result == DialogResult.No)
                                        {
                                            Program.Logger.Debug(
                                                "User cancelled execution due to incorrect mod load order.");
                                            return; // Stop execution
                                        }
                                    }
                                }

                                // NEW: Validate mapper-declared CK3 mod file names against the enabled playset
                                if (!string.IsNullOrEmpty(activePlaythrough))
                                {
                                    // Resolve game type from the playthrough directly: _gameType may still be
                                    // the default "attila" here on the first click, before SetPlaythrough() runs.
                                    var gameTypeForLookup = games.GameServiceFactory.ResolveGameTypeFromPlaythrough(activePlaythrough);
                                    var ck3ModFileNames = UnitMappers_BETA.GetUnitMappersModsCollectionFromTag(activePlaythrough, gameTypeForLookup).ck3ModFileNames;
                                    if (ck3ModFileNames.Any())
                                    {
                                        var missingCk3Mods = ck3ModFileNames.Where(pair => !enabledMods.Contains(pair.fileName)).ToList();
                                        if (missingCk3Mods.Any())
                                        {
                                            Program.Logger.Debug("Missing mapper-declared CK3 mods: " + string.Join(", ", missingCk3Mods.Select(p => p.fileName)));
                                            string missingList = string.Join(Environment.NewLine, missingCk3Mods.Select(p => p.displayName != null ? $"{p.displayName} ({p.fileName})" : p.fileName));
                                            var result = MessageBox.Show(LocalizationService.GetString("CK3ModsNotEnabled", missingList),
                                                                         LocalizationService.GetString("CK3ModsNotEnabledTitle"),
                                                                         MessageBoxButtons.YesNo,
                                                                         MessageBoxIcon.Warning);
                                            if (result == DialogResult.No)
                                            {
                                                Program.Logger.Debug("User cancelled execution because required CK3 mods are not enabled.");
                                                return; // Stop execution
                                            }
                                        }
                                    }
                                }
                            }
                        }
                        catch (Exception ex)
                        {
                            Program.Logger.Debug($"Error checking dlc_load.json: {ex.Message}. Proceeding without check.");
                        }
                    }
                    else
                    {
                        Program.Logger.Debug($"dlc_load.json not found at '{dlcLoadPath}'. Skipping playset check.");
                    }
                }
            }


            // Cancel any previous monitoring operation
            _battleMonitoringCts?.Cancel();
            _battleMonitoringCts?.Dispose();
            _battleMonitoringCts = new CancellationTokenSource();
            CancellationToken token = _battleMonitoringCts.Token;

            UnitMappers_BETA.ClearProvinceMapCache();

            if (BattleState.IsBattleInProgress())
            {
                var confirmResult = MessageBox.Show(LocalizationService.GetString("ConfirmStartCK3"),
                                                     LocalizationService.GetString("ConfirmStartCK3Title"),
                                                     MessageBoxButtons.YesNo,
                                                     MessageBoxIcon.Warning);
                if (confirmResult == DialogResult.No)
                {
                    SetBattleButtonsEnabled(true); // Re-enable buttons if user cancels
                    _battleMonitoringCts.Cancel(); // Cancel the newly created CTS if user aborts
                    return;
                }
            }

            if (!_programmaticClick)
            {
                PlaySound(@".\data\sounds\sword-slash-with-metal-shield-impact-185433.wav");
            }
            _programmaticClick = false; // Always reset after check

            _myVariable = 1;
            ExecuteButton.Enabled = false;
            ExecuteButton.BackgroundImage = Properties.Resources.start_new_disabled;
            ProcessCommands.ResumeProcess();

            BattleResult.Player_Combat = null; // Reset the static combat data
            BattleState.ClearBattleState();
            Unit.ResetUniqueIDCounter();
            UpdateUIForBattleState();

            /*
             *  ERASES OLD FILES
             */
            Program.Logger.Debug("Erasing old files.");
            string gamestateFile = @".\data\save_file_data\gamestate_file\gamestate";
            string editedGamestateFile = @".\data\save_file_data\gamestate";
            string savefileZip = @".\data\save_file_data\last_save.zip";
            if (System.IO.File.Exists(gamestateFile))
                System.IO.File.Delete(gamestateFile);
            if (System.IO.File.Exists(editedGamestateFile))
                System.IO.File.Delete(editedGamestateFile);
            if (System.IO.File.Exists(savefileZip))
                System.IO.File.Delete(savefileZip);

            string tempSiegesFile = CrusaderWars.data.save_file.Writter.DataTEMPFilesPaths.Sieges_Path();
            if (System.IO.File.Exists(tempSiegesFile))
            {
                System.IO.File.Delete(tempSiegesFile);
                Program.Logger.Debug("Deleted stale temp Sieges.txt file.");
            }

            // UnitsCardsNames.RemoveFiles(); // Moved to ProcessBattle

            while (true)
            {
                if (token.IsCancellationRequested)
                {
                    Program.Logger.Debug("ExecuteButton_Click loop cancelled.");
                    break;
                }

                Program.Logger.Debug("Starting main loop, waiting for CK3 battle.");
                this.Text = LocalizationService.GetString("AppTitleWaitingBattle");

                if (battleJustCompleted)
                {
                    // await BattleProcessor.CleanupAfterBattle(); // Method doesn't exist - commented out
                }

                bool filesCleared = false;
                int maxRetries = 3;
                for (int i = 0; i < maxRetries; i++)
                {
                    try
                    {
                        DataSearch.ClearLogFile();
                        // DeclarationsFile.Erase(); // Moved to ProcessBattle
                        // BattleScript.EraseScript(); // Moved to ProcessBattle
                        // BattleResult.ClearAttilaLog(); // Moved to ProcessBattle
                        Program.Logger.Debug("CK3 log snippet file cleared.");
                        filesCleared = true;
                        break; // Exit retry loop on success
                    }
                    catch (IOException ex)
                    {
                        Program.Logger.Debug($"Attempt {i + 1} to clear log files failed due to file lock: {ex.Message}. Retrying in 500ms...");
                        if (i == maxRetries - 1)
                        {
                            Program.Logger.Debug("Final attempt to clear log files failed.");
                            MessageBox.Show(LocalizationService.GetString("FileAccessError", ex.Message), LocalizationService.GetString("FileLockErrorTitle"),
                                MessageBoxButtons.OK, MessageBoxIcon.Error, MessageBoxDefaultButton.Button1, MessageBoxOptions.DefaultDesktopOnly);
                        }
                        else
                        {
                            Program.Logger.Debug($"Retrying file clear in 500ms...");
                            await Task.Delay(500); // Wait before retrying
                        }
                    }
                    catch (Exception ex)
                    {
                        Program.Logger.Debug($"Error clearing log files: {ex.Message}");
                        MessageBox.Show(LocalizationService.GetString("UnexpectedErrorClearingLogs"), LocalizationService.GetString("ErrorTitle"),
                            MessageBoxButtons.OK, MessageBoxIcon.Error, MessageBoxDefaultButton.Button1, MessageBoxOptions.DefaultDesktopOnly);
                        break; // Exit retry loop on unexpected error
                    }
                }

                if (!filesCleared)
                {
                    // If files could not be cleared after retries, break from the main loop
                    infoLabel.Text = LocalizationService.GetString("ReadyToStart");
                    ExecuteButton.Enabled = true;
                    this.Text = LocalizationService.GetString("AppTitle");
                    break;
                }

                if (!new client.LinuxSetup.Services.LinuxEnvironmentDetector().IsRunningOnLinux())
                {
                    try
                    {
                        CreateGameShortcut(_gameType);
                        Program.Logger.Debug("Attila shortcut created/verified for Windows.");
                    }
                    catch (Exception ex)
                    {
                        Program.Logger.Debug($"Error creating Attila shortcut: {ex.Message}");
                        MessageBox.Show(LocalizationService.GetString("ErrorCreatingShortcut"), LocalizationService.GetString("FileErrorTitle"),
                        MessageBoxButtons.OK, MessageBoxIcon.Error, MessageBoxDefaultButton.Button1, MessageBoxOptions.DefaultDesktopOnly);
                        infoLabel.Text = LocalizationService.GetString("ReadyToStart");
                        ExecuteButton.Enabled = true;
                        this.Text = LocalizationService.GetString("AppTitle");
                        break;
                    }
                }
                else
                {
                    Program.Logger.Debug("Running on Linux, skipping Windows shortcut creation.");
                }

                try
                {
                    //Open Crusader Kings 3
                    Games.StartCrusaderKingsProcess();
                    Program.Logger.Debug("CK3 process started/verified.");
                }
                catch (Exception ex)
                {
                    Program.Logger.Debug($"Error starting CK3: {ex.Message}");
                    MessageBox.Show(LocalizationService.GetString("PathError", "ck3.exe", "Crusader Kings 3"), LocalizationService.GetString("PathErrorTitle"),
                    MessageBoxButtons.OK, MessageBoxIcon.Error, MessageBoxDefaultButton.Button1, MessageBoxOptions.DefaultDesktopOnly);
                    infoLabel.Text = LocalizationService.GetString("ReadyToStart");
                    ExecuteButton.Enabled = true;
                    this.Text = LocalizationService.GetString("AppTitle");
                    break;
                }

                // BattleFile.ClearFile(); // Moved to ProcessBattle

                bool battleHasStarted = false;

                //Read log file and get all data from CK3
                using (FileStream logFile = System.IO.File.Open(debugLog_Path, FileMode.Open, FileAccess.Read, FileShare.Delete | FileShare.ReadWrite))
                {

                    using (StreamReader reader = new StreamReader(logFile))
                    {
                        logFile.Position = 0;
                        reader.DiscardBufferedData();

                        if (battleJustCompleted)
                        {
                            if (MultiplayerBattle.IsActive)
                            {
                                infoLabel.Text = LocalizationService.GetString(MultiplayerBattle.WasCancelled ? "WaitingForCK3Battle" : "MultiplayerBattleComplete");
                            }
                            else if (ModOptions.CloseCK3DuringBattle())
                            {
                                infoLabel.Text = LocalizationService.GetString("BattleCompleteLoadResults");
                            }
                            else
                            {
                                await Task.Delay(5000); // Delay to allow CK3 to recognize the new save file
                                infoLabel.Text = LocalizationService.GetString("BattleCompleteContinue");
                            }
                        }
                        else
                        {
                            infoLabel.Text = LocalizationService.GetString("WaitingForCK3Battle");
                        }
                        // Paste the line here
                        ExecuteButton.Size = new Size(197, 115);

                        Program.Logger.Debug("Waiting for CRUSADERCONFLICTS keyword in CK3 log...");
                        try
                        {
                            //Wait for CC keyword
                            while (!battleHasStarted)
                            {
                                if (token.IsCancellationRequested)
                                {
                                    Program.Logger.Debug("Waiting for CK3 battle loop cancelled.");
                                    break;
                                }

                                //Read each line
                                while (!reader.EndOfStream)
                                {
                                    string? line = reader.ReadLine();
                                    if (line == null) continue; // Ensure line is not null

                                    //If Battle Started
                                    if (line.Contains("CRUSADERWARS3") || line.Contains("CRUSADERCONFLICTS"))
                                    {
                                        Program.Logger.Debug("Battle keyword found in CK3 log. ");
                                        battleJustCompleted = false;
                                        battleHasStarted = true;
                                        break;
                                    }

                                }

                                // Check if CK3 process is still running
                                Process[] ck3Processes = Process.GetProcessesByName("ck3");
                                if (ck3Processes.Length == 0)
                                {
                                    Program.Logger.Debug("CK3 process not found while waiting for battle. Resetting UI.");
                                    _myVariable = 0;
                                    ExecuteButton.Enabled = true;
                                    if (ExecuteButton.Enabled)
                                    {
                                        ExecuteButton.BackgroundImage = Properties.Resources.start_new;
                                    }
                                    UpdateUIForBattleState();
                                    this.Text = LocalizationService.GetString("AppTitle");
                                    return;
                                }

                                logFile.Position = 0;
                                reader.DiscardBufferedData();
                                await Task.Delay(500); // Increased delay for efficiency
                            }
                        }
                        catch (Exception ex)
                        {
                            Program.Logger.Debug($"Error searching for battle in log: {ex.Message}");
                            MessageBox.Show(LocalizationService.GetString("ErrorSearchingBattle"), LocalizationService.GetString("CriticalErrorTitle"),
                            MessageBoxButtons.OK, MessageBoxIcon.Error, MessageBoxDefaultButton.Button1, MessageBoxOptions.DefaultDesktopOnly);
                            infoLabel.Text = LocalizationService.GetString("ReadyToStart");
                            ExecuteButton.Enabled = true;
                            this.Text = LocalizationService.GetString("AppTitle");
                            if (loadingScreen != null) CloseLoadingScreen();
                            break;
                        }

                        if (token.IsCancellationRequested)
                        {
                            Program.Logger.Debug("Skipping battle data reading due to cancellation.");
                            break;
                        }

                        try
                        {
                            UpdateLoadingScreenMessage("Getting data from CK3 save file...");
                            StartLoadingScreen();

                            infoLabel.Text = LocalizationService.GetString("ReadingCK3BattleData");
                            this.Text = LocalizationService.GetString("AppTitleReadingBattle");
                            this.Hide();

                            logFile.Position = 0;
                            reader.DiscardBufferedData();
                            log = reader.ReadToEnd();
                            log = RemoveASCII(log);
                            log = MultiplayerBattle.ReadLog(log);
                            BattleState.SaveLogSnippet(log);

                            if (battleHasStarted)
                            {
                                Program.Logger.Debug("Reading CK3 battle data from log.");
                                Data.Reset(); // ADDED as per plan
                                Program.Logger.Debug("Searching log data...");
                                DataSearch.Search(log);

                                Program.Logger.Debug("Setting playthrough...");
                                var requiredMods = SetPlaythrough(); // resolves _gameType and returns required mods (applied after ReadInstalledMods — see §17.4)
                                Program.Logger.Debug($"Reading installed mods for game type: {_gameType}...");
                                AttilaModManager.ReadInstalledMods(_gameType);
                                AttilaModManager.SetLoadingRequiredMods(requiredMods, _gameType); // must run AFTER ReadInstalledMods so it flags the freshly populated ModsPaths (chicken-and-egg fix, §17)
                                UpdateLoadingScreenUnitMapperMessage(UnitMappers_BETA.GetLoadedUnitMapperString(_gameType));
                                Program.Logger.Debug($"Creating user mods file for game type: {_gameType}...");
                                AttilaModManager.CreateUserModsFile(_gameType);
                            }
                        }
                        catch (Exception ex)
                        {
                            Program.Logger.Debug($"Error reading battle data from log: {ex.Message}");
                            this.Show();
                            if (loadingScreen != null) CloseLoadingScreen();
                            MessageBox.Show(LocalizationService.GetString("ErrorReadingBattleData", ex.Message), LocalizationService.GetString("DataErrorTitle"),
                            MessageBoxButtons.OK, MessageBoxIcon.Error, MessageBoxDefaultButton.Button1, MessageBoxOptions.DefaultDesktopOnly);
                            infoLabel.Text = LocalizationService.GetString("WaitingForCK3Battle");
                            this.Text = LocalizationService.GetString("AppTitleWaitingBattle");

                            //Data Clear
                            Data.Reset();
                            SetPlaythrough(); // Re-initialize playthrough after reset

                            continue;
                        }

                        logFile.Position = 0;
                        reader.DiscardBufferedData();

                        reader.Close();
                        logFile.Close();

                    }
                }

                if (token.IsCancellationRequested)
                {
                    Program.Logger.Debug("Skipping save file processing due to cancellation.");
                    break;
                }

                try
                {
                    UpdateLoadingScreenMessage("Getting data from CK3 save file...");

                    // Find the latest save file
                    var directory = new DirectoryInfo(saveGames_Path);
                    var lastSave = MultiplayerBattle.IsActive
                        ? await MultiplayerBattle.WaitForSave(saveGames_Path, token)
                        : directory.GetFiles("*.ck3")
                        .OrderByDescending(f => f.LastWriteTime)
                        .FirstOrDefault();

                    if (lastSave == null)
                    {
                        throw new FileNotFoundException("No CK3 save file found in the save games directory.");
                    }

                    // NEW: Wait for the file to be accessible
                    if (await WaitForFileAccess(lastSave.FullName, token) == false)
                    {
                        throw new IOException("Timed out waiting for CK3 to finish writing the save file. The file may be locked or corrupted.");
                    }

                    if (MultiplayerBattle.IsActive) await MultiplayerBattle.CheckFileLoading(token);

                    if (ModOptions.CloseCK3DuringBattle())
                    {
                        Games.CloseCrusaderKingsProcess();
                    }

                    //path_editedSave = Properties.Settings.Default.VAR_dir_save + @"\CrusaderWars_Battle.ck3";
                    path_editedSave = @".\data\save_file_data\gamestate_file\gamestate";
                    Program.Logger.Debug("Uncompressing and reading CK3 save file.");
                    SaveFile.Uncompress(MultiplayerBattle.IsActive ? lastSave.FullName : null);
                    Reader.ReadFile(path_editedSave);
                    DataSearch.FindSiegeCombatID();
                    if (!twbattle.BattleState.IsSiegeBattle)
                    {
                        BattleResult.GetPlayerCombatResult();
                        BattleResult.ReadPlayerCombat(CK3LogData.LeftSide.GetCommander().id);
                    }
                }
                catch (InvalidDataException ex) // SPECIFIC CATCH for zip errors
                {
                    Program.Logger.Debug($"Error reading save file (InvalidDataException): {ex.Message}");
                    this.Show();
                    if (loadingScreen != null) CloseLoadingScreen();
                    string errorMessage = "Error reading the save file: The file is not a valid save or is corrupted.\n\n" +
                                          "This often happens with Ironman or Cloud saves, which are not supported.\n\n" +
                                          "Troubleshooting:\n" +
                                          "1. Disable Ironman mode.\n" +
                                          "2. Use local saves instead of Steam Cloud.\n" +
                                          "3. Ensure the game has fully saved before a battle starts.\n" +
                                          "4. Verify game files in Steam.";
                    MessageBox.Show($"{LocalizationService.GetString("InvalidSaveFile")}\n\nTechnical Details: {ex.Message}", LocalizationService.GetString("InvalidSaveFileTitle"),
                        MessageBoxButtons.OK, MessageBoxIcon.Error, MessageBoxDefaultButton.Button1, MessageBoxOptions.DefaultDesktopOnly);

                    if (ModOptions.CloseCK3DuringBattle())
                    {
                        Games.StartCrusaderKingsProcess();
                    }
                    else
                    {
                        ProcessCommands.ResumeProcess();
                    }

                    //Data Clear
                    Data.Reset();
                    SetPlaythrough(); // Re-initialize playthrough after reset

                    continue;
                }
                catch (Exception ex)
                {
                    Program.Logger.Debug($"Error reading save file: {ex.Message}");
                    this.Show();
                    if (loadingScreen != null) CloseLoadingScreen();
                    MessageBox.Show(LocalizationService.GetString("ErrorReadingSaveFile", ex.Message), LocalizationService.GetString("SaveFileErrorTitle"),
                    MessageBoxButtons.OK, MessageBoxIcon.Error, MessageBoxDefaultButton.Button1, MessageBoxOptions.DefaultDesktopOnly);
                    if (ModOptions.CloseCK3DuringBattle())
                    {
                        Games.StartCrusaderKingsProcess();
                    }
                    else
                    {
                        ProcessCommands.ResumeProcess();
                    }

                    //Data Clear
                    Data.Reset();
                    SetPlaythrough(); // Re-initialize playthrough after reset

                    continue;

                }

                if (token.IsCancellationRequested)
                {
                    Program.Logger.Debug("Skipping army data processing due to cancellation.");
                    break;
                }

                try
                {
                    //1.0 Beta Debug
                    UpdateLoadingScreenMessage("Reading CK3 save file data...");
                    Program.Logger.Debug("Reading battle armies from CK3 save file.");
                    var armies = ArmiesReader.ReadBattleArmies();
                    attacker_armies = armies.attacker;
                    defender_armies = armies.defender;
                    MultiplayerBattle.ReadPositions(attacker_armies, defender_armies);

                    // The previous siege garrison generation logic has been removed as ArmiesReader now correctly identifies siege defenders.

                    Program.Logger.Debug($"Found {attacker_armies.Count} attacker armies and {defender_armies.Count} defender armies.");

                    // Mark battle as started only if setup succeeded
                    BattleState.MarkBattleStarted();
                    UpdateUIForBattleState();
                }
                catch (Exception ex)
                {
                    string errorDetails = $"Error reading battle armies: {ex.Message}";
                    string? stackTrace = ex.StackTrace;
                    Program.Logger.Debug(errorDetails);
                    if (!string.IsNullOrEmpty(stackTrace))
                    {
                        // Extract relevant part of stack trace
                        int index = stackTrace.IndexOf(" at Program");
                        string relevantStack = index >= 0 ? stackTrace.Substring(0, index) : stackTrace;
                        Program.Logger.Debug($"Stack Trace: {relevantStack}");
                    }

                    this.Show();
                    if (loadingScreen != null) CloseLoadingScreen();
                    string errorMessage = "Error reading the battle armies.\n\n" +
                            "Possible causes:\n" +
                            "❌ Playing in Ironman mode\n" +
                            "❌ Using Steam Cloud saves\n" +
                            "❌ Playing in debug mode\n" +
                            "❌ Save file using old format\n" +
                            "❌ Unsupported CK3 mods\n" +
                            "❌ Crusader Conflicts CK3 mod is not at the bottom of your playset\n\n" +
                            "Troubleshooting:\n" +
                            "1. Disable Ironman mode\n" +
                            "2. Use local saves instead of Steam Cloud\n" +
                            "3. Start a new non-debug game\n" +
                            "4. Verify game files in Steam\n" +
                            "5. Try a different save file\n" +
                            "6. Place Crusader Conflicts at the bottom of your playset";

                    MessageBox.Show($"{LocalizationService.GetString("ArmyDataError")}\n\nTechnical Details: {ex.Message}", LocalizationService.GetString("ArmyDataErrorTitle"),
                        MessageBoxButtons.OK, MessageBoxIcon.Error, MessageBoxDefaultButton.Button1, MessageBoxOptions.DefaultDesktopOnly);
                    if (ModOptions.CloseCK3DuringBattle())
                    {
                        Games.StartCrusaderKingsProcess();
                    }
                    else
                    {
                        ProcessCommands.ResumeProcess();
                    }
                    infoLabel.Text = LocalizationService.GetString("WaitingForCK3Battle");
                    this.Text = LocalizationService.GetString("AppTitleWaitingBattle");

                    //Data Clear
                    Data.Reset();
                    SetPlaythrough(); // Re-initialize playthrough after reset

                    continue;
                }

                if (token.IsCancellationRequested)
                {
                    Program.Logger.Debug("Skipping ProcessBattle due to cancellation.");
                    break;
                }

                ExecuteButton.Enabled = false;
                ContinueBattleButton.Enabled = false;
                if (!await BattleProcessor.ProcessBattle(this, attacker_armies, defender_armies, token))
                {
                    break;
                }

                // Battle processed successfully. Loop will continue.
                // Manually reset some UI elements for the next iteration,
                // without touching infoLabel.
                battleJustCompleted = true;
                UpdateUIForBattleState();
                // The line `ExecuteButton.Size = new Size(197, 115);` was moved from here.
            }

            // Reset UI if the main loop is broken by a critical error or cancellation
            _myVariable = 0;
            ExecuteButton.Enabled = true;
            if (ExecuteButton.Enabled)
            {
                ExecuteButton.BackgroundImage = Properties.Resources.start_new;
            }
            UpdateUIForBattleState();
            if (BattleState.IsBattleInProgress())
            {
                ContinueBattleButton.Enabled = true;
                LaunchAutoFixerButton.Enabled = true;
            }
            this.Text = LocalizationService.GetString("AppTitle");
        }

        private async Task<bool> WaitForFileAccess(string filePath, CancellationToken token)
        {
            UpdateLoadingScreenMessage("Waiting for CK3 to finish saving...");
            Program.Logger.Debug($"Waiting for file access to: {filePath}");

            long lastSize = -1;
            int stableCounter = 0;
            const int checksForStability = 3; // e.g., 3 checks * 500ms = 1.5 seconds of stability

            var stopwatch = Stopwatch.StartNew();
            while (stopwatch.Elapsed.TotalSeconds < 30)
            {
                if (token.IsCancellationRequested)
                {
                    Program.Logger.Debug("File access wait cancelled by user.");
                    return false;
                }

                try
                {
                    long currentSize = new FileInfo(filePath).Length;

                    if (lastSize == currentSize)
                    {
                        stableCounter++;
                        Program.Logger.Debug($"File size stable at {currentSize} bytes. Count: {stableCounter}/{checksForStability}");
                    }
                    else
                    {
                        stableCounter = 0;
                        Program.Logger.Debug($"File size changed to {currentSize} bytes. Resetting stability count.");
                    }

                    lastSize = currentSize;

                    if (stableCounter >= checksForStability)
                    {
                        // Now that size is stable, try to get exclusive access as a final check
                        using (FileStream fs = new FileStream(filePath, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                        {
                            fs.Close();
                            Program.Logger.Debug("File size stable and exclusive access acquired. Proceeding.");
                            return true;
                        }
                    }
                }
                catch (FileNotFoundException)
                {
                    Program.Logger.Debug("Save file not found yet. Waiting...");
                    stableCounter = 0; // Reset if file disappears
                }
                catch (IOException)
                {
                    // File is locked, wait and try again.
                    Program.Logger.Debug("Save file is locked by another process. Waiting...");
                    stableCounter = 0; // Reset stability count if we lose access
                }
                catch (Exception ex)
                {
                    Program.Logger.Debug($"An unexpected error occurred while waiting for file access: {ex.Message}");
                    return false;
                }

                await Task.Delay(500, token); // Wait 500ms before the next check
            }

            Program.Logger.Debug("Timed out waiting for file access after 30 seconds.");
            return false; // Timeout reached
        }

        private async void ContinueBattleButton_Click(object sender, EventArgs e)
        {
            SetBattleButtonsEnabled(false);
            if (await ValidateActiveUnitMapper() == false)
            {
                SetBattleButtonsEnabled(true);
                return;
            }
            Program.Logger.Debug("Continue Battle button clicked.");

            // Cancel any previous monitoring operation
            _battleMonitoringCts?.Cancel();
            _battleMonitoringCts?.Dispose();
            _battleMonitoringCts = new CancellationTokenSource();
            CancellationToken token = _battleMonitoringCts.Token;

            PlaySound(@".\data\sounds\sword-slash-with-metal-shield-impact-185444.wav");
            _myVariable = 1;
            ExecuteButton.BackgroundImage = Properties.Resources.start_new_disabled;

            // Update status label immediately
            string twDisplayName = _gameType == "rome_2" ? LocalizationService.GetString("TWRome2") : LocalizationService.GetString("TWAttila");
            infoLabel.Text = LocalizationService.GetString("PreparingBattle", twDisplayName);
            this.Text = LocalizationService.GetString("AppTitlePreparingBattle", twDisplayName);
            await Task.Delay(50); // Allow UI to update

            // Ensure Attila shortcut exists
            CreateGameShortcut(_gameType);

            // Restore battle context from saved log snippet
            Program.Logger.Debug("Restoring battle context from log snippet...");
            string? logSnippet = BattleState.LoadLogSnippet(); // Changed to nullable string
            if (string.IsNullOrEmpty(logSnippet))
            {
                Program.Logger.Debug("Failed to load battle context. Log snippet is missing or empty.");
                MessageBox.Show(LocalizationService.GetString("ContinueBattleError", LocalizationService.GetString("BattleContextFileMissing")), LocalizationService.GetString("ContinueBattleErrorTitle"), MessageBoxButtons.OK, MessageBoxIcon.Error);
                _myVariable = 0;
                ExecuteButton.Enabled = true;
                ContinueBattleButton.Enabled = true;
                LaunchAutoFixerButton.Enabled = true; // Re-enable Battle Tools button
                ExecuteButton.BackgroundImage = Properties.Resources.start_new;
                infoLabel.Text = LocalizationService.GetString("BattleInProgress"); // Reset status on early exit
                this.Text = LocalizationService.GetString("AppTitle"); // Reset status on early exit
                return;
            }
            Data.Reset(); // ADDED as per plan
            Unit.ResetUniqueIDCounter();
            Reader.ReadMetaData();
            DataSearch.Search(logSnippet);

            Program.Logger.Debug("Battle context restored.");

            path_editedSave = @".\data\save_file_data\gamestate_file\gamestate";

            try
            {
                Program.Logger.Debug("Re-loading army data for continued battle.");
                MultiplayerBattle.ReadLog(logSnippet);

                // Re-initialize mod and unit mapper context. Order matters: SetPlaythrough
                // resolves the battle game type (5.15.4) before either mod-manager call, so
                // both operate on the same game. SetLoadingRequiredMods must run AFTER
                // ReadInstalledMods so it flags the freshly populated ModsPaths (§17).
                var requiredMods = SetPlaythrough(); // resolves _gameType and returns required mods
                AttilaModManager.ReadInstalledMods(_gameType);
                AttilaModManager.SetLoadingRequiredMods(requiredMods, _gameType); // must run AFTER ReadInstalledMods so it flags the freshly populated ModsPaths (chicken-and-egg fix, §17)
                AttilaModManager.CreateUserModsFile(_gameType);
                Program.Logger.Debug($"Continued battle using game type: {_gameType}");

                DataSearch.FindSiegeCombatID();
                if (!twbattle.BattleState.IsSiegeBattle)
                {
                    BattleResult.GetPlayerCombatResult();
                    BattleResult.ReadPlayerCombat(CK3LogData.LeftSide.GetCommander().id);
                }
                var armies = ArmiesReader.ReadBattleArmies();
                attacker_armies = armies.attacker;
                defender_armies = armies.defender;
                MultiplayerBattle.ReadPositions(attacker_armies, defender_armies);
                Program.Logger.Debug($"Successfully re-loaded {attacker_armies.Count} attacker and {defender_armies.Count} defender armies.");
            }
            catch (Exception ex)
            {
                Program.Logger.Debug($"Failed to re-load army data: {ex.Message}");
                MessageBox.Show(LocalizationService.GetString("ContinueBattleError", LocalizationService.GetString("ArmyDataLoadFailed", ex.Message)), LocalizationService.GetString("ContinueBattleErrorTitle"), MessageBoxButtons.OK, MessageBoxIcon.Error);
                // Reset UI state
                _myVariable = 0;
                ExecuteButton.Enabled = true;
                ContinueBattleButton.Enabled = true;
                LaunchAutoFixerButton.Enabled = true; // Re-enable Battle Tools button
                ExecuteButton.BackgroundImage = Properties.Resources.start_new;
                infoLabel.Text = LocalizationService.GetString("BattleInProgress"); // Reset status on early exit
                this.Text = LocalizationService.GetString("AppTitle"); // Reset status on early exit
                return;
            }

            bool regenerateAndRestart = true; // Default behavior

            string twProcessName = _gameType == "rome_2" ? "Rome2" : "Attila";
            string twRunningName = _gameType == "rome_2" ? LocalizationService.GetString("TWRome2") : LocalizationService.GetString("TWAttila");
            Process[] attilaProcesses = Process.GetProcessesByName(twProcessName);
            if (attilaProcesses.Length > 0)
            {
                string message = LocalizationService.GetString("TotalWarRunning", twRunningName);
                string title = LocalizationService.GetString("TotalWarRunningTitle", twRunningName);
                DialogResult result = MessageBox.Show(message, title, MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);

                if (result == DialogResult.Yes)
                {
                    regenerateAndRestart = true;
                }
                else if (result == DialogResult.No)
                {
                    regenerateAndRestart = false;
                }
                else // Cancel
                {
                    // Re-enable buttons and return
                    _myVariable = 0;
                    ExecuteButton.Enabled = true;
                    ContinueBattleButton.Enabled = true;
                    LaunchAutoFixerButton.Enabled = true; // Re-enable Battle Tools button
                    if (ExecuteButton.Enabled)
                    {
                        ExecuteButton.BackgroundImage = Properties.Resources.start_new;
                    }
                    infoLabel.Text = LocalizationService.GetString("BattleInProgress"); // Reset status on early exit
                    this.Text = LocalizationService.GetString("AppTitle"); // Reset status on early exit
                    _battleMonitoringCts.Cancel(); // Cancel the newly created CTS if user aborts
                    return;
                }
            }

            ExecuteButton.Enabled = false;
            ContinueBattleButton.Enabled = false;
            _programmaticClick = true;
            if (await BattleProcessor.ProcessBattle(this, attacker_armies, defender_armies, token, regenerateAndRestart))
            {
                battleJustCompleted = true;
                // The battle finished successfully, start the main loop to wait for the next one.
                // ExecuteButton.PerformClick() does not work on a disabled button, so we call the handler directly.
                ExecuteButton_Click(this, EventArgs.Empty);
            }
            else
            {
                // A critical error occurred (e.g., couldn't start Attila) or was cancelled. Reset UI.
                UpdateUIForBattleState();
                ExecuteButton.Enabled = true;
                ContinueBattleButton.Enabled = true;
                LaunchAutoFixerButton.Enabled = true; // Re-enable Battle Tools button
                if (ExecuteButton.Enabled)
                {
                    ExecuteButton.BackgroundImage = Properties.Resources.start_new;
                }
                _myVariable = 0;
            }
        }

        private void ContinueBattleButton_MouseEnter(object sender, EventArgs e)
        {
            ContinueBattleButton.BackgroundImage = Properties.Resources.start_new_hover;
        }

        private void ContinueBattleButton_MouseLeave(object sender, EventArgs e)
        {
            ContinueBattleButton.BackgroundImage = Properties.Resources.start_new;
        }

        public void UpdateInfoLabel(string? message)
        {
            if (infoLabel != null && !infoLabel.IsDisposed && infoLabel.IsHandleCreated)
            {
                infoLabel.BeginInvoke(new Action(() =>
                {
                    if (infoLabel != null && !infoLabel.IsDisposed)
                    {
                        infoLabel.Text = message ?? string.Empty;
                    }
                }));
            }
        }

        public void SetBattleButtonsEnabled(bool enabled)
        {
            if (ExecuteButton != null && !ExecuteButton.IsDisposed && ExecuteButton.IsHandleCreated)
            {
                ExecuteButton.BeginInvoke(new Action(() =>
                {
                    ExecuteButton.Enabled = enabled;
                    if (ContinueBattleButton != null && !ContinueBattleButton.IsDisposed)
                    {
                        ContinueBattleButton.Enabled = enabled;
                    }
                    if (LaunchAutoFixerButton != null && !LaunchAutoFixerButton.IsDisposed)
                    {
                        LaunchAutoFixerButton.Enabled = enabled;
                    }
                }));
            }
        }

        /*---------------------------------------------
         * :::::::::::::PROCESS COMMANDS:::::::::::::::
         ---------------------------------------------*/

        /// <summary>
        /// Cross-platform process control commands. Delegates to an IProcessController implementation
        /// that is initialized at application startup based on the detected platform.
        /// The static API is preserved for backward compatibility with BattleProcessor.cs.
        /// </summary>
        public static class ProcessCommands
        {
            private static IProcessController? _controller;

            /// <summary>
            /// Initializes the ProcessCommands with a platform-specific controller.
            /// Must be called once at application startup before any Suspend/Resume operations.
            /// </summary>
            /// <param name="controller">The platform-specific process controller implementation.</param>
            /// <exception cref="ArgumentNullException">Thrown if controller is null.</exception>
            public static void Initialize(IProcessController controller)
            {
                _controller = controller ?? throw new ArgumentNullException(nameof(controller));
                Program.Logger.Debug($"ProcessCommands initialized with {controller.GetType().Name}. IsSupported: {controller.IsSupported}");
            }

            /// <summary>
            /// Suspends the ck3.exe process using the platform-specific controller.
            /// </summary>
            /// <exception cref="InvalidOperationException">Thrown if ProcessCommands has not been initialized.</exception>
            public static void SuspendProcess()
            {
                if (_controller == null)
                {
                    throw new InvalidOperationException(
                        "ProcessCommands has not been initialized. Call Initialize() at application startup.");
                }

                if (!_controller.IsSupported)
                {
                    Program.Logger.Debug("ProcessCommands.SuspendProcess: Controller does not support suspend on this platform. Skipping.");
                    return;
                }

                if (MultiplayerBattle.IsActive)
                {
                    Program.Logger.Debug("Multiplayer battle: CK3 keeps running for the other player.");
                    return;
                }

                _controller.SuspendProcess("ck3.exe");
            }

            /// <summary>
            /// Resumes the ck3.exe process using the platform-specific controller.
            /// </summary>
            /// <exception cref="InvalidOperationException">Thrown if ProcessCommands has not been initialized.</exception>
            public static void ResumeProcess()
            {
                if (_controller == null)
                {
                    throw new InvalidOperationException(
                        "ProcessCommands has not been initialized. Call Initialize() at application startup.");
                }

                if (!_controller.IsSupported)
                {
                    Program.Logger.Debug("ProcessCommands.ResumeProcess: Controller does not support resume on this platform. Skipping.");
                    return;
                }

                _controller.ResumeProcess("ck3.exe");
            }
        }

        /*---------------------------------------------
         * :::::::::::::: PLAYTHROUGHS ::::::::::::::::
         ---------------------------------------------*/
        private string GetActivePlaythroughTag()
        {
            string um_file = @".\settings\UnitMappers.xml";
            if (File.Exists(um_file))
            {
                try
                {
                    XmlDocument xmlDoc = new XmlDocument();
                    xmlDoc.Load(um_file);
                    var root = xmlDoc.DocumentElement;
                    if (root != null)
                    {
                        foreach (XmlNode node in root.ChildNodes)
                        {
                            if (node is XmlComment) continue;
                            if (node.InnerText == "True")
                            {
                                return node.Attributes?["name"]?.Value ?? "";
                            }
                        }
                    }
                }
                catch (Exception ex)
                {
                    Program.Logger.Debug($"Error reading UnitMappers.xml for playthrough tag: {ex.Message}");
                }
            }
            return "";
        }
        private string GetFriendlyPlaythroughName(string tag)
        {
            // First try to get the dynamic playthrough info from mapper folders
            var info = UnitMappers_BETA.GetPlaythroughInfoByTag(tag);
            if (info != null)
            {
                // Prefer ScreenNameShort for compact labels, fall back to ScreenName
                if (!string.IsNullOrEmpty(info.ScreenNameShort))
                    return info.ScreenNameShort;
                if (!string.IsNullOrEmpty(info.ScreenName))
                    return info.ScreenName;
            }
            // Fallback to legacy hardcoded names for known tags
            switch (tag)
            {
                case "DefaultCK3":
                    return "Crusader Kings";
                case "TheFallenEagle":
                    return "The Fallen Eagle";
                case "RealmsInExile":
                    return "Realms in Exile (LOTR)";
                case "AGOT":
                    return "A Game of Thrones (AGOT)";
                case "BookmarksPlus":
                    return "Bookmarks+ (pre-768)";
                case "Custom":
                    string? customName = UnitMappers_BETA.GetPlaythroughScreenName(tag);
                    if (!string.IsNullOrEmpty(customName)) return customName;
                    return "Custom";
                default:
                    string? friendlyName = UnitMappers_BETA.GetPlaythroughScreenName(tag);
                    if (!string.IsNullOrEmpty(friendlyName)) return friendlyName;
                    return "Selected"; // A safe default
            }
        }
        List<string> SetPlaythrough()
        {
            Program.Logger.Debug("Setting playthrough...");
            XmlDocument xmlDoc = new XmlDocument();
            xmlDoc.Load(@".\settings\UnitMappers.xml");
            string tagName = "";
            var root = xmlDoc.DocumentElement;
            if (root != null)
            {
                foreach (XmlNode node in root.ChildNodes)
                {
                    if (node is XmlComment) continue;
                    if (node.InnerText == "True")
                    {
                        tagName = node.Attributes?["name"]?.Value ?? "";
                        Program.Logger.Debug($"Playthrough tag found: {tagName}");
                        // Resolve and set the game type for this playthrough
                        _gameType = games.GameServiceFactory.ResolveGameTypeFromPlaythrough(tagName);
                        Program.Logger.Debug($"Game type resolved: {_gameType}");
                        break;
                    }
                }
            }
            var activeSubmods = mod_manager.SubmodManager.GetActiveSubmodsForPlaythrough(tagName);
            // 5.15.4: game type is resolved per battle inside GetUnitMapperModFromTagAndTimePeriod
            // (tag + Date.Year + MapperSelections). Adopt the resolved type afterwards; the
            // tag-level fallback above stays as the pre-battle guess for UI contexts.
            var requiredMods = UnitMappers_BETA.GetUnitMapperModFromTagAndTimePeriod(tagName, activeSubmods);
            _gameType = UnitMappers_BETA.ResolvedBattleGameType;
            Program.Logger.Debug($"Battle game type resolved: {_gameType}");
            return requiredMods;
        }



        /*---------------------------------------------
         * :::::::::::GAMES INITIALIZATION:::::::::::::
         ---------------------------------------------*/
        public struct Games // Changed to public for BattleProcessor access
        {
            public static void StartCrusaderKingsProcess()
            {
                Program.Logger.Debug("Checking for CK3 process...");
                Process[] process_ck3 = Process.GetProcessesByName("ck3");
                if (process_ck3.Length == 0)
                {
                    Program.Logger.Debug("CK3 process not found. Starting CK3.");
                    MultiplayerBattle.RemoveOldResult();
                    string arguments = ModOptions.IsMultiplayerModeEnabled() ? "-filewatcher" : ""; // CK3 then loads changed files while it is running
                    Process.Start(new ProcessStartInfo(Properties.Settings.Default.VAR_ck3_path, arguments) { UseShellExecute = true });
                }
                else
                {
                    Program.Logger.Debug("CK3 process already running.");
                }

            }

            public static void CloseCrusaderKingsProcess()
            {
                Program.Logger.Debug("Closing CK3 process...");
                Process[] process_ck3 = Process.GetProcessesByName("ck3");
                foreach (Process worker in process_ck3)
                {
                    worker.Kill();
                    worker.WaitForExit();
                    worker.Dispose();
                }

                Program.Logger.Debug("CK3 process closed.");
            }

            public static void LoadBattleResults()
            {
                Program.Logger.Debug("Loading CK3 with battle results...");
                Process[] process_ck3 = Process.GetProcessesByName("ck3");
                if (process_ck3.Length == 0)
                {
                    Program.Logger.Debug("CK3 process not found. Starting CK3 with --continuelastsave.");
                    string ck3_path = Properties.Settings.Default.VAR_ck3_path;
                    Process.Start(new ProcessStartInfo(ck3_path, "--continuelastsave") { UseShellExecute = true });
                }
                else
                {
                    Program.Logger.Debug("CK3 process is already running. Cannot automatically load last save. Please continue manually in CK3.");
                }
            }

            public static void StartTotalWarProcess(string gameType)
            {
                // The resolved service owns the display name and shortcut names; for Attila
                // these are edition-aware (ATTILA_EE.exe -> "CC Attila EE.lnk" / EE args).
                var gameService = games.GameServiceFactory.GetGameService(gameType);
                string gameDisplayName = gameService.GetDisplayName();
                Program.Logger.Debug($"Starting {gameDisplayName} process...");
                string shortcutPath;
                bool isLinux = new client.LinuxSetup.Services.LinuxEnvironmentDetector().IsRunningOnLinux();

                if (isLinux)
                {
                    shortcutPath = @".\data\attila\" + gameService.GetLinuxShortcutName();
                    Program.Logger.Debug($"Using Linux shortcut path: {shortcutPath}");
                }
                else
                {
                    // Determine shortcut name based on game type (edition-aware for Attila)
                    string shortcutName = gameService.GetShortcutName();
                    shortcutPath = @".\" + shortcutName;
                    Program.Logger.Debug($"Using Windows shortcut path: {shortcutPath}");
                    // Ensure the shortcut exists before we try to launch it: it may not have
                    // been created at startup if the game path was configured afterwards.
                    CreateGameShortcut(gameType);
                }

                // Prefer the .lnk shortcut; fall back to the .bat launcher written by
                // CreateBatchFallback when WSH could not create the .lnk.
                string launchPath = shortcutPath;
                if (!System.IO.File.Exists(launchPath))
                {
                    string batchPath = shortcutPath.Replace(".lnk", ".bat");
                    if (System.IO.File.Exists(batchPath))
                    {
                        Program.Logger.Debug($"Shortcut '{shortcutPath}' missing; using batch fallback '{batchPath}'.");
                        launchPath = batchPath;
                    }
                    else
                    {
                        string errorMessage = $"The required launcher shortcut was not found at '{shortcutPath}'.";
                        if (isLinux)
                        {
                            errorMessage += "\nPlease run the Linux Setup wizard from the Mod Settings screen to generate it.";
                        }
                        else
                        {
                            errorMessage += "\nPlease restart the process. The application should create it automatically.";
                        }
                        Program.Logger.Debug(errorMessage);
                        MessageBox.Show(errorMessage, LocalizationService.GetString("ShortcutMissingTitle"), MessageBoxButtons.OK, MessageBoxIcon.Error);
                        return; // Stop execution
                    }
                }

                Program.Logger.Debug($"Executing shortcut: {launchPath}");
                Process.Start(new ProcessStartInfo(launchPath) { UseShellExecute = true });
            }

            public async static Task CloseTotalWarProcess()
            {
                // Kill whichever Total War game the current battle resolved to (Attila,
                // Attila Enhanced Edition or Rome 2) — the service owns the process name.
                var gameService = games.GameServiceFactory.GetGameService(unit_mapper.UnitMappers_BETA.ResolvedBattleGameType);
                string processName = gameService.GetProcessName();
                string gameDisplayName = gameService.GetDisplayName();
                Program.Logger.Debug($"Closing {gameDisplayName} process...");
                Process[] process_attila = Process.GetProcessesByName(processName);
                foreach (Process worker in process_attila)
                {
                    worker.Kill();
                    worker.WaitForExit();
                    worker.Dispose();
                }
                await Task.Delay(1);
                Program.Logger.Debug($"{gameDisplayName} process closed.");
            }
        };

        /*---------------------------------------------
         * :::::::::::LOADING SCREEN FUNCS:::::::::::::
         ---------------------------------------------*/
        // Returns the InnerText of the named UnitMappers node, or "False" if the node is missing.
        // This prevents a NullReferenceException when UnitMappers.xml is out of date or lacks a node
        // (e.g. a playthrough added in a newer version). Mirrors GetOrCreateUnitMapperOption's safe default.
        private static string GetUnitMapperState(XmlDocument doc, string name)
        {
            return doc.SelectSingleNode($"//UnitMappers [@name='{name}']")?.InnerText ?? "False";
        }

        void ChangeLoadingScreenImage()
        {
            Program.Logger.Debug("Changing loading screen image based on playthrough.");
            string file = @".\settings\UnitMappers.xml";
            XmlDocument xmlDoc = new XmlDocument();
            xmlDoc.Load(file);

            var ck3ToggleStateStr = GetUnitMapperState(xmlDoc, "DefaultCK3");
            var tfeToggleStateStr = GetUnitMapperState(xmlDoc, "TheFallenEagle");
            var lotrToggleStateStr = GetUnitMapperState(xmlDoc, "RealmsInExile");
            var agotToggleStateStr = GetUnitMapperState(xmlDoc, "AGOT");
            var bookmarksPlusToggleStateStr = GetUnitMapperState(xmlDoc, "BookmarksPlus");

            string playthrough = "";
            if (ck3ToggleStateStr == "True") playthrough = "Medieval";
            if (tfeToggleStateStr == "True") playthrough = "TheFallenEagle";
            if (lotrToggleStateStr == "True") playthrough = "Lotr";
            if (agotToggleStateStr == "True") playthrough = "AGOT"; // Added AGOT tab
            if (bookmarksPlusToggleStateStr == "True") playthrough = "BookmarksPlus";

            // Prefer a mapper-provided loading_screen.png matching the active playthrough tag
            // and the current game year; fall back to the hardcoded images below when absent.
            string activeTag = GetActivePlaythroughTag();
            if (!string.IsNullOrEmpty(activeTag))
            {
                try
                {
                    string? screenPath = UnitMappers_BETA.GetLoadingScreenPath(activeTag);
                    if (screenPath != null)
                    {
                        byte[] imageBytes = File.ReadAllBytes(screenPath);
                        using (var ms = new MemoryStream(imageBytes))
                        {
                            var custom = new Bitmap(ms);
                            loadingScreen!.BackgroundImage?.Dispose();
                            loadingScreen!.BackgroundImage = custom;
                            Program.Logger.Debug($"Using mapper loading screen '{screenPath}' for playthrough '{activeTag}'.");
                            return;
                        }
                    }
                }
                catch (Exception ex)
                {
                    Program.Logger.Debug($"Error loading mapper loading screen for '{activeTag}': {ex.Message}. Using fallback.");
                }
            }

            Program.Logger.Debug($"Playthrough detected: {playthrough}. Setting background image.");
            switch (playthrough)
            {
                case "Medieval":
                    loadingScreen!.BackgroundImage = Properties.Resources.LS_medieval;
                    break;
                case "LateAntiquity":
                    loadingScreen!.BackgroundImage = Properties.Resources.LS_late_antiquity;
                    break;
                case "TheFallenEagle":
                    loadingScreen!.BackgroundImage = Properties.Resources.LS_late_antiquity;
                    break;
                case "Lotr":
                    loadingScreen!.BackgroundImage = Properties.Resources.LS_lotr;
                    break;
                case "AGOT": // Added AGOT tab
                    loadingScreen!.BackgroundImage = Properties.Resources.LS_agot;
                    break;
                case "BookmarksPlus":
                    loadingScreen!.BackgroundImage = Properties.Resources.LS_bookmarksplus;
                    break;
                default:
                    loadingScreen!.BackgroundImage = Properties.Resources.LS_medieval;
                    break;
            }
        }
        public void StartLoadingScreen()
        {
            Program.Logger.Debug("Starting loading screen thread.");
            loadingThread = new Thread(new ThreadStart(() =>
            {
                loadingScreen = new LoadingScreen();
                ChangeLoadingScreenImage();
                Application.Run(loadingScreen);
            }));

            loadingThread.IsBackground = true;
            loadingThread.SetApartmentState(ApartmentState.STA);
            loadingThread.Start();

            // Ensure the loading screen is created before continuing
            while (loadingScreen == null || !loadingScreen.IsHandleCreated)
            {
                Thread.Sleep(50);
            }
        }

        public void UpdateLoadingScreenMessage(string? message)
        {
            if (loadingScreen != null && loadingScreen.IsHandleCreated)
            {
                loadingScreen.BeginInvoke(new Action(() => loadingScreen.ChangeMessage(message ?? string.Empty)));
            }
        }

        public void UpdateLoadingScreenUnitMapperMessage(string? message)
        {
            if (loadingScreen != null && loadingScreen.IsHandleCreated)
            {
                loadingScreen.BeginInvoke(new Action(() => loadingScreen.ChangeUnitMapperMessage(message ?? string.Empty)));
            }
        }

        public void CloseLoadingScreen()
        {
            Program.Logger.Debug("Closing loading screen.");
            if (loadingScreen == null) return;

            if (loadingScreen.InvokeRequired)
            {
                loadingScreen.Invoke(new Action(() => loadingScreen.Close()));
            }
            else
            {
                loadingScreen.Close();
            }

            // Ensure the thread is properly cleaned up
            if (loadingThread != null)
            {
                loadingThread.Join();
                loadingThread = null;
            }
            loadingScreen = null;
        }



        /*---------------------------------------------
         * :::::::::::LOW-LEVEL FUNCTIONS  :::::::::::::
         ---------------------------------------------*/
        public static string RemoveASCII(string inputString)
        {
            StringBuilder sb = new StringBuilder();
            string apostrophe = "'";
            foreach (char c in inputString)
            {
                if ((c >= '0' && c <= '9') || (c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z') || c == '.' || c == '_' || c == '\n' || c == '-' || c == ':' || c == ' ' || char.IsLetter(c) || c == '?' || c == apostrophe[0] || c == '%')
                {
                    sb.Append(c);
                }
            }
            return sb.ToString();
        }

        private void LoadDLLs()
        {
            Program.Logger.Debug("Loading DLLs from data\\dlls folder.");
            try
            {
                string dll_folder = @".\data\dlls";
                foreach (string dllFile in Directory.GetFiles(dll_folder, "*.dll"))
                {
                    Program.Logger.Debug($"Loading DLL: {dllFile}");
                    Assembly assembly = Assembly.LoadFrom(dllFile);
                    AppDomain.CurrentDomain.Load(assembly.GetName());
                }
                Program.Logger.Debug("Finished loading DLLs.");
            }
            catch (Exception ex)
            {
                Program.Logger.Debug($"Error loading DLLs: {ex.Message}");
                return;
            }

        }

        private void SettingsBtn_Click(object sender, EventArgs e)
        {
            Program.Logger.Debug("Settings button clicked.");
            SettingsBtn.BackgroundImage = Properties.Resources.options_btn_click_no_text;
            PlaySound(@".\data\sounds\metal-dagger-hit-185444.wav");

            // Capture state before settings change
            string originalPlaythrough = GetActivePlaythroughTag();
            bool wasBattleInProgress = BattleState.IsBattleInProgress();

            Options optionsChild = new Options();
            optionsChild.ShowDialog();

            // Check if playthrough changed during an active battle
            if (wasBattleInProgress)
            {
                string newPlaythrough = GetActivePlaythroughTag();
                if (originalPlaythrough != newPlaythrough)
                {
                    Program.Logger.Debug("Playthrough changed during active battle. Resetting battle state.");
                    MessageBox.Show(
                        LocalizationService.GetString("PlaythroughChangedDuringBattle") + "\n\n" + LocalizationService.GetString("BattleDiscardedDetail"),
                        LocalizationService.GetString("BattleDiscardedTitle"),
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Warning
                    );
                    BattleState.ClearBattleState();
                    Unit.ResetUniqueIDCounter();
                    UpdateUIForBattleState();
                }
            }

            Options.ReadOptionsFile();
            UpdatePlaythroughDisplay(); // Update display after settings are closed
        }


        private void HomePage_FormClosing(object sender, EventArgs e)
        {
            Program.Logger.Debug("HomePage form closing.");
            _battleMonitoringCts?.Cancel(); // Cancel any active monitoring
            _battleMonitoringCts?.Dispose(); // Dispose the CTS
            ProcessCommands.ResumeProcess();
        }

        private void PlaySound(string soundFilePath)
        {
            try
            {
                if (File.Exists(soundFilePath))
                {
                    new SoundPlayer(soundFilePath).Play();
                }
                else
                {
                    Program.Logger.Debug($"Sound file not found: {soundFilePath}");
                }
            }
            catch (Exception ex)
            {
                Program.Logger.Debug($"Error playing sound {soundFilePath}: {ex.Message}");
            }
        }

        private void viewLogsLink_Click(object sender, EventArgs e)
        {
            PlaySound(@".\data\sounds\metal-dagger-hit-185444.wav");

            string logPath = Path.GetFullPath(@".\data\debug.log");
            if (System.IO.File.Exists(logPath))
            {
                // Open explorer and highlight debug.log
                Process.Start(new ProcessStartInfo("explorer.exe", $"/select, \"{logPath}\"") { UseShellExecute = true });
            }
            else
            {
                // Fallback if file not found
                string folderPath = Path.GetFullPath(@".\data");
                if (Directory.Exists(folderPath))
                {
                    Process.Start(new ProcessStartInfo("explorer.exe", folderPath) { UseShellExecute = true });
                }
                else
                {
                    MessageBox.Show(LocalizationService.GetString("LogFolderNotFound"),
                                    LocalizationService.GetString("LogLocationErrorTitle"),
                                    MessageBoxButtons.OK,
                                    MessageBoxIcon.Information);
                }
            }
        }

        private void discordLink_Click(object sender, EventArgs e)
        {
            PlaySound(@".\data\sounds\metal-dagger-hit-185444.wav");
            Process.Start(new ProcessStartInfo("https://discord.gg/eFZTprHh3j") { UseShellExecute = true });
        }

        private void WebsiteBTN_Click(object sender, EventArgs e)
        {
            Program.Logger.Debug("Website button clicked.");
            WebsiteBTN.BackgroundImage = Properties.Resources.website_btn_click_no_text;
            PlaySound(@"..\data\sounds\metal-dagger-hit-185444.wav");
            Process.Start(new ProcessStartInfo("https://crusader-conflicts.vercel.app/") { UseShellExecute = true });

        }

        private void SteamBTN_Click(object sender, EventArgs e)
        {
            Program.Logger.Debug("Steam button clicked.");
            SteamBTN.BackgroundImage = Properties.Resources.steam_btn_click_no_text;
            PlaySound(@".\data\sounds\metal-dagger-hit-185444.wav");
            Process.Start(new ProcessStartInfo("https://steamcommunity.com/sharedfiles/filedetails/?id=3612451961") { UseShellExecute = true });
        }

        private void ExecuteButton_MouseEnter(object sender, EventArgs e)
        {
            if (ExecuteButton.Enabled)
                ExecuteButton.BackgroundImage = Properties.Resources.start_new_hover;
        }

        private void ExecuteButton_MouseHover(object sender, EventArgs e)
        {
            if (ExecuteButton.Enabled)
                ExecuteButton.BackgroundImage = Properties.Resources.start_new_hover;
        }

        private void ExecuteButton_MouseLeave(object sender, EventArgs e)
        {
            if (ExecuteButton.Enabled)
                ExecuteButton.BackgroundImage = Properties.Resources.start_new;
        }

        private void SettingsBtn_MouseHover(object sender, EventArgs e)
        {
            SettingsBtn.BackgroundImage = Properties.Resources.options_btn_hover_no_text;
        }

        private void SettingsBtn_MouseLeave(object sender, EventArgs e)
        {
            SettingsBtn.BackgroundImage = Properties.Resources.options_btn_no_text;
        }

        private void SettingsBtn_MouseEnter(object sender, EventArgs e)
        {
            SettingsBtn.BackgroundImage = Properties.Resources.options_btn_hover_no_text;
        }

        private void WebsiteBTN_MouseEnter(object sender, EventArgs e)
        {
            WebsiteBTN.BackgroundImage = Properties.Resources.website_btn_hover1_no_text;
        }

        private void WebsiteBTN_MouseHover(object sender, EventArgs e)
        {
            WebsiteBTN.BackgroundImage = Properties.Resources.website_btn_hover1_no_text;
        }

        private void WebsiteBTN_MouseLeave(object sender, EventArgs e)
        {
            WebsiteBTN.BackgroundImage = Properties.Resources.website_btn_no_text;
        }

        private void SteamBTN_MouseEnter(object sender, EventArgs e)
        {
            SteamBTN.BackgroundImage = Properties.Resources.steam_btn_hover1_no_text;
        }

        private void SteamBTN_MouseHover(object sender, EventArgs e)
        {
            SteamBTN.BackgroundImage = Properties.Resources.steam_btn_hover1_no_text;
        }

        private void SteamBTN_MouseLeave(object sender, EventArgs e)
        {
            SteamBTN.BackgroundImage = Properties.Resources.steam_btn_no_text;
        }

        private async void labelVersion_Click(object sender, EventArgs e)
        {
            var version = _appVersion;
            if (!string.IsNullOrEmpty(version))
            {
                string? url = await _updater.GetReleaseUrlForVersion(version, false);
                if (!string.IsNullOrEmpty(url))
                {
                    Process.Start(new ProcessStartInfo(url!) { UseShellExecute = true });
                }
            }
        }

        [SupportedOSPlatform("windows")]
        private async void labelMappersVersion_Click(object sender, EventArgs e)
        {
            if (!string.IsNullOrEmpty(_umVersion))
            {
                string? url = await _updater.GetReleaseUrlForVersion(_umVersion, true);
                if (!string.IsNullOrEmpty(url))
                {
                    Process.Start(new ProcessStartInfo(url!) { UseShellExecute = true });
                }
            }
        }

        [SupportedOSPlatform("windows")]
        private void LaunchAutoFixerButton_MouseEnter(object sender, EventArgs e)
        {
            LaunchAutoFixerButton.BackgroundImage = Properties.Resources.start_new_hover;
        }


        [SupportedOSPlatform("windows")]
        private void LaunchAutoFixerButton_MouseLeave(object sender, EventArgs e)
        {
            LaunchAutoFixerButton.BackgroundImage = Properties.Resources.start_new;
        }

        #region CK3 Mod Updater Logic

        private class ModUpdateInfo
        {
            public string Name { get; set; } = "";
            public string OldVersion { get; set; } = "0.0.0";
            public string NewVersion { get; set; } = "0.0.0";
            public string SourceModFile { get; set; } = "";
            public string SourceModDir { get; set; } = "";
            public string TargetModFile { get; set; } = "";
            public string TargetModDir { get; set; } = "";
            public string ModDirectoryName { get; set; } = "";
            public string SteamWorkshopId { get; set; } = ""; // Added to track Steam Workshop ID
            public bool IsSteamWorkshopPresent { get; set; } = false; // Added to track if Steam version exists
        }

        [SupportedOSPlatform("windows")]
        private (string version, string name, string pathDir, string steamWorkshopId) ParseModFile(string modFilePath)
        {
            if (!File.Exists(modFilePath))
            {
                return ("0.0.0", "", "", "");
            }

            string version = "0.0.0";
            string name = "";
            string pathDir = "";
            string steamWorkshopId = "";

            try
            {
                var lines = File.ReadAllLines(modFilePath);
                foreach (var line in lines)
                {
                    if (line.Trim().StartsWith("version="))
                    {
                        var match = System.Text.RegularExpressions.Regex.Match(line, @"version\s*=\s*""([^""]*)""");
                        if (match.Success)
                        {
                            version = match.Groups[1].Value;
                        }
                    }
                    else if (line.Trim().StartsWith("name="))
                    {
                        var match = System.Text.RegularExpressions.Regex.Match(line, @"name\s*=\s*""([^""]*)""");
                        if (match.Success)
                        {
                            name = match.Groups[1].Value;
                        }
                    }
                    else if (line.Trim().StartsWith("path="))
                    {
                        var match = System.Text.RegularExpressions.Regex.Match(line, @"path\s*=\s*""([^""]*)""");
                        if (match.Success)
                        {
                            pathDir = Path.GetFileName(match.Groups[1].Value.TrimEnd('/', '\\'));
                        }
                    }
                    else if (line.Trim().StartsWith("steam_workshop_id="))
                    {
                        var match = System.Text.RegularExpressions.Regex.Match(line, @"steam_workshop_id\s*=\s*""([^""]*)""");
                        if (match.Success)
                        {
                            steamWorkshopId = match.Groups[1].Value;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Program.Logger.Debug($"Error parsing .mod file '{modFilePath}': {ex.Message}");
                return ("0.0.0", "", "", "");
            }

            return (version, name, pathDir, steamWorkshopId);
        }

        [SupportedOSPlatform("windows")]
        private async Task<bool> CheckForCK3ModUpdatesAsync()
        {
            Program.Logger.Debug("Checking for CK3 mod updates...");
            string sourceModsDir = @".\ck3_mods";

            string ck3SaveGameDir = Properties.Settings.Default.VAR_dir_save;
            if (string.IsNullOrEmpty(ck3SaveGameDir) || !ck3SaveGameDir.EndsWith("save games"))
            {
                Program.Logger.Debug("CK3 save game directory is not configured correctly. Skipping CK3 mod update check.");
                return true; // Allow execution to continue if path is bad
            }
            string targetModsDir = ck3SaveGameDir.Replace("save games", "mod");

            if (!Directory.Exists(sourceModsDir))
            {
                Program.Logger.Debug("Source ck3_mods directory not found. Skipping check.");
                return true; // Allow execution to continue
            }
            if (!Directory.Exists(targetModsDir))
            {
                Program.Logger.Debug($"Target CK3 mod directory not found at '{targetModsDir}'. Skipping check.");
                return true; // Allow execution to continue
            }

            var modsToUpdate = new List<ModUpdateInfo>();
            var skippedMods = new List<string>(); // Track mods that are skipped

            try
            {
                foreach (var sourceModFile in Directory.GetFiles(sourceModsDir, "*.mod"))
                {
                    var (newVersion, modName, modDirName, steamWorkshopId) = ParseModFile(sourceModFile);

                    if (string.IsNullOrEmpty(modName) || string.IsNullOrEmpty(modDirName))
                    {
                        Program.Logger.Debug($"Could not parse name or path from '{sourceModFile}'. Skipping.");
                        continue;
                    }

                    string targetModFile = Path.Combine(targetModsDir, Path.GetFileName(sourceModFile));
                    var (oldVersion, _, _, _) = ParseModFile(targetModFile);

                    // Check if a Steam Workshop version exists
                    bool isSteamWorkshopPresent = false;
                    if (!string.IsNullOrEmpty(steamWorkshopId))
                    {
                        string steamWorkshopModFile = Path.Combine(targetModsDir, $"ugc_{steamWorkshopId}.mod");
                        isSteamWorkshopPresent = File.Exists(steamWorkshopModFile);
                        if (isSteamWorkshopPresent)
                        {
                            Program.Logger.Debug($"Steam Workshop version of '{modName}' (ugc_{steamWorkshopId}.mod) found. Skipping local mod installation.");
                            skippedMods.Add(modName);
                        }
                    }

                    // Only add to update list if Steam Workshop version is NOT present
                    if (_updater.IsNewerVersion(oldVersion, newVersion) && !isSteamWorkshopPresent)
                    {
                        Program.Logger.Debug($"Found newer version for mod '{modName}'. Old: {oldVersion}, New: {newVersion}");
                        modsToUpdate.Add(new ModUpdateInfo
                        {
                            Name = modName,
                            OldVersion = oldVersion,
                            NewVersion = newVersion,
                            SourceModFile = sourceModFile,
                            TargetModFile = targetModFile,
                            ModDirectoryName = modDirName,
                            SourceModDir = Path.Combine(sourceModsDir, modDirName),
                            TargetModDir = Path.Combine(targetModsDir, modDirName),
                            SteamWorkshopId = steamWorkshopId,
                            IsSteamWorkshopPresent = isSteamWorkshopPresent
                        });
                    }
                }
            }
            catch (Exception ex)
            {
                Program.Logger.Debug($"An error occurred while checking for mod updates: {ex.Message}");
                return true; // Allow execution to continue on unexpected error
            }

            if (!modsToUpdate.Any() && !skippedMods.Any())
            {
                Program.Logger.Debug("All CK3 mods are up-to-date.");
                return true;
            }

            var sb = new StringBuilder();
            bool needsUpdate = modsToUpdate.Any();

            if (needsUpdate)
            {
                sb.AppendLine("Updates are available for your Crusader Kings III mods managed by this app.");
                sb.AppendLine();
                sb.AppendLine("The following mods will be updated:");
                foreach (var mod in modsToUpdate)
                {
                    sb.AppendLine($"  • {mod.Name} (v{mod.OldVersion} -> v{mod.NewVersion})");
                }
                sb.AppendLine();
                sb.AppendLine($"Mods will be updated in the following directory:");
                sb.AppendLine(targetModsDir);
                sb.AppendLine();
            }

            if (skippedMods.Any())
            {
                if (needsUpdate)
                {
                    sb.AppendLine("The following mods will NOT be updated because you have the Steam Workshop version installed:");
                }
                else
                {
                    sb.AppendLine("All available mod updates have been skipped because you have the Steam Workshop versions installed:");
                }

                foreach (var modName in skippedMods)
                {
                    sb.AppendLine($"  • {modName}");
                }
                sb.AppendLine();
            }

            if (!needsUpdate)
            {
                sb.AppendLine("No local mod updates will be performed.");
                MessageBox.Show(sb.ToString(), LocalizationService.GetString("CK3ModUpdatesSkippedTitle"), MessageBoxButtons.OK, MessageBoxIcon.Information);
                Program.Logger.Debug("All CK3 mod updates skipped due to Steam Workshop versions being present.");
                return true;
            }
            else
            {
                sb.AppendLine("Crusader Kings III must be closed to perform this update.");
                sb.AppendLine();
                sb.AppendLine("Do you want to update these mods now?");

                var result = MessageBox.Show(sb.ToString(), LocalizationService.GetString("CK3ModUpdatesAvailableTitle"), MessageBoxButtons.YesNo, MessageBoxIcon.Information);

                if (result == DialogResult.Yes)
                {
                    return await PerformModUpdateAsync(modsToUpdate, targetModsDir);
                }
                else
                {
                    Program.Logger.Debug("User declined CK3 mod updates.");
                    return true;
                }
            }
        }

        [SupportedOSPlatform("windows")]
        private async Task<bool> PerformModUpdateAsync(List<ModUpdateInfo> modsToUpdate, string targetModsDir)
        {
            Program.Logger.Debug("Starting CK3 mod update process...");

            if (Process.GetProcessesByName("ck3").Length > 0)
            {
                var closeResult = MessageBox.Show(LocalizationService.GetString("CloseCK3Prompt"), LocalizationService.GetString("CloseCK3Title"), MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
                if (closeResult == DialogResult.Yes)
                {
                    Games.CloseCrusaderKingsProcess();
                    await Task.Delay(1000); // Give it a moment to close
                }
                else
                {
                    MessageBox.Show(LocalizationService.GetString("ModUpdateCancelled"), LocalizationService.GetString("UpdateCancelledTitle"), MessageBoxButtons.OK, MessageBoxIcon.Information);
                    Program.Logger.Debug("Mod update cancelled by user because CK3 is running.");
                    return false; // User cancelled
                }
            }

            int successCount = 0;
            foreach (var mod in modsToUpdate)
            {
                try
                {
                    // Delete old files
                    if (File.Exists(mod.TargetModFile))
                    {
                        Program.Logger.Debug($"Deleting old mod file: {mod.TargetModFile}");
                        File.Delete(mod.TargetModFile);
                    }
                    if (Directory.Exists(mod.TargetModDir))
                    {
                        Program.Logger.Debug($"Deleting old mod directory: {mod.TargetModDir}");
                        Directory.Delete(mod.TargetModDir, true);
                    }

                    // Copy new files
                    Program.Logger.Debug($"Copying new mod file from {mod.SourceModFile} to {mod.TargetModFile}");
                    File.Copy(mod.SourceModFile, mod.TargetModFile);

                    if (Directory.Exists(mod.SourceModDir))
                    {
                        Program.Logger.Debug($"Copying new mod directory from {mod.SourceModDir} to {mod.TargetModDir}");
                        CopyDirectory(mod.SourceModDir, mod.TargetModDir, true);
                    }
                    Program.Logger.Debug($"Successfully updated mod '{mod.Name}'.");
                    successCount++;
                }
                catch (Exception ex)
                {
                    Program.Logger.Debug($"Failed to update mod '{mod.Name}'. Error: {ex.Message}");
                    MessageBox.Show(LocalizationService.GetString("ModUpdateFailedDetail", mod.Name, ex.Message), LocalizationService.GetString("ModUpdateFailedTitle"), MessageBoxButtons.OK, MessageBoxIcon.Error);
                    // Stop on first error to prevent further issues
                    return false; // Update failed
                }
            }

            if (successCount == modsToUpdate.Count)
            {
                MessageBox.Show(LocalizationService.GetString("ModsUpdated"), LocalizationService.GetString("UpdateComplete"), MessageBoxButtons.OK, MessageBoxIcon.Information);
                Program.Logger.Debug("CK3 mod update process completed successfully.");
                return true; // All updates successful
            }
            return false; // Should not be reached if successCount != modsToUpdate.Count and no exception was thrown.
        }

        [SupportedOSPlatform("windows")]
        private static void CopyDirectory(string sourceDir, string destinationDir, bool recursive)
        {
            var dir = new DirectoryInfo(sourceDir);
            if (!dir.Exists)
                return;

            DirectoryInfo[] dirs = dir.GetDirectories();
            Directory.CreateDirectory(destinationDir);

            foreach (FileInfo file in dir.GetFiles())
            {
                string targetFilePath = Path.Combine(destinationDir, file.Name);
                file.CopyTo(targetFilePath, true);
            }

            if (recursive)
            {
                foreach (DirectoryInfo subDir in dirs)
                {
                    string newDestinationDir = Path.Combine(destinationDir, subDir.Name);
                    CopyDirectory(subDir.FullName, newDestinationDir, true);
                }
            }
        }

        private bool PrepareBattleDataContext()
        {
            // This method was attempting to re-extract the gamestate from a save file,
            // which is unnecessary and causes errors when the "Battle Tools" button is used
            // during an active battle. The gamestate is already extracted at this point.
            Program.Logger.Debug("PrepareBattleDataContext: Skipping gamestate extraction as battle is in progress.");
            return true;
        }

        [SupportedOSPlatform("windows")]
        private void LaunchAutoFixerButton_Click(object sender, EventArgs e)
        {
            string originalInfoText = infoLabel.Text;
            infoLabel.Text = LocalizationService.GetString("LoadingBattleTools");

            if (!PrepareBattleDataContext())
            {
                infoLabel.Text = originalInfoText;
                return;
            }

            string? logSnippet = BattleState.LoadLogSnippet();
            if (logSnippet == null)
            {
                MessageBox.Show(this, LocalizationService.GetString("BattleContextMissing"), LocalizationService.GetString("BattleNotFound"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                infoLabel.Text = originalInfoText;
                return;
            }
            DataSearch.Search(logSnippet);

            var availableStrategies = new List<BattleProcessor.AutofixState.AutofixStrategy>
            {
                BattleProcessor.AutofixState.AutofixStrategy.ManualUnitReplacement,
                BattleProcessor.AutofixState.AutofixStrategy.DeploymentZoneEditor
            };

            infoLabel.Text = LocalizationService.GetString("SelectTool");
            infoLabel.ForeColor = Original_Color;
            infoLabel.BackColor = _originalInfoLabelBackColor;
            var (result, chosenStrategy) = BattleProcessor.ShowPostCrashAutofixPrompt(this, availableStrategies, isCrash: true);

            bool changesMade = false;
            if (result == DialogResult.OK && chosenStrategy.HasValue)
            {
                if (chosenStrategy.Value == BattleProcessor.AutofixState.AutofixStrategy.ManualUnitReplacement)
                {
                    changesMade = LaunchUnitReplacerTool();
                }
                else if (chosenStrategy.Value == BattleProcessor.AutofixState.AutofixStrategy.DeploymentZoneEditor)
                {
                    changesMade = LaunchDeploymentZoneEditor();
                }
            }


            if (changesMade)
            {
                infoLabel.Text = LocalizationService.GetString("SettingsSaved");
            }
            else
            {
                infoLabel.Text = originalInfoText;
            }
        }

        [SupportedOSPlatform("windows")]
        public bool LaunchUnitReplacerTool()
        {
            Program.Logger.Debug("LaunchUnitReplacerTool called.");
            try
            {
                Program.Logger.Debug("--- Manual AutoFixer Launched from UI ---");
                Options.ReadOptionsFile();

                // Load log snippet to restore context before reading armies
                string? logSnippet = BattleState.LoadLogSnippet();
                if (logSnippet == null)
                {
                    MessageBox.Show(LocalizationService.GetString("AutoFixerContextMissing"), LocalizationService.GetString("Error"), MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return false;
                }
                DataSearch.Search(logSnippet);

                // Manually determine and set the active playthrough for the autofixer context
                string? activePlaythroughTag = GetActivePlaythroughTag();
                if (!string.IsNullOrEmpty(activePlaythroughTag))
                {
                    if (ModOptions.optionsValuesCollection.ContainsKey("Playthrough"))
                    {
                        ModOptions.optionsValuesCollection["Playthrough"] = activePlaythroughTag;
                    }
                    else
                    {
                        ModOptions.optionsValuesCollection.Add("Playthrough", activePlaythroughTag);
                    }
                    Program.Logger.Debug($"Autofixer context: Active playthrough set to '{activePlaythroughTag}'.");
                }

                // Load the unit mapper before reading armies
                string? selectedPlaythrough = ModOptions.GetSelectedPlaythrough();
                if (string.IsNullOrEmpty(selectedPlaythrough))
                {
                    MessageBox.Show(LocalizationService.GetString("AutoFixerNoPlaythrough"), LocalizationService.GetString("Error"), MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return false;
                }

                UnitMappers_BETA.ClearFactionCache(); // Clear any old data
                var activeSubmods = SubmodManager.GetActiveSubmodsForPlaythrough(selectedPlaythrough);
                UnitMappers_BETA.GetUnitMapperModFromTagAndTimePeriod(selectedPlaythrough, activeSubmods);
                _gameType = UnitMappers_BETA.ResolvedBattleGameType;

                if (string.IsNullOrEmpty(UnitMappers_BETA.GetLoadedUnitMapperName()))
                {
                    MessageBox.Show(LocalizationService.GetString("MapperLoadError", selectedPlaythrough), LocalizationService.GetString("Error"), MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return false;
                }
                Program.Logger.Debug($"LaunchAutoFixer: Loaded unit mapper '{UnitMappers_BETA.GetLoadedUnitMapperName()}' for playthrough '{selectedPlaythrough}'.");


                // 1. Read battle armies
                DataSearch.FindSiegeCombatID();
                if (!twbattle.BattleState.IsSiegeBattle)
                {
                    BattleResult.GetPlayerCombatResult();
                    BattleResult.ReadPlayerCombat(CK3LogData.LeftSide.GetCommander().id);
                }
                var (attackerArmies, defenderArmies) = ArmiesReader.ReadBattleArmies();
                if (attackerArmies == null || defenderArmies == null || !attackerArmies.Any() || !defenderArmies.Any())
                {
                    MessageBox.Show(LocalizationService.GetString("AutoFixerArmyReadError"), LocalizationService.GetString("Error"), MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return false;
                }
                Program.Logger.Debug($"LaunchAutoFixer: Read {attackerArmies.Count} attacker and {defenderArmies.Count} defender armies.");

                // Post-crash path: prompt for culture mapping overrides before the tool opens.
                if (ModOptions.GetHybridCulturePopup())
                {
                    var cultureFailures = unit_mapper.CultureMappingService.GetPendingFailures();
                    if (cultureFailures.Any())
                    {
                        Program.Logger.Debug($"LaunchAutoFixer: {cultureFailures.Count} culture mapping failure(s) pending. Showing CultureMappingPopup.");
                        CultureMappingPopup.ShowDialog(cultureFailures, unit_mapper.UnitMappers_BETA.GetLoadedUnitMapperPath() ?? string.Empty);
                    }
                }


                // 2. Set army sides and collect data
                BattleFile.SetArmiesSides(attackerArmies, defenderArmies);
                Program.Logger.Debug("LaunchAutoFixer: Army sides set.");
                var allArmies = attackerArmies.Concat(defenderArmies).ToList();
                Program.Logger.Debug($"LaunchAutoFixer: Collected {allArmies.Count} total armies.");

                // Ensure levies are expanded before filtering for the Unit Replacer Form
                Armies_Functions.ExpandLevyArmies(allArmies);
                var currentUnits = allArmies.Where(a => a.Units != null).SelectMany(a => a.Units)
                                            .Where(u => u != null && (
                                                u.GetRegimentType() == RegimentType.Levy ||
                                                (!string.IsNullOrEmpty(u.GetAttilaUnitKey()) && u.GetAttilaUnitKey() != UnitMappers_BETA.NOT_FOUND_KEY)
                                            ))
                                            .ToList();
                var allAvailableUnits = UnitMappers_BETA.GetAllAvailableUnits();
                var unitScreenNames = UnitsCardsNames.GetUnitScreenNames(UnitMappers_BETA.GetLoadedUnitMapperName() ?? "");

                if (unitScreenNames is null)
                {
                    Program.Logger.Debug("ERROR: unitScreenNames is null, cannot launch UnitReplacerForm.");
                    MessageBox.Show(this, LocalizationService.GetString("UnitNamesLoadError"), LocalizationService.GetString("ErrorTitle"), MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return false;
                }
                if (unitScreenNames is null || !unitScreenNames.Any())
                {
                    Program.Logger.Debug("ERROR: unitScreenNames is null or empty, cannot launch UnitReplacerForm.");
                    MessageBox.Show(this, LocalizationService.GetString("UnitNamesLoadError"), LocalizationService.GetString("ErrorTitle"), MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return false;
                }
                if (allAvailableUnits is null || !allAvailableUnits.Any())
                {
                    Program.Logger.Debug("ERROR: allAvailableUnits is null or empty, cannot launch UnitReplacerForm.");
                    MessageBox.Show(this, LocalizationService.GetString("AvailableUnitsLoadError"), LocalizationService.GetString("ErrorTitle"), MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return false;
                }

                // Do not filter available units by screen name here. The UnitReplacerForm will handle fallbacks.
                var availableUnits = allAvailableUnits.Where(u => u != null && !string.IsNullOrEmpty(u.AttilaUnitKey)).ToList();

                Program.Logger.Debug($"LaunchAutoFixer: Collected {allAvailableUnits.Count} total available units, filtered down to {availableUnits.Count} with screen names.");
                Program.Logger.Debug($"LaunchAutoFixer: Collected {unitScreenNames.Count} unit screen names.");


                // 3. Show form
                Program.Logger.Debug("LaunchAutoFixer: Creating UnitReplacerForm...");
                using (var replacerForm = new client.UnitReplacerForm(currentUnits, availableUnits, BattleState.ManualUnitReplacements, unitScreenNames))
                {
                    Program.Logger.Debug("LaunchAutoFixer: UnitReplacerForm created. Showing dialog...");
                    if (replacerForm.ShowDialog(this) == DialogResult.OK)
                    {
                        // 4. Process results
                        var replacements = replacerForm.Replacements;
                        if (replacements.Any())
                        {
                            Program.Logger.Debug($"Applying {replacements.Count} manual unit replacements from UI.");
                            BattleState.ManualUnitReplacements = replacements;
                            // Stamp each replacement with the active playthrough so persistent_settings.json
                            // can group/sort entries by playthrough tag.
                            string tagForReplacements = UnitMappers_BETA.ActivePlaythroughTag ?? string.Empty;
                            BattleState.ReplacementPlaythroughTags.Clear();
                            foreach (var key in replacements.Keys)
                                BattleState.ReplacementPlaythroughTags[key] = tagForReplacements;
                            BattleState.SavePersistentBattleSettings();
                            Program.Logger.Debug($"Saved {replacements.Count} manual unit replacements to persistent settings.");
                            return true;
                        }
                        else
                        {
                            Program.Logger.Debug("Unit Replacer was closed with OK, but no replacements were made.");
                        }
                    }
                    else
                    {
                        Program.Logger.Debug("Manual unit replacement was cancelled.");
                    }
                }
            }
            catch (Exception ex)
            {
                Program.Logger.Debug($"Error in LaunchUnitReplacerTool: {ex.Message}\n{ex.StackTrace}");
                MessageBox.Show(LocalizationService.GetString("UnitReplacerLaunchError", ex.Message), LocalizationService.GetString("Error"), MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            return false;
        }

        [SupportedOSPlatform("windows")]
        public bool LaunchDeploymentZoneEditor()
        {
            Program.Logger.Debug("LaunchDeploymentZoneEditor called.");
            try
            {
                Program.Logger.Debug("--- Manual Deployment Zone Editor Launched from UI ---");
                Options.ReadOptionsFile();

                // Load log snippet to restore context
                string? logSnippet = BattleState.LoadLogSnippet();
                if (logSnippet == null)
                {
                    MessageBox.Show(LocalizationService.GetString("ToolContextMissing"), LocalizationService.GetString("Error"), MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return false;
                }
                DataSearch.Search(logSnippet);

                // Set playthrough
                string? activePlaythroughTag = GetActivePlaythroughTag();
                if (!string.IsNullOrEmpty(activePlaythroughTag))
                {
                    if (ModOptions.optionsValuesCollection.ContainsKey("Playthrough"))
                    {
                        ModOptions.optionsValuesCollection["Playthrough"] = activePlaythroughTag;
                    }
                    else
                    {
                        ModOptions.optionsValuesCollection.Add("Playthrough", activePlaythroughTag);
                    }
                }

                // Load the unit mapper before reading armies
                string? selectedPlaythrough = ModOptions.GetSelectedPlaythrough();
                if (string.IsNullOrEmpty(selectedPlaythrough))
                {
                    MessageBox.Show(LocalizationService.GetString("ToolNoPlaythrough"), LocalizationService.GetString("Error"), MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return false;
                }

                UnitMappers_BETA.ClearFactionCache(); // Clear any old data
                var activeSubmods = SubmodManager.GetActiveSubmodsForPlaythrough(selectedPlaythrough);
                UnitMappers_BETA.GetUnitMapperModFromTagAndTimePeriod(selectedPlaythrough, activeSubmods);
                _gameType = UnitMappers_BETA.ResolvedBattleGameType;

                if (string.IsNullOrEmpty(UnitMappers_BETA.GetLoadedUnitMapperName()))
                {
                    MessageBox.Show(LocalizationService.GetString("MapperLoadError", selectedPlaythrough), LocalizationService.GetString("Error"), MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return false;
                }
                Program.Logger.Debug($"LaunchDeploymentZoneEditor: Loaded unit mapper '{UnitMappers_BETA.GetLoadedUnitMapperName()}' for playthrough '{selectedPlaythrough}'.");

                // Post-crash path: prompt for culture mapping overrides before the tool opens.
                if (ModOptions.GetHybridCulturePopup())
                {
                    var cultureFailures = unit_mapper.CultureMappingService.GetPendingFailures();
                    if (cultureFailures.Any())
                    {
                        Program.Logger.Debug($"LaunchDeploymentZoneEditor: {cultureFailures.Count} culture mapping failure(s) pending. Showing CultureMappingPopup.");
                        CultureMappingPopup.ShowDialog(cultureFailures, unit_mapper.UnitMappers_BETA.GetLoadedUnitMapperPath() ?? string.Empty);
                    }
                }


                // Read armies to get total soldier count for map size calculation
                DataSearch.FindSiegeCombatID();
                BattleResult.ReadCombatBlockByProvinceID(); // Read province name from combat block
                if (!twbattle.BattleState.IsSiegeBattle)
                {
                    BattleResult.GetPlayerCombatResult();
                    BattleResult.ReadPlayerCombat(CK3LogData.LeftSide.GetCommander().id);
                }
                var (attackerArmies, defenderArmies) = ArmiesReader.ReadBattleArmies();
                if (attackerArmies == null || defenderArmies == null || !attackerArmies.Any() || !defenderArmies.Any())
                {
                    MessageBox.Show(LocalizationService.GetString("ToolArmyReadError"), LocalizationService.GetString("Error"), MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return false;
                }
                int total_soldiers = attackerArmies.Sum(a => a.GetTotalSoldiers()) + defenderArmies.Sum(a => a.GetTotalSoldiers());
                string option_map_size = ModOptions.DeploymentsZones();

                // Determine which side is the player
                BattleFile.SetArmiesSides(attackerArmies, defenderArmies);
                bool isAttackerPlayer = attackerArmies.First().IsPlayer();

                // Generate initial deployment areas
                string attacker_direction = BattleState.IsSiegeBattle ? (BattleState.OriginalSiegeAttackerDirection ?? "N") : "N";
                string defender_direction = "S";

                DeploymentArea attackerArea = new DeploymentArea(attacker_direction, option_map_size, total_soldiers);
                DeploymentArea defenderArea = new DeploymentArea(defender_direction, option_map_size, total_soldiers, BattleState.IsSiegeBattle);
                float map_dimension = float.Parse(ModOptions.SetMapSize(total_soldiers, BattleState.IsSiegeBattle), System.Globalization.CultureInfo.InvariantCulture);

                // Get Battle Details
                if (!BattleState.IsSiegeBattle)
                {
                    TerrainGenerator.CheckForSpecialCrossingBattle(attackerArmies, defenderArmies);
                }
                var (mapX, mapY, _, _) = TerrainGenerator.GetBattleMap();
                string provinceName = BattleResult.ProvinceName ?? "Unknown";
                string battleDate = $"{Date.Day}/{Date.Month}/{Date.Year}";
                string battleType;
                if (BattleState.IsSiegeBattle)
                {
                    battleType = "Siege Battle";
                }
                else if (TerrainGenerator.isRiver || TerrainGenerator.isStrait)
                {
                    battleType = "River/Strait Battle";
                }
                else if (TerrainGenerator.isCoastal)
                {
                    battleType = "Coastal Battle";
                }
                else
                {
                    battleType = "Field Battle";
                }


                using (var toolForm = new client.DeploymentZoneToolForm(attackerArea, defenderArea, map_dimension, isAttackerPlayer, BattleState.IsSiegeBattle, battleDate, battleType, provinceName, mapX, mapY))
                {
                    if (toolForm.ShowDialog(this) == DialogResult.OK)
                    {
                        if (toolForm.IsReset)
                        {
                            BattleState.ClearDeploymentZoneOverrides();
                            MessageBox.Show(LocalizationService.GetString("DefaultZonesRestored"), LocalizationService.GetString("SettingsSavedTitle"), MessageBoxButtons.OK, MessageBoxIcon.Information);
                            return true;
                        }
                        else
                        {
                            var attackerValues = toolForm.GetAttackerValues();
                            var defenderValues = toolForm.GetDefenderValues();

                            BattleState.DeploymentZoneOverrideAttacker = new BattleState.ZoneOverride
                            {
                                X = (float)attackerValues.CenterX,
                                Y = (float)attackerValues.CenterY,
                                Width = (float)attackerValues.Width,
                                Height = (float)attackerValues.Height
                            };
                            BattleState.DeploymentZoneOverrideDefender = new BattleState.ZoneOverride
                            {
                                X = (float)defenderValues.CenterX,
                                Y = (float)defenderValues.CenterY,
                                Width = (float)defenderValues.Width,
                                Height = (float)defenderValues.Height
                            };

                            BattleState.SavePersistentBattleSettings();
                            MessageBox.Show(LocalizationService.GetString("DeploymentZonesSaved"), LocalizationService.GetString("SettingsSavedTitle"), MessageBoxButtons.OK, MessageBoxIcon.Information);
                            return true;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Program.Logger.Debug($"Error in LaunchDeploymentZoneEditor: {ex.Message}");
                MessageBox.Show(LocalizationService.GetString("AutoFixerError", ex.Message), LocalizationService.GetString("Error"), MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            return false;
        }
        #endregion
    }
}

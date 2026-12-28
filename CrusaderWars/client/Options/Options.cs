using CrusaderWars.client;
using CrusaderWars.client.Options;
using CrusaderWars.client.WarningMessage;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using System.Xml;
using System.Media;
using Control = System.Windows.Forms.Control;
using CrusaderWars.client.LinuxSetup;
using CrusaderWars.client.LinuxSetup.Services;
using CrusaderWars.client.MacSetup;
using CrusaderWars.mod_manager;
using CrusaderWars.unit_mapper;
using System.Runtime.Versioning;
using Timer = System.Windows.Forms.Timer;

namespace CrusaderWars
{
    [SupportedOSPlatform("windows")]
    public partial class Options : Form, ILocalizableForm
    {
        private Timer _pulseTimer;
        private bool _isPulsing = false;
        private bool _pulseState = false;
        private string CK3_Path { get; set; } = string.Empty;
        private string Attila_Path { get; set; } = string.Empty;
        private bool _isModManagerExpanded = true; // Default to expanded
        private bool _unitMappersXmlChanged = false; // Added: To track if UnitMappers.xml was modified

        public Options()
        {
            InitializeComponent();
            this.Icon = Properties.Resources.logo;

            _pulseTimer = new Timer();
            _pulseTimer.Interval = 500;
            _pulseTimer.Tick += PulseTimer_Tick;

            // The Playthroughs panel is AutoSize: its height changes with DPI scaling and
            // with the dynamic playthrough tabs built in ReadUnitMappersOptions(). Keep the
            // Mod Manager pinned below it so the two never overlap and their combined
            // bounds define the form's scroll range (AutoScroll).
            TableLayoutPlaythroughs.SizeChanged += (s, e) => PositionModManagerBelowPlaythroughs();
            // Wired here rather than in InitializeComponent(): the WinForms designer cannot
            // parse lambdas in the generated file and fails to reopen the form in VS.
            ScrollHost.Resize += (s, e) => UpdateScrollHostScrollRange();
        }

        private void PulseTimer_Tick(object? sender, EventArgs e)
        {
            _pulseState = !_pulseState;
            var activePlaythrough = GetActivePlaythrough();

            // Reset all tab buttons to default non-pulsing state
            foreach (var btn in _playthroughTabButtons)
            {
                if (btn == null) continue;
                btn.FlatAppearance.BorderSize = 1;
                btn.FlatAppearance.BorderColor = Color.Black;
            }

            // Reset submod button borders on all playthrough tabs
            foreach (var playthrough in _playthroughTabs)
            {
                if (playthrough == null) continue;
                var submodButton = playthrough.Controls.Find("BtnSubmods", true).FirstOrDefault() as Button;
                if (submodButton != null)
                {
                    submodButton.FlatAppearance.BorderSize = 0;
                }
            }


            if (activePlaythrough != null)
            {
                // Find the button paired with the active tab (same index in both lists)
                int idx = _playthroughTabs.IndexOf(activePlaythrough);
                Button? activeButton = (idx >= 0 && idx < _playthroughTabButtons.Count) ? _playthroughTabButtons[idx] : null;

                if (activeButton != null)
                {
                    activeButton.FlatAppearance.BorderColor = _pulseState ? Color.FromArgb(255, 215, 0) : Color.FromArgb(255, 165, 0); // Gold/Orange pulse
                    activeButton.FlatAppearance.BorderSize = 2;
                }

                // Submod button pulsation on the active tab
                var activeSubmods = SubmodManager.GetActiveSubmodsForPlaythrough(activePlaythrough.GetPlaythroughTag());
                if (activeSubmods.Any())
                {
                    var submodButton = activePlaythrough.Controls.Find("BtnSubmods", true).FirstOrDefault() as Button;
                    if (submodButton != null && submodButton.Visible)
                    {
                        submodButton.FlatAppearance.BorderColor = _pulseState ? Color.FromArgb(255, 215, 0) : Color.FromArgb(255, 165, 0);
                        submodButton.FlatAppearance.BorderSize = 2;
                    }
                }
            }
            else
            {
                TableLayoutPlaythroughs.Invalidate();
                TableLayoutModManager.Invalidate();
            }
        }

        private UC_UnitMapper? GetActivePlaythrough()
        {
            return _playthroughTabs.FirstOrDefault(t => t != null && t.GetState());
        }

        private void CloseBtn_Click(object sender, EventArgs e)
        {
            Program.Logger.Debug("Close button clicked, attempting to close Options form.");
            this.Close(); // This will trigger the FormClosing event
        }


        private void btnLinuxSetup_Click(object sender, EventArgs e)
        {
            using (var wizard = new LinuxSetupWizard())
            {
                wizard.ShowDialog();
            }
        }

        private void btnMacSetup_Click(object sender, EventArgs e)
        {
            try
            {
                using (var wizard = new MacSetupWizard())
                {
                    wizard.ShowDialog();
                }
            }
            catch (Exception ex)
            {
                Program.Logger.Log(ex);
                MessageBox.Show($"Error launching the Mac Setup Wizard: {ex.Message}", "Crusader Conflicts: Error",
                                MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void Btn_GamePaths_Click(object sender, EventArgs e)
        {
            ChangeSystemTab(TableLayoutGamePaths);
        }
        private void Btn_OS_Click(object sender, EventArgs e)
        {
            if (OSPanel is null) return;
            ChangeSystemTab(OSPanel);
        }

        void ChangeSystemTab(Control control)
        {
            // Hide all controls in the content panel
            if (SystemContentPanel != null)
            {
                SystemContentPanel.Controls.OfType<Control>().ToList().ForEach(c => c.Visible = false);
            }

            // Show the selected control
            control.Visible = true;
            control.Dock = DockStyle.Fill;

            // Define colors
            Color inactiveColor = System.Drawing.Color.FromArgb(140, 87, 63);
            Color activeColor = System.Drawing.Color.FromArgb(128, 53, 0);

            // Reset all buttons
            Btn_GamePaths.BackColor = inactiveColor;
            Btn_OS.BackColor = inactiveColor;
            Btn_GamePaths.FlatAppearance.BorderSize = 1;
            Btn_OS.FlatAppearance.BorderSize = 1;

            // Highlight active button
            Button activeButton = null;
            if (control == TableLayoutGamePaths) activeButton = Btn_GamePaths;
            else if (control == OSPanel) activeButton = Btn_OS;

            if (activeButton != null)
            {
                activeButton.BackColor = activeColor;
                activeButton.FlatAppearance.BorderSize = 2;
            }
        }

        /// <summary>
        /// Shrinks the window to the monitor's working area when DPI scaling makes it
        /// larger than the screen. The process is system-DPI-aware (app.manifest), so
        /// Form.Size and Screen.WorkingArea are in the same device-pixel space. Without
        /// this cap the OS clips the oversized window and AutoScroll never engages,
        /// because the client area still contains all content in form coordinates.
        /// </summary>
        private void CapFormSizeToWorkingArea()
        {
            Rectangle workingArea = Screen.FromControl(this).WorkingArea;
            if (Width > workingArea.Width || Height > workingArea.Height)
            {
                Size = new Size(Math.Min(Width, workingArea.Width),
                                Math.Min(Height, workingArea.Height));
                CenterToParent(); // resizing keeps the old top-left; re-center so no edge sits off-screen
            }
        }

        /// <summary>
        /// Pins the Mod Manager section directly below the AutoSize Playthroughs section
        /// so the two can never overlap and their combined bounds define the form's
        /// vertical scroll range when the window is smaller than the content.
        /// </summary>
        private void PositionModManagerBelowPlaythroughs()
        {
            TableLayoutModManager.Location = new Point(20, TableLayoutPlaythroughs.Bottom);
            UpdateScrollHostScrollRange();
        }

        /// <summary>
        /// Forces ScrollHost's scroll range to cover the full content bounds.
        /// AutoScroll normally derives the range from the union of its direct children,
        /// but that computation has failed to engage on this form before (v1/v2 history);
        /// AutoScrollMinSize makes the range explicit and is honored because ScrollHost
        /// contains no Right/Bottom-anchored children (the documented AutoScroll killer).
        /// Measured from live runtime bounds, so it adapts to DPI scaling and content changes.
        /// </summary>
        private void UpdateScrollHostScrollRange()
        {
            int right = 0;
            int bottom = 0;
            // Child bounds are reported in the scrolled coordinate space: once the user
            // scrolls, AutoScrollPosition is negative and every child's Right/Bottom is
            // shifted by that offset. Subtract it to recover the true content extent,
            // otherwise a recompute while scrolled (resize, Mod Manager toggle) shrinks
            // the scroll range by the scroll offset and jumps the view back to the top.
            int offsetX = -ScrollHost.AutoScrollPosition.X;
            int offsetY = -ScrollHost.AutoScrollPosition.Y;
            foreach (Control c in ScrollHost.Controls)
            {
                right = Math.Max(right, c.Right + offsetX + c.Margin.Right);
                bottom = Math.Max(bottom, c.Bottom + offsetY + c.Margin.Bottom);
            }
            ScrollHost.AutoScrollMinSize = new Size(right, bottom);
        }


        private void Options_Load(object sender, EventArgs e)
        {
            CapFormSizeToWorkingArea();
            if (new LinuxEnvironmentDetector().IsRunningOnLinux())
            {
                btnLinuxSetup.Visible = true;
                btnMacSetup.Visible = true;
                if (Btn_OS != null) Btn_OS.Visible = true;
            }
            else
            {
                // Make visible for easier testing on non-Linux systems
                if (Btn_OS != null) Btn_OS.Visible = true;
                btnLinuxSetup.Visible = true;
                btnMacSetup.Visible = true;
            }

            Program.Logger.Debug("Options form loading...");
            General_Tab = new UC_GeneralOptions();
            Units_Tab = new UC_UnitsOptions();
            CandK_Tab = new UC_CommandersAndKnightsOptions();

            SubmodManager.LoadActiveSubmods();
            ReadUnitMappersOptions();
            // Explicit call covers the case where the playthrough panel's size did not change
            // from the designer value, so SizeChanged never fired.
            PositionModManagerBelowPlaythroughs();
            ReadOptionsFile();
            SetOptionsUIData();
            Status_Refresh();

            if (!string.IsNullOrEmpty(Properties.Settings.Default.VAR_attila_path))
            {
                Program.Logger.Debug("Attila path found. Initializing mod manager...");
                AttilaModManager.SetControlReference(ModManager);
                AttilaModManager.ReadInstalledModsAndPopulateModManager();
            }
            if (!string.IsNullOrEmpty(Properties.Settings.Default.VAR_rome2_path))
            {
                Program.Logger.Debug("Rome 2 path found. Initializing Rome 2 mod manager...");
                AttilaModManager.SetControlReference(ModManagerRome2, "rome_2");
                AttilaModManager.ReadInstalledModsAndPopulateModManager("rome_2");
            }
            // Hide the tab for any game whose path is not configured.
            if (string.IsNullOrEmpty(Properties.Settings.Default.VAR_attila_path) && ModManagerTabControl.TabPages.Contains(tabPageAttila))
                ModManagerTabControl.TabPages.Remove(tabPageAttila);
            if (string.IsNullOrEmpty(Properties.Settings.Default.VAR_rome2_path) && ModManagerTabControl.TabPages.Contains(tabPageRome2))
                ModManagerTabControl.TabPages.Remove(tabPageRome2);

            Program.Logger.Debug("Options form loaded.");

            // Set initial state for Mod Manager (expanded by default)
            _isModManagerExpanded = true; // Explicitly set to true for default expanded state
            ModManagerTabControl.Visible = _isModManagerExpanded;
            toggleModManagerButton.Text = ModManagerToggleLabel();
            ToolTip_Options.SetToolTip(toggleModManagerButton, client.LocalizationService.GetString("TooltipCollapseModManager"));

            // Set default system tab
            if (TableLayoutGamePaths != null)
            {
                ChangeSystemTab(TableLayoutGamePaths);
            }
        }

        /*##############################################
         *####              MOD OPTIONS             ####
         *####--------------------------------------####
         *####          Mod options section         ####
         *##############################################
         */
        UC_GeneralOptions General_Tab = null!;
        UC_UnitsOptions Units_Tab = null!;
        UC_CommandersAndKnightsOptions CandK_Tab = null!;
        private void Btn_GeneralTab_Click(object sender, EventArgs e)
        {
            if (OptionsPanel.Controls.Count > 0 && OptionsPanel.Controls[0] != General_Tab)
                ChangeOptionsTab(General_Tab);
        }

        private void Btn_UnitsTab_Click(object sender, EventArgs e)
        {
            if (OptionsPanel.Controls.Count > 0 && OptionsPanel.Controls[0] != Units_Tab)
                ChangeOptionsTab(Units_Tab);
        }
        private void Btn_CandKTab_Click(object sender, EventArgs e)
        {
            if (OptionsPanel.Controls.Count > 0 && OptionsPanel.Controls[0] != CandK_Tab && CandK_Tab != null)
                ChangeOptionsTab(CandK_Tab);
        }

        void ChangeOptionsTab(Control control)
        {
            control.Dock = DockStyle.Fill;
            OptionsPanel.Controls.Clear();
            OptionsPanel.Controls.Add(control);
            control.BringToFront();

            // Define colors
            Color inactiveColor = System.Drawing.Color.FromArgb(140, 87, 63);
            Color activeColor = System.Drawing.Color.FromArgb(128, 53, 0);

            // Reset all buttons
            Btn_GeneralTab.BackgroundImage = null;
            Btn_UnitsTab.BackgroundImage = null;
            Btn_CandKTab.BackgroundImage = null;
            Btn_GeneralTab.BackColor = inactiveColor;
            Btn_UnitsTab.BackColor = inactiveColor;
            Btn_CandKTab.BackColor = inactiveColor;
            Btn_GeneralTab.FlatAppearance.BorderColor = System.Drawing.Color.Black;
            Btn_UnitsTab.FlatAppearance.BorderColor = System.Drawing.Color.Black;
            Btn_CandKTab.FlatAppearance.BorderColor = System.Drawing.Color.Black;
            Btn_GeneralTab.FlatAppearance.BorderSize = 1;
            Btn_UnitsTab.FlatAppearance.BorderSize = 1;
            Btn_CandKTab.FlatAppearance.BorderSize = 1;

            // Highlight active button
            Button? activeButton = null;
            if (control == General_Tab) activeButton = Btn_GeneralTab;
            else if (control == Units_Tab) activeButton = Btn_UnitsTab;
            else if (control == CandK_Tab) activeButton = Btn_CandKTab;

            if (activeButton != null)
            {
                activeButton.BackColor = activeColor;
                activeButton.FlatAppearance.BorderSize = 2;
            }
        }

        //this is to read the options values on the .xml file

        private static string GetOptionValue(XmlDocument doc, string optionName, string defaultValue)
        {
            if (doc.DocumentElement is null) return defaultValue;
            XmlNode? node = doc.SelectSingleNode($"//Option[@name='{optionName}']");
            if (node != null)
            {
                var text = node.InnerText?.Trim();
                if (!string.IsNullOrEmpty(text))
                {
                    return text;
                }
                // Self-heal empty/whitespace-only values so they cannot wipe the UI dropdowns on save
                Program.Logger.Debug($"Option '{optionName}' is empty in Options.xml. Resetting to default value '{defaultValue}'.");
                node.InnerText = defaultValue;
                return defaultValue;
            }
            else
            {
                Program.Logger.Debug($"Option '{optionName}' not found in Options.xml. Creating with default value '{defaultValue}'.");
                XmlElement newOption = doc.CreateElement("Option");
                newOption.SetAttribute("name", optionName);
                newOption.InnerText = defaultValue; // This line sets the InnerText
                doc.DocumentElement?.AppendChild(newOption);
                return defaultValue;
            }
        }
        private static readonly string OptionsFilePath = @".\\settings\\Options.xml";
        private static readonly string PathsFilePath = @".\\settings\\Paths.xml";
        private static readonly string UnitMappersFilePath = @".\\settings\\UnitMappers.xml";
        private static readonly string OptionsXsdPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "settings", "schemas", "Options.xsd");
        private static readonly string PathsXsdPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "settings", "schemas", "Paths.xsd");
        private static readonly string UnitMappersXsdPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "settings", "schemas", "UnitMappers.xsd");
        private static bool _isRetryingOptionsLoad = false;
        private static bool _isRetryingPathsLoad = false;
        private static bool _isRetryingUnitMappersLoad = false;

        public static void ReadOptionsFile()
        {
            Program.Logger.Debug("Reading options file...");
            try
            {
                string file = OptionsFilePath;

                if (!File.Exists(file))
                {
                    Program.Logger.Debug("Options.xml not found. Creating default.");
                    CreateDefaultOptionsFile();
                    // No validation needed for a freshly created file, so we can return.
                    // The file will be read on the next application start.
                }
                else
                {
                    var validationErrors = XmlValidator.Validate(file, OptionsXsdPath);
                    if (validationErrors.Count > 0)
                    {
                        if (_isRetryingOptionsLoad)
                        {
                            MessageBox.Show(LocalizationService.GetString("DefaultOptionsFileInvalid"), LocalizationService.GetString("FatalErrorTitle"), MessageBoxButtons.OK, MessageBoxIcon.Error);
                            Application.Exit();
                            return;
                        }

                        bool reset = ValidationHelper.HandleValidationFailure(file, "Options.xml", validationErrors, CreateDefaultOptionsFile);
                        if (reset)
                        {
                            _isRetryingOptionsLoad = true;
                            ReadOptionsFile(); // Re-run to load the new default file
                        }
                        return; // Exit the current execution path
                    }
                }



                XmlDocument xmlDoc = new XmlDocument();
                xmlDoc.Load(file);

                ModOptions.optionsValuesCollection.Clear();
                var CloseCK3_Value = GetOptionValue(xmlDoc, "CloseCK3", "Enabled");
                var CloseAttila_Value = GetOptionValue(xmlDoc, "CloseAttila", "Enabled");
                // "Close Total War game after battle" supersedes the legacy CloseAttila option;
                // seed it from the legacy value so existing configs keep their setting.
                var CloseTotalWarGame_Value = GetOptionValue(xmlDoc, "CloseTotalWarGame", CloseAttila_Value);
                var FullArmies_Value = GetOptionValue(xmlDoc, "FullArmies", "Disabled");
                var TimeLimit_Value = GetOptionValue(xmlDoc, "TimeLimit", "Enabled");
                var BattleMapsSize_Value = GetOptionValue(xmlDoc, "BattleMapsSize", "Dynamic");
                var DefensiveDeployables_Value = GetOptionValue(xmlDoc, "DefensiveDeployables", "Enabled");
                var UnitCards_Value = GetOptionValue(xmlDoc, "UnitCards", "Enabled");
                var LeviesMax_Value = GetOptionValue(xmlDoc, "LeviesMax", "300");
                var RangedMax_Value = GetOptionValue(xmlDoc, "RangedMax", "200");
                var InfantryMax_Value = GetOptionValue(xmlDoc, "InfantryMax", "200");
                var CavalryMax_Value = GetOptionValue(xmlDoc, "CavalryMax", "100");
                var BattleScale_Value = GetOptionValue(xmlDoc, "BattleScale", "100%");
                var AutoScaleUnits_Value = GetOptionValue(xmlDoc, "AutoScaleUnits", "Enabled");
                var SeparateArmies_Value = GetOptionValue(xmlDoc, "SeparateArmies", "Friendly Only");
                var SiegeEnginesInFieldBattles_Value = GetOptionValue(xmlDoc, "SiegeEnginesInFieldBattles", "Enabled");
                var ShowPostBattleReport_Value = GetOptionValue(xmlDoc, "ShowPostBattleReport", "Enabled");
                var CoastalBattleFrequency_Value = GetOptionValue(xmlDoc, "CoastalBattleFrequency", "30");
                var RiverCrossingBattleFrequency_Value = GetOptionValue(xmlDoc, "RiverCrossingBattleFrequency", "75");

                // New Commander and Knight wound chances
                var CommanderWoundedChance_Value = GetOptionValue(xmlDoc, "CommanderWoundedChance", "65");
                var CommanderSeverelyInjuredChance_Value = GetOptionValue(xmlDoc, "CommanderSeverelyInjuredChance", "10");
                var CommanderBrutallyMauledChance_Value = GetOptionValue(xmlDoc, "CommanderBrutallyMauledChance", "5");
                var CommanderMaimedChance_Value = GetOptionValue(xmlDoc, "CommanderMaimedChance", "5");
                var CommanderOneLeggedChance_Value = GetOptionValue(xmlDoc, "CommanderOneLeggedChance", "2");
                var CommanderOneEyedChance_Value = GetOptionValue(xmlDoc, "CommanderOneEyedChance", "3");
                var CommanderDisfiguredChance_Value = GetOptionValue(xmlDoc, "CommanderDisfiguredChance", "2");
                var CommanderSlainChance_Value = GetOptionValue(xmlDoc, "CommanderSlainChance", "8");
                var CommanderPrisonerChance_Value = GetOptionValue(xmlDoc, "CommanderPrisonerChance", "60");

                var KnightWoundedChance_Value = GetOptionValue(xmlDoc, "KnightWoundedChance", "65");
                var KnightSeverelyInjuredChance_Value = GetOptionValue(xmlDoc, "KnightSeverelyInjuredChance", "10");
                var KnightBrutallyMauledChance_Value = GetOptionValue(xmlDoc, "KnightBrutallyMauledChance", "5");
                var KnightMaimedChance_Value = GetOptionValue(xmlDoc, "KnightMaimedChance", "5");
                var KnightOneLeggedChance_Value = GetOptionValue(xmlDoc, "KnightOneLeggedChance", "2");
                var KnightOneEyedChance_Value = GetOptionValue(xmlDoc, "KnightOneEyedChance", "3");
                var KnightDisfiguredChance_Value = GetOptionValue(xmlDoc, "KnightDisfiguredChance", "2");
                var KnightSlainChance_Value = GetOptionValue(xmlDoc, "KnightSlainChance", "8");
                var KnightPrisonerChance_Value = GetOptionValue(xmlDoc, "KnightPrisonerChance", "60");

                // Add new OptInPreReleases option
                var OptInPreReleases_Value = GetOptionValue(xmlDoc, "OptInPreReleases", "Enabled");
                var SelectedCustomMapper_Value = GetOptionValue(xmlDoc, "SelectedCustomMapper", "");
                var CombineKnights_Value = GetOptionValue(xmlDoc, "CombineKnights", "Disabled");
                var LinuxSetupCompleted_Value = GetOptionValue(xmlDoc, "LinuxSetupCompleted", "False");
                var MacSetupCompleted_Value = GetOptionValue(xmlDoc, "MacSetupCompleted", "False");
                var LevyMinSize_Value = GetOptionValue(xmlDoc, "LevyMinSize", "10");
                var SendAnonymousTelemetry_Value = GetOptionValue(xmlDoc, "SendAnonymousTelemetry", "Enabled");
                var HybridCulturePopup_Value = GetOptionValue(xmlDoc, "HybridCulturePopup", "Disabled");
                var MultiplayerMode_Value = GetOptionValue(xmlDoc, "MultiplayerMode", "Disabled");


                xmlDoc.Save(file);
                Program.Logger.Debug("All options read from XML.");

                ModOptions.optionsValuesCollection.Add("CloseCK3", CloseCK3_Value);
                ModOptions.optionsValuesCollection.Add("MultiplayerMode", MultiplayerMode_Value);
                ModOptions.optionsValuesCollection.Add("CloseAttila", CloseAttila_Value);
                ModOptions.optionsValuesCollection.Add("CloseTotalWarGame", CloseTotalWarGame_Value);
                ModOptions.optionsValuesCollection.Add("FullArmies", FullArmies_Value);
                ModOptions.optionsValuesCollection.Add("TimeLimit", TimeLimit_Value);
                ModOptions.optionsValuesCollection.Add("BattleMapsSize", BattleMapsSize_Value);
                ModOptions.optionsValuesCollection.Add("DefensiveDeployables", DefensiveDeployables_Value);
                ModOptions.optionsValuesCollection.Add("UnitCards", UnitCards_Value);
                ModOptions.optionsValuesCollection.Add("SeparateArmies", SeparateArmies_Value);
                ModOptions.optionsValuesCollection.Add("LeviesMax", LeviesMax_Value);
                ModOptions.optionsValuesCollection.Add("RangedMax", RangedMax_Value);
                ModOptions.optionsValuesCollection.Add("InfantryMax", InfantryMax_Value);
                ModOptions.optionsValuesCollection.Add("CavalryMax", CavalryMax_Value);
                ModOptions.optionsValuesCollection.Add("BattleScale", BattleScale_Value);
                ModOptions.optionsValuesCollection.Add("AutoScaleUnits", AutoScaleUnits_Value);
                ModOptions.optionsValuesCollection.Add("SiegeEnginesInFieldBattles", SiegeEnginesInFieldBattles_Value);
                ModOptions.optionsValuesCollection.Add("ShowPostBattleReport", ShowPostBattleReport_Value);
                ModOptions.optionsValuesCollection.Add("CoastalBattleFrequency", CoastalBattleFrequency_Value);
                ModOptions.optionsValuesCollection.Add("RiverCrossingBattleFrequency", RiverCrossingBattleFrequency_Value);
                ModOptions.optionsValuesCollection.Add("CommanderWoundedChance", CommanderWoundedChance_Value);
                ModOptions.optionsValuesCollection.Add("CommanderSeverelyInjuredChance", CommanderSeverelyInjuredChance_Value);
                ModOptions.optionsValuesCollection.Add("CommanderBrutallyMauledChance", CommanderBrutallyMauledChance_Value);
                ModOptions.optionsValuesCollection.Add("CommanderMaimedChance", CommanderMaimedChance_Value);
                ModOptions.optionsValuesCollection.Add("CommanderOneLeggedChance", CommanderOneLeggedChance_Value);
                ModOptions.optionsValuesCollection.Add("CommanderOneEyedChance", CommanderOneEyedChance_Value);
                ModOptions.optionsValuesCollection.Add("CommanderDisfiguredChance", CommanderDisfiguredChance_Value);
                ModOptions.optionsValuesCollection.Add("CommanderSlainChance", CommanderSlainChance_Value);
                ModOptions.optionsValuesCollection.Add("CommanderPrisonerChance", CommanderPrisonerChance_Value);
                ModOptions.optionsValuesCollection.Add("KnightWoundedChance", KnightWoundedChance_Value);
                ModOptions.optionsValuesCollection.Add("KnightSeverelyInjuredChance", KnightSeverelyInjuredChance_Value);
                ModOptions.optionsValuesCollection.Add("KnightBrutallyMauledChance", KnightBrutallyMauledChance_Value);
                ModOptions.optionsValuesCollection.Add("KnightMaimedChance", KnightMaimedChance_Value);
                ModOptions.optionsValuesCollection.Add("KnightOneLeggedChance", KnightOneLeggedChance_Value);
                ModOptions.optionsValuesCollection.Add("KnightOneEyedChance", KnightOneEyedChance_Value);
                ModOptions.optionsValuesCollection.Add("KnightDisfiguredChance", KnightDisfiguredChance_Value);
                ModOptions.optionsValuesCollection.Add("KnightSlainChance", KnightSlainChance_Value);
                ModOptions.optionsValuesCollection.Add("KnightPrisonerChance", KnightPrisonerChance_Value);
                ModOptions.optionsValuesCollection.Add("OptInPreReleases", OptInPreReleases_Value); // Add new option
                ModOptions.optionsValuesCollection.Add("SelectedCustomMapper", SelectedCustomMapper_Value);
                ModOptions.optionsValuesCollection.Add("CombineKnights", CombineKnights_Value);
                ModOptions.optionsValuesCollection.Add("LinuxSetupCompleted", LinuxSetupCompleted_Value);
                ModOptions.optionsValuesCollection.Add("LevyMinSize", LevyMinSize_Value);
                ModOptions.optionsValuesCollection.Add("MacSetupCompleted", MacSetupCompleted_Value);
                ModOptions.optionsValuesCollection.Add("SendAnonymousTelemetry", SendAnonymousTelemetry_Value);
                ModOptions.optionsValuesCollection.Add("HybridCulturePopup", HybridCulturePopup_Value);
                ModOptions.SelectedCustomMapper = SelectedCustomMapper_Value;
                Program.Logger.Debug("Options collection populated.");


            }
            catch (Exception ex)
            {
                Program.Logger.Log(ex);
                MessageBox.Show(LocalizationService.GetString("ErrorReadingGameOptions"), LocalizationService.GetString("DataErrorTitle"),
                                MessageBoxButtons.OK, MessageBoxIcon.Error, MessageBoxDefaultButton.Button1, MessageBoxOptions.DefaultDesktopOnly);
                Application.Exit();
            }
        }

        private static List<string> ValidateOptionsFile(string filePath, string xsdPath)
        {
            return XmlValidator.Validate(filePath, xsdPath);
        }

        public static void CreateDefaultOptionsFile()
        {
            Program.Logger.Debug("Creating default Options.xml file...");
            try
            {
                string file = @".\settings\Options.xml";
                string dir = Path.GetDirectoryName(file)!;
                if (!Directory.Exists(dir))
                {
                    Directory.CreateDirectory(dir);
                }

                XmlDocument xmlDoc = new XmlDocument();
                XmlElement root = xmlDoc.CreateElement("Options");
                xmlDoc.AppendChild(root);

                AddDefaultOption(xmlDoc, root, "CloseCK3", "Enabled");
                AddDefaultOption(xmlDoc, root, "MultiplayerMode", "Disabled");
                AddDefaultOption(xmlDoc, root, "CloseAttila", "Enabled");
                AddDefaultOption(xmlDoc, root, "CloseTotalWarGame", "Enabled");
                AddDefaultOption(xmlDoc, root, "FullArmies", "Disabled");
                AddDefaultOption(xmlDoc, root, "TimeLimit", "Enabled");
                AddDefaultOption(xmlDoc, root, "BattleMapsSize", "Dynamic");
                AddDefaultOption(xmlDoc, root, "DefensiveDeployables", "Enabled");
                AddDefaultOption(xmlDoc, root, "UnitCards", "Enabled");
                AddDefaultOption(xmlDoc, root, "LeviesMax", "300");
                AddDefaultOption(xmlDoc, root, "RangedMax", "200");
                AddDefaultOption(xmlDoc, root, "InfantryMax", "200");
                AddDefaultOption(xmlDoc, root, "CavalryMax", "100");
                AddDefaultOption(xmlDoc, root, "BattleScale", "100%");
                AddDefaultOption(xmlDoc, root, "AutoScaleUnits", "Enabled");
                AddDefaultOption(xmlDoc, root, "SeparateArmies", "Friendly Only");
                AddDefaultOption(xmlDoc, root, "SiegeEnginesInFieldBattles", "Enabled");
                AddDefaultOption(xmlDoc, root, "ShowPostBattleReport", "Enabled");
                AddDefaultOption(xmlDoc, root, "CommanderWoundedChance", "65");
                AddDefaultOption(xmlDoc, root, "CommanderSeverelyInjuredChance", "10");
                AddDefaultOption(xmlDoc, root, "CommanderBrutallyMauledChance", "5");
                AddDefaultOption(xmlDoc, root, "CommanderMaimedChance", "5");
                AddDefaultOption(xmlDoc, root, "CommanderOneLeggedChance", "2");
                AddDefaultOption(xmlDoc, root, "CommanderOneEyedChance", "3");
                AddDefaultOption(xmlDoc, root, "CommanderDisfiguredChance", "2");
                AddDefaultOption(xmlDoc, root, "CommanderSlainChance", "8");
                AddDefaultOption(xmlDoc, root, "CommanderPrisonerChance", "60");
                AddDefaultOption(xmlDoc, root, "KnightWoundedChance", "65");
                AddDefaultOption(xmlDoc, root, "KnightSeverelyInjuredChance", "10");
                AddDefaultOption(xmlDoc, root, "KnightBrutallyMauledChance", "5");
                AddDefaultOption(xmlDoc, root, "KnightMaimedChance", "5");
                AddDefaultOption(xmlDoc, root, "KnightOneLeggedChance", "2");
                AddDefaultOption(xmlDoc, root, "KnightOneEyedChance", "3");
                AddDefaultOption(xmlDoc, root, "KnightDisfiguredChance", "2");
                AddDefaultOption(xmlDoc, root, "KnightSlainChance", "8");
                AddDefaultOption(xmlDoc, root, "KnightPrisonerChance", "60");
                AddDefaultOption(xmlDoc, root, "OptInPreReleases", "Enabled");
                AddDefaultOption(xmlDoc, root, "SelectedCustomMapper", string.Empty);
                AddDefaultOption(xmlDoc, root, "CombineKnights", "Disabled");
                AddDefaultOption(xmlDoc, root, "LinuxSetupCompleted", "False");
                AddDefaultOption(xmlDoc, root, "MacSetupCompleted", "False");
                AddDefaultOption(xmlDoc, root, "LevyMinSize", "10");
                AddDefaultOption(xmlDoc, root, "SendAnonymousTelemetry", "Enabled");
                AddDefaultOption(xmlDoc, root, "HybridCulturePopup", "Disabled");
                AddDefaultOption(xmlDoc, root, "CoastalBattleFrequency", "30");
                AddDefaultOption(xmlDoc, root, "RiverCrossingBattleFrequency", "75");

                xmlDoc.Save(file);
                Program.Logger.Debug("Default Options.xml file created successfully.");
            }
            catch (Exception ex)
            {
                Program.Logger.Log(ex);
                MessageBox.Show(LocalizationService.GetString("ErrorCreatingDefaultOptions"),
                    LocalizationService.GetString("FileErrorTitle"), MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
            }
        }

        public static void CreateDefaultPathsFile()
        {
            Program.Logger.Debug("Creating default Paths.xml file...");
            try
            {
                string file = @".\settings\Paths.xml";
                string dir = Path.GetDirectoryName(file)!;
                if (!Directory.Exists(dir))
                {
                    Directory.CreateDirectory(dir);
                }

                string defaultContent = "<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n<Paths>\n    <TotalWarAttila path=\"\" />\n    <CrusaderKings path=\"\" />\n    <TotalWarRome2 path=\"\" />\n</Paths>";

                File.WriteAllText(file, defaultContent);
                Program.Logger.Debug("Default Paths.xml file created successfully.");
            }
            catch (Exception ex)
            {
                Program.Logger.Log(ex);
                MessageBox.Show(LocalizationService.GetString("ErrorCreatingDefaultPaths"),
                    LocalizationService.GetString("FileErrorTitle"), MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
            }
        }

        private static void AddDefaultOption(XmlDocument doc, XmlElement root,
            string name, string defaultValue)
        {
            XmlElement option = doc.CreateElement("Option");
            option.SetAttribute("name", name);
            option.InnerText = defaultValue;
            root.AppendChild(option);
        }
        void SetOptionsUIData()
        {
            Program.Logger.Debug("Setting options UI data...");
            try
            {
                // General Tab
                if (General_Tab != null)
                {
                    General_Tab.SetCloseCK3(ModOptions.optionsValuesCollection["CloseCK3"]);
                    General_Tab.SetMultiplayerMode(ModOptions.optionsValuesCollection["MultiplayerMode"]);
                    // Prefer the new "Close Total War game after battle" value; fall back to the
                    // legacy CloseAttila value for older configs that predate the rename.
                    General_Tab.SetCloseAttila(ModOptions.optionsValuesCollection.TryGetValue("CloseTotalWarGame", out var closeTwGame)
                        ? closeTwGame
                        : ModOptions.optionsValuesCollection["CloseAttila"]);
                    General_Tab.SetFullArmies(ModOptions.optionsValuesCollection["FullArmies"]);
                    General_Tab.SetTimeLimit(ModOptions.optionsValuesCollection["TimeLimit"]);
                    General_Tab.SetBattleMapsSize(ModOptions.optionsValuesCollection["BattleMapsSize"]);
                    General_Tab.SetDefensiveDeployables(ModOptions.optionsValuesCollection["DefensiveDeployables"]);
                    General_Tab.SetUnitCards(ModOptions.optionsValuesCollection["UnitCards"]);
                    General_Tab.SetSeparateArmies(ModOptions.optionsValuesCollection["SeparateArmies"]);
                    General_Tab.SetSiegeEnginesInFieldBattles(ModOptions.optionsValuesCollection["SiegeEnginesInFieldBattles"]);
                    General_Tab.SetShowPostBattleReport(ModOptions.optionsValuesCollection["ShowPostBattleReport"]);
                    General_Tab.SetSendAnonymousTelemetry(ModOptions.optionsValuesCollection["SendAnonymousTelemetry"]);
                    General_Tab.SetOptInPreReleases(ModOptions.optionsValuesCollection["OptInPreReleases"]);
                    General_Tab.SetHybridCulturePopup(ModOptions.optionsValuesCollection["HybridCulturePopup"]);
                    General_Tab.SetCoastalBattleFrequency(ModOptions.optionsValuesCollection["CoastalBattleFrequency"]);
                    General_Tab.SetRiverCrossingBattleFrequency(ModOptions.optionsValuesCollection["RiverCrossingBattleFrequency"]);
                }


                var LeviesMax_ComboBox = Units_Tab.Controls.Find("OptionSelection_LeviesMax", true).FirstOrDefault() as ComboBox;
                var RangedMax_ComboBox = Units_Tab.Controls.Find("OptionSelection_RangedMax", true).FirstOrDefault() as ComboBox;
                var InfantryMax_ComboBox = Units_Tab.Controls.Find("OptionSelection_InfantryMax", true).FirstOrDefault() as ComboBox;
                var CavalryMax_ComboBox = Units_Tab.Controls.Find("OptionSelection_CavalryMax", true).FirstOrDefault() as ComboBox;

                var BattleScale_ComboBox = Units_Tab.Controls.Find("OptionSelection_BattleSizeScale", true).FirstOrDefault() as ComboBox;
                var AutoScaleUnits_ComboBox = Units_Tab.Controls.Find("OptionSelection_AutoScale", true).FirstOrDefault() as ComboBox;

                // Commander NumericUpDowns
                var numCommanderWounded = CandK_Tab.numCommanderWounded;
                var numCommanderSeverelyInjured = CandK_Tab.numCommanderSeverelyInjured;
                var numCommanderBrutallyMauled = CandK_Tab.numCommanderBrutallyMauled;
                var numCommanderMaimed = CandK_Tab.numCommanderMaimed;
                var numCommanderOneLegged = CandK_Tab.numCommanderOneLegged;
                var numCommanderOneEyed = CandK_Tab.numCommanderOneEyed;
                var numCommanderDisfigured = CandK_Tab.numCommanderDisfigured;
                var numCommanderSlain = CandK_Tab.numCommanderSlain;
                var numCommanderPrisoner = CandK_Tab.numCommanderPrisoner;

                // Knight NumericUpDowns
                var numKnightWounded = CandK_Tab.numKnightWounded;
                var numKnightSeverelyInjured = CandK_Tab.numKnightSeverelyInjured;
                var numKnightBrutallyMauled = CandK_Tab.numKnightBrutallyMauled;
                var numKnightMaimed = CandK_Tab.numKnightMaimed;
                var numKnightOneLegged = CandK_Tab.numKnightOneLegged;
                var numKnightOneEyed = CandK_Tab.numKnightOneEyed;
                var numKnightDisfigured = CandK_Tab.numKnightDisfigured;
                var numKnightSlain = CandK_Tab.numKnightSlain;
                var numKnightPrisoner = CandK_Tab.numKnightPrisoner;


                if (LeviesMax_ComboBox != null) LeviesMax_ComboBox.SelectedItem = LeviesMax_ComboBox.Items.Contains(ModOptions.optionsValuesCollection["LeviesMax"]) ? ModOptions.optionsValuesCollection["LeviesMax"] : "300";
                if (RangedMax_ComboBox != null) RangedMax_ComboBox.SelectedItem = RangedMax_ComboBox.Items.Contains(ModOptions.optionsValuesCollection["RangedMax"]) ? ModOptions.optionsValuesCollection["RangedMax"] : "200";
                if (InfantryMax_ComboBox != null) InfantryMax_ComboBox.SelectedItem = InfantryMax_ComboBox.Items.Contains(ModOptions.optionsValuesCollection["InfantryMax"]) ? ModOptions.optionsValuesCollection["InfantryMax"] : "200";
                if (CavalryMax_ComboBox != null) CavalryMax_ComboBox.SelectedItem = CavalryMax_ComboBox.Items.Contains(ModOptions.optionsValuesCollection["CavalryMax"]) ? ModOptions.optionsValuesCollection["CavalryMax"] : "100";

                var LevyMinSize_TextBox = Units_Tab.Controls.Find("OptionSelection_LevyMinSize", true).FirstOrDefault() as TextBox;
                if (BattleScale_ComboBox != null) BattleScale_ComboBox.SelectedItem = ModOptions.optionsValuesCollection["BattleScale"];
                if (AutoScaleUnits_ComboBox != null) AutoScaleUnits_ComboBox.SelectedItem = ModOptions.optionsValuesCollection["AutoScaleUnits"];
                if (LevyMinSize_TextBox != null) LevyMinSize_TextBox.Text = ModOptions.optionsValuesCollection["LevyMinSize"];

                // Temporarily disable event handlers in CandK_Tab to prevent validation logic from firing
                if (CandK_Tab is UC_CommandersAndKnightsOptions candKOptionsForEvents)
                {
                    candKOptionsForEvents.UnsubscribeEventHandlers();
                }

                // Set Commander NumericUpDown values with proper validation
                if (numCommanderWounded != null)
                {
                    int val = Int32.Parse(ModOptions.optionsValuesCollection["CommanderWoundedChance"]);
                    numCommanderWounded.Value = Math.Max(numCommanderWounded.Minimum, Math.Min(numCommanderWounded.Maximum, val));
                }
                if (numCommanderSeverelyInjured != null)
                {
                    int val = Int32.Parse(ModOptions.optionsValuesCollection["CommanderSeverelyInjuredChance"]);
                    numCommanderSeverelyInjured.Value = Math.Max(numCommanderSeverelyInjured.Minimum, Math.Min(numCommanderSeverelyInjured.Maximum, val));
                }
                if (numCommanderBrutallyMauled != null)
                {
                    int val = Int32.Parse(ModOptions.optionsValuesCollection["CommanderBrutallyMauledChance"]);
                    numCommanderBrutallyMauled.Value = Math.Max(numCommanderBrutallyMauled.Minimum, Math.Min(numCommanderBrutallyMauled.Maximum, val));
                }
                if (numCommanderMaimed != null)
                {
                    int val = Int32.Parse(ModOptions.optionsValuesCollection["CommanderMaimedChance"]);
                    numCommanderMaimed.Value = Math.Max(numCommanderMaimed.Minimum, Math.Min(numCommanderMaimed.Maximum, val));
                }
                if (numCommanderOneLegged != null)
                {
                    int val = Int32.Parse(ModOptions.optionsValuesCollection["CommanderOneLeggedChance"]);
                    numCommanderOneLegged.Value = Math.Max(numCommanderOneLegged.Minimum, Math.Min(numCommanderOneLegged.Maximum, val));
                }
                if (numCommanderOneEyed != null)
                {
                    int val = Int32.Parse(ModOptions.optionsValuesCollection["CommanderOneEyedChance"]);
                    numCommanderOneEyed.Value = Math.Max(numCommanderOneEyed.Minimum, Math.Min(numCommanderOneEyed.Maximum, val));
                }
                if (numCommanderDisfigured != null)
                {
                    int val = Int32.Parse(ModOptions.optionsValuesCollection["CommanderDisfiguredChance"]);
                    numCommanderDisfigured.Value = Math.Max(numCommanderDisfigured.Minimum, Math.Min(numCommanderDisfigured.Maximum, val));
                }
                if (numCommanderSlain != null)
                {
                    int val = Int32.Parse(ModOptions.optionsValuesCollection["CommanderSlainChance"]);
                    numCommanderSlain.Value = Math.Max(numCommanderSlain.Minimum, Math.Min(numCommanderSlain.Maximum, val));
                }

                // Set Knight NumericUpDown values with proper validation
                if (numKnightWounded != null)
                {
                    int val = Int32.Parse(ModOptions.optionsValuesCollection["KnightWoundedChance"]);
                    numKnightWounded.Value = Math.Max(numKnightWounded.Minimum, Math.Min(numKnightWounded.Maximum, val));
                }
                if (numKnightSeverelyInjured != null)
                {
                    int val = Int32.Parse(ModOptions.optionsValuesCollection["KnightSeverelyInjuredChance"]);
                    numKnightSeverelyInjured.Value = Math.Max(numKnightSeverelyInjured.Minimum, Math.Min(numKnightSeverelyInjured.Maximum, val));
                }
                if (numKnightBrutallyMauled != null)
                {
                    int val = Int32.Parse(ModOptions.optionsValuesCollection["KnightBrutallyMauledChance"]);
                    numKnightBrutallyMauled.Value = Math.Max(numKnightBrutallyMauled.Minimum, Math.Min(numKnightBrutallyMauled.Maximum, val));
                }
                if (numKnightMaimed != null)
                {
                    int val = Int32.Parse(ModOptions.optionsValuesCollection["KnightMaimedChance"]);
                    numKnightMaimed.Value = Math.Max(numKnightMaimed.Minimum, Math.Min(numKnightMaimed.Maximum, val));
                }
                if (numKnightOneLegged != null)
                {
                    int val = Int32.Parse(ModOptions.optionsValuesCollection["KnightOneLeggedChance"]);
                    numKnightOneLegged.Value = Math.Max(numKnightOneLegged.Minimum, Math.Min(numKnightOneLegged.Maximum, val));
                }
                if (numKnightOneEyed != null)
                {
                    int val = Int32.Parse(ModOptions.optionsValuesCollection["KnightOneEyedChance"]);
                    numKnightOneEyed.Value = Math.Max(numKnightOneEyed.Minimum, Math.Min(numKnightOneEyed.Maximum, val));
                }
                if (numKnightDisfigured != null)
                {
                    int val = Int32.Parse(ModOptions.optionsValuesCollection["KnightDisfiguredChance"]);
                    numKnightDisfigured.Value = Math.Max(numKnightDisfigured.Minimum, Math.Min(numKnightDisfigured.Maximum, val));
                }
                if (numKnightSlain != null)
                {
                    int val = Int32.Parse(ModOptions.optionsValuesCollection["KnightSlainChance"]);
                    numKnightSlain.Value = Math.Max(numKnightSlain.Minimum, Math.Min(numKnightSlain.Maximum, val));
                }

                // Set Prisoner NumericUpDown values with proper validation
                if (numCommanderPrisoner != null)
                {
                    int val = Int32.Parse(ModOptions.optionsValuesCollection["CommanderPrisonerChance"]);
                    numCommanderPrisoner.Value = Math.Max(numCommanderPrisoner.Minimum, Math.Min(numCommanderPrisoner.Maximum, val));
                }
                if (numKnightPrisoner != null)
                {
                    int val = Int32.Parse(ModOptions.optionsValuesCollection["KnightPrisonerChance"]);
                    numKnightPrisoner.Value = Math.Max(numKnightPrisoner.Minimum, Math.Min(numKnightPrisoner.Maximum, val));
                }

                // Set CombineKnights dropdown value
                CandK_Tab.comboCombineKnights.SelectedItem = ModOptions.optionsValuesCollection["CombineKnights"];

                // Manually trigger UpdateTotal for CandK_Tab after setting values
                if (CandK_Tab is UC_CommandersAndKnightsOptions candKOptions)
                {
                    // Re-enable event handlers before updating totals
                    candKOptions.SubscribeEventHandlers();
                    // Update totals after setting values
                    candKOptions.UpdateCommanderTotal();
                    candKOptions.UpdateKnightTotal();
                }

                Program.Logger.Debug("Options UI data set.");
                ChangeOptionsTab(General_Tab);
            }
            catch (Exception ex)
            {
                Program.Logger.Log(ex);
                MessageBox.Show(client.LocalizationService.GetString("ErrorSettingOptionsUI"), client.LocalizationService.GetString("UIErrorTitle"),
                                MessageBoxButtons.OK, MessageBoxIcon.Error, MessageBoxDefaultButton.Button1, MessageBoxOptions.DefaultDesktopOnly);
            }
        }


        void SaveValuesToOptionsFile()
        {
            Program.Logger.Debug("Saving options to file...");
            try
            {
                string file = @".\settings\Options.xml";
                XmlDocument xmlDoc = new XmlDocument();
                xmlDoc.Load(file);

                if (General_Tab != null)
                {
                    var CloseCK3_Node = xmlDoc.SelectSingleNode("//Option [@name='CloseCK3']");
                    if (CloseCK3_Node != null) CloseCK3_Node.InnerText = General_Tab.GetCloseCK3();

                    var MultiplayerMode_Node = xmlDoc.SelectSingleNode("//Option [@name='MultiplayerMode']");
                    if (MultiplayerMode_Node != null) MultiplayerMode_Node.InnerText = General_Tab.GetMultiplayerMode();

                    var CloseAttila_Node = xmlDoc.SelectSingleNode("//Option [@name='CloseAttila']");
                    if (CloseAttila_Node != null) CloseAttila_Node.InnerText = General_Tab.GetCloseAttila();

                    var CloseTotalWarGame_Node = xmlDoc.SelectSingleNode("//Option [@name='CloseTotalWarGame']");
                    if (CloseTotalWarGame_Node != null) CloseTotalWarGame_Node.InnerText = General_Tab.GetCloseAttila();

                    var FullArmies_Node = xmlDoc.SelectSingleNode("//Option [@name='FullArmies']");
                    if (FullArmies_Node != null) FullArmies_Node.InnerText = General_Tab.GetFullArmies();

                    var TimeLimit_Node = xmlDoc.SelectSingleNode("//Option [@name='TimeLimit']");
                    if (TimeLimit_Node != null) TimeLimit_Node.InnerText = General_Tab.GetTimeLimit();

                    var BattleMapsSize_Node = xmlDoc.SelectSingleNode("//Option [@name='BattleMapsSize']");
                    if (BattleMapsSize_Node != null) BattleMapsSize_Node.InnerText = General_Tab.GetBattleMapsSize();

                    var DefensiveDeployables_Node = xmlDoc.SelectSingleNode("//Option [@name='DefensiveDeployables']");
                    if (DefensiveDeployables_Node != null) DefensiveDeployables_Node.InnerText = General_Tab.GetDefensiveDeployables();

                    var UnitCards_Node = xmlDoc.SelectSingleNode("//Option [@name='UnitCards']");
                    if (UnitCards_Node != null) UnitCards_Node.InnerText = General_Tab.GetUnitCards();

                    var SeparateArmies_Node = xmlDoc.SelectSingleNode("//Option [@name='SeparateArmies']");
                    if (SeparateArmies_Node != null) SeparateArmies_Node.InnerText = General_Tab.GetSeparateArmies();

                    var SiegeEnginesInFieldBattles_Node = xmlDoc.SelectSingleNode("//Option [@name='SiegeEnginesInFieldBattles']");
                    if (SiegeEnginesInFieldBattles_Node != null) SiegeEnginesInFieldBattles_Node.InnerText = General_Tab.GetSiegeEnginesInFieldBattles();

                    var ShowPostBattleReport_Node = xmlDoc.SelectSingleNode("//Option [@name='ShowPostBattleReport']");
                    if (ShowPostBattleReport_Node != null) ShowPostBattleReport_Node.InnerText = General_Tab.GetShowPostBattleReport();

                    var SendAnonymousTelemetry_Node = xmlDoc.SelectSingleNode("//Option [@name='SendAnonymousTelemetry']");
                    if (SendAnonymousTelemetry_Node != null) SendAnonymousTelemetry_Node.InnerText = General_Tab.GetSendAnonymousTelemetry();

                    // OptInPreReleases is persisted as True/False; the UI dropdown uses Enabled/Disabled.
                    var OptInPreReleases_Node = xmlDoc.SelectSingleNode("//Option [@name='OptInPreReleases']");
                    string optInPreReleasesValue = General_Tab.GetOptInPreReleases();
                    if (OptInPreReleases_Node != null)
                        OptInPreReleases_Node.InnerText = optInPreReleasesValue;
                    else
                    {
                        XmlElement newOption = xmlDoc.CreateElement("Option");
                        newOption.SetAttribute("name", "OptInPreReleases");
                        newOption.InnerText = optInPreReleasesValue;
                        xmlDoc.DocumentElement?.AppendChild(newOption);
                    }
                    ModOptions.optionsValuesCollection["OptInPreReleases"] = optInPreReleasesValue;

                    var HybridCulturePopup_Node = xmlDoc.SelectSingleNode("//Option [@name='HybridCulturePopup']");
                    if (HybridCulturePopup_Node != null) HybridCulturePopup_Node.InnerText = General_Tab.GetHybridCulturePopup();

                    var CoastalBattleFrequency_Node = xmlDoc.SelectSingleNode("//Option [@name='CoastalBattleFrequency']");
                    if (CoastalBattleFrequency_Node != null) CoastalBattleFrequency_Node.InnerText = General_Tab.GetCoastalBattleFrequency();

                    var RiverCrossingBattleFrequency_Node = xmlDoc.SelectSingleNode("//Option [@name='RiverCrossingBattleFrequency']");
                    if (RiverCrossingBattleFrequency_Node != null) RiverCrossingBattleFrequency_Node.InnerText = General_Tab.GetRiverCrossingBattleFrequency();
                }


                var LeviesMax_ComboBox = Units_Tab.Controls.Find("OptionSelection_LeviesMax", true).FirstOrDefault() as ComboBox;
                var RangedMax_ComboBox = Units_Tab.Controls.Find("OptionSelection_RangedMax", true).FirstOrDefault() as ComboBox;
                var InfantryMax_ComboBox = Units_Tab.Controls.Find("OptionSelection_InfantryMax", true).FirstOrDefault() as ComboBox;
                var CavalryMax_ComboBox = Units_Tab.Controls.Find("OptionSelection_CavalryMax", true).FirstOrDefault() as ComboBox;

                var BattleScale_ComboBox = Units_Tab.Controls.Find("OptionSelection_BattleSizeScale", true).FirstOrDefault() as ComboBox;
                var AutoScaleUnits_ComboBox = Units_Tab.Controls.Find("OptionSelection_AutoScale", true).FirstOrDefault() as ComboBox;

                // Commander NumericUpDowns
                var numCommanderWounded = CandK_Tab.numCommanderWounded;
                var numCommanderSeverelyInjured = CandK_Tab.numCommanderSeverelyInjured;
                var numCommanderBrutallyMauled = CandK_Tab.numCommanderBrutallyMauled;
                var numCommanderMaimed = CandK_Tab.numCommanderMaimed;
                var numCommanderOneLegged = CandK_Tab.numCommanderOneLegged;
                var numCommanderOneEyed = CandK_Tab.numCommanderOneEyed;
                var numCommanderDisfigured = CandK_Tab.numCommanderDisfigured;
                var numCommanderSlain = CandK_Tab.numCommanderSlain;
                var numCommanderPrisoner = CandK_Tab.numCommanderPrisoner;

                // Knight NumericUpDowns
                var numKnightWounded = CandK_Tab.numKnightWounded;
                var numKnightSeverelyInjured = CandK_Tab.numKnightSeverelyInjured;
                var numKnightBrutallyMauled = CandK_Tab.numKnightBrutallyMauled;
                var numKnightMaimed = CandK_Tab.numKnightMaimed;
                var numKnightOneLegged = CandK_Tab.numKnightOneLegged;
                var numKnightOneEyed = CandK_Tab.numKnightOneEyed;
                var numKnightDisfigured = CandK_Tab.numKnightDisfigured;
                var numKnightSlain = CandK_Tab.numKnightSlain;
                var numKnightPrisoner = CandK_Tab.numKnightPrisoner;


                var LeviesMax_Node = xmlDoc.SelectSingleNode("//Option [@name='LeviesMax']");
                if (LeviesMax_Node != null && LeviesMax_ComboBox != null) LeviesMax_Node.InnerText = LeviesMax_ComboBox.SelectedItem?.ToString() ?? ModOptions.optionsValuesCollection["LeviesMax"];
                var RangedMax_Node = xmlDoc.SelectSingleNode("//Option [@name='RangedMax']");
                if (RangedMax_Node != null && RangedMax_ComboBox != null) RangedMax_Node.InnerText = RangedMax_ComboBox.SelectedItem?.ToString() ?? ModOptions.optionsValuesCollection["RangedMax"];
                var InfantryMax_Node = xmlDoc.SelectSingleNode("//Option [@name='InfantryMax']");
                if (InfantryMax_Node != null && InfantryMax_ComboBox != null) InfantryMax_Node.InnerText = InfantryMax_ComboBox.SelectedItem?.ToString() ?? ModOptions.optionsValuesCollection["InfantryMax"];
                var CavalryMax_Node = xmlDoc.SelectSingleNode("//Option [@name='CavalryMax']");
                if (CavalryMax_Node != null && CavalryMax_ComboBox != null) CavalryMax_Node.InnerText = CavalryMax_ComboBox.SelectedItem?.ToString() ?? ModOptions.optionsValuesCollection["CavalryMax"];

                var BattleScale_Node = xmlDoc.SelectSingleNode("//Option [@name='BattleScale']");
                if (BattleScale_Node != null && BattleScale_ComboBox != null) BattleScale_Node.InnerText = BattleScale_ComboBox.SelectedItem?.ToString() ?? ModOptions.optionsValuesCollection["BattleScale"];
                var AutoScaleUnits_Node = xmlDoc.SelectSingleNode("//Option [@name='AutoScaleUnits']");
                if (AutoScaleUnits_Node != null && AutoScaleUnits_ComboBox != null) AutoScaleUnits_Node.InnerText = AutoScaleUnits_ComboBox.SelectedItem?.ToString() ?? ModOptions.optionsValuesCollection["AutoScaleUnits"];
                var LevyMinSize_TextBox = Units_Tab.Controls.Find("OptionSelection_LevyMinSize", true).FirstOrDefault() as TextBox;
                var LevyMinSize_Node = xmlDoc.SelectSingleNode("//Option [@name='LevyMinSize']");
                if (LevyMinSize_Node != null && LevyMinSize_TextBox != null) LevyMinSize_Node.InnerText = LevyMinSize_TextBox.Text;

                // Save Commander NumericUpDown values
                var CommanderWoundedChance_Node = xmlDoc.SelectSingleNode("//Option [@name='CommanderWoundedChance']");
                if (CommanderWoundedChance_Node != null && numCommanderWounded != null) CommanderWoundedChance_Node.InnerText = numCommanderWounded.Value.ToString();
                var CommanderSeverelyInjuredChance_Node = xmlDoc.SelectSingleNode("//Option [@name='CommanderSeverelyInjuredChance']");
                if (CommanderSeverelyInjuredChance_Node != null && numCommanderSeverelyInjured != null) CommanderSeverelyInjuredChance_Node.InnerText = numCommanderSeverelyInjured.Value.ToString();
                var CommanderBrutallyMauledChance_Node = xmlDoc.SelectSingleNode("//Option [@name='CommanderBrutallyMauledChance']");
                if (CommanderBrutallyMauledChance_Node != null && numCommanderBrutallyMauled != null) CommanderBrutallyMauledChance_Node.InnerText = numCommanderBrutallyMauled.Value.ToString();
                var CommanderMaimedChance_Node = xmlDoc.SelectSingleNode("//Option [@name='CommanderMaimedChance']");
                if (CommanderMaimedChance_Node != null && numCommanderMaimed != null) CommanderMaimedChance_Node.InnerText = numCommanderMaimed.Value.ToString();
                var CommanderOneLeggedChance_Node = xmlDoc.SelectSingleNode("//Option [@name='CommanderOneLeggedChance']");
                if (CommanderOneLeggedChance_Node != null && numCommanderOneLegged != null) CommanderOneLeggedChance_Node.InnerText = numCommanderOneLegged.Value.ToString();
                var CommanderOneEyedChance_Node = xmlDoc.SelectSingleNode("//Option [@name='CommanderOneEyedChance']");
                if (CommanderOneEyedChance_Node != null && numCommanderOneEyed != null) CommanderOneEyedChance_Node.InnerText = numCommanderOneEyed.Value.ToString();
                var CommanderDisfiguredChance_Node = xmlDoc.SelectSingleNode("//Option [@name='CommanderDisfiguredChance']");
                if (CommanderDisfiguredChance_Node != null && numCommanderDisfigured != null) CommanderDisfiguredChance_Node.InnerText = numCommanderDisfigured.Value.ToString();
                var CommanderSlainChance_Node = xmlDoc.SelectSingleNode("//Option [@name='CommanderSlainChance']");
                if (CommanderSlainChance_Node != null && numCommanderSlain != null) CommanderSlainChance_Node.InnerText = numCommanderSlain.Value.ToString();
                var CommanderPrisonerChance_Node = xmlDoc.SelectSingleNode("//Option [@name='CommanderPrisonerChance']");
                if (CommanderPrisonerChance_Node != null && numCommanderPrisoner != null) CommanderPrisonerChance_Node.InnerText = numCommanderPrisoner.Value.ToString();

                // Save Knight NumericUpDown values
                var KnightWoundedChance_Node = xmlDoc.SelectSingleNode("//Option [@name='KnightWoundedChance']");
                if (KnightWoundedChance_Node != null && numKnightWounded != null) KnightWoundedChance_Node.InnerText = numKnightWounded.Value.ToString();
                var KnightSeverelyInjuredChance_Node = xmlDoc.SelectSingleNode("//Option [@name='KnightSeverelyInjuredChance']");
                if (KnightSeverelyInjuredChance_Node != null && numKnightSeverelyInjured != null) KnightSeverelyInjuredChance_Node.InnerText = numKnightSeverelyInjured.Value.ToString();
                var KnightBrutallyMauledChance_Node = xmlDoc.SelectSingleNode("//Option [@name='KnightBrutallyMauledChance']");
                if (KnightBrutallyMauledChance_Node != null && numKnightBrutallyMauled != null) KnightBrutallyMauledChance_Node.InnerText = numKnightBrutallyMauled.Value.ToString();
                var KnightMaimedChance_Node = xmlDoc.SelectSingleNode("//Option [@name='KnightMaimedChance']");
                if (KnightMaimedChance_Node != null && numKnightMaimed != null) KnightMaimedChance_Node.InnerText = numKnightMaimed.Value.ToString();
                var KnightOneLeggedChance_Node = xmlDoc.SelectSingleNode("//Option [@name='KnightOneLeggedChance']");
                if (KnightOneLeggedChance_Node != null && numKnightOneLegged != null) KnightOneLeggedChance_Node.InnerText = numKnightOneLegged.Value.ToString();
                var KnightOneEyedChance_Node = xmlDoc.SelectSingleNode("//Option [@name='KnightOneEyedChance']");
                if (KnightOneEyedChance_Node != null && numKnightOneEyed != null) KnightOneEyedChance_Node.InnerText = numKnightOneEyed.Value.ToString();
                var KnightDisfiguredChance_Node = xmlDoc.SelectSingleNode("//Option [@name='KnightDisfiguredChance']");
                if (KnightDisfiguredChance_Node != null && numKnightDisfigured != null) KnightDisfiguredChance_Node.InnerText = numKnightDisfigured.Value.ToString();
                var KnightSlainChance_Node = xmlDoc.SelectSingleNode("//Option [@name='KnightSlainChance']");
                if (KnightSlainChance_Node != null && numKnightSlain != null) KnightSlainChance_Node.InnerText = numKnightSlain.Value.ToString();
                var KnightPrisonerChance_Node = xmlDoc.SelectSingleNode("//Option [@name='KnightPrisonerChance']");
                if (KnightPrisonerChance_Node != null && numKnightPrisoner != null) KnightPrisonerChance_Node.InnerText = numKnightPrisoner.Value.ToString();

                var SelectedCustomMapper_Node = xmlDoc.SelectSingleNode("//Option [@name='SelectedCustomMapper']");
                if (SelectedCustomMapper_Node != null) SelectedCustomMapper_Node.InnerText = ModOptions.SelectedCustomMapper;

                var CombineKnights_Node = xmlDoc.SelectSingleNode("//Option [@name='CombineKnights']");
                if (CombineKnights_Node != null)
                    CombineKnights_Node.InnerText = ModOptions.optionsValuesCollection["CombineKnights"];
                else
                {
                    XmlElement newOption = xmlDoc.CreateElement("Option");
                    newOption.SetAttribute("name", "CombineKnights");
                    newOption.InnerText = ModOptions.optionsValuesCollection["CombineKnights"];
                    xmlDoc.DocumentElement?.AppendChild(newOption);
                }

                var LinuxSetupCompleted_Node = xmlDoc.SelectSingleNode("//Option [@name='LinuxSetupCompleted']");
                if (LinuxSetupCompleted_Node != null && ModOptions.optionsValuesCollection.ContainsKey("LinuxSetupCompleted"))
                {
                    LinuxSetupCompleted_Node.InnerText = ModOptions.optionsValuesCollection["LinuxSetupCompleted"];
                }


                var MacSetupCompleted_Node = xmlDoc.SelectSingleNode("//Option [@name='MacSetupCompleted']");
                if (MacSetupCompleted_Node != null && ModOptions.optionsValuesCollection.ContainsKey("MacSetupCompleted"))
                {
                    MacSetupCompleted_Node.InnerText = ModOptions.optionsValuesCollection["MacSetupCompleted"];
                }
                else if (MacSetupCompleted_Node == null)
                {
                    XmlElement newOption = xmlDoc.CreateElement("Option");
                    newOption.SetAttribute("name", "MacSetupCompleted");
                    newOption.InnerText = ModOptions.optionsValuesCollection.TryGetValue("MacSetupCompleted", out var macVal) ? macVal : "False";
                    xmlDoc.DocumentElement?.AppendChild(newOption);
                }
                xmlDoc.Save(file);
                Program.Logger.Debug("Options saved to file.");

                // Post-save validation
                var validationErrors = ValidateOptionsFile(file, @".\settings\schemas\Options.xsd");
                if (validationErrors.Count > 0)
                {
                    Program.Logger.Debug("Post-save validation failed for Options.xml:");
                    foreach (var error in validationErrors)
                        Program.Logger.Debug($"  {error}");
                    MessageBox.Show(LocalizationService.GetString("OptionsValidationWarning"),
                        LocalizationService.GetString("SaveWarningTitle"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }

            }
            catch (Exception ex)
            {
                Program.Logger.Log(ex);
                MessageBox.Show(LocalizationService.GetString("ErrorSavingOptions"), LocalizationService.GetString("SaveErrorTitle"),
                                MessageBoxButtons.OK, MessageBoxIcon.Error, MessageBoxDefaultButton.Button1, MessageBoxOptions.DefaultDesktopOnly);
            }
        }

        /*##############################################
         *####              GAMES PATHS             ####
         *####--------------------------------------####
         *####          Game paths section          ####
         *##############################################
         */

        private void Rome2Btn_Click(object sender, EventArgs e)
        {
            string game_node = "TotalWarRome2";

            // Open the file explorer dialog
            OpenFileDialog openFileDialog1 = new OpenFileDialog();
            openFileDialog1.Title = LocalizationService.GetString("SelectRome2Exe");
            if (openFileDialog1.ShowDialog() == DialogResult.OK)
            {
                string Rome2_Path = openFileDialog1.FileName; // Get the selected file path
                Properties.Settings.Default.VAR_rome2_path = Rome2_Path;
                if (Rome2_Path.Contains("Rome2.exe"))
                {
                    Properties.Settings.Default.VAR_log_rome2 = Rome2_Path.Substring(0, Rome2_Path.IndexOf("Rome2.exe")) + "data\\\\BattleResults_log.txt";
                }
                ChangePathSettings(game_node, Rome2_Path);
                Properties.Settings.Default.Save();
            }

            if (!string.IsNullOrEmpty(Properties.Settings.Default.VAR_rome2_path))
            {
                AttilaModManager.SetControlReference(ModManagerRome2, "rome_2");
                AttilaModManager.ReadInstalledModsAndPopulateModManager("rome_2");
            }

            Status_Refresh();
        }

        private void Rome2Btn_MouseHover(object sender, EventArgs e)
        {
            ToolTip_Attila.ToolTipTitle = client.LocalizationService.GetString("Rome2Path");
            ToolTip_Attila.SetToolTip(Rome2Btn, Properties.Settings.Default.VAR_rome2_path);
        }

        private void AttilaBtn_MouseHover(object sender, EventArgs e)
        {
            SetAttilaPathTooltip();
        }

        /// <summary>
        /// Attila tooltip: the title reflects the detected edition (standard vs Enhanced
        /// Edition) and the body shows the configured path plus a hint that both
        /// executables are accepted.
        /// </summary>
        private void SetAttilaPathTooltip()
        {
            string path = Properties.Settings.Default.VAR_attila_path;
            bool isEE = path.IndexOf("ATTILA_EE.exe", StringComparison.OrdinalIgnoreCase) >= 0;
            ToolTip_Attila.ToolTipTitle = client.LocalizationService.GetString(isEE ? "AttilaEEPath" : "AttilaPath");
            string hint = client.LocalizationService.GetString("Options_TooltipAttilaPath");
            ToolTip_Attila.SetToolTip(AttilaBtn, string.IsNullOrEmpty(path) ? hint : $"{path}\n{hint}");
        }

        private void ck3Btn_MouseHover(object sender, EventArgs e)
        {
            var tooltip = ToolTip_Attila;
            if (tooltip != null)
            {
                tooltip.ToolTipTitle = client.LocalizationService.GetString("CK3Path");
                tooltip.SetToolTip(ck3Btn, Properties.Settings.Default.VAR_ck3_path);
            }
        }

        private void Status_Refresh()
        {
            //Path Status
            //Ck3
            if (Properties.Settings.Default.VAR_ck3_path.Contains("ck3.exe"))
            {
                Status_Ck3_Icon.BackgroundImage = CrusaderWars.Properties.Resources.correct;
            }
            else
            {
                Status_Ck3_Icon.BackgroundImage = CrusaderWars.Properties.Resources.warning__1_;
            }

            //Attila
            if (Properties.Settings.Default.VAR_attila_path.Contains("Attila.exe", StringComparison.OrdinalIgnoreCase) ||
                Properties.Settings.Default.VAR_attila_path.Contains("ATTILA_EE.exe", StringComparison.OrdinalIgnoreCase))
            {
                Status_Attila_Icon.BackgroundImage = CrusaderWars.Properties.Resources.correct;
            }
            else
            {
                Status_Attila_Icon.BackgroundImage = CrusaderWars.Properties.Resources.warning__1_;
            }
            //Rome2
            if (Properties.Settings.Default.VAR_rome2_path.Contains("Rome2.exe"))
            {
                Status_Rome2_Icon.BackgroundImage = CrusaderWars.Properties.Resources.correct;
            }
            else
            {
                Status_Rome2_Icon.BackgroundImage = CrusaderWars.Properties.Resources.warning__1_;
            }

        }


        private void ck3Btn_Click(object sender, EventArgs e)
        {
            string game_node = "CrusaderKings";

            // Open the file explorer dialog
            OpenFileDialog openFileDialog1 = new OpenFileDialog();
            openFileDialog1.Title = LocalizationService.GetString("SelectCK3Exe");
            if (openFileDialog1.ShowDialog() == DialogResult.OK)
            {

                CK3_Path = openFileDialog1.FileName; // Get the selected file path
                Properties.Settings.Default.VAR_ck3_path = CK3_Path;
                ChangePathSettings(game_node, CK3_Path);
                Properties.Settings.Default.Save();
            }

            Status_Refresh();

        }

        private void AttilaBtn_Click(object sender, EventArgs e)
        {
            string game_node = "TotalWarAttila";

            // Open the file explorer dialog
            OpenFileDialog openFileDialog1 = new OpenFileDialog();
            openFileDialog1.Title = LocalizationService.GetString("SelectAttilaExe");
            if (openFileDialog1.ShowDialog() == DialogResult.OK)
            {

                Attila_Path = openFileDialog1.FileName; // Get the selected file path
                Properties.Settings.Default.VAR_attila_path = Attila_Path;
                if (Attila_Path.Contains("ATTILA_EE.exe", StringComparison.OrdinalIgnoreCase))
                {
                    Properties.Settings.Default.VAR_log_attila = Attila_Path.Substring(0, Attila_Path.IndexOf("ATTILA_EE.exe", StringComparison.OrdinalIgnoreCase)) + "data\\BattleResults_log.txt";
                }
                else if (Attila_Path.Contains("Attila.exe", StringComparison.OrdinalIgnoreCase))
                {
                    Properties.Settings.Default.VAR_log_attila = Attila_Path.Substring(0, Attila_Path.IndexOf("Attila.exe")) + "data\\BattleResults_log.txt";
                }
                ChangePathSettings(game_node, Attila_Path);
                Properties.Settings.Default.Save();
            }

            if (!string.IsNullOrEmpty(Properties.Settings.Default.VAR_attila_path))
            {
                AttilaModManager.SetControlReference(ModManager);
                AttilaModManager.ReadInstalledModsAndPopulateModManager();
            }

            if (!string.IsNullOrEmpty(Properties.Settings.Default.VAR_rome2_path))
            {
                AttilaModManager.SetControlReference(ModManagerRome2, "rome_2");
                AttilaModManager.ReadInstalledModsAndPopulateModManager("rome_2");
            }

            Status_Refresh();

        }

        private void ChangePathSettings(string game, string new_path)
        {
            Program.Logger.Debug($"Attempting to change path setting for {game} to {new_path}");
            try
            {
                string file = @".\settings\Paths.xml";
                XmlDocument xmlDoc = new XmlDocument();

                // Ensure the file exists, if not, create a basic structure
                if (!File.Exists(file))
                {
                    Program.Logger.Debug("Paths.xml not found, creating default structure.");
                    XmlElement rootElement = xmlDoc.CreateElement("Paths");
                    xmlDoc.AppendChild(rootElement);

                    XmlElement attilaElement = xmlDoc.CreateElement("TotalWarAttila");
                    attilaElement.SetAttribute("path", "");
                    rootElement.AppendChild(attilaElement);

                    XmlElement ck3Element = xmlDoc.CreateElement("CrusaderKings");
                    ck3Element.SetAttribute("path", "");
                    rootElement.AppendChild(ck3Element);

                    xmlDoc.Save(file);
                }
                else
                {
                    xmlDoc.Load(file);
                }

                XmlNode? root = xmlDoc.DocumentElement;
                if (root == null)
                {
                    Program.Logger.Debug("Paths.xml has no root element, recreating.");
                    root = xmlDoc.CreateElement("Paths");
                    xmlDoc.AppendChild(root);
                }

                XmlNode? node = root.SelectSingleNode(game);
                if (node == null)
                {
                    Program.Logger.Debug($"Node '{game}' not found in Paths.xml, creating.");
                    node = xmlDoc.CreateElement(game);
                    root.AppendChild(node);
                }

                XmlAttribute? pathAttribute = node.Attributes?["path"];
                if (pathAttribute == null)
                {
                    Program.Logger.Debug($"'path' attribute not found for node '{game}', creating.");
                    pathAttribute = xmlDoc.CreateAttribute("path");
                    node.Attributes?.Append(pathAttribute);
                }

                pathAttribute.Value = new_path;
                xmlDoc.Save(file);
                Program.Logger.Debug($"Path setting for {game} updated successfully.");
                RefreshPlaythroughTabs();
            }
            catch (Exception ex)
            {
                Program.Logger.Log(ex);
                MessageBox.Show($"Error setting game path for {game}: {ex.Message}", "Crusader Conflicts: Data Error",
                                MessageBoxButtons.OK, MessageBoxIcon.Error, MessageBoxDefaultButton.Button1, MessageBoxOptions.DefaultDesktopOnly);
                Application.Exit();
            }
        }

        /*
         * To read after each update, so that the user
         * doesnt need to always set the game paths
         *
         */
        public static void ReadGamePaths()
        {
            Program.Logger.Debug("Reading game paths from Paths.xml...");
            try
            {
                string file = PathsFilePath;
                XmlDocument xmlDoc = new XmlDocument();
                bool fileModified = false;

                if (!File.Exists(file))
                {
                    Program.Logger.Debug("Paths.xml not found. Creating default.");
                    CreateDefaultPathsFile();
                }
                else
                {
                    // Self-heal: insert a missing <TotalWarRome2> element before XSD
                    // validation so legacy files keep their existing settings instead of
                    // triggering the reset-to-default prompt. Malformed XML defers to validation.
                    try
                    {
                        var healDoc = new XmlDocument();
                        healDoc.Load(file);
                        if (healDoc.DocumentElement is { Name: "Paths" } healRoot &&
                            healRoot.SelectSingleNode("TotalWarRome2") == null)
                        {
                            var rome2 = healDoc.CreateElement("TotalWarRome2");
                            rome2.SetAttribute("path", string.Empty);
                            healRoot.AppendChild(rome2);
                            healDoc.Save(file);
                            Program.Logger.Debug("Paths.xml self-heal: added missing <TotalWarRome2 path=\"\" /> element.");
                        }
                    }
                    catch (XmlException) { /* malformed XML: defer to validation + reset prompt */ }
                    catch (IOException) { /* locked file: defer to validation */ }

                    var validationErrors = XmlValidator.Validate(file, PathsXsdPath);
                    if (validationErrors.Count > 0)
                    {
                        if (_isRetryingPathsLoad)
                        {
                            MessageBox.Show(client.LocalizationService.GetString("DefaultPathsFileInvalid"), client.LocalizationService.GetString("FatalErrorTitle"), MessageBoxButtons.OK, MessageBoxIcon.Error);
                            Application.Exit();
                            return;
                        }

                        bool reset = ValidationHelper.HandleValidationFailure(file, "Paths.xml", validationErrors, CreateDefaultPathsFile);
                        if (reset)
                        {
                            _isRetryingPathsLoad = true;
                            ReadGamePaths(); // Re-run to load the new default file
                        }
                        return; // Exit the current execution path
                    }
                }
                xmlDoc.Load(file);

                XmlNode? root = xmlDoc.DocumentElement;
                if (root == null)
                {
                    Program.Logger.Debug("Paths.xml has no root element. Recreating root.");
                    root = xmlDoc.CreateElement("Paths");
                    xmlDoc.AppendChild(root);
                    fileModified = true;
                }

                // 2. Handle missing TotalWarAttila node or path attribute
                XmlNode? attila_node = root.SelectSingleNode("TotalWarAttila");
                if (attila_node == null)
                {
                    Program.Logger.Debug("TotalWarAttila node not found. Creating.");
                    attila_node = xmlDoc.CreateElement("TotalWarAttila");
                    root.AppendChild(attila_node);
                    fileModified = true;
                }
                if (attila_node.Attributes?["path"] == null)
                {
                    Program.Logger.Debug("'path' attribute not found for TotalWarAttila. Creating.");
                    ((XmlElement)attila_node).SetAttribute("path", "");
                    fileModified = true;
                }

                // 3. Handle missing CrusaderKings node or path attribute
                XmlNode? ck3_node = root.SelectSingleNode("CrusaderKings");
                if (ck3_node == null)
                {
                    Program.Logger.Debug("CrusaderKings node not found. Creating.");
                    ck3_node = xmlDoc.CreateElement("CrusaderKings");
                    root.AppendChild(ck3_node);
                    fileModified = true;
                }
                if (ck3_node.Attributes?["path"] == null)
                {
                    Program.Logger.Debug("'path' attribute not found for CrusaderKings. Creating.");
                    ((XmlElement)ck3_node).SetAttribute("path", "");
                    fileModified = true;
                }

                XmlNode? rome2_node = root.SelectSingleNode("TotalWarRome2");

                if (rome2_node == null)
                {
                    Program.Logger.Debug("TotalWarRome2 node not found. Creating.");
                    rome2_node = xmlDoc.CreateElement("TotalWarRome2");
                    root.AppendChild(rome2_node);
                    fileModified = true;
                }
                if (rome2_node.Attributes?["path"] == null)
                {
                    Program.Logger.Debug("'path' attribute not found for TotalWarRome2. Creating.");
                    ((XmlElement)rome2_node).SetAttribute("path", "");
                    fileModified = true;
                }

                // Save if any modifications were made to the XML structure
                if (fileModified)
                {
                    xmlDoc.Save(file);
                    Program.Logger.Debug("Paths.xml created or repaired with default structure.");
                }

                // 4. Load values into application settings
                Properties.Settings.Default.VAR_attila_path = attila_node.Attributes?["path"]?.Value ?? string.Empty;
                Properties.Settings.Default.VAR_ck3_path = ck3_node.Attributes?["path"]?.Value ?? string.Empty;
                Properties.Settings.Default.VAR_rome2_path = rome2_node.Attributes?["path"]?.Value ?? string.Empty;
                Properties.Settings.Default.Save();
                Program.Logger.Debug("Game paths loaded successfully.");
            }
            catch (Exception ex)
            {
                Program.Logger.Log(ex);
                MessageBox.Show($"Error reading or creating game paths file (Paths.xml): {ex.Message}", "Crusader Conflicts: Data Error",
                                MessageBoxButtons.OK, MessageBoxIcon.Error, MessageBoxDefaultButton.Button1, MessageBoxOptions.DefaultDesktopOnly);
                Application.Exit();
            }
        }

        public static void SetArmiesControl(ModOptions.ArmiesSetup value)
        {
            Program.Logger.Debug($"Setting 'Armies Control' to {value}.");
            string valueString = "";
            switch (value)
            {
                case ModOptions.ArmiesSetup.All_Controled:
                    valueString = "All Controled";
                    break;
                case ModOptions.ArmiesSetup.Friendly_Only:
                    valueString = "Friendly Only";
                    break;
                case ModOptions.ArmiesSetup.All_Separate:
                    valueString = "All Separate";
                    break;
            }

            try
            {
                string file = @".\settings\Options.xml";
                XmlDocument xmlDoc = new XmlDocument();
                xmlDoc.Load(file);

                var separateArmiesNode = xmlDoc.SelectSingleNode("//Option [@name='SeparateArmies']");
                if (separateArmiesNode != null)
                {
                    separateArmiesNode.InnerText = valueString;
                    xmlDoc.Save(file);
                    Program.Logger.Debug("'SeparateArmies' option updated in Options.xml.");

                    ModOptions.optionsValuesCollection["SeparateArmies"] = valueString;
                    Program.Logger.Debug("In-memory options collections updated.");
                }
            }
            catch (Exception ex)
            {
                Program.Logger.Debug($"Error in SetArmiesControl: {ex.Message}");
            }
        }


        /*##############################################
         *####         OPTIONS FORM MOVEMENT        ####
         *####--------------------------------------####
         *####--------------------------------------####
         *##############################################
         */


        Point mouseOffset;
        private void Options_MouseDown(object sender, MouseEventArgs e)
        {
            mouseOffset = new Point(-e.X, -e.Y);
        }

        private void Options_MouseMove(object sender, MouseEventArgs e)
        {
            // Move the form when the left mouse button is down
            if (e.Button == MouseButtons.Left)
            {
                Point mousePos = Control.MousePosition;
                mousePos.Offset(mouseOffset.X, mouseOffset.Y);
                Location = mousePos;
            }
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= 0x02000000;
                return cp;
            }
        }





        /*##############################################
         *####              MOD MANAGER             ####
         *####--------------------------------------####
         *####         Mod Manager Section          ####
         *##############################################
         */

        // Both grids (ModManager and ModManagerRome2) share these handlers; the sender
        // tells us which game's mod list to update.
        private static string GameTypeForGrid(DataGridView? grid) =>
            grid != null && grid.Name == "ModManagerRome2" ? "rome_2" : "attila";

        private void ModManager_CellValueChanged(object sender, DataGridViewCellEventArgs e)
        {
            var grid = sender as DataGridView;
            if (grid == null) return;
            if (e.ColumnIndex == grid.Columns[0].Index && e.RowIndex != -1)
            {
                AttilaModManager.ChangeEnabledState(grid.Rows[e.RowIndex], GameTypeForGrid(grid));
            }
        }
        private void ModManager_CellMouseUp(object sender, DataGridViewCellMouseEventArgs e)
        {
            // End of edition on each click on column of checkbox
            var grid = sender as DataGridView;
            if (grid != null && e.ColumnIndex == grid.Columns[0].Index && e.RowIndex != -1)
            {
                grid.EndEdit();
            }
        }

        private void ModManager_CellMouseDoubleClick(object sender, DataGridViewCellMouseEventArgs e)
        {
            // End of edition on each click on column of checkbox
            var grid = sender as DataGridView;
            if (grid != null && e.ColumnIndex == grid.Columns[0].Index && e.RowIndex != -1)
            {
                grid.EndEdit();
            }
        }

        /// <summary>
        /// Owner-draws the Mod Manager tab headers to match the dark theme: dark
        /// background, white Paradox King Script text, active brown highlight.
        /// </summary>

        private void ModManagerTabControl_DrawItem(object sender, DrawItemEventArgs e)
        {
            if (e.Index < 0 || e.Index >= ModManagerTabControl.TabPages.Count) return;

            bool selected = (e.State & DrawItemState.Selected) == DrawItemState.Selected;
            Color backColor = selected ? System.Drawing.Color.FromArgb(128, 53, 0) : System.Drawing.Color.FromArgb(37, 37, 37);
            Color foreColor = selected ? System.Drawing.Color.White : System.Drawing.Color.FromArgb(200, 200, 200);

            using (var brush = new SolidBrush(backColor))
            {
                e.Graphics.FillRectangle(brush, e.Bounds);
            }
            TextRenderer.DrawText(e.Graphics, ModManagerTabControl.TabPages[e.Index].Text,
                new Font("Paradox King Script", 9.75F), e.Bounds, foreColor,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }

        /// <summary>
        /// Forces a full repaint of both mod grids when the user switches tabs. Without
        /// this, fragments of the previously shown page (including its mod images) can
        /// remain visible on the newly selected page — a classic stale-paint artifact of
        /// the WinForms TabControl with owner-drawn headers.
        /// </summary>
        private void ModManagerTabControl_SelectedIndexChanged(object? sender, EventArgs e)
        {
            ModManager?.Invalidate();
            ModManagerRome2?.Invalidate();
        }

        private void toggleModManagerButton_Click(object sender, EventArgs e)
        {
            this.SuspendLayout();
            var originalAnchor = this.TableLayoutModManager.Anchor;
            this.TableLayoutModManager.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;

            // Measure the TabControl (the control actually shown/hidden), not panel1:
            // panel1 is nested inside tabPageAttila, so its height collapses when hidden.
            int panelHeight = ModManagerTabControl.Height;
            _isModManagerExpanded = !_isModManagerExpanded;
            ModManagerTabControl.Visible = _isModManagerExpanded;

            if (_isModManagerExpanded)
            {
                // Expanding
                this.Height += panelHeight;
                this.TableLayoutModManager.Height += panelHeight;
                toggleModManagerButton.Text = ModManagerToggleLabel();
                ToolTip_Options.SetToolTip(toggleModManagerButton, client.LocalizationService.GetString("TooltipCollapseModManager"));
            }
            else
            {
                // Collapsing
                this.Height -= panelHeight;
                this.TableLayoutModManager.Height -= panelHeight;
                toggleModManagerButton.Text = ModManagerToggleLabel();
                ToolTip_Options.SetToolTip(toggleModManagerButton, client.LocalizationService.GetString("TooltipExpandModManager"));
            }

            this.TableLayoutModManager.Anchor = originalAnchor;
            this.ResumeLayout(true);
            // Expanding the Mod Manager grows this.Height and could push the window past the
            // screen again; the cap clamps it and AutoScroll provides the scrollbar instead.
            CapFormSizeToWorkingArea();
            // Content height changed (Mod Manager expanded/collapsed); refresh the
            // explicit scroll range so the scrollbar tracks the new content bounds.
            UpdateScrollHostScrollRange();
        }


        /*##############################################
         *####             UNIT MAPPERS             ####
         *####--------------------------------------####
         *####         Unit Mappers Section         ####
         *##############################################
         */

        // Dynamic playthrough tabs, built from mapper folders in ReadUnitMappersOptions().
        // Ordered: CK3/DefaultCK3 first, then dynamic playthroughs by StartYear, then Custom last.
        private readonly List<UC_UnitMapper> _playthroughTabs = new List<UC_UnitMapper>();
        // Tab strip buttons, one per entry in _playthroughTabs (same order).
        private readonly List<Button> _playthroughTabButtons = new List<Button>();

        // Backward-compatible accessors for the legacy named tabs. These return null when the
        // tab was not generated (e.g. a mapper folder is missing), so callers must null-check.
        private UC_UnitMapper? CrusaderKings_Tab => GetTabByTag("DefaultCK3");
        private UC_UnitMapper? TheFallenEagle_Tab => GetTabByTag("TheFallenEagle");
        private UC_UnitMapper? RealmsInExile_Tab => GetTabByTag("RealmsInExile");
        private UC_UnitMapper? AGOT_Tab => GetTabByTag("AGOT");
        private UC_UnitMapper? BookmarksPlus_Tab => GetTabByTag("BookmarksPlus");
        private UC_UnitMapper? Custom_Tab => GetTabByTag("Custom");

        private UC_UnitMapper? GetTabByTag(string tag)
        {
            return _playthroughTabs.FirstOrDefault(t => t != null && t.GetPlaythroughTag().Equals(tag, StringComparison.OrdinalIgnoreCase));
        }

        private void Btn_CK3Tab_Click(object sender, EventArgs e)
        {
            if (UMpanel.Controls.Count > 0 && UMpanel.Controls[0] != CrusaderKings_Tab)
                ChangeUnitMappersTab(CrusaderKings_Tab);
        }

        private void Btn_TFETab_Click(object sender, EventArgs e)
        {
            if (UMpanel.Controls.Count > 0 && UMpanel.Controls[0] != TheFallenEagle_Tab)
                ChangeUnitMappersTab(TheFallenEagle_Tab);
        }

        private void Btn_LOTRTab_Click(object sender, EventArgs e)
        {
            if (UMpanel.Controls.Count > 0 && UMpanel.Controls[0] != RealmsInExile_Tab)
                ChangeUnitMappersTab(RealmsInExile_Tab);
        }
        private void Btn_BookmarksPlusTab_Click(object sender, EventArgs e)
        {
            if (UMpanel.Controls.Count > 0 && UMpanel.Controls[0] != BookmarksPlus_Tab)
                ChangeUnitMappersTab(BookmarksPlus_Tab);
        }

        private void Btn_CustomTab_Click(object sender, EventArgs e)
        {
            if (UMpanel.Controls.Count > 0 && UMpanel.Controls[0] != Custom_Tab)
                ChangeUnitMappersTab(Custom_Tab);
        }
        private void Btn_AGOTTab_Click(object sender, EventArgs e)
        {
            if (UMpanel.Controls.Count > 0 && UMpanel.Controls[0] != AGOT_Tab)
                ChangeUnitMappersTab(AGOT_Tab);
        }



        void ChangeUnitMappersTab(Control control)
        {
            if (control == null) return; // Guard: a playthrough tag may be absent from the mappers
            UMpanel.Controls.Clear();
            UMpanel.Controls.Add(control);
            // Fill the panel: the playthrough window (and its yellow selection border) now
            // spans the full width, aligning its left edge with the 'Playthroughs' label above.
            control.Dock = DockStyle.Fill;
            control.BringToFront();

            // Define colors
            Color inactiveColor = System.Drawing.Color.FromArgb(140, 87, 63);
            Color activeColor = System.Drawing.Color.FromArgb(128, 53, 0);

            // Reset all tab buttons (designer + dynamically created)
            foreach (var btn in _playthroughTabButtons)
            {
                if (btn == null) continue;
                btn.BackgroundImage = null;
                btn.BackColor = inactiveColor;
                btn.FlatAppearance.BorderColor = System.Drawing.Color.Black;
                btn.FlatAppearance.BorderSize = 1;
            }



            // Highlight active button
            // The button paired with the selected tab (same index in both lists)
            int activeIdx = _playthroughTabs.IndexOf(control as UC_UnitMapper);
            Button? activeButton = (activeIdx >= 0 && activeIdx < _playthroughTabButtons.Count)
                ? _playthroughTabButtons[activeIdx]
                : null;

            if (activeButton != null)
            {
                activeButton.BackColor = activeColor;
                activeButton.FlatAppearance.BorderSize = 2;
            }
        }

        // NEW HELPER METHOD: GetOrCreateUnitMapperOption
        private string GetOrCreateUnitMapperOption(XmlDocument doc, string mapperName)
        {
            XmlNode? node = doc.SelectSingleNode($"//UnitMappers[@name='{mapperName}']");
            if (node != null)
            {
                return node.InnerText;
            }
            else
            {
                Program.Logger.Debug($"Unit mapper '{mapperName}' not found in UnitMappers.xml. Creating with default value 'False'.");
                XmlElement newMapper = doc.CreateElement("UnitMappers");
                newMapper.SetAttribute("name", mapperName);
                newMapper.InnerText = "False";
                doc.DocumentElement?.AppendChild(newMapper);
                _unitMappersXmlChanged = true; // Mark the document as changed
                return "False";
            }
        }

        private Bitmap LoadCustomPlaythroughImage()
        {
            string imagePath = @"Resources\playthrough_custom.png";
            if (File.Exists(imagePath))
            {
                try
                {
                    return new Bitmap(imagePath);
                }
                catch (Exception ex)
                {
                    Program.Logger.Log(ex);
                    return Properties.Resources._default;
                }
            }
            else
            {
                Program.Logger.Debug($"Custom playthrough image not found at {imagePath}. Using default image.");
                return Properties.Resources._default;
            }
        }

        private void ReadUnitMappersOptions()
        {
            string file = UnitMappersFilePath;
            XmlDocument xmlDoc = new XmlDocument();

            if (!File.Exists(file))
            {
                CreateDefaultUnitMappersFile();
            }
            else
            {
                var validationErrors = XmlValidator.Validate(file, UnitMappersXsdPath);
                if (validationErrors.Count > 0)
                {
                    if (_isRetryingUnitMappersLoad)
                    {
                        MessageBox.Show(
                            "The default UnitMappers.xml file is also invalid. The application will now exit.",
                            "Fatal Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                        Application.Exit();
                        return;
                    }

                    bool reset = ValidationHelper.HandleValidationFailure(file, "UnitMappers.xml", validationErrors,
                        CreateDefaultUnitMappersFile);
                    if (reset)
                    {
                        _isRetryingUnitMappersLoad = true;
                        ReadUnitMappersOptions(); // Re-run to load the new default file
                    }

                    return; // Exit the current execution path
                }

                xmlDoc.Load(file);
                _unitMappersXmlChanged = false;

                // Build the dynamic tab list from mapper folders: CK3/DefaultCK3 first,
                // then playthroughs chronologically by StartYear, then Custom last.
                // Falls back to the hardcoded legacy tabs when no mapper data is complete.
                BuildPlaythroughTabs(xmlDoc);

                if (_unitMappersXmlChanged)
                {
                    xmlDoc.Save(file);
                    Program.Logger.Debug("UnitMappers.xml updated with new entries.");
                }

                var activePlaythrough = GetActivePlaythrough();
                if (activePlaythrough != null)
                {
                    ChangeUnitMappersTab(activePlaythrough);
                }
                else
                {
                    var firstTab = _playthroughTabs.FirstOrDefault();
                    if (firstTab != null) ChangeUnitMappersTab(firstTab);
                }

                CheckPlaythroughSelection();
            }
        }


        // Hardcoded fallback steam-collection links per legacy playthrough tag (Mods.xml has
        // no collection-link attribute; used for both dynamic and fallback tabs).
        private static readonly Dictionary<string, string> LegacyPlaythroughLinks = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["DefaultCK3"] = "https://crusader-conflicts-website.vercel.app/playthroughs/medieval-eras#mod-requirements",
            ["TheFallenEagle"] = "https://crusader-conflicts-website.vercel.app/playthroughs/late-roman-era#mod-requirements",
            ["RealmsInExile"] = "https://crusader-conflicts-website.vercel.app/playthroughs/realms-in-exile#mod-requirements",
            ["AGOT"] = "https://crusader-conflicts-website.vercel.app/playthroughs/agot#mod-requirements",
            ["BookmarksPlus"] = "https://crusader-conflicts-website.vercel.app/playthroughs/bookmarks-plus",
            ["Custom"] = "https://crusader-conflicts-website.vercel.app/playthroughs/custom-playthrough",
        };

        private UC_UnitMapper CreatePlaythroughTab(PlaythroughInfo info, bool state)
        {
            string tag = info.Tag;
            string gameType = games.GameServiceFactory.ResolveGameTypeFromPlaythrough(tag);
            var mods = UnitMappers_BETA.GetUnitMappersModsCollectionFromTag(tag, gameType);
            string link = LegacyPlaythroughLinks.TryGetValue(tag, out var l) ? l : LegacyPlaythroughLinks["Custom"];
            Bitmap image = tag == "Custom"
                ? UnitMappers_BETA.LoadPlaythroughThumbnail("Custom", LoadCustomPlaythroughImage())
                : UnitMappers_BETA.LoadPlaythroughThumbnail(tag);
            var tab = new UC_UnitMapper(image, link,
                mods.requiredMods.Select(m => (m.FileName, m.Sha256, m.ScreenName, m.Url)).ToList(),
                state, tag, mods.submods.GroupBy(s => s.Tag).Select(g => g.First()).ToList(), gameType);
            if (tag == "TheFallenEagle") tab.SetSteamLinkButtonTooltip("Now requires TW:Attila mod 'Age of Justinian 555 2.0'.");
            return tab;
        }

        private Button? GetDesignerTabButton(string tag)
        {
            return tag switch
            {
                "DefaultCK3" => Btn_CK3Tab,
                "TheFallenEagle" => Btn_TFETab,
                "RealmsInExile" => Btn_LOTRTab,
                "AGOT" => Btn_AGOTTab,
                "BookmarksPlus" => Btn_BookmarksPlusTab,
                "Custom" => Btn_CustomTab,
                _ => null,
            };
        }

        /// <summary>True when the playthrough has mapper folders only under the Attila
        /// subdirectory (no Rome 2 mapper), so it cannot run without a configured Attila path.</summary>
        private static bool IsAttilaOnlyPlaythrough(string tag)
        {
            string tagToFind = tag.Equals("Custom", StringComparison.OrdinalIgnoreCase)
                ? ModOptions.GetSelectedCustomMapper()
                : tag;
            if (string.IsNullOrEmpty(tagToFind)) return false;
            return HasMapperFolderForTag("attila", tagToFind) && !HasMapperFolderForTag("rome_2", tagToFind);
        }

        /// <summary>True when the playthrough has mapper folders only under the Rome 2
        /// subdirectory (no Attila mapper), so it cannot run without a configured Rome 2 path.</summary>
        private static bool IsRome2OnlyPlaythrough(string tag)
        {
            string tagToFind = tag.Equals("Custom", StringComparison.OrdinalIgnoreCase)
                ? ModOptions.GetSelectedCustomMapper()
                : tag;
            if (string.IsNullOrEmpty(tagToFind)) return false;
            return HasMapperFolderForTag("rome_2", tagToFind) && !HasMapperFolderForTag("attila", tagToFind);
        }


        /// <summary>True when the playthrough has mapper folders in BOTH game subdirectories
        /// (attila and rome_2), so it can run on either game but needs at least one path configured.</summary>
        private static bool HasMappersForBothGames(string tag)
        {
            string tagToFind = tag.Equals("Custom", StringComparison.OrdinalIgnoreCase)
                ? ModOptions.GetSelectedCustomMapper()
                : tag;
            if (string.IsNullOrEmpty(tagToFind)) return false;
            return HasMapperFolderForTag("attila", tagToFind) && HasMapperFolderForTag("rome_2", tagToFind);
        }
        private static bool HasMapperFolderForTag(string game, string tagToFind)
        {
            foreach (var dir in UnitMappers_BETA.GetMapperDirectories(game))
            {
                string tagFile = Path.Combine(dir, "tag.txt");
                if (File.Exists(tagFile) &&
                    File.ReadAllText(tagFile).Trim().Equals(tagToFind, StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }

        private void DynamicTabButton_Click(object? sender, EventArgs e)
        {
            if (sender is Button b && b.Tag is string tag)
            {
                var tab = GetTabByTag(tag);
                if (tab != null && UMpanel.Controls.Count > 0 && UMpanel.Controls[0] != tab)
                    ChangeUnitMappersTab(tab);
            }
        }

        /// <summary>
        /// Builds _playthroughTabs from mapper folders (ordered: DefaultCK3 first, then by
        /// StartYear, Custom last). When no discovered playthrough has complete data, falls
        /// back to the six legacy hardcoded tabs so the UI is never empty.
        /// </summary>
        private void BuildPlaythroughTabs(XmlDocument xmlDoc)
        {
            _playthroughTabs.Clear();
            _playthroughTabButtons.Clear();

            var infos = UnitMappers_BETA.GetAllPlaythroughInfos();
            var usable = infos.Where(i => !string.IsNullOrEmpty(i.Tag)).ToList();

            List<(string tag, PlaythroughInfo? info)> entries;
            if (usable.Any())
            {
                entries = usable
                    .OrderBy(i => i.Tag.Equals("DefaultCK3", StringComparison.OrdinalIgnoreCase) ? 0 : 1)
                    // "DEFAULT"/non-numeric StartYear is clamped to 0 by ReadPlaythroughInfoFromFolder;
                    // sort those to the end (just before Custom) instead of ahead of dated playthroughs.
                    .ThenBy(i => i.StartYear == 0 ? 1 : 0)
                    .ThenBy(i => i.StartYear)
                    .ThenBy(i => i.Tag, StringComparer.OrdinalIgnoreCase)
                    .Select(i => (i.Tag, (PlaythroughInfo?)i))
                    .ToList();
                entries.Add(("Custom", null)); // Custom tab is always last
            }
            else
            {
                // Step 6 fallback: legacy hardcoded tabs in their original order.
                Program.Logger.Debug("No complete dynamic playthrough data found; using hardcoded fallback tabs.");
                entries = new List<(string, PlaythroughInfo?)>
                {
                    ("DefaultCK3", null), ("TheFallenEagle", null), ("RealmsInExile", null),
                    ("AGOT", null), ("BookmarksPlus", null), ("Custom", null),
                };
            }

            // A playthrough that only has Attila mappers cannot run when the Attila path is
            // unconfigured. Disable those tabs (Custom is always allowed) so the user cannot
            // select an unplayable playthrough.
            bool attilaConfigured = !string.IsNullOrEmpty(Properties.Settings.Default.VAR_attila_path);
            bool rome2Configured = !string.IsNullOrEmpty(Properties.Settings.Default.VAR_rome2_path);

            foreach (var (tag, info) in entries)
            {
                string stateStr = GetOrCreateUnitMapperOption(xmlDoc, tag); // ensures the XML node exists for persistence
                bool state = stateStr == "True";

                bool disabled = !tag.Equals("Custom", StringComparison.OrdinalIgnoreCase)
                    && ((!attilaConfigured && IsAttilaOnlyPlaythrough(tag))
                        || (!rome2Configured && IsRome2OnlyPlaythrough(tag))
                        || ((!attilaConfigured && !rome2Configured) && HasMappersForBothGames(tag)));
                if (disabled)
                {
                    // Force the playthrough off and persist that so it is not restored on next load.
                    state = false;
                    var node = xmlDoc.SelectSingleNode("//UnitMappers [@name='" + tag + "']");
                    if (node != null) node.InnerText = "False";
                }

                var tab = CreatePlaythroughTab(info ?? new PlaythroughInfo { Tag = tag }, state);
                tab.ToggleClicked += PlaythroughToggle_Clicked;
                if (disabled)
                {
                    bool needsAttila = !attilaConfigured && IsAttilaOnlyPlaythrough(tag);
                    bool needsEitherGame = !attilaConfigured && !rome2Configured && HasMappersForBothGames(tag);
                    string disabledReason;
                    if (needsEitherGame)
                        disabledReason = "This playthrough requires Total War: Attila or Total War: Rome 2. Set at least one game path in Mod Settings to enable it. (requires Total War: Attila or Rome 2)";
                    else if (needsAttila)
                        disabledReason = "This playthrough requires Total War: Attila. Set the Attila path in Mod Settings to enable it. (requires Total War: Attila)";
                    else
                        disabledReason = "This playthrough requires Total War: Rome 2. Set the Rome 2 path in Mod Settings to enable it. (requires Total War: Rome 2)";
                    tab.SetPlaythroughEnabled(false, disabledReason);
                }
                _playthroughTabs.Add(tab);

                // Reuse the designer button for legacy tags; create one for dynamic playthroughs.
                var btn = GetDesignerTabButton(tag);
                if (btn == null)
                {
                    string label = !string.IsNullOrEmpty(info?.ScreenNameShort) ? info!.ScreenNameShort! : tag;
                    btn = new Button
                    {
                        AutoSize = true,
                        BackColor = System.Drawing.Color.LightGray,
                        FlatStyle = FlatStyle.Flat,
                        Font = new Font("Paradox King Script", 9.749999F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point, 0),
                        ForeColor = System.Drawing.Color.White,
                        Text = label,
                        Cursor = Cursors.Hand,
                        Tag = tag,
                    };
                    btn.FlatAppearance.BorderColor = System.Drawing.Color.Black;
                    btn.Click += DynamicTabButton_Click;
                    flowLayoutPanel2.Controls.Add(btn);
                }
                _playthroughTabButtons.Add(btn);
                if (disabled)
                {
                    btn.Enabled = false;
                    btn.ForeColor = System.Drawing.Color.Gray;
                }
                else
                {
                    // Re-enable designer buttons that were disabled in a previous pass
                    // (e.g. before a game path was set) so they recover immediately on refresh.
                    btn.Enabled = true;
                    btn.ForeColor = System.Drawing.Color.White;
                    tab.SetPlaythroughEnabled(true);
                }

            }
            // Reorder FlowLayoutPanel controls to match the sorted button order
            flowLayoutPanel2.SuspendLayout();
            flowLayoutPanel2.Controls.Clear();
            foreach (var btn in _playthroughTabButtons)
                flowLayoutPanel2.Controls.Add(btn);
            flowLayoutPanel2.ResumeLayout();

            // Each tab needs references to all the others (mutual exclusion on toggle).
            foreach (var tab in _playthroughTabs)
                tab.SetOtherControlsReferences(_playthroughTabs.Where(t => !ReferenceEquals(t, tab)).ToArray());
        }

        private static void CreateDefaultUnitMappersFile()
        {
            Program.Logger.Debug("Creating default UnitMappers.xml file...");
            try
            {
                string file = UnitMappersFilePath;
                string dir = Path.GetDirectoryName(file)!;
                if (!Directory.Exists(dir))
                {
                    Directory.CreateDirectory(dir);
                }

                XmlDocument xmlDoc = new XmlDocument();
                XmlDeclaration xmlDeclaration = xmlDoc.CreateXmlDeclaration("1.0", "UTF-8", null);
                xmlDoc.AppendChild(xmlDeclaration);

                XmlElement rootElement = xmlDoc.CreateElement("UMOptions");
                xmlDoc.AppendChild(rootElement);

                void createMapper(string name)
                {
                    XmlElement mapperElement = xmlDoc.CreateElement("UnitMappers");
                    mapperElement.SetAttribute("name", name);
                    mapperElement.InnerText = "False";
                    rootElement.AppendChild(mapperElement);
                }

                createMapper("DefaultCK3");
                createMapper("TheFallenEagle");
                createMapper("RealmsInExile");
                createMapper("AGOT");
                createMapper("BookmarksPlus");
                createMapper("Custom");

                xmlDoc.Save(file);
                Program.Logger.Debug("Default UnitMappers.xml file created successfully.");
            }
            catch (Exception ex)
            {
                Program.Logger.Log(ex);
                MessageBox.Show(client.LocalizationService.GetString("ErrorCreatingUnitMappersFile"), client.LocalizationService.GetString("FileErrorTitle"), MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        void WriteUnitMappersOptions(UC_UnitMapper? preferredActive = null)
        {
            string file = @".\settings\UnitMappers.xml";
            XmlDocument xmlDoc = new XmlDocument();
            xmlDoc.Load(file);

            // Enforce a single enabled playthrough at the write layer: keep only the
            // intended tab (the one whose toggle triggered this write, or the first
            // enabled in playset order as a fallback) and force the rest off.
            // Iterate the dynamically generated tabs (CK3 first, chronological, Custom last).
            // Each tab's playthrough tag is the UnitMappers.xml node name.
            UC_UnitMapper? intended = preferredActive;
            if (intended != null && !intended.GetState()) intended = null; // user toggled it off
            if (intended == null)
            {
                intended = _playthroughTabs.FirstOrDefault(t => t != null && t.GetState());
            }

            foreach (var tab in _playthroughTabs)
            {
                if (tab == null) continue;
                string name = tab.GetPlaythroughTag();
                var node = xmlDoc.SelectSingleNode("//UnitMappers [@name='" + name + "']");
                if (node == null) continue;

                bool shouldBeEnabled = intended != null && ReferenceEquals(tab, intended);
                bool wasEnabled = tab.GetState();
                if (wasEnabled && !shouldBeEnabled)
                {
                    Program.Logger.Debug("WARNING: Multiple playthroughs were enabled; forcing " + name + " off to keep a single active playthrough.");
                    tab.SetState(false);
                }
                node.InnerText = shouldBeEnabled ? "True" : "False";
            }

            xmlDoc.Save(file);
        }

        private void TableLayoutPlaythroughs_Paint(object sender, PaintEventArgs e)
        {
            if (_isPulsing)
            {
                Control control = (Control)sender;
                Color pulseColor = _pulseState ? Color.FromArgb(255, 80, 80) : Color.FromArgb(180, 30, 30);
                using (Pen pen = new Pen(pulseColor, 3))
                {
                    e.Graphics.DrawRectangle(pen, 0, 0, control.ClientSize.Width - 1, control.ClientSize.Height - 1);
                }
            }
        }


        private void TableLayoutModManager_Paint(object sender, PaintEventArgs e)
        {
            if (_isPulsing)
            {
                Control control = (Control)sender;
                Color pulseColor = _pulseState ? Color.FromArgb(255, 80, 80) : Color.FromArgb(180, 30, 30);
                using (Pen pen = new Pen(pulseColor, 3))
                {
                    // Inset by half pen width (1.5px) to prevent clipping
                    e.Graphics.DrawRectangle(pen, 1, 1, control.ClientSize.Width - 3, control.ClientSize.Height - 3);
                }
            }
        }

        private void CheckPlaythroughSelection()
        {
            var activePlaythrough = GetActivePlaythrough();

            // Stop pulsing on all tabs first
            foreach (var tab in _playthroughTabs)
                tab?.SetPulsing(false);

            if (activePlaythrough == null)
            {
                // No playthrough selected, pulse the container
                _isPulsing = true;
                if (!_pulseTimer.Enabled)
                {
                    _pulseTimer.Start();
                }
            }
            else
            {
                // A playthrough is selected, stop pulsing the container and pulse the active tab
                _isPulsing = false;
                TableLayoutPlaythroughs.Invalidate(); // Redraw to remove border if it was there
                activePlaythrough.SetPulsing(true);
                if (!_pulseTimer.Enabled)
                {
                    _pulseTimer.Start();
                }
            }
        }

        private void PlaythroughToggle_Clicked(object? sender, EventArgs e)
        {
            if (sender is UC_UnitMapper { Tag: string activePlaythroughTag } && !string.IsNullOrEmpty(activePlaythroughTag))
            {
                WriteUnitMappersOptions(sender as UC_UnitMapper);
            }

            CheckPlaythroughSelection();
        }

        /// <summary>
        /// Re-reads all unit mapper options and rebuilds the playthrough tabs.
        /// Ensures the UI reflects the latest game path configurations.
        /// </summary>
        public void RefreshPlaythroughTabs()
        {
            Program.Logger.Debug("Refreshing playthrough tabs...");

            // This method might be called from different threads if invoked directly
            // by event handlers that are not on the UI thread. Use Invoke if necessary.
            if (InvokeRequired)
            {
                Invoke(new Action(RefreshPlaythroughTabs));
                return;
            }

            // Clear existing tabs and buttons to rebuild them fresh
            _playthroughTabs.Clear();
            _playthroughTabButtons.Clear();
            flowLayoutPanel2.Controls.Clear();

            // Re-read unit mappers options, which includes rebuilding tabs and checking selection
            ReadUnitMappersOptions();

            Program.Logger.Debug("Playthrough tabs refreshed.");
        }
        /// <summary>
        /// Re-applies all localized strings on the Options form after a language change
        /// (ILocalizableForm). Refreshes section labels, system/mod-options tab buttons,
        /// the Mod Manager toggle + tab headers + grid columns, and every tooltip, then
        /// delegates to the embedded option controls so their labels/tooltips update too.
        /// Selection state (combo boxes, checkboxes, numeric values) is never touched.
        /// </summary>
        public void ApplyLocalization()
        {
            if (InvokeRequired) { BeginInvoke(new Action(ApplyLocalization)); return; }

            // Section labels
            if (label1 != null) label1.Text = LocalizationService.GetString("Playthroughs");
            if (label2 != null) label2.Text = LocalizationService.GetString("GamePaths");
            if (label3 != null) label3.Text = LocalizationService.GetString("ModOptions");

            // System tab buttons
            Btn_GamePaths.Text = LocalizationService.GetString("GamePaths");
            Btn_OS.Text = LocalizationService.GetString("OperatingSystem");
            btnLinuxSetup.Text = LocalizationService.GetString("LinuxSetup");

            // Mod Options tab buttons
            Btn_GeneralTab.Text = LocalizationService.GetString("General");
            Btn_UnitsTab.Text = LocalizationService.GetString("UnitScaleMax");
            Btn_CandKTab.Text = LocalizationService.GetString("CmdrKnights");

            // Playthrough tab buttons: designer tabs carry their tag as Text-key; dynamic
            // tabs store the playthrough tag in Tag and use ScreenNameShort as label.
            // Re-derive the label the same way BuildPlaythroughTabs does.
            foreach (var btn in _playthroughTabButtons)
            {
                if (btn == null) continue;
                if (btn.Tag is string tag && tag.Length > 0)
                {
                    // Dynamic button: look up the friendly screen name from the playthrough info.
                    var info = UnitMappers_BETA.GetPlaythroughInfoByTag(tag);
                    btn.Text = !string.IsNullOrEmpty(info?.ScreenNameShort) ? info.ScreenNameShort : tag;
                }
                else
                {
                    // Designer buttons: match by control identity.
                    if (ReferenceEquals(btn, Btn_CK3Tab)) btn.Text = LocalizationService.GetString("CK3");
                    else if (ReferenceEquals(btn, Btn_TFETab)) btn.Text = LocalizationService.GetString("TheFallenEagle");
                    else if (ReferenceEquals(btn, Btn_LOTRTab)) btn.Text = LocalizationService.GetString("RealmsInExile");
                    else if (ReferenceEquals(btn, Btn_AGOTTab)) btn.Text = LocalizationService.GetString("AGOT");
                    else if (ReferenceEquals(btn, Btn_BookmarksPlusTab)) btn.Text = LocalizationService.GetString("BookmarksPlus");
                    else if (ReferenceEquals(btn, Btn_CustomTab)) btn.Text = LocalizationService.GetString("Custom");
                }
            }

            // Mod Manager toggle + tab headers + grid columns
            toggleModManagerButton.Text = ModManagerToggleLabel();
            ToolTip_Options.SetToolTip(toggleModManagerButton,
                LocalizationService.GetString(_isModManagerExpanded ? "TooltipCollapseModManager" : "TooltipExpandModManager"));
            tabPageAttila.Text = LocalizationService.GetString("AttilaModManager");
            tabPageRome2.Text = LocalizationService.GetString("Rome2ModManager");
            if (ModManager != null)
            {
                ActiveBoxes.HeaderText = LocalizationService.GetString("Active");
                ImageColumn.HeaderText = LocalizationService.GetString("Image");
                ModName.HeaderText = LocalizationService.GetString("ModName");
                StatusColumn.HeaderText = LocalizationService.GetString("Status");
            }
            if (ModManagerRome2 != null)
            {
                ActiveBoxesRome2.HeaderText = LocalizationService.GetString("Active");
                ImageColumnRome2.HeaderText = LocalizationService.GetString("Image");
                ModNameRome2.HeaderText = LocalizationService.GetString("ModName");
                StatusColumnRome2.HeaderText = LocalizationService.GetString("Status");
            }

            // Game-path tooltips + open-file dialog titles
            ToolTip_Attila.SetToolTip(ck3Btn, Properties.Settings.Default.VAR_ck3_path);
            ToolTip_Attila.SetToolTip(Rome2Btn, Properties.Settings.Default.VAR_rome2_path);
            ToolTip_Attila.ToolTipTitle = LocalizationService.GetString("AttilaPath");
            // Attila tooltip is edition-aware (title + both-exe hint); set it last so its
            // ToolTipTitle choice is not overwritten by the generic default above.
            SetAttilaPathTooltip();

            // Option tab button tooltips
            ToolTip_Options.SetToolTip(Btn_GeneralTab, LocalizationService.GetString("TooltipGeneralTab"));
            ToolTip_Options.SetToolTip(Btn_UnitsTab, LocalizationService.GetString("TooltipUnitsTab"));
            ToolTip_Options.SetToolTip(Btn_CandKTab, LocalizationService.GetString("TooltipCandKTab"));

            // Playthrough tab button tooltips
            ToolTip_UnitMappers.SetToolTip(Btn_CK3Tab, LocalizationService.GetString("TooltipCK3Tab"));
            ToolTip_UnitMappers.SetToolTip(Btn_TFETab, LocalizationService.GetString("TooltipTFETab"));
            ToolTip_UnitMappers.SetToolTip(Btn_LOTRTab, LocalizationService.GetString("TooltipLOTRTab"));
            ToolTip_UnitMappers.SetToolTip(Btn_AGOTTab, LocalizationService.GetString("TooltipAGOTTab"));
            ToolTip_UnitMappers.SetToolTip(Btn_BookmarksPlusTab, LocalizationService.GetString("TooltipBookmarksPlusTab"));
            ToolTip_UnitMappers.SetToolTip(Btn_CustomTab, LocalizationService.GetString("TooltipCustomTab"));

            ToolTip_Options.SetToolTip(btnLinuxSetup, LocalizationService.GetString("TooltipLinuxSetup"));

            // Embedded option controls
            General_Tab?.ApplyLocalization();
            Units_Tab?.ApplyLocalization();
            (CandK_Tab as UC_CommandersAndKnightsOptions)?.ApplyLocalization();

            // Force the owner-drawn tab control to repaint with the new header text
            ModManagerTabControl?.Invalidate();
        }

        // "Mod Manager [▲]" / "Mod Manager [▼]" — arrow reflects expand state, word is localized.
        private string ModManagerToggleLabel()
        {
            string arrow = _isModManagerExpanded ? "▲" : "▼";
            return $"{LocalizationService.GetString("ModManager")} [{arrow}]";
        }

        private void Options_FormClosing(object sender, FormClosingEventArgs e)
        {
            Program.Logger.Debug("Options form closing event triggered.");


            // Save Combine Knights setting before closing
            UC_CommandersAndKnightsOptions? candKOptions = CandK_Tab as UC_CommandersAndKnightsOptions;
            if (candKOptions != null)
            {
                candKOptions.SaveCombineKnightsSetting();
            }

            // Perform validation for Commander and Knight wound chances
            if (candKOptions != null)
            {
                bool commanderValid = candKOptions.IsCommanderTotalValid();
                bool knightValid = candKOptions.IsKnightTotalValid();

                if (!commanderValid || !knightValid)
                {
                    string errorMessage = "Wound chance percentages must total 100% for both Commanders and Knights.\n\n";
                    if (!commanderValid)
                    {
                        errorMessage += $"Commander Total: {candKOptions.GetCommanderTotal()}%\n";
                    }
                    if (!knightValid)
                    {
                        errorMessage += $"Knight Total: {candKOptions.GetKnightTotal()}%\n";
                    }
                    errorMessage += "\nPlease adjust the values in the 'Cmdr/Knights' tab.";

                    MessageBox.Show(errorMessage, LocalizationService.GetString("ConfigurationError"),
                                    MessageBoxButtons.OK,
                                    MessageBoxIcon.Error);

                    // Switch to the Cmdr/Knights tab to show the user where the error is
                    ChangeOptionsTab(CandK_Tab);
                    e.Cancel = true; // Prevent the form from closing
                    return;
                }
            }

            // If validation passes, proceed with saving and cleanup
            SaveValuesToOptionsFile();
            WriteUnitMappersOptions();
            // 5.15.2 rule 6: flush per-tag mapper folder selections on form close, alongside
            // WriteUnitMappersOptions. Immediate-persist writers (folder dialog, custom
            // dropdown) call Flush themselves; this is the safety net for a dirty model.
            unit_mapper.MapperSelectionsStore.Flush();
            SubmodManager.SaveActiveSubmods(); // Save active submods

            if (!string.IsNullOrEmpty(Properties.Settings.Default.VAR_attila_path))
            {
                Program.Logger.Debug("Saving active mods...");
                AttilaModManager.SaveActiveMods();
            }

            if (!string.IsNullOrEmpty(Properties.Settings.Default.VAR_rome2_path))
            {
                Program.Logger.Debug("Saving active Rome 2 mods...");
                AttilaModManager.SaveActiveMods("rome_2");
            }

            this.Dispose(); // Dispose resources
        }
    }
}

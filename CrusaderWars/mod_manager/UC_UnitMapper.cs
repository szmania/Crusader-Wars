using CrusaderWars.client;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using System.Text; // Added for StringBuilder
using System.Linq;
using System.Security.Cryptography;
using System.Threading.Tasks;
using CrusaderWars.unit_mapper;
using System.Xml;
using System.Xml.Schema;
using System.Runtime.Versioning;

namespace CrusaderWars.mod_manager
{
    [SupportedOSPlatform("windows")]
    public partial class UC_UnitMapper : UserControl
    {
        public event EventHandler? ToggleClicked;
        private bool _isPulsing;
        private bool _pulseState;
        List<UC_UnitMapper> AllControlsReferences { get; set; } = null!;

        string SteamCollectionLink { get; set; }
        List<(string FileName, string Sha256, string? ScreenName, string? Url)> RequiredModsList { get; set; }
        private ToolTip toolTip2; // Added ToolTip field
        private List<Submod> _availableSubmods = new List<Submod>();
        private readonly string _playthroughTag;
        private readonly string _gameType; // Add this
        private bool _playthroughDisabled; // Set when the playthrough requires an unconfigured game

        public string GetPlaythroughTag() { return _playthroughTag; }

        /// <summary>
        /// Resolves the display title for this playthrough tab: hardcoded screen names for the
        /// legacy tags (mirroring the fallbacks in HomePage.GetFriendlyPlaythroughName), the
        /// selected custom mapper for the Custom tab, and the mapper's Mods.xml screen name
        /// for dynamic playthroughs.
        /// </summary>
        private string ResolvePlaythroughTitle()
        {
            switch (_playthroughTag)
            {
                case "DefaultCK3": return "Crusader Kings";
                case "TheFallenEagle": return "The Fallen Eagle";
                case "RealmsInExile": return "Realms in Exile (LOTR)";
                case "AGOT": return "A Game of Thrones (AGOT)";
                case "BookmarksPlus": return "Bookmarks+ (pre-768)";
                case "Custom":
                    string customMapper = client.ModOptions.GetSelectedCustomMapper();
                    return string.IsNullOrEmpty(customMapper) ? "Custom" : customMapper;
                default:
                    var info = UnitMappers_BETA.GetPlaythroughInfoByTag(_playthroughTag);
                    if (!string.IsNullOrEmpty(info?.ScreenNameShort)) return info.ScreenNameShort!;
                    if (!string.IsNullOrEmpty(info?.ScreenName)) return info.ScreenName!;
                    return _playthroughTag;
            }
        }

        /// <summary>
        /// Keeps the playthrough toggle horizontally centered and just below the title.
        /// WinForms anchors cannot center a control, and this UserControl is docked Fill
        /// inside a padded panel so its width can change at runtime.
        /// </summary>
        private void CenterPlaythroughToggle()
        {
            uC_Toggle1.Left = (Width - uC_Toggle1.Width) / 2;
            uC_Toggle1.Top = playthroughTitleLabel.Bottom + 4;
        }

        public UC_UnitMapper(Bitmap image, string steamCollectionLink, List<(string FileName, string Sha256, string? ScreenName, string? Url)> requiredMods, bool state, string playthroughTag, List<Submod> submods, string gameType) // Add gameType
        {
            InitializeComponent();

            // Center the playthrough toggle at runtime: WinForms anchors cannot center,
            // and this control is docked Fill so its width changes with the parent panel.
            Resize += (s, e) => CenterPlaythroughToggle();
            CenterPlaythroughToggle();

            toolTip2 = new ToolTip(); // Initialize ToolTip
            toolTip2.AutoPopDelay = 5000;
            toolTip2.InitialDelay = 1000;
            toolTip2.ReshowDelay = 500;
            toolTip2.ShowAlways = true;

            pictureBox1.BackgroundImage = image;
            pictureBox1.BackgroundImageLayout = ImageLayout.Zoom; // Changed from Stretch to Zoom
            SteamCollectionLink = steamCollectionLink;
            uC_Toggle1.SetState(state);
            RequiredModsList = requiredMods;
            _playthroughTag = playthroughTag;
            _gameType = gameType; // Store it
            Tag = playthroughTag; // Needed by Options.PlaythroughToggle_Clicked
            playthroughTitleLabel.Text = ResolvePlaythroughTitle();
            _availableSubmods = submods;

            BtnSubmods.Visible = _availableSubmods != null && _availableSubmods.Any();


            if (_playthroughTag == "Custom")
            {
                customMapperLabel.Visible = true;
                customMapperComboBox.Visible = true;
                button1.Visible = false; // "Required Mods" button
                BtnVerifyMods.Visible = false; // "Verify Mods" button
                PopulateCustomMappers();
                customMapperComboBox.SelectedIndexChanged += CustomMapperComboBox_SelectedIndexChanged;
                toolTip2.SetToolTip(customMapperComboBox, LocalizationService.GetString("UM_CustomMapperTooltip"));
            }

            InitializeGameSelection();
        }

        /// <summary>
        /// Shows the "TW Game Selection" button only when mapper folders for this
        /// playthrough tag exist in BOTH game subdirectories. The button opens a dialog
        /// with a year-range matrix (one row per distinct time period, one column per game).
        /// </summary>
        private void InitializeGameSelection()
        {
            string tagToFind = _playthroughTag == "Custom" ? client.ModOptions.GetSelectedCustomMapper() : _playthroughTag;
            bool bothGamesCoverTag = FindMapperFolderForTag("attila", tagToFind) != null
                                  && FindMapperFolderForTag("rome_2", tagToFind) != null;
            if (!bothGamesCoverTag)
            {
                BtnTwGame.Visible = false;
                return;
            }

            BtnTwGame.Visible = true;

            toolTip2.SetToolTip(BtnTwGame,
                "Choose which Total War game runs this playthrough for each time period.\n" +
                "Only shown when both Attila and Rome 2 have mappers for this playthrough.");
        }

        /// <summary>Returns the mapper folder name under the game's subdirectory whose tag.txt matches tagToFind, or null.</summary>
        private static string? FindMapperFolderForTag(string game, string tagToFind)
        {
            if (string.IsNullOrEmpty(tagToFind)) return null;
            foreach (var dir in UnitMappers_BETA.GetMapperDirectories(game))
            {
                string tagFile = Path.Combine(dir, "tag.txt");
                if (File.Exists(tagFile) &&
                    File.ReadAllText(tagFile).Trim().Equals(tagToFind, StringComparison.OrdinalIgnoreCase))
                {
                    return Path.GetFileName(dir);
                }
            }
            return null;
        }

        private void BtnTwGame_Click(object sender, EventArgs e)
        {
            var rows = TwGameSelectionForm.BuildRows(_playthroughTag);
            if (!rows.Any())
            {
                MessageBox.Show(LocalizationService.GetString("UM_NoMapperFolders"), LocalizationService.GetString("UM_AppTitle"),
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            using (var dialog = new TwGameSelectionForm(rows, _playthroughTag))
            {
                if (dialog.ShowDialog(this.FindForm()) != DialogResult.OK) return;

                // Persist the per-row choice: exactly one game per year range.
                foreach (var row in dialog.Result)
                {
                    if (row.AttilaSelected && !string.IsNullOrEmpty(row.AttilaFolder))
                        MapperSelectionsStore.SetSelection(_playthroughTag, "attila", row.AttilaFolder);
                    else if (!string.IsNullOrEmpty(row.AttilaFolder))
                        MapperSelectionsStore.RemoveSelection(_playthroughTag, "attila", row.AttilaFolder);

                    if (row.Rome2Selected && !string.IsNullOrEmpty(row.Rome2Folder))
                        MapperSelectionsStore.SetSelection(_playthroughTag, "rome_2", row.Rome2Folder);
                    else if (!string.IsNullOrEmpty(row.Rome2Folder))
                        MapperSelectionsStore.RemoveSelection(_playthroughTag, "rome_2", row.Rome2Folder);
                }

                MapperSelectionsStore.Flush();
            }
        }

        private void PopulateCustomMappers()
        {
            customMapperComboBox.Items.Clear();
            string unitMappersDir = Path.Combine(UnitMappers_BETA.UnitMappersRootDir, UnitMappers_BETA.GetMapperSubDir(_gameType));
            if (Directory.Exists(unitMappersDir))
            {
                var customTags = Directory.GetDirectories(unitMappersDir)
                                          .Select(d =>
                                          {
                                              string tagFile = Path.Combine(d, "tag.txt");
                                              if (File.Exists(tagFile))
                                              {
                                                  string tag = File.ReadAllText(tagFile).Trim();
                                                  if (tag.StartsWith("Custom_", StringComparison.OrdinalIgnoreCase))
                                                  {
                                                      return tag;
                                                  }
                                              }
                                              return null;
                                          })
                                          .Where(t => t != null)
                                          .Distinct()
                                          .OrderBy(t => t)
                                          .ToList();


                foreach (var tag in customTags)
                {
                    customMapperComboBox.Items.Add(tag);
                }
            }

            if (customMapperComboBox.Items.Count > 0)
            {
                string selectedMapper = client.ModOptions.GetSelectedCustomMapper();
                if (!string.IsNullOrEmpty(selectedMapper) && customMapperComboBox.Items.Contains(selectedMapper))
                {
                    customMapperComboBox.SelectedItem = selectedMapper;
                }
                else
                {
                    customMapperComboBox.SelectedIndex = 0;
                }
                if (customMapperComboBox.SelectedItem != null)
                    UpdateCustomMapperSelection(customMapperComboBox.SelectedItem.ToString()!);
            }
            else
            {
                // No custom mappers found, clear any saved selection.
                client.ModOptions.SelectedCustomMapper = string.Empty;
                UpdateCustomMapperSelection(null);
            }
        }

        private void CustomMapperComboBox_SelectedIndexChanged(object? sender, EventArgs e)
        {
            if (customMapperComboBox.SelectedItem != null)
            {
                string selectedMapper = customMapperComboBox.SelectedItem.ToString()!;
                UpdateCustomMapperSelection(selectedMapper);
            }
        }

        private void UpdateCustomMapperSelection(string? selectedMapper)
        {
            if (string.IsNullOrEmpty(selectedMapper))
            {
                this.RequiredModsList = new List<(string FileName, string Sha256, string? ScreenName, string? Url)>();
                this._availableSubmods.Clear();
                BtnSubmods.Visible = false;
                client.ModOptions.SelectedCustomMapper = "";
                playthroughTitleLabel.Text = ResolvePlaythroughTitle();
                BtnTwGame.Visible = false;
                return;
            }

            // 1. Update the static ModOptions
            client.ModOptions.SelectedCustomMapper = selectedMapper;
            playthroughTitleLabel.Text = ResolvePlaythroughTitle();

            // 2. Persist the selection immediately for the main window
            try
            {
                string file = @".\settings\Options.xml";
                XmlDocument xmlDoc = new XmlDocument();
                xmlDoc.Load(file);
                var node = xmlDoc.SelectSingleNode("//Option [@name='SelectedCustomMapper']");
                if (node != null)
                {
                    node.InnerText = selectedMapper;
                    xmlDoc.Save(file);
                }
            }
            catch (Exception ex)
            {
                Program.Logger.Debug($"Error saving selected custom mapper on change: {ex.Message}");
            }

            // 3. Update this control's instance with the new mod/submod data
            var modsCollection = UnitMappers_BETA.GetUnitMappersModsCollectionFromTag(selectedMapper, _gameType); // Pass _gameType
            this.RequiredModsList = modsCollection.requiredMods.Select(m => (m.FileName, m.Sha256, m.ScreenName, m.Url)).ToList();

            this._availableSubmods.Clear();
            this._availableSubmods.AddRange(modsCollection.submods);

            // 4. Update the UI
            BtnSubmods.Visible = this._availableSubmods.Any();

            // 5. The custom mapper may live in a different game's folder set, so re-evaluate
            // whether the Attila/Rome2 preference dropdown applies.
            InitializeGameSelection();
        }

        public void SetPulsing(bool isPulsing)
        {
            _isPulsing = isPulsing;
            this.Invalidate();
        }

        public void Pulse()
        {
            if (!_isPulsing) return;
            _pulseState = !_pulseState;
            this.Invalidate();
        }

        private void UC_UnitMapper_Paint(object sender, PaintEventArgs e)
        {
            if (_isPulsing)
            {
                Color pulseColor = _pulseState ? Color.FromArgb(100, 255, 255, 0) : Color.FromArgb(200, 255, 215, 0); // Yellowish pulse
                using (Pen pen = new Pen(pulseColor, 3))
                {
                    // Inset by half pen width (1.5px) to prevent clipping
                    e.Graphics.DrawRectangle(pen, 1, 1, this.ClientSize.Width - 3, this.ClientSize.Height - 3);
                }
            }
        }

        internal void SetOtherControlsReferences(UC_UnitMapper[] references)
        {
            AllControlsReferences = new List<UC_UnitMapper>();
            for (int i = 0; i < references.Length; i++) { AllControlsReferences.Add(references[i]); }
        }

        [SupportedOSPlatform("windows")]
        private void button1_Click(object sender, EventArgs e)
        {
            if (_playthroughTag == "AGOT")
            {
                Process.Start(new ProcessStartInfo("https://crusader-conflicts.vercel.app/playthroughs/a-game-of-thrones") { UseShellExecute = true });
            }
            else if (_playthroughTag == "TheFallenEagle")
            {
                Process.Start(new ProcessStartInfo("https://crusader-conflicts.vercel.app/playthroughs/late-roman-era") { UseShellExecute = true });
            }
            else if (!string.IsNullOrEmpty(SteamCollectionLink)) // Original logic for other playthroughs
            {
                Process.Start(new ProcessStartInfo(SteamCollectionLink) { UseShellExecute = true });
            }
        }

        public bool GetState()
        {
            return uC_Toggle1.State;
        }

        public void SetState(bool state)
        {
            uC_Toggle1.SetState(state);
        }

        /// <summary>Disables (or re-enables) this playthrough's toggle so it cannot be activated.
        /// Used when the playthrough requires a Total War game whose path is not configured.</summary>
        public void SetPlaythroughEnabled(bool enabled, string? reason = null)
        {
            _playthroughDisabled = !enabled;
            uC_Toggle1.Enabled = enabled;
            if (!enabled)
            {
                uC_Toggle1.SetState(false);
                if (!string.IsNullOrEmpty(reason)) toolTip2?.SetToolTip(uC_Toggle1, reason);
            }
        }

        private static List<string> ValidateUnitMapper(string unitMapperDirectory)
        {
            var allErrors = new List<string>();
            string schemasDir = @".\\unit_mappers\\schemas";

            // Validate Mods.xml
            string modsXml = Path.Combine(unitMapperDirectory, "Mods.xml");
            if (File.Exists(modsXml))
                allErrors.AddRange(XmlValidator.Validate(modsXml, Path.Combine(schemasDir, "mods.xsd")));

            // Validate Time Period.xml
            string timePeriodXml = Path.Combine(unitMapperDirectory, "Time Period.xml");
            if (!File.Exists(timePeriodXml))
            {
                timePeriodXml = Path.Combine(unitMapperDirectory, "TimePeriod.xml");
            }
            if (File.Exists(timePeriodXml))
                allErrors.AddRange(XmlValidator.Validate(timePeriodXml, Path.Combine(schemasDir, "timeperiod.xsd")));

            // Validate Cultures
            string culturesDir = Path.Combine(unitMapperDirectory, "Cultures");
            if (Directory.Exists(culturesDir))
            {
                foreach (var file in Directory.GetFiles(culturesDir, "*.xml"))
                {
                    allErrors.AddRange(XmlValidator.Validate(file, Path.Combine(schemasDir, "cultures.xsd")));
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

                    allErrors.AddRange(XmlValidator.Validate(file, schemaToUse));
                }
            }

            // Validate Titles
            string titlesDir = Path.Combine(unitMapperDirectory, "Titles");
            if (Directory.Exists(titlesDir))
            {
                foreach (var file in Directory.GetFiles(titlesDir, "*.xml"))
                {
                    allErrors.AddRange(XmlValidator.Validate(file, Path.Combine(schemasDir, "titles.xsd")));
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
                    allErrors.AddRange(XmlValidator.Validate(file, weatherSchema));
                }
            }
            return allErrors;
        }

        [SupportedOSPlatform("windows")]
        private async void uC_Toggle1_Click(object sender, EventArgs e)
        {
            if (uC_Toggle1.State && _playthroughTag == "Custom" && customMapperComboBox.SelectedItem == null)
            {
                MessageBox.Show(LocalizationService.GetString("UM_SelectCustomMapperFirst"), LocalizationService.GetString("UM_NoMapperSelected"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                uC_Toggle1.SetState(false); // Revert the toggle state
                return;
            }

            // 1. When deactivating a playthrough, clear its submods and skip verification.
            if (!uC_Toggle1.State)
            {
                SubmodManager.SetActiveSubmodsForPlaythrough(_playthroughTag, new List<string>());
                ToggleClicked?.Invoke(this, EventArgs.Empty);
                return;
            }

            // Show loading state
            this.Cursor = Cursors.WaitCursor;
            uC_Toggle1.Enabled = false;
            BtnVerifyMods.Enabled = false;
            button1.Enabled = false;
            // Disable ALL playthrough toggles during validation to close the race window
            // (clicking another toggle mid-validation starts a second exclusion chain).
            if (AllControlsReferences != null)
            {
                foreach (var controlReference in AllControlsReferences)
                {
                    if (controlReference != this) { controlReference.uC_Toggle1.Enabled = false; }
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
            statusForm.Show(this.FindForm());

            try
            {
                // XML VALIDATION LOGIC
                var allErrors = new List<string>();
                string unitMappersBaseDir = UnitMappers_BETA.AttilaMappersDir;
                var unitMapperDirectories = new List<string>();

                if (_playthroughTag == "Custom")
                {
                    string customMapperTag = client.ModOptions.GetSelectedCustomMapper();
                    if (!string.IsNullOrEmpty(customMapperTag) && Directory.Exists(unitMappersBaseDir))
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
                            if (File.Exists(tagFile) && File.ReadAllText(tagFile).Trim() == _playthroughTag)
                            {
                                unitMapperDirectories.Add(dir);
                                // Removed 'break;' here to allow finding all directories with the same tag
                            }
                        }
                    }
                }

                if (unitMapperDirectories.Any())
                {
                    foreach (var dir in unitMapperDirectories)
                    {
                        allErrors.AddRange(ValidateUnitMapper(dir));
                    }

                    if (allErrors.Any())
                    {
                        StringBuilder sb = new StringBuilder();
                        sb.Append("The selected unit mapper has validation errors and cannot be enabled.\n");
                        sb.Append("Please fix the following issues:\n");
                        sb.Append("\n");

                        var groupedErrors = allErrors
                            .Select(e =>
                            {
                                var parts = e.Split(new[] { ", Error: " }, 2, StringSplitOptions.None);
                                var filePart = parts[0].Replace("File: ", "").Trim();
                                var messagePart = parts.Length > 1 ? parts[1] : filePart; // if no 'Error:', message is the file part
                                return new { FilePath = filePart, Message = messagePart };
                            })
                            .GroupBy(e => e.FilePath)
                            .OrderBy(g => g.Key);

                        foreach (var group in groupedErrors)
                        {
                            sb.Append($"File: {group.Key}\n");
                            foreach (var error in group)
                            {
                                sb.Append($"  - {error.Message}\n");
                            }
                            sb.Append("\n");
                        }

                        ShowClickableMessageBox(sb.ToString(), "Unit Mapper Validation Failed");
                        uC_Toggle1.SetState(false);
                        return; // Stop execution
                    }
                }
                else
                {
                    Program.Logger.Debug($"Unit mapper directory not found for playthrough '{_playthroughTag}'. Skipping validation.");
                }


                statusLabel.Text = LocalizationService.GetString("UM_ValidatingMods");
                var progress = new Progress<string>(update =>
                {
                    statusLabel.Text = update;
                });

                var verificationResult = await VerifyAllErasBothGamesAsync(progress, "Validating mod files...");

                // 1. Check for missing files (highest priority)
                if (verificationResult.MissingFiles.Any())
                {
                    var sb = new StringBuilder();
                    sb.Append("You are missing these required mods:\n");
                    foreach (var (fileName, screenName, url, game) in verificationResult.MissingFiles)
                    {
                        string line = $"- {AttilaModManager.GetGameLabel(game)} {(string.IsNullOrEmpty(screenName) ? fileName : $"{screenName} ({fileName})")}";
                        if (!string.IsNullOrEmpty(url))
                        {
                            line += $"\n  {url}";
                        }
                        sb.Append(line + "\n");
                    }
                    ShowClickableMessageBox(sb.ToString(), "Crusader Conflicts: Missing Mods!");
                    uC_Toggle1.SetState(false);
                    return; // Stop here
                }

                // 2. Check for mismatched files
                if (verificationResult.MismatchedFiles.Any())
                {
                    var sb = new StringBuilder();
                    sb.Append("One or more required mod files for this playthrough have different versions than expected.\n");
                    sb.Append("\nThis is informational only: the Crusader Conflicts mappers have not yet been updated to the latest version of these playthrough mod files. The playthrough may still work fine, so you can safely ignore this and continue.\n");
                    sb.Append("\nMismatched files:\n");
                    foreach (var (fileName, _, screenName, url) in verificationResult.MismatchedFiles)
                    {
                        string line = $"- {(string.IsNullOrEmpty(screenName) ? fileName : $"{screenName} ({fileName})")}";
                        if (!string.IsNullOrEmpty(url))
                        {
                            line += $"\n  {url}";
                        }
                        sb.Append(line + "\n");
                    }
                    sb.Append("\nIf you run into problems, make sure you have the latest versions of these mods from the Steam Workshop.\n");
                    sb.Append("If your mods are up-to-date and you still see this message, please report it to the Crusader Conflicts Development Team at https://discord.gg/eFZTprHh3j so we can update our compatibility check.\n");
                    sb.Append("\nDo you want to activate this playthrough anyway?\n");

                    var dialogResult = ShowClickableWarningDialog(sb.ToString(), "Crusader Conflicts: Mod Version Info", MessageBoxButtons.YesNo, SystemIcons.Information);

                    if (dialogResult == DialogResult.No)
                    {
                        uC_Toggle1.SetState(false);
                        return; // User cancelled
                    }
                }

                // If we get here, either everything is fine, or the user chose to ignore mismatches.
                // 2. Correctly Deactivate Other Playthroughs on Activation
                foreach (var controlReference in AllControlsReferences)
                {
                    if (controlReference != this)
                    {
                        if (controlReference.GetState())
                        {
                            SubmodManager.SetActiveSubmodsForPlaythrough(controlReference.GetPlaythroughTag(), new List<string>());
                        }
                        controlReference.uC_Toggle1.SetState(false);
                    }
                }
                ToggleClicked?.Invoke(this, EventArgs.Empty);
            }
            catch (Exception ex)
            {
                // An unexpected validation error must not leave the playthrough half-enabled
                // (and must not disturb the previously enabled playthrough).
                Program.Logger.Debug("WARNING: Playthrough validation failed unexpectedly for " + _playthroughTag + ": " + ex.Message);
                uC_Toggle1.SetState(false);
                ToggleClicked?.Invoke(this, EventArgs.Empty);
            }
            finally
            {
                // Restore UI state
                statusForm.Close();
                this.Cursor = Cursors.Default;
                uC_Toggle1.Enabled = true;
                if (AllControlsReferences != null)
                {
                    foreach (var controlReference in AllControlsReferences)
                    {
                        // Do not re-enable a tab that was disabled because its game path is unconfigured.
                        if (controlReference != this) { controlReference.uC_Toggle1.Enabled = !controlReference._playthroughDisabled; }
                    }
                }
                BtnVerifyMods.Enabled = true;
                button1.Enabled = true;
            }
        }

        [SupportedOSPlatform("windows")]
        private void ShowClickableMessageBox(string text, string title)
        {
            using (Form form = new Form())
            {
                form.Text = title;
                form.StartPosition = FormStartPosition.CenterParent;
                form.FormBorderStyle = FormBorderStyle.Sizable;
                form.ClientSize = new Size(900, 500);
                form.MaximizeBox = true;
                form.MinimizeBox = true;

                RichTextBox richTextBox = new RichTextBox
                {
                    Dock = DockStyle.Fill,
                    ReadOnly = true,
                    BorderStyle = BorderStyle.None,
                    Text = text,
                    DetectUrls = true,
                    BackColor = SystemColors.Control,
                    Font = new Font("Segoe UI", 9F),
                    Padding = new Padding(10)
                };
                richTextBox.LinkClicked += (s, args) =>
                {
                    Process.Start(new ProcessStartInfo(args.LinkText) { UseShellExecute = true });
                };

                Button okButton = new Button
                {
                    Text = "OK",
                    DialogResult = DialogResult.OK,
                    Size = new Size(75, 25)
                };

                TableLayoutPanel panel = new TableLayoutPanel
                {
                    Dock = DockStyle.Fill,
                    ColumnCount = 1,
                    RowCount = 2,
                    Padding = new Padding(0, 0, 0, 5)
                };
                panel.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
                panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 40F));

                panel.Controls.Add(richTextBox, 0, 0);

                FlowLayoutPanel buttonPanel = new FlowLayoutPanel
                {
                    Dock = DockStyle.Fill,
                    FlowDirection = FlowDirection.RightToLeft,
                    Padding = new Padding(0, 5, 10, 0)
                };
                buttonPanel.Controls.Add(okButton);

                panel.Controls.Add(buttonPanel, 0, 1);

                form.Controls.Add(panel);
                form.AcceptButton = okButton;

                form.ShowDialog(this.FindForm());
            }
        }

        [SupportedOSPlatform("windows")]
        private DialogResult ShowClickableWarningDialog(string text, string title, MessageBoxButtons buttons, Icon? icon = null)
        {
            using (Form form = new Form())
            {
                form.Text = title;
                form.StartPosition = FormStartPosition.CenterParent;
                form.FormBorderStyle = FormBorderStyle.FixedDialog;
                form.ClientSize = new Size(500, 350);
                form.MaximizeBox = false;
                form.MinimizeBox = false;
                if (icon != null) form.Icon = icon; // Informational dialogs show the info icon in the title bar

                RichTextBox richTextBox = new RichTextBox
                {
                    Dock = DockStyle.Fill,
                    ReadOnly = true,
                    BorderStyle = BorderStyle.None,
                    Text = text,
                    DetectUrls = true,
                    BackColor = SystemColors.Control,
                    Font = new Font("Segoe UI", 9F),
                    Padding = new Padding(10)
                };
                richTextBox.LinkClicked += (s, args) =>
                {
                    try
                    {
                        if (args != null && !string.IsNullOrEmpty(args.LinkText))
                        {
                            Process.Start(new ProcessStartInfo(args.LinkText) { UseShellExecute = true });
                        }
                    }
                    catch (Exception ex)
                    {
                        Program.Logger.Debug($"Error opening link: {ex.Message}");
                        MessageBox.Show($"Could not open the link: {args?.LinkText}\n\nError: {ex.Message}", "Link Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    }
                };

                TableLayoutPanel panel = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, Padding = new Padding(0, 0, 0, 5) };
                panel.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
                panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 40F));
                panel.Controls.Add(richTextBox, 0, 0);

                FlowLayoutPanel buttonPanel = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(0, 5, 10, 0) };

                if (buttons == MessageBoxButtons.YesNo)
                {
                    Button noButton = new Button { Text = "No", DialogResult = DialogResult.No, Size = new Size(75, 25) };
                    Button yesButton = new Button { Text = "Yes", DialogResult = DialogResult.Yes, Size = new Size(75, 25) };
                    buttonPanel.Controls.Add(noButton);
                    buttonPanel.Controls.Add(yesButton);
                    form.AcceptButton = yesButton;
                    form.CancelButton = noButton;
                }
                else // Default to OK
                {
                    Button okButton = new Button { Text = "OK", DialogResult = DialogResult.OK, Size = new Size(75, 25) };
                    buttonPanel.Controls.Add(okButton);
                    form.AcceptButton = okButton;
                }
                panel.Controls.Add(buttonPanel, 0, 1);
                form.Controls.Add(panel);
                return form.ShowDialog(this.FindForm());
            }
        }

        [SupportedOSPlatform("windows")]
        private async Task<VerificationResult> VerifyAllErasBothGamesAsync(
            IProgress<string> progress, string initialStatus)
        {
            // 5.15.7 (D3): verify the tag's required mods for ALL eras in BOTH games, not just
            // the currently loaded era. A mid-campaign era switch can otherwise crash on stale
            // mods the active era never referenced. Per game: collect, dedupe by
            // (FileName, Sha256), then one VerifyModFiles call (paths are game-specific).
            var combined = new VerificationResult();

            foreach (var game in new[] { "attila", "rome_2" })
            {
                // Games whose exe path is not configured are skipped: verification needs the
                // game's data/workshop folders to exist (5.15.7 rule 4).
                if (!games.GameServiceFactory.GetGameService(game)
                        .ValidatePath(games.GameServiceFactory.GetGameService(game).GetGamePath()))
                {
                    Program.Logger.Debug(
                        $"Mapper verification skipped for game '{game}': executable path not configured.");
                    continue;
                }

                // A tag with no folder in this game's dir has no mods to verify here.
                var collection = UnitMappers_BETA.GetUnitMappersModsCollectionFromTag(_playthroughTag, game);
                var mods = collection.requiredMods
                    .Select(m => (m.FileName, m.Sha256, m.ScreenName, m.Url))
                    .Where(m => !string.IsNullOrEmpty(m.FileName))
                    .GroupBy(m => (m.FileName, m.Sha256))
                    .Select(g => g.First())
                    .ToList();
                if (!mods.Any()) continue;

                // Prefix progress so the user can tell which game a pack belongs to (5.15.7 rule 5).
                string gamePrefix = game == "rome_2" ? "[TW: Rome 2] " : "[TW: Attila] ";
                var gameProgress = new Progress<string>(msg => progress.Report(gamePrefix + msg));

                statusLabelDelegate?.Invoke(gamePrefix + initialStatus);
                var result = await Task.Run(() =>
                    AttilaModManager.VerifyModFiles(mods, gameProgress, game));

                combined.MissingFiles.AddRange(result.MissingFiles);
                combined.MismatchedFiles.AddRange(result.MismatchedFiles);
            }

            // Dedupe across games: the same pack can be required by both games' eras.
            // MissingFiles/MismatchedFiles are read-only (get-only) properties, so dedupe in place.
            var uniqueMissing = combined.MissingFiles.Distinct().ToList();
            combined.MissingFiles.Clear();
            combined.MissingFiles.AddRange(uniqueMissing);

            var uniqueMismatched = combined.MismatchedFiles.Distinct().ToList();
            combined.MismatchedFiles.Clear();
            combined.MismatchedFiles.AddRange(uniqueMismatched);

            return combined;
        }

        // Optional status-label reporter injected by callers that own a status form; keeps this
        // helper independent of each button's modal state form.
        private Action<string>? statusLabelDelegate;

        private async void BtnVerifyMods_Click(object sender, EventArgs e)
        {
            if (RequiredModsList != null)
            {
                // Show loading state
                this.Cursor = Cursors.WaitCursor;
                uC_Toggle1.Enabled = false;
                BtnVerifyMods.Enabled = false;
                button1.Enabled = false;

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
                    Text = "Validating TW:Attila mod files...",
                    Dock = DockStyle.Fill,
                    TextAlign = ContentAlignment.MiddleCenter
                };
                statusForm.Controls.Add(statusLabel);
                statusForm.Show(this.FindForm());

                var progress = new Progress<string>(update =>
                {
                    statusLabel.Text = update;
                });

                try
                {
                    var verificationResult = await Task.Run(() => AttilaModManager.VerifyModFiles(RequiredModsList, progress, _gameType));

                    // 1. Check for missing files
                    if (verificationResult.MissingFiles.Any())
                    {
                        var sb = new StringBuilder();
                        sb.Append("You are missing these mods:\n");
                        foreach (var (fileName, screenName, url, game) in verificationResult.MissingFiles)
                        {
                            string line = $"- {AttilaModManager.GetGameLabel(game)} {(string.IsNullOrEmpty(screenName) ? fileName : $"{screenName} ({fileName})")}";
                            if (!string.IsNullOrEmpty(url))
                            {
                                line += $"\n  {url}";
                            }
                            sb.Append(line + "\n");
                        }
                        ShowClickableMessageBox(sb.ToString(), "Crusader Conflicts: Missing Mods!");
                        uC_Toggle1.SetState(false);
                    }

                    // 2. Check for mismatched files
                    if (verificationResult.MismatchedFiles.Any())
                    {
                        var sb = new StringBuilder();
                        sb.Append("The following required mods have a different version than expected:\n");
                        foreach (var (fileName, _, screenName, url) in verificationResult.MismatchedFiles)
                        {
                            string line = $"- {(string.IsNullOrEmpty(screenName) ? fileName : $"{screenName} ({fileName})")}";
                            if (!string.IsNullOrEmpty(url))
                            {
                                line += $"\n  {url}";
                            }
                            sb.Append(line + "\n");
                        }
                        sb.Append("\nThis may cause issues. Please ensure you have the latest versions of these mods from the Steam Workshop.\n");
                        sb.Append("If you believe this is an error, please raise the issue on our Discord: https://discord.gg/eFZTprHh3j\n");
                        ShowClickableWarningDialog(sb.ToString(), "Crusader Conflicts: TW:Attila Mod Version Mismatch", MessageBoxButtons.OK);
                    }

                    // 3. If no missing files, show success message
                    if (!verificationResult.MissingFiles.Any())
                    {
                        string message = verificationResult.MismatchedFiles.Any()
                            ? "All required mods are installed.\n(Note: Version mismatches were detected, see previous message)."
                            : "Successfully validated TW:Attila mod files.";
                        MessageBox.Show(message, LocalizationService.GetString("UM_ModVerificationComplete"), MessageBoxButtons.OK, MessageBoxIcon.Information);
                    }
                }
                finally
                {
                    // Restore UI state
                    statusForm.Close();
                    this.Cursor = Cursors.Default;
                    uC_Toggle1.Enabled = true;
                    BtnVerifyMods.Enabled = true;
                    button1.Enabled = true;
                }
            }
        }

        public void SetSteamLinkButtonTooltip(string text)
        {
            Button? btn = this.Controls.Find("button1", true).FirstOrDefault() as Button;
            if (btn != null)
            {
                toolTip2.SetToolTip(btn, text);
            }
            else
            {
                Program.Logger.Debug("Steam link button (button1) not found in UC_UnitMapper for tooltip setting.");
            }
        }

        [SupportedOSPlatform("windows")]
        private async void BtnSubmods_Click(object sender, EventArgs e)
        {
            var activeSubmods = SubmodManager.GetActiveSubmodsForPlaythrough(_playthroughTag);

            using (var selectionForm = new SubmodSelectionForm(_availableSubmods, activeSubmods))
            {
                if (selectionForm.ShowDialog() == DialogResult.OK)
                {
                    var selectedSubmodTags = selectionForm.SelectedSubmodTags;

                    // Compare old and new selections to see if validation is needed
                    var initialSelection = new HashSet<string>(activeSubmods);
                    var newSelection = new HashSet<string>(selectedSubmodTags);

                    if (initialSelection.SetEquals(newSelection))
                    {
                        Program.Logger.Debug("Optional sub-mod selection unchanged. Skipping validation.");
                        return; // Nothing changed, so just exit.
                    }
                    Program.Logger.Debug("Optional sub-mod selection changed. Proceeding with validation.");


                    var selectedSubmods = _availableSubmods.Where(s => selectedSubmodTags.Contains(s.Tag)).ToList();
                    var modsToValidate = selectedSubmods.SelectMany(s => s.Mods).Select(m => (m.FileName, m.Sha256, m.ScreenName, m.Url)).ToList();

                    Action activatePlaythroughIfNeeded = () =>
                    {
                        if (!GetState() && selectedSubmodTags.Any())
                        {
                            Program.Logger.Debug($"Playthrough '{_playthroughTag}' is not active. Activating it because submods were successfully enabled.");
                            uC_Toggle1.SetState(true);
                            uC_Toggle1_Click(this, EventArgs.Empty);
                        }
                    };

                    if (!modsToValidate.Any())
                    {
                        SubmodManager.SetActiveSubmodsForPlaythrough(_playthroughTag, selectedSubmodTags);
                        MessageBox.Show(LocalizationService.GetString("UM_SubmodsUpdated"), LocalizationService.GetString("UM_AppTitle"), MessageBoxButtons.OK, MessageBoxIcon.Information);
                        activatePlaythroughIfNeeded();
                        return;
                    }

                    this.Cursor = Cursors.WaitCursor;
                    BtnSubmods.Enabled = false;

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
                        Text = "Validating sub-mod files...",
                        Dock = DockStyle.Fill,
                        TextAlign = ContentAlignment.MiddleCenter
                    };
                    statusForm.Controls.Add(statusLabel);
                    statusForm.Show(this.FindForm());

                    var progress = new Progress<string>(update =>
                    {
                        statusLabel.Text = update;
                    });

                    try
                    {
                        var verificationResult = await Task.Run(() => AttilaModManager.VerifyModFiles(modsToValidate, progress, _gameType));

                        if (verificationResult.MissingFiles.Any())
                        {
                            var sb = new StringBuilder();
                            sb.Append("You are missing these required sub-mod files:\n");
                            foreach (var (fileName, screenName, url, game) in verificationResult.MissingFiles)
                            {
                                string line = $"- {AttilaModManager.GetGameLabel(game)} {(string.IsNullOrEmpty(screenName) ? fileName : $"{screenName} ({fileName})")}";
                                if (!string.IsNullOrEmpty(url))
                                {
                                    line += $"\n  {url}";
                                }
                                sb.Append(line + "\n");
                            }
                            ShowClickableMessageBox(sb.ToString(), "Crusader Conflicts: Missing Sub-Mod Files!");
                            return;
                        }

                        if (verificationResult.MismatchedFiles.Any())
                        {
                            var sb = new StringBuilder();
                            sb.Append("One or more required sub-mod files have different versions than expected.\n");
                            sb.Append("\nThis is informational only: the Crusader Conflicts mappers have not yet been updated to the latest version of these sub-mod files. They may still work fine, so you can safely ignore this and continue.\n");
                            sb.Append("\nMismatched files:\n");
                            foreach (var (fileName, _, screenName, url) in verificationResult.MismatchedFiles)
                            {
                                string line = $"- {(string.IsNullOrEmpty(screenName) ? fileName : $"{screenName} ({fileName})")}";
                                if (!string.IsNullOrEmpty(url))
                                {
                                    line += $"\n  {url}";
                                }
                                sb.Append(line + "\n");
                            }
                            sb.Append("\nDo you want to activate these sub-mods anyway?\n");

                            var dialogResult = ShowClickableWarningDialog(sb.ToString(), "Crusader Conflicts: Sub-Mod Version Info", MessageBoxButtons.YesNo, SystemIcons.Information);

                            if (dialogResult == DialogResult.No)
                            {
                                return;
                            }
                        }

                        SubmodManager.SetActiveSubmodsForPlaythrough(_playthroughTag, selectedSubmodTags);
                        MessageBox.Show(LocalizationService.GetString("UM_ModsUpdated"), LocalizationService.GetString("UM_AppTitle"), MessageBoxButtons.OK, MessageBoxIcon.Information);
                        activatePlaythroughIfNeeded();
                    }
                    finally
                    {
                        statusForm.Close();
                        this.Cursor = Cursors.Default;
                        BtnSubmods.Enabled = true;
                    }
                }
            }
        }
    }

}

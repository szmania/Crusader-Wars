using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Runtime.Versioning;
using System.Windows.Forms;

namespace CrusaderWars.client.Options
{
    [SupportedOSPlatform("windows")]
    public partial class UC_CommandersAndKnightsOptions : UserControl, ILocalizableForm
    {
        private List<NumericUpDown> commanderControls;
        private List<NumericUpDown> knightControls;

        public UC_CommandersAndKnightsOptions()
        {
            InitializeComponent();


            // Set Prisoner Chance labels/controls to a distinct color since they are
            // a separate roll (not part of the 100% wound/death total)
            var prisonerColor = Color.DarkCyan;
            lblCommanderPrisoner.ForeColor = prisonerColor;
            numCommanderPrisoner.ForeColor = prisonerColor;
            lblKnightPrisoner.ForeColor = prisonerColor;
            numKnightPrisoner.ForeColor = prisonerColor;

            // Adjust table layouts for better alignment and add tooltips
            AdjustTableLayouts();

            commanderControls = new List<NumericUpDown>
            {
                numCommanderWounded, numCommanderSeverelyInjured, numCommanderBrutallyMauled,
                numCommanderMaimed, numCommanderOneLegged, numCommanderOneEyed, numCommanderDisfigured, numCommanderSlain
            };

            knightControls = new List<NumericUpDown>
            {
                numKnightWounded, numKnightSeverelyInjured, numKnightBrutallyMauled,
                numKnightMaimed, numKnightOneLegged, numKnightOneEyed, numKnightDisfigured, numKnightSlain
            };

            // Add event handler for CombineKnights dropdown
            comboCombineKnights.SelectedIndexChanged += comboCombineKnights_SelectedIndexChanged;

            // Initial subscription
            SubscribeEventHandlers();

            // Set default values
            SetDefaults();
        }

        private bool _combineKnightsChanged = false;

        private void comboCombineKnights_SelectedIndexChanged(object? sender, EventArgs e)
        {
            _combineKnightsChanged = true;
        }

        public void SaveCombineKnightsSetting()
        {
            if (_combineKnightsChanged)
            {
                ModOptions.optionsValuesCollection["CombineKnights"] = comboCombineKnights.SelectedItem.ToString();
            }
        }

        [System.ComponentModel.Browsable(false)]
        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        public string CombineKnightsValue
        {
            get { return comboCombineKnights.SelectedItem?.ToString() ?? "Disabled"; }
            set { comboCombineKnights.SelectedItem = value; }
        }

        public void UnsubscribeEventHandlers()
        {
            foreach (var control in commanderControls)
            {
                control.ValueChanged -= Commander_ValueChanged;
            }
            foreach (var control in knightControls)
            {
                control.ValueChanged -= Knight_ValueChanged;
            }
        }

        public void SubscribeEventHandlers()
        {
            foreach (var control in commanderControls)
            {
                control.ValueChanged += Commander_ValueChanged;
            }
            foreach (var control in knightControls)
            {
                control.ValueChanged += Knight_ValueChanged;
            }
        }

        private void Commander_ValueChanged(object? sender, EventArgs e)
        {
            if (sender is not NumericUpDown changedControl) return;

            int total = commanderControls.Sum(c => (int)c.Value);

            if (total > 100)
            {
                // Prevent the change by reducing the value that was just increased
                int excess = total - 100;
                changedControl.Value -= excess;
            }

            UpdateCommanderTotal();
        }

        private void Knight_ValueChanged(object? sender, EventArgs e)
        {
            if (sender is not NumericUpDown changedControl) return;

            int total = knightControls.Sum(c => (int)c.Value);

            if (total > 100)
            {
                // Prevent the change by reducing the value that was just increased
                int excess = total - 100;
                changedControl.Value -= excess;
            }

            UpdateKnightTotal();
        }

        public void UpdateCommanderTotal()
        {
            int total = commanderControls.Sum(c => (int)c.Value);
            lblCommanderTotal.Text = LocalizationService.GetString("TotalPercent", total);
            lblCommanderTotal.ForeColor = total == 100 ? Color.White : Color.Red;
        }

        public void UpdateKnightTotal()
        {
            int total = knightControls.Sum(c => (int)c.Value);
            lblKnightTotal.Text = LocalizationService.GetString("TotalPercent", total);
            lblKnightTotal.ForeColor = total == 100 ? Color.White : Color.Red;
        }

        public void SetDefaults()
        {
            // Commander Defaults
            numCommanderWounded.Value = 65;
            numCommanderSeverelyInjured.Value = 10;
            numCommanderBrutallyMauled.Value = 5;
            numCommanderMaimed.Value = 5;
            numCommanderOneLegged.Value = 2;
            numCommanderOneEyed.Value = 3;
            numCommanderDisfigured.Value = 2;
            numCommanderSlain.Value = 8;
            numCommanderPrisoner.Value = 60;

            // Knight Defaults
            numKnightWounded.Value = 65;
            numKnightSeverelyInjured.Value = 10;
            numKnightBrutallyMauled.Value = 5;
            numKnightMaimed.Value = 5;
            numKnightOneLegged.Value = 2;
            numKnightOneEyed.Value = 3;
            numKnightDisfigured.Value = 2;
            numKnightSlain.Value = 8;
            numKnightPrisoner.Value = 60;

            // Knight Settings Defaults
            comboCombineKnights.SelectedItem = "Disabled";

            UpdateCommanderTotal();
            UpdateKnightTotal();
        }

        // Re-applies localized labels and tooltips after a language switch (ILocalizableControl).
        // Totals are refreshed through Update*Total so the "Total: N%" caption re-localizes too.
        public void ApplyLocalization()
        {
            groupCommanders.Text = LocalizationService.GetString("LabelWoundGroup");
            lblCommanderHeader.Text = LocalizationService.GetString("LabelCommandersHeader");
            lblKnightHeader.Text = LocalizationService.GetString("LabelKnightsHeader");

            lblCommanderWounded.Text = LocalizationService.GetString("LabelWoundedPct");
            lblCommanderSeverelyInjured.Text = LocalizationService.GetString("LabelSeverelyInjuredPct");
            lblCommanderBrutallyMauled.Text = LocalizationService.GetString("LabelBrutallyMauledPct");
            lblCommanderMaimed.Text = LocalizationService.GetString("LabelMaimedPct");
            lblCommanderOneLegged.Text = LocalizationService.GetString("LabelOneLeggedPct");
            lblCommanderOneEyed.Text = LocalizationService.GetString("LabelOneEyedPct");
            lblCommanderDisfigured.Text = LocalizationService.GetString("LabelDisfiguredPct");
            lblCommanderSlain.Text = LocalizationService.GetString("LabelSlainPct");
            lblCommanderPrisoner.Text = LocalizationService.GetString("LabelPrisonerChancePct");

            lblKnightWounded.Text = LocalizationService.GetString("LabelWoundedPct");
            lblKnightSeverelyInjured.Text = LocalizationService.GetString("LabelSeverelyInjuredPct");
            lblKnightBrutallyMauled.Text = LocalizationService.GetString("LabelBrutallyMauledPct");
            lblKnightMaimed.Text = LocalizationService.GetString("LabelMaimedPct");
            lblKnightOneLegged.Text = LocalizationService.GetString("LabelOneLeggedPct");
            lblKnightOneEyed.Text = LocalizationService.GetString("LabelOneEyedPct");
            lblKnightDisfigured.Text = LocalizationService.GetString("LabelDisfiguredPct");
            lblKnightSlain.Text = LocalizationService.GetString("LabelSlainPct");
            lblKnightPrisoner.Text = LocalizationService.GetString("LabelPrisonerChancePct");

            groupKnightsSettings.Text = LocalizationService.GetString("LabelKnightSettings");
            lblCombineKnights.Text = LocalizationService.GetString("LabelCombineKnights");
            btnReset.Text = LocalizationService.GetString("LabelResetToDefaults");

            ApplyLocalizedTooltips();
            UpdateCommanderTotal();
            UpdateKnightTotal();
        }

        // Centralized tooltip texts so they can be re-applied on language change.
        [SupportedOSPlatform("windows")]
        private void ApplyLocalizedTooltips()
        {
            string prisonerTip = LocalizationService.GetString("TooltipPrisonerChance");
            toolTip1.SetToolTip(groupCommanders, LocalizationService.GetString("TooltipGroupCommanders"));
            toolTip1.SetToolTip(groupKnightsSettings, LocalizationService.GetString("TooltipGroupKnightsSettings"));

            toolTip1.SetToolTip(lblCommanderWounded, LocalizationService.GetString("TooltipCmdrWounded"));
            toolTip1.SetToolTip(lblCommanderSeverelyInjured, LocalizationService.GetString("TooltipCmdrSeverelyInjured"));
            toolTip1.SetToolTip(lblCommanderBrutallyMauled, LocalizationService.GetString("TooltipCmdrBrutallyMauled"));
            toolTip1.SetToolTip(lblCommanderMaimed, LocalizationService.GetString("TooltipCmdrMaimed"));
            toolTip1.SetToolTip(lblCommanderOneLegged, LocalizationService.GetString("TooltipCmdrOneLegged"));
            toolTip1.SetToolTip(lblCommanderOneEyed, LocalizationService.GetString("TooltipCmdrOneEyed"));
            toolTip1.SetToolTip(lblCommanderDisfigured, LocalizationService.GetString("TooltipCmdrDisfigured"));

            toolTip1.SetToolTip(lblKnightWounded, LocalizationService.GetString("TooltipKnightWounded"));
            toolTip1.SetToolTip(lblKnightSeverelyInjured, LocalizationService.GetString("TooltipKnightSeverelyInjured"));
            toolTip1.SetToolTip(lblKnightBrutallyMauled, LocalizationService.GetString("TooltipKnightBrutallyMauled"));
            toolTip1.SetToolTip(lblKnightMaimed, LocalizationService.GetString("TooltipKnightMaimed"));
            toolTip1.SetToolTip(lblKnightOneLegged, LocalizationService.GetString("TooltipKnightOneLegged"));
            toolTip1.SetToolTip(lblKnightOneEyed, LocalizationService.GetString("TooltipKnightOneEyed"));
            toolTip1.SetToolTip(lblKnightDisfigured, LocalizationService.GetString("TooltipKnightDisfigured"));
            toolTip1.SetToolTip(numCommanderSlain, LocalizationService.GetString("TooltipSlainCommander"));
            toolTip1.SetToolTip(numKnightSlain, LocalizationService.GetString("TooltipSlainKnight"));
            toolTip1.SetToolTip(lblCommanderPrisoner, prisonerTip);
            toolTip1.SetToolTip(numCommanderPrisoner, prisonerTip);
            toolTip1.SetToolTip(lblKnightPrisoner, prisonerTip);
            toolTip1.SetToolTip(numKnightPrisoner, prisonerTip);
            toolTip1.SetToolTip(lblCombineKnights, LocalizationService.GetString("TooltipCombineKnights"));
            toolTip1.SetToolTip(btnReset, LocalizationService.GetString("TooltipBtnReset"));
        }

        private void btnReset_Click(object sender, EventArgs e)
        {
            UnsubscribeEventHandlers(); // Temporarily disable event handlers
            SetDefaults();              // Set all default values
            SubscribeEventHandlers();   // Re-enable event handlers

            // Manually update totals to reflect the newly set defaults
            UpdateCommanderTotal();
            UpdateKnightTotal();
        }

        [SupportedOSPlatform("windows")]
        private void AdjustTableLayouts()
        {
            // Tooltips are centralized in ApplyLocalizedTooltips so a language switch can re-apply them.
            ApplyLocalizedTooltips();


            // Add padding for better vertical alignment
            tableCommanders.Padding = new Padding(0, 5, 0, 0);

            // Ensure controls are properly anchored in the combined tableCommanders
            foreach (Control control in tableCommanders.Controls)
            {
                if (control is Label && control.Name != "lblCommanderTotal" && control.Name != "lblKnightTotal" && control.Name != "lblCommanderHeader" && control.Name != "lblKnightHeader") // Exclude total and header labels
                {
                    control.Anchor = AnchorStyles.Left;
                }
                else if (control.Name == "lblCommanderTotal" || control.Name == "lblKnightTotal") // Both total labels
                {
                    control.Anchor = AnchorStyles.Right;
                }
                else if (control.Name == "lblCommanderHeader" || control.Name == "lblKnightHeader") // Both header labels
                {
                    control.Anchor = AnchorStyles.Left; // CHANGE THIS LINE: from AnchorStyles.None to AnchorStyles.Left
                }
                else if (control is NumericUpDown)
                {
                    control.Anchor = AnchorStyles.Left;
                }
            }
        }

        [SupportedOSPlatform("windows")]
        public bool IsCommanderTotalValid()
        {
            return commanderControls.Sum(c => (int)c.Value) == 100;
        }

        [SupportedOSPlatform("windows")]
        public bool IsKnightTotalValid()
        {
            return knightControls.Sum(c => (int)c.Value) == 100;
        }

        [SupportedOSPlatform("windows")]
        public int GetCommanderTotal()
        {
            return commanderControls.Sum(c => (int)c.Value);
        }

        [SupportedOSPlatform("windows")]
        public int GetKnightTotal()
        {
            return knightControls.Sum(c => (int)c.Value);
        }

        [SupportedOSPlatform("windows")]
        public int GetCommanderSlainChance() => (int)numCommanderSlain.Value;
        [SupportedOSPlatform("windows")]
        public int GetKnightSlainChance() => (int)numKnightSlain.Value;
        [SupportedOSPlatform("windows")]
        public int GetCommanderPrisonerChance() => (int)numCommanderPrisoner.Value;
        [SupportedOSPlatform("windows")]
        public int GetKnightPrisonerChance() => (int)numKnightPrisoner.Value;
    }
}

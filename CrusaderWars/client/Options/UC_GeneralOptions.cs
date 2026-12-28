using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Runtime.Versioning;

namespace CrusaderWars.client
{
    [SupportedOSPlatform("windows")]
    public partial class UC_GeneralOptions : UserControl, ILocalizableForm
    {
        public UC_GeneralOptions()
        {
            InitializeComponent();

        }

        // Methods to get values from controls
        [SupportedOSPlatform("windows")]
        public string GetCloseCK3() => OptionSelection_CloseCK3.SelectedItem?.ToString() ?? "Enabled";
        [SupportedOSPlatform("windows")]
        public string GetCloseAttila() => OptionSelection_CloseAttila.SelectedItem?.ToString() ?? "Enabled";
        [SupportedOSPlatform("windows")]
        // "Close Total War game after battle" shares the same dropdown as the legacy CloseAttila option.
        public string GetCloseTotalWarGame() => GetCloseAttila();
        [SupportedOSPlatform("windows")]
        public string GetFullArmies() => OptionSelection_FullArmies.SelectedItem?.ToString() ?? "Disabled";
        [SupportedOSPlatform("windows")]
        public string GetTimeLimit() => OptionSelection_TimeLimit.SelectedItem?.ToString() ?? "Enabled";
        [SupportedOSPlatform("windows")]
        public string GetBattleMapsSize() => OptionSelection_BattleMapsSize.SelectedItem?.ToString() ?? "Dynamic";
        [SupportedOSPlatform("windows")]
        public string GetDefensiveDeployables() => OptionSelection_DefensiveDeployables.SelectedItem?.ToString() ?? "Enabled";
        [SupportedOSPlatform("windows")]
        public string GetUnitCards() => OptionSelection_UnitCards.SelectedItem?.ToString() ?? "Enabled";
        [SupportedOSPlatform("windows")]
        public string GetSeparateArmies() => OptionSelection_SeparateArmies.SelectedItem?.ToString() ?? "Friendly Only";
        [SupportedOSPlatform("windows")]
        public string GetSiegeEnginesInFieldBattles() => OptionSelection_SiegeEngines.SelectedItem?.ToString() ?? "Enabled";
        [SupportedOSPlatform("windows")]
        public string GetShowPostBattleReport() => OptionSelection_ShowPostBattleReport.SelectedItem?.ToString() ?? "Enabled";
        [SupportedOSPlatform("windows")]
        public string GetSendAnonymousTelemetry() => OptionSelection_SendTelemetry.SelectedItem?.ToString() ?? "Enabled";
        public string GetMultiplayerMode() => OptionSelection_MultiplayerMode.SelectedItem?.ToString() ?? "Disabled";
        public string GetHybridCulturePopup() => OptionSelection_HybridCulturePopup.SelectedItem?.ToString() ?? "Disabled";

        public string GetCoastalBattleFrequency() => OptionSelection_CoastalBattleFrequency.SelectedItem?.ToString() ?? "30";

        public void SetCoastalBattleFrequency(string value) { OptionSelection_CoastalBattleFrequency.SelectedItem = value; if (OptionSelection_CoastalBattleFrequency.SelectedItem == null) OptionSelection_CoastalBattleFrequency.SelectedIndex = 0; }

        public string GetRiverCrossingBattleFrequency() => OptionSelection_RiverCrossingBattleFrequency.SelectedItem?.ToString() ?? "75";

        public void SetRiverCrossingBattleFrequency(string value) { OptionSelection_RiverCrossingBattleFrequency.SelectedItem = value; if (OptionSelection_RiverCrossingBattleFrequency.SelectedItem == null) OptionSelection_RiverCrossingBattleFrequency.SelectedIndex = 0; }

        [SupportedOSPlatform("windows")]
        public string GetOptInPreReleases() => OptionSelection_OptInPreReleases.SelectedItem?.ToString() ?? "Enabled";

        // Re-applies localized labels and tooltips after a language switch (ILocalizableForm).
        // Only the text is refreshed — the selected values and their order are untouched.
        public void ApplyLocalization()
        {
            label_CloseCK3.Text = LocalizationService.GetString("LabelCloseCK3");
            label1.Text = LocalizationService.GetString("LabelDynamicUnitCardsNames");
            label6.Text = LocalizationService.GetString("LabelBattlesTimeLimit");
            label5.Text = LocalizationService.GetString("LabelUseStartingArmies");
            label4.Text = LocalizationService.GetString("LabelCloseTotalWarGame");
            label7.Text = LocalizationService.GetString("LabelBattleMapsSize");
            label8.Text = LocalizationService.GetString("LabelDefensiveDeployables");
            label2.Text = LocalizationService.GetString("LabelArmiesControl");
            label_SiegeEngines.Text = LocalizationService.GetString("LabelSiegeEnginesInFieldBattles");
            label_ShowPostBattleReport.Text = LocalizationService.GetString("LabelShowPostBattleReport");
            label_SendTelemetry.Text = LocalizationService.GetString("LabelSendAnonymousTelemetry");
            label_OptInPreReleases.Text = LocalizationService.GetString("LabelOptInPreReleases");
            label_HybridCulturePopup.Text = LocalizationService.GetString("LabelHybridCulturePopup");
            label_CoastalBattleFrequency.Text = LocalizationService.GetString("LabelCoastalBattleFrequency");
            label_RiverCrossingBattleFrequency.Text = LocalizationService.GetString("LabelRiverCrossingBattleFrequency");
            label_MultiplayerMode.Text = LocalizationService.GetString("LabelMultiplayerMode");

            General_ToopTip.SetToolTip(OptionSelection_CloseCK3, LocalizationService.GetString("TooltipCloseCK3"));
            General_ToopTip.SetToolTip(OptionSelection_CloseAttila, LocalizationService.GetString("TooltipCloseTotalWarGame"));
            General_ToopTip.SetToolTip(OptionSelection_FullArmies, LocalizationService.GetString("TooltipFullArmies"));
            General_ToopTip.SetToolTip(OptionSelection_TimeLimit, LocalizationService.GetString("TooltipBattlesTimeLimit"));
            General_ToopTip.SetToolTip(OptionSelection_BattleMapsSize, LocalizationService.GetString("TooltipBattleMapsSize"));
            General_ToopTip.SetToolTip(OptionSelection_DefensiveDeployables, LocalizationService.GetString("TooltipDefensiveDeployables"));
            General_ToopTip.SetToolTip(OptionSelection_UnitCards, LocalizationService.GetString("TooltipDynamicUnitCardsNames"));
            General_ToopTip.SetToolTip(OptionSelection_SeparateArmies, LocalizationService.GetString("TooltipArmiesControl"));
            General_ToopTip.SetToolTip(OptionSelection_SiegeEngines, LocalizationService.GetString("TooltipSiegeEnginesInFieldBattles"));
            General_ToopTip.SetToolTip(OptionSelection_ShowPostBattleReport, LocalizationService.GetString("TooltipShowPostBattleReport"));
            General_ToopTip.SetToolTip(OptionSelection_SendTelemetry, LocalizationService.GetString("TooltipSendAnonymousTelemetry"));
            General_ToopTip.SetToolTip(OptionSelection_OptInPreReleases, LocalizationService.GetString("TooltipOptInPreReleases"));
            General_ToopTip.SetToolTip(OptionSelection_HybridCulturePopup, LocalizationService.GetString("TooltipHybridCulturePopup"));
            General_ToopTip.SetToolTip(OptionSelection_CoastalBattleFrequency, LocalizationService.GetString("TooltipCoastalBattleFrequency"));
            General_ToopTip.SetToolTip(OptionSelection_RiverCrossingBattleFrequency, LocalizationService.GetString("TooltipRiverCrossingBattleFrequency"));
            General_ToopTip.SetToolTip(OptionSelection_MultiplayerMode, LocalizationService.GetString("TooltipMultiplayerMode"));
        }

        // Methods to set values of controls
        public void SetCloseCK3(string value) { OptionSelection_CloseCK3.SelectedItem = value; }
        public void SetMultiplayerMode(string value) { OptionSelection_MultiplayerMode.SelectedItem = value; if (OptionSelection_MultiplayerMode.SelectedItem == null) OptionSelection_MultiplayerMode.SelectedIndex = 1; }
        public void SetCloseAttila(string value) { OptionSelection_CloseAttila.SelectedItem = value; }
        // "Close Total War game after battle" shares the same dropdown as the legacy CloseAttila option.
        public void SetCloseTotalWarGame(string value) { SetCloseAttila(value); }
        public void SetFullArmies(string value) { OptionSelection_FullArmies.SelectedItem = value; }
        public void SetTimeLimit(string value) { OptionSelection_TimeLimit.SelectedItem = value; }
        public void SetBattleMapsSize(string value) { OptionSelection_BattleMapsSize.SelectedItem = value; }
        public void SetDefensiveDeployables(string value) { OptionSelection_DefensiveDeployables.SelectedItem = value; }
        public void SetUnitCards(string value) { OptionSelection_UnitCards.SelectedItem = value; }
        public void SetSeparateArmies(string value) { OptionSelection_SeparateArmies.SelectedItem = value; }
        public void SetSiegeEnginesInFieldBattles(string value) { OptionSelection_SiegeEngines.SelectedItem = value; }
        public void SetShowPostBattleReport(string value) { OptionSelection_ShowPostBattleReport.SelectedItem = value; }
        public void SetSendAnonymousTelemetry(string value) { OptionSelection_SendTelemetry.SelectedItem = value; if (OptionSelection_SendTelemetry.SelectedItem == null) OptionSelection_SendTelemetry.SelectedIndex = 0; }
        public void SetOptInPreReleases(string value) { OptionSelection_OptInPreReleases.SelectedItem = value; if (OptionSelection_OptInPreReleases.SelectedItem == null) OptionSelection_OptInPreReleases.SelectedIndex = 0; }
        public void SetHybridCulturePopup(string value) { OptionSelection_HybridCulturePopup.SelectedItem = value; if (OptionSelection_HybridCulturePopup.SelectedItem == null) OptionSelection_HybridCulturePopup.SelectedIndex = 0; }
    }
}

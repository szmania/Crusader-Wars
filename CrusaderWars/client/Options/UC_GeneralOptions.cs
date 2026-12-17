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
    public partial class UC_GeneralOptions : UserControl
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
        public string GetHybridCulturePopup() => OptionSelection_HybridCulturePopup.SelectedItem?.ToString() ?? "Disabled";

        public string GetCoastalBattleFrequency() => OptionSelection_CoastalBattleFrequency.SelectedItem?.ToString() ?? "30";

        public void SetCoastalBattleFrequency(string value) { OptionSelection_CoastalBattleFrequency.SelectedItem = value; if (OptionSelection_CoastalBattleFrequency.SelectedItem == null) OptionSelection_CoastalBattleFrequency.SelectedIndex = 0; }

        public string GetRiverCrossingBattleFrequency() => OptionSelection_RiverCrossingBattleFrequency.SelectedItem?.ToString() ?? "75";

        public void SetRiverCrossingBattleFrequency(string value) { OptionSelection_RiverCrossingBattleFrequency.SelectedItem = value; if (OptionSelection_RiverCrossingBattleFrequency.SelectedItem == null) OptionSelection_RiverCrossingBattleFrequency.SelectedIndex = 0; }

        [SupportedOSPlatform("windows")]
        public string GetOptInPreReleases() => OptionSelection_OptInPreReleases.SelectedItem?.ToString() ?? "Enabled";

        // Methods to set values of controls
        [SupportedOSPlatform("windows")]
        public void SetCloseCK3(string value) { OptionSelection_CloseCK3.SelectedItem = value; }
        [SupportedOSPlatform("windows")]
        public void SetCloseAttila(string value) { OptionSelection_CloseAttila.SelectedItem = value; }
        [SupportedOSPlatform("windows")]
        public void SetCloseTotalWarGame(string value) { SetCloseAttila(value); }
        [SupportedOSPlatform("windows")]
        public void SetFullArmies(string value) { OptionSelection_FullArmies.SelectedItem = value; }
        [SupportedOSPlatform("windows")]
        public void SetTimeLimit(string value) { OptionSelection_TimeLimit.SelectedItem = value; }
        [SupportedOSPlatform("windows")]
        public void SetBattleMapsSize(string value) { OptionSelection_BattleMapsSize.SelectedItem = value; }
        [SupportedOSPlatform("windows")]
        public void SetDefensiveDeployables(string value) { OptionSelection_DefensiveDeployables.SelectedItem = value; }
        [SupportedOSPlatform("windows")]
        public void SetUnitCards(string value) { OptionSelection_UnitCards.SelectedItem = value; }
        [SupportedOSPlatform("windows")]
        public void SetSeparateArmies(string value) { OptionSelection_SeparateArmies.SelectedItem = value; }
        [SupportedOSPlatform("windows")]
        public void SetSiegeEnginesInFieldBattles(string value) { OptionSelection_SiegeEngines.SelectedItem = value; }
        [SupportedOSPlatform("windows")]
        public void SetShowPostBattleReport(string value) { OptionSelection_ShowPostBattleReport.SelectedItem = value; }
        [SupportedOSPlatform("windows")]
        public void SetSendAnonymousTelemetry(string value) { OptionSelection_SendTelemetry.SelectedItem = value; if (OptionSelection_SendTelemetry.SelectedItem == null) OptionSelection_SendTelemetry.SelectedIndex = 0; }

        [SupportedOSPlatform("windows")]
        public void SetOptInPreReleases(string value) { OptionSelection_OptInPreReleases.SelectedItem = value; if (OptionSelection_OptInPreReleases.SelectedItem == null) OptionSelection_OptInPreReleases.SelectedIndex = 0; }
        public void SetHybridCulturePopup(string value) { OptionSelection_HybridCulturePopup.SelectedItem = value; if (OptionSelection_HybridCulturePopup.SelectedItem == null) OptionSelection_HybridCulturePopup.SelectedIndex = 0; }
    }
}

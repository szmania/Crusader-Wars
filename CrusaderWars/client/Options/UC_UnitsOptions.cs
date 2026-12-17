using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace CrusaderWars.client
{
    public partial class UC_UnitsOptions : UserControl, ILocalizableForm
    {
        public UC_UnitsOptions()
        {
            InitializeComponent();

        }

        // Re-applies localized labels and tooltips after a language switch (ILocalizableForm).
        // The combo-box item lists and selected values are intentionally left untouched.
        public void ApplyLocalization()
        {
            label1.Text = LocalizationService.GetString("UnitTypeLevies");
            label2.Text = LocalizationService.GetString("UnitTypeRanged");
            label3.Text = LocalizationService.GetString("UnitTypeInfantry");
            label4.Text = LocalizationService.GetString("UnitTypeCavalry");
            label5.Text = LocalizationService.GetString("LabelBattleSizeScale");
            label6.Text = LocalizationService.GetString("LabelAutoScaleUnitsMax");
            label7.Text = LocalizationService.GetString("LabelMinimumLevySize");

            toolTip1.SetToolTip(OptionSelection_InfantryMax, LocalizationService.GetString("TooltipInfantryMax"));
            toolTip1.SetToolTip(OptionSelection_CavalryMax, LocalizationService.GetString("TooltipCavalryMax"));
            toolTip1.SetToolTip(OptionSelection_RangedMax, LocalizationService.GetString("TooltipRangedMax"));
            toolTip1.SetToolTip(OptionSelection_LeviesMax, LocalizationService.GetString("TooltipLeviesMax"));
            toolTip1.SetToolTip(OptionSelection_BattleSizeScale, LocalizationService.GetString("TooltipBattleSizeScale"));
            toolTip1.SetToolTip(OptionSelection_AutoScale, LocalizationService.GetString("TooltipAutoScaleUnitsMax"));
            toolTip1.SetToolTip(OptionSelection_LevyMinSize, LocalizationService.GetString("TooltipMinimumLevySize"));
        }
    }
}

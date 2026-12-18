using System.Drawing;
using System.Windows.Forms;

namespace CrusaderWars.client.MacSetup.Steps
{
    public partial class SteamConfigStepControl : UserControl
    {
        public SteamConfigStepControl()
        {
            InitializeComponent();
        }

        public void SetStatus(string message, bool success)
        {
            lblSteamConfigStatus.Text = message;
            lblSteamConfigStatus.ForeColor = success ? Color.Green : Color.Black;
        }
    }
}

using System.Drawing;
using System.Windows.Forms;

namespace CrusaderWars.client.MacSetup.Steps
{
    public partial class ModSymlinkStepControl : UserControl
    {
        public ModSymlinkStepControl()
        {
            InitializeComponent();
        }

        public void SetStatus(string message, bool success)
        {
            lblModSymlinkStatus.Text = message;
            lblModSymlinkStatus.ForeColor = success ? Color.Green : Color.Black;
        }
    }
}

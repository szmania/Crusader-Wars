using System.Drawing;
using System.Windows.Forms;

namespace CrusaderWars.client.MacSetup.Steps
{
    public partial class ShortcutCreationStepControl : UserControl
    {
        public ShortcutCreationStepControl()
        {
            InitializeComponent();
        }

        public void SetStatus(string message, bool success)
        {
            lblShortcutStatus.Text = message;
            lblShortcutStatus.ForeColor = success ? Color.Green : Color.Black;
        }
    }
}

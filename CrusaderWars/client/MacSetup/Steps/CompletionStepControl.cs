using System.Drawing;
using System.Windows.Forms;

namespace CrusaderWars.client.MacSetup.Steps
{
    public partial class CompletionStepControl : UserControl
    {
        public CompletionStepControl()
        {
            InitializeComponent();
        }

        public void SetMessage(string message)
        {
            lblCompletionMessage.Text = message;
        }
    }
}

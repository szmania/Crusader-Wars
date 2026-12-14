namespace CrusaderWars.client.MacSetup.Steps
{
    partial class SteamConfigStepControl
    {
        private System.ComponentModel.IContainer components = null;

        protected override void Dispose(bool disposing)
        {
            if (disposing && (components != null))
            {
                components.Dispose();
            }
            base.Dispose(disposing);
        }

        private void InitializeComponent()
        {
            this.lblSteamConfigStatus = new System.Windows.Forms.Label();
            this.SuspendLayout();
            // 
            // lblSteamConfigStatus
            // 
            this.lblSteamConfigStatus.AutoSize = true;
            this.lblSteamConfigStatus.Font = new System.Drawing.Font("Microsoft Sans Serif", 9.75F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point, ((byte)(0)));
            this.lblSteamConfigStatus.Location = new System.Drawing.Point(3, 3);
            this.lblSteamConfigStatus.Name = "lblSteamConfigStatus";
            this.lblSteamConfigStatus.Size = new System.Drawing.Size(85, 16);
            this.lblSteamConfigStatus.TabIndex = 0;
            this.lblSteamConfigStatus.Text = "Steam Config";
            // 
            // SteamConfigStepControl
            // 
            this.Controls.Add(this.lblSteamConfigStatus);
            this.Name = "SteamConfigStepControl";
            this.ResumeLayout(false);
            this.PerformLayout();
        }

        private System.Windows.Forms.Label lblSteamConfigStatus;
    }
}
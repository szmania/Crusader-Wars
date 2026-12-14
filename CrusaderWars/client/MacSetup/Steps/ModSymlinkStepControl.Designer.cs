namespace CrusaderWars.client.MacSetup.Steps
{
    partial class ModSymlinkStepControl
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
            this.lblModSymlinkStatus = new System.Windows.Forms.Label();
            this.SuspendLayout();
            // 
            // lblModSymlinkStatus
            // 
            this.lblModSymlinkStatus.AutoSize = true;
            this.lblModSymlinkStatus.Font = new System.Drawing.Font("Microsoft Sans Serif", 9.75F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point, ((byte)(0)));
            this.lblModSymlinkStatus.Location = new System.Drawing.Point(3, 3);
            this.lblModSymlinkStatus.Name = "lblModSymlinkStatus";
            this.lblModSymlinkStatus.Size = new System.Drawing.Size(88, 16);
            this.lblModSymlinkStatus.TabIndex = 0;
            this.lblModSymlinkStatus.Text = "Mod Symlink";
            // 
            // ModSymlinkStepControl
            // 
            this.Controls.Add(this.lblModSymlinkStatus);
            this.Name = "ModSymlinkStepControl";
            this.ResumeLayout(false);
            this.PerformLayout();
        }

        private System.Windows.Forms.Label lblModSymlinkStatus;
    }
}
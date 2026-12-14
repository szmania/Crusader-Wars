namespace CrusaderWars.client.MacSetup.Steps
{
    partial class ShortcutCreationStepControl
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
            this.lblShortcutStatus = new System.Windows.Forms.Label();
            this.SuspendLayout();
            // 
            // lblShortcutStatus
            // 
            this.lblShortcutStatus.AutoSize = true;
            this.lblShortcutStatus.Font = new System.Drawing.Font("Microsoft Sans Serif", 9.75F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point, ((byte)(0)));
            this.lblShortcutStatus.Location = new System.Drawing.Point(3, 3);
            this.lblShortcutStatus.Name = "lblShortcutStatus";
            this.lblShortcutStatus.Size = new System.Drawing.Size(100, 16);
            this.lblShortcutStatus.TabIndex = 0;
            this.lblShortcutStatus.Text = "Shortcut Creation";
            // 
            // ShortcutCreationStepControl
            // 
            this.Controls.Add(this.lblShortcutStatus);
            this.Name = "ShortcutCreationStepControl";
            this.ResumeLayout(false);
            this.PerformLayout();
        }

        private System.Windows.Forms.Label lblShortcutStatus;
    }
}
namespace CrusaderWars.client.MacSetup.Steps
{
    partial class DetectionStepControl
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

        #region Component Designer generated code

        private void InitializeComponent()
        {
            this.lblMacCheck = new System.Windows.Forms.Label();
            this.lblWineCheck = new System.Windows.Forms.Label();
            this.lblSteamCheck = new System.Windows.Forms.Label();
            this.lblAttilaCheck = new System.Windows.Forms.Label();
            this.lblWineDistCheck = new System.Windows.Forms.Label();
            this.lblCrossOverCheck = new System.Windows.Forms.Label();
            this.SuspendLayout();
            // 
            // lblMacCheck
            // 
            this.lblMacCheck.AutoSize = true;
            this.lblMacCheck.Location = new System.Drawing.Point(20, 20);
            this.lblMacCheck.Name = "lblMacCheck";
            this.lblMacCheck.Size = new System.Drawing.Size(100, 13);
            this.lblMacCheck.TabIndex = 0;
            this.lblMacCheck.Text = "Detecting macOS...";
            // 
            // lblWineCheck
            // 
            this.lblWineCheck.AutoSize = true;
            this.lblWineCheck.Location = new System.Drawing.Point(20, 50);
            this.lblWineCheck.Name = "lblWineCheck";
            this.lblWineCheck.Size = new System.Drawing.Size(100, 13);
            this.lblWineCheck.TabIndex = 1;
            this.lblWineCheck.Text = "Detecting Wine...";
            // 
            // lblSteamCheck
            // 
            this.lblSteamCheck.AutoSize = true;
            this.lblSteamCheck.Location = new System.Drawing.Point(20, 80);
            this.lblSteamCheck.Name = "lblSteamCheck";
            this.lblSteamCheck.Size = new System.Drawing.Size(100, 13);
            this.lblSteamCheck.TabIndex = 2;
            this.lblSteamCheck.Text = "Detecting Steam...";
            // 
            // lblAttilaCheck
            // 
            this.lblAttilaCheck.AutoSize = true;
            this.lblAttilaCheck.Location = new System.Drawing.Point(20, 110);
            this.lblAttilaCheck.Name = "lblAttilaCheck";
            this.lblAttilaCheck.Size = new System.Drawing.Size(100, 13);
            this.lblAttilaCheck.TabIndex = 3;
            this.lblAttilaCheck.Text = "Detecting Attila...";
            // 
            // lblWineDistCheck
            // 
            this.lblWineDistCheck.AutoSize = true;
            this.lblWineDistCheck.Location = new System.Drawing.Point(20, 140);
            this.lblWineDistCheck.Name = "lblWineDistCheck";
            this.lblWineDistCheck.Size = new System.Drawing.Size(150, 13);
            this.lblWineDistCheck.TabIndex = 4;
            this.lblWineDistCheck.Text = "Detecting Wine Distribution...";
            // 
            // lblCrossOverCheck
            // 
            this.lblCrossOverCheck.AutoSize = true;
            this.lblCrossOverCheck.Location = new System.Drawing.Point(20, 170);
            this.lblCrossOverCheck.Name = "lblCrossOverCheck";
            this.lblCrossOverCheck.Size = new System.Drawing.Size(150, 13);
            this.lblCrossOverCheck.TabIndex = 5;
            this.lblCrossOverCheck.Text = "Detecting CrossOver...";
            // 
            // DetectionStepControl
            // 
            this.AutoScaleDimensions = new System.Drawing.SizeF(6F, 13F);
            this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
            this.Controls.Add(this.lblCrossOverCheck);
            this.Controls.Add(this.lblWineDistCheck);
            this.Controls.Add(this.lblAttilaCheck);
            this.Controls.Add(this.lblSteamCheck);
            this.Controls.Add(this.lblWineCheck);
            this.Controls.Add(this.lblMacCheck);
            this.Name = "DetectionStepControl";
            this.Size = new System.Drawing.Size(760, 316);
            this.ResumeLayout(false);
            this.PerformLayout();

        }

        #endregion

        private System.Windows.Forms.Label lblMacCheck;
        private System.Windows.Forms.Label lblWineCheck;
        private System.Windows.Forms.Label lblSteamCheck;
        private System.Windows.Forms.Label lblAttilaCheck;
        private System.Windows.Forms.Label lblWineDistCheck;
        private System.Windows.Forms.Label lblCrossOverCheck;
    }
}

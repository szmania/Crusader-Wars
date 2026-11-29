namespace CrusaderWars.client
{
    partial class CultureMappingPopup
    {
        private System.ComponentModel.IContainer components = null;

        private System.Windows.Forms.Label labelHeader;
        private System.Windows.Forms.ListBox listBoxFailures;
        private System.Windows.Forms.Label labelFailures;
        private System.Windows.Forms.TextBox textBoxSearch;
        private System.Windows.Forms.Label labelSearch;
        private System.Windows.Forms.ListBox listBoxCultures;
        private System.Windows.Forms.Label labelCultures;
        private System.Windows.Forms.CheckBox checkBoxDontAskThisCulture;
        private System.Windows.Forms.CheckBox checkBoxDontAskAny;
        private System.Windows.Forms.Label labelCountdown;
        private System.Windows.Forms.Button buttonOK;
        private System.Windows.Forms.Button buttonCancel;

        protected override void Dispose(bool disposing)
        {
            if (disposing && (components != null))
                components.Dispose();
            base.Dispose(disposing);
        }

        private void InitializeComponent()
        {
            this.labelHeader = new System.Windows.Forms.Label();
            this.labelFailures = new System.Windows.Forms.Label();
            this.listBoxFailures = new System.Windows.Forms.ListBox();
            this.labelSearch = new System.Windows.Forms.Label();
            this.textBoxSearch = new System.Windows.Forms.TextBox();
            this.labelCultures = new System.Windows.Forms.Label();
            this.listBoxCultures = new System.Windows.Forms.ListBox();
            this.checkBoxDontAskThisCulture = new System.Windows.Forms.CheckBox();
            this.checkBoxDontAskAny = new System.Windows.Forms.CheckBox();
            this.labelCountdown = new System.Windows.Forms.Label();
            this.buttonOK = new System.Windows.Forms.Button();
            this.buttonCancel = new System.Windows.Forms.Button();
            this.SuspendLayout();
            //
            // labelHeader
            //
            this.labelHeader.AutoSize = false;
            this.labelHeader.Font = new System.Drawing.Font("Microsoft Sans Serif", 10F, System.Drawing.FontStyle.Bold);
            this.labelHeader.Location = new System.Drawing.Point(12, 9);
            this.labelHeader.Size = new System.Drawing.Size(560, 40);
            this.labelHeader.Text = "The following CK3 cultures were not found in the active unit mapper. Select a matching culture for each:";
            //
            // labelFailures
            //
            this.labelFailures.AutoSize = true;
            this.labelFailures.Location = new System.Drawing.Point(12, 55);
            this.labelFailures.Text = "Unmapped cultures:";
            //
            // listBoxFailures
            //
            this.listBoxFailures.Location = new System.Drawing.Point(12, 75);
            this.listBoxFailures.Size = new System.Drawing.Size(260, 120);
            this.listBoxFailures.SelectedIndexChanged += new System.EventHandler(this.listBoxFailures_SelectedIndexChanged);
            //
            // labelSearch
            //
            this.labelSearch.AutoSize = true;
            this.labelSearch.Location = new System.Drawing.Point(290, 55);
            this.labelSearch.Text = "Search cultures:";
            //
            // textBoxSearch
            //
            this.textBoxSearch.Location = new System.Drawing.Point(290, 75);
            this.textBoxSearch.Size = new System.Drawing.Size(282, 20);
            this.textBoxSearch.TextChanged += new System.EventHandler(this.textBoxSearch_TextChanged);
            //
            // labelCultures
            //
            this.labelCultures.AutoSize = true;
            this.labelCultures.Location = new System.Drawing.Point(290, 105);
            this.labelCultures.Text = "Available cultures (by heritage):";
            //
            // listBoxCultures
            //
            this.listBoxCultures.Location = new System.Drawing.Point(290, 125);
            this.listBoxCultures.Size = new System.Drawing.Size(282, 160);
            this.listBoxCultures.DrawMode = System.Windows.Forms.DrawMode.OwnerDrawFixed;
            this.listBoxCultures.ItemHeight = 18;
            //
            // checkBoxDontAskThisCulture
            //
            this.checkBoxDontAskThisCulture.AutoSize = true;
            this.checkBoxDontAskThisCulture.Location = new System.Drawing.Point(12, 210);
            this.checkBoxDontAskThisCulture.Size = new System.Drawing.Size(260, 20);
            this.checkBoxDontAskThisCulture.Text = "Don't ask again for this hybrid culture";
            //
            // checkBoxDontAskAny
            //
            this.checkBoxDontAskAny.AutoSize = true;
            this.checkBoxDontAskAny.Location = new System.Drawing.Point(12, 236);
            this.checkBoxDontAskAny.Size = new System.Drawing.Size(260, 20);
            this.checkBoxDontAskAny.Text = "Don't ask again for any hybrid culture";
            //
            // labelCountdown
            //
            this.labelCountdown.AutoSize = true;
            this.labelCountdown.ForeColor = System.Drawing.Color.Gray;
            this.labelCountdown.Location = new System.Drawing.Point(12, 300);
            this.labelCountdown.Text = "Auto-selecting best match in 30s";
            //
            // buttonOK
            //
            this.buttonOK.Location = new System.Drawing.Point(416, 296);
            this.buttonOK.Size = new System.Drawing.Size(75, 28);
            this.buttonOK.Text = "OK";
            this.buttonOK.Click += new System.EventHandler(this.buttonOK_Click);
            //
            // buttonCancel
            //
            this.buttonCancel.Location = new System.Drawing.Point(497, 296);
            this.buttonCancel.Size = new System.Drawing.Size(75, 28);
            this.buttonCancel.Text = "Cancel";
            this.buttonCancel.Click += new System.EventHandler(this.buttonCancel_Click);
            //
            // CultureMappingPopup
            //
            this.ClientSize = new System.Drawing.Size(584, 341);
            this.Controls.Add(this.labelHeader);
            this.Controls.Add(this.labelFailures);
            this.Controls.Add(this.listBoxFailures);
            this.Controls.Add(this.labelSearch);
            this.Controls.Add(this.textBoxSearch);
            this.Controls.Add(this.labelCultures);
            this.Controls.Add(this.listBoxCultures);
            this.Controls.Add(this.checkBoxDontAskThisCulture);
            this.Controls.Add(this.checkBoxDontAskAny);
            this.Controls.Add(this.labelCountdown);
            this.Controls.Add(this.buttonOK);
            this.Controls.Add(this.buttonCancel);
            this.FormBorderStyle = System.Windows.Forms.FormBorderStyle.FixedDialog;
            this.MaximizeBox = false;
            this.MinimizeBox = false;
            this.StartPosition = System.Windows.Forms.FormStartPosition.CenterParent;
            this.Text = "Culture Mapping Required";
            this.AcceptButton = this.buttonOK;
            this.CancelButton = this.buttonCancel;
            this.ResumeLayout(false);
            this.PerformLayout();
        }
    }
}

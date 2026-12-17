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
        private System.Windows.Forms.Button buttonOK;
        private System.Windows.Forms.Button buttonCancel;
        private System.Windows.Forms.Button buttonSwap;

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
            this.buttonOK = new System.Windows.Forms.Button();
            this.buttonCancel = new System.Windows.Forms.Button();
            this.buttonSwap = new System.Windows.Forms.Button();
            this.SuspendLayout();
            //
            // labelHeader
            //
            this.labelHeader.Anchor = ((System.Windows.Forms.AnchorStyles)(((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Left) | System.Windows.Forms.AnchorStyles.Right)));
            this.labelHeader.AutoSize = false;
            this.labelHeader.Font = new System.Drawing.Font("Microsoft Sans Serif", 10F, System.Drawing.FontStyle.Bold);
            this.labelHeader.Location = new System.Drawing.Point(12, 9);
            this.labelHeader.Size = new System.Drawing.Size(856, 40);
            this.labelHeader.Text = LocalizationService.GetString("CM_Header");
            //
            // labelFailures
            //
            this.labelFailures.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Left)));
            this.labelFailures.AutoSize = true;
            this.labelFailures.Location = new System.Drawing.Point(12, 55);
            this.labelFailures.Text = LocalizationService.GetString("CM_UnmappedCultures");
            //
            // listBoxFailures
            //
            this.listBoxFailures.Anchor = ((System.Windows.Forms.AnchorStyles)(((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Bottom) | System.Windows.Forms.AnchorStyles.Left)));
            this.listBoxFailures.DrawMode = System.Windows.Forms.DrawMode.OwnerDrawFixed;
            this.listBoxFailures.ItemHeight = 15;
            this.listBoxFailures.Location = new System.Drawing.Point(12, 75);
            this.listBoxFailures.Size = new System.Drawing.Size(360, 380);
            this.listBoxFailures.SelectedIndexChanged += new System.EventHandler(this.listBoxFailures_SelectedIndexChanged);
            this.listBoxFailures.MouseEnter += new System.EventHandler(this.listBoxFailures_MouseEnter);
            this.listBoxFailures.DrawItem += new System.Windows.Forms.DrawItemEventHandler(this.listBoxFailures_DrawItem);
            //
            // labelSearch
            //
            this.labelSearch.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Left)));
            this.labelSearch.AutoSize = true;
            this.labelSearch.Location = new System.Drawing.Point(480, 55);
            this.labelSearch.Text = LocalizationService.GetString("CM_SearchLabel");
            //
            // textBoxSearch
            //
            this.textBoxSearch.Anchor = ((System.Windows.Forms.AnchorStyles)(((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Left) | System.Windows.Forms.AnchorStyles.Right)));
            this.textBoxSearch.Location = new System.Drawing.Point(480, 75);
            this.textBoxSearch.Size = new System.Drawing.Size(388, 20);
            this.textBoxSearch.TextChanged += new System.EventHandler(this.textBoxSearch_TextChanged);
            //
            // labelCultures
            //
            this.labelCultures.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Left)));
            this.labelCultures.AutoSize = true;
            this.labelCultures.Location = new System.Drawing.Point(480, 105);
            this.labelCultures.Text = LocalizationService.GetString("CM_AvailableLabel");
            //
            // listBoxCultures
            //
            this.listBoxCultures.Anchor = ((System.Windows.Forms.AnchorStyles)((((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Bottom) | System.Windows.Forms.AnchorStyles.Left) | System.Windows.Forms.AnchorStyles.Right)));
            this.listBoxCultures.Location = new System.Drawing.Point(480, 125);
            this.listBoxCultures.Size = new System.Drawing.Size(388, 380);
            this.listBoxCultures.HorizontalScrollbar = true;
            this.listBoxCultures.SelectedIndexChanged += new System.EventHandler(this.listBoxCultures_SelectedIndexChanged);
            this.listBoxCultures.MouseEnter += new System.EventHandler(this.listBoxCultures_MouseEnter);
            //
            // checkBoxDontAskThisCulture
            //
            this.checkBoxDontAskThisCulture.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Left)));
            this.checkBoxDontAskThisCulture.AutoSize = true;
            this.checkBoxDontAskThisCulture.Location = new System.Drawing.Point(12, 470);
            this.checkBoxDontAskThisCulture.Size = new System.Drawing.Size(260, 20);
            this.checkBoxDontAskThisCulture.Text = LocalizationService.GetString("CM_DontAskThis");
            //
            // checkBoxDontAskAny
            //
            this.checkBoxDontAskAny.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Left)));
            this.checkBoxDontAskAny.AutoSize = true;
            this.checkBoxDontAskAny.Location = new System.Drawing.Point(12, 496);
            this.checkBoxDontAskAny.Size = new System.Drawing.Size(260, 20);
            this.checkBoxDontAskAny.Text = LocalizationService.GetString("CM_DontAskAny");
            //
            // buttonOK
            //
            this.buttonOK.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Right)));
            this.buttonOK.Location = new System.Drawing.Point(710, 540);
            this.buttonOK.Size = new System.Drawing.Size(75, 28);
            this.buttonOK.Text = LocalizationService.GetString("OK");
            this.buttonOK.Click += new System.EventHandler(this.buttonOK_Click);
            //
            // buttonCancel
            //
            this.buttonCancel.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Right)));
            this.buttonCancel.Location = new System.Drawing.Point(793, 540);
            this.buttonCancel.Size = new System.Drawing.Size(75, 28);
            this.buttonCancel.Text = LocalizationService.GetString("Cancel");
            this.buttonCancel.Click += new System.EventHandler(this.buttonCancel_Click);
            // 
            // buttonSwap
            // 
            this.buttonSwap.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Left)));
            this.buttonSwap.Location = new System.Drawing.Point(376, 265);
            this.buttonSwap.Size = new System.Drawing.Size(92, 28);
            this.buttonSwap.Text = LocalizationService.GetString("UM_Swap");
            this.buttonSwap.UseVisualStyleBackColor = true;
            this.buttonSwap.Click += new System.EventHandler(this.buttonSwap_Click);
            //
            // CultureMappingPopup
            //
            this.ClientSize = new System.Drawing.Size(1040, 580);
            this.Controls.Add(this.labelHeader);
            this.Controls.Add(this.labelFailures);
            this.Controls.Add(this.listBoxFailures);
            this.Controls.Add(this.labelSearch);
            this.Controls.Add(this.textBoxSearch);
            this.Controls.Add(this.labelCultures);
            this.Controls.Add(this.listBoxCultures);
            this.Controls.Add(this.checkBoxDontAskThisCulture);
            this.Controls.Add(this.checkBoxDontAskAny);
            this.Controls.Add(this.buttonOK);
            this.Controls.Add(this.buttonCancel);
            this.Controls.Add(this.buttonSwap);
            this.FormBorderStyle = System.Windows.Forms.FormBorderStyle.Sizable;
            this.MaximizeBox = false;
            this.MinimizeBox = false;
            this.MinimumSize = new System.Drawing.Size(608, 380);
            this.StartPosition = System.Windows.Forms.FormStartPosition.CenterParent;
            this.Text = LocalizationService.GetString("CM_FormTitle");
            this.CancelButton = this.buttonCancel;
            this.ResumeLayout(false);
            this.PerformLayout();
        }
    }
}

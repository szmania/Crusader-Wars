namespace CrusaderWars.client.MacSetup.Steps
{
    partial class CompletionStepControl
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
            this.lblCompletionMessage = new System.Windows.Forms.Label();
            this.SuspendLayout();
            // 
            // lblCompletionMessage
            // 
            this.lblCompletionMessage.AutoSize = true;
            this.lblCompletionMessage.Font = new System.Drawing.Font("Microsoft Sans Serif", 9.75F, System.Drawing.FontStyle.Bold, System.Drawing.GraphicsUnit.Point, ((byte)(0)));
            this.lblCompletionMessage.Location = new System.Drawing.Point(3, 3);
            this.lblCompletionMessage.Name = "lblCompletionMessage";
            this.lblCompletionMessage.Size = new System.Drawing.Size(100, 16);
            this.lblCompletionMessage.TabIndex = 0;
            this.lblCompletionMessage.Text = "Completion";
            // 
            // CompletionStepControl
            // 
            this.Controls.Add(this.lblCompletionMessage);
            this.Name = "CompletionStepControl";
            this.ResumeLayout(false);
            this.PerformLayout();
        }

        private System.Windows.Forms.Label lblCompletionMessage;
    }
}
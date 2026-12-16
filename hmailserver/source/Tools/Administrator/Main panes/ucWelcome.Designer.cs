namespace hMailServer.Administrator
{
    partial class ucWelcome
    {
        /// <summary> 
        /// Required designer variable.
        /// </summary>
        private System.ComponentModel.IContainer components = null;

        /// <summary> 
        /// Clean up any resources being used.
        /// </summary>
        /// <param name="disposing">true if managed resources should be disposed; otherwise, false.</param>
        protected override void Dispose(bool disposing)
        {
            if (disposing && (components != null))
            {
                components.Dispose();
            }
            base.Dispose(disposing);
        }

        #region Component Designer generated code

        /// <summary> 
        /// Required method for Designer support - do not modify 
        /// the contents of this method with the code editor.
        /// </summary>
        private void InitializeComponent()
        {
            this.flowStatus = new System.Windows.Forms.FlowLayoutPanel();
            this.labelGettingStarted = new System.Windows.Forms.Label();
            this.flowActions = new System.Windows.Forms.FlowLayoutPanel();
            this.SuspendLayout();
            // 
            // flowActions
            // 
            this.flowActions.AutoScroll = true;
            this.flowActions.Dock = System.Windows.Forms.DockStyle.Fill;
            this.flowActions.Name = "flowActions";
            this.flowActions.TabIndex = 0;
            // 
            // labelGettingStarted
            // 
            this.labelGettingStarted.Dock = System.Windows.Forms.DockStyle.Top;
            this.labelGettingStarted.Font = new System.Drawing.Font("Segoe UI", 11.25F, System.Drawing.FontStyle.Bold);
            this.labelGettingStarted.Name = "labelGettingStarted";
            this.labelGettingStarted.Size = new System.Drawing.Size(573, 34);
            this.labelGettingStarted.TabIndex = 1;
            this.labelGettingStarted.Text = "What do you want to do?";
            // 
            // flowStatus
            // 
            this.flowStatus.Dock = System.Windows.Forms.DockStyle.Top;
            this.flowStatus.Name = "flowStatus";
            this.flowStatus.Size = new System.Drawing.Size(573, 88);
            this.flowStatus.TabIndex = 2;
            // 
            // ucWelcome
            // 
            this.AutoScaleDimensions = new System.Drawing.SizeF(6F, 13F);
            this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
            this.Controls.Add(this.flowActions);
            this.Controls.Add(this.labelGettingStarted);
            this.Controls.Add(this.flowStatus);
            this.Name = "ucWelcome";
            this.Padding = new System.Windows.Forms.Padding(6, 10, 0, 0);
            this.Size = new System.Drawing.Size(573, 447);
            this.ResumeLayout(false);

        }

        #endregion

        private System.Windows.Forms.FlowLayoutPanel flowStatus;
        private System.Windows.Forms.Label labelGettingStarted;
        private System.Windows.Forms.FlowLayoutPanel flowActions;
    }
}

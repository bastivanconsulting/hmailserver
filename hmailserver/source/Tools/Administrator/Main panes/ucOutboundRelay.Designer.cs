namespace hMailServer.Administrator
{
    partial class ucOutboundRelay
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
         this.labelName = new System.Windows.Forms.Label();
         this.textName = new hMailServer.Shared.ucText();
         this.checkActive = new hMailServer.Administrator.Controls.ucCheckbox();
         this.labelHostName = new System.Windows.Forms.Label();
         this.textHostName = new hMailServer.Shared.ucText();
         this.labelPort = new System.Windows.Forms.Label();
         this.textPort = new hMailServer.Shared.ucText();
         this.labelPriority = new System.Windows.Forms.Label();
         this.textPriority = new hMailServer.Shared.ucText();
         this.labelConnectionSecurity = new System.Windows.Forms.Label();
         this.comboConnectionSecurity = new hMailServer.Administrator.Controls.ucComboBox();
         this.checkRequiresAuthentication = new hMailServer.Administrator.Controls.ucCheckbox();
         this.labelUsername = new System.Windows.Forms.Label();
         this.textUsername = new hMailServer.Shared.ucText();
         this.labelPassword = new System.Windows.Forms.Label();
         this.textPassword = new hMailServer.Administrator.Controls.ucPassword();
         this.SuspendLayout();
         // 
         // labelName
         // 
         this.labelName.AutoSize = true;
         this.labelName.Location = new System.Drawing.Point(31, 32);
         this.labelName.Name = "labelName";
         this.labelName.Size = new System.Drawing.Size(80, 17);
         this.labelName.TabIndex = 0;
         this.labelName.Text = "Name";
         // 
         // textName
         // 
         this.textName.Location = new System.Drawing.Point(33, 48);
         this.textName.Name = "textName";
         this.textName.Number = 0;
         this.textName.Number64 = ((long)(0));
         this.textName.Numeric = false;
         this.textName.Size = new System.Drawing.Size(200, 20);
         this.textName.TabIndex = 1;
         // 
         // checkActive
         // 
         this.checkActive.AutoSize = true;
         this.checkActive.Location = new System.Drawing.Point(260, 50);
         this.checkActive.Name = "checkActive";
         this.checkActive.Size = new System.Drawing.Size(80, 17);
         this.checkActive.TabIndex = 2;
         this.checkActive.Text = "Enabled";
         this.checkActive.UseVisualStyleBackColor = true;
         // 
         // labelHostName
         // 
         this.labelHostName.AutoSize = true;
         this.labelHostName.Location = new System.Drawing.Point(31, 78);
         this.labelHostName.Name = "labelHostName";
         this.labelHostName.Size = new System.Drawing.Size(80, 17);
         this.labelHostName.TabIndex = 3;
         this.labelHostName.Text = "Host name";
         // 
         // textHostName
         // 
         this.textHostName.Location = new System.Drawing.Point(33, 94);
         this.textHostName.Name = "textHostName";
         this.textHostName.Number = 0;
         this.textHostName.Number64 = ((long)(0));
         this.textHostName.Numeric = false;
         this.textHostName.Size = new System.Drawing.Size(200, 20);
         this.textHostName.TabIndex = 4;
         // 
         // labelPort
         // 
         this.labelPort.AutoSize = true;
         this.labelPort.Location = new System.Drawing.Point(258, 78);
         this.labelPort.Name = "labelPort";
         this.labelPort.Size = new System.Drawing.Size(80, 17);
         this.labelPort.TabIndex = 5;
         this.labelPort.Text = "TCP/IP port";
         // 
         // textPort
         // 
         this.textPort.Location = new System.Drawing.Point(260, 94);
         this.textPort.Name = "textPort";
         this.textPort.Number = 0;
         this.textPort.Number64 = ((long)(0));
         this.textPort.Numeric = true;
         this.textPort.Size = new System.Drawing.Size(80, 20);
         this.textPort.TabIndex = 6;
         // 
         // labelPriority
         // 
         this.labelPriority.AutoSize = true;
         this.labelPriority.Location = new System.Drawing.Point(31, 124);
         this.labelPriority.Name = "labelPriority";
         this.labelPriority.Size = new System.Drawing.Size(80, 17);
         this.labelPriority.TabIndex = 7;
         this.labelPriority.Text = "Priority (lower is tried first)";
         // 
         // textPriority
         // 
         this.textPriority.Location = new System.Drawing.Point(33, 140);
         this.textPriority.Name = "textPriority";
         this.textPriority.Number = 0;
         this.textPriority.Number64 = ((long)(0));
         this.textPriority.Numeric = true;
         this.textPriority.Size = new System.Drawing.Size(80, 20);
         this.textPriority.TabIndex = 8;
         // 
         // labelConnectionSecurity
         // 
         this.labelConnectionSecurity.AutoSize = true;
         this.labelConnectionSecurity.Location = new System.Drawing.Point(258, 124);
         this.labelConnectionSecurity.Name = "labelConnectionSecurity";
         this.labelConnectionSecurity.Size = new System.Drawing.Size(80, 17);
         this.labelConnectionSecurity.TabIndex = 9;
         this.labelConnectionSecurity.Text = "Connection security";
         // 
         // comboConnectionSecurity
         // 
         this.comboConnectionSecurity.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
         this.comboConnectionSecurity.FormattingEnabled = true;
         this.comboConnectionSecurity.Location = new System.Drawing.Point(260, 140);
         this.comboConnectionSecurity.Name = "comboConnectionSecurity";
         this.comboConnectionSecurity.Size = new System.Drawing.Size(171, 20);
         this.comboConnectionSecurity.TabIndex = 10;
         // 
         // checkRequiresAuthentication
         // 
         this.checkRequiresAuthentication.AutoSize = true;
         this.checkRequiresAuthentication.Location = new System.Drawing.Point(33, 180);
         this.checkRequiresAuthentication.Name = "checkRequiresAuthentication";
         this.checkRequiresAuthentication.Size = new System.Drawing.Size(80, 17);
         this.checkRequiresAuthentication.TabIndex = 11;
         this.checkRequiresAuthentication.Text = "Server requires authentication";
         this.checkRequiresAuthentication.UseVisualStyleBackColor = true;
         this.checkRequiresAuthentication.CheckedChanged += new System.EventHandler(this.checkRequiresAuthentication_CheckedChanged);
         // 
         // labelUsername
         // 
         this.labelUsername.AutoSize = true;
         this.labelUsername.Location = new System.Drawing.Point(31, 208);
         this.labelUsername.Name = "labelUsername";
         this.labelUsername.Size = new System.Drawing.Size(80, 17);
         this.labelUsername.TabIndex = 12;
         this.labelUsername.Text = "User name";
         // 
         // textUsername
         // 
         this.textUsername.Location = new System.Drawing.Point(33, 224);
         this.textUsername.Name = "textUsername";
         this.textUsername.Number = 0;
         this.textUsername.Number64 = ((long)(0));
         this.textUsername.Numeric = false;
         this.textUsername.Size = new System.Drawing.Size(200, 20);
         this.textUsername.TabIndex = 13;
         // 
         // labelPassword
         // 
         this.labelPassword.AutoSize = true;
         this.labelPassword.Location = new System.Drawing.Point(258, 208);
         this.labelPassword.Name = "labelPassword";
         this.labelPassword.Size = new System.Drawing.Size(80, 17);
         this.labelPassword.TabIndex = 14;
         this.labelPassword.Text = "Password";
         // 
         // textPassword
         // 
         this.textPassword.Location = new System.Drawing.Point(260, 224);
         this.textPassword.Name = "textPassword";
         this.textPassword.Size = new System.Drawing.Size(200, 20);
         this.textPassword.TabIndex = 15;
         // 
         // ucOutboundRelay
         // 
         this.AutoScaleDimensions = new System.Drawing.SizeF(6F, 13F);
         this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
         this.Controls.Add(this.labelName);
         this.Controls.Add(this.textName);
         this.Controls.Add(this.checkActive);
         this.Controls.Add(this.labelHostName);
         this.Controls.Add(this.textHostName);
         this.Controls.Add(this.labelPort);
         this.Controls.Add(this.textPort);
         this.Controls.Add(this.labelPriority);
         this.Controls.Add(this.textPriority);
         this.Controls.Add(this.labelConnectionSecurity);
         this.Controls.Add(this.comboConnectionSecurity);
         this.Controls.Add(this.checkRequiresAuthentication);
         this.Controls.Add(this.labelUsername);
         this.Controls.Add(this.textUsername);
         this.Controls.Add(this.labelPassword);
         this.Controls.Add(this.textPassword);
         this.Name = "ucOutboundRelay";
         this.Size = new System.Drawing.Size(635, 450);
         this.ResumeLayout(false);
         this.PerformLayout();

        }

        #endregion

        private System.Windows.Forms.Label labelName;
        private hMailServer.Shared.ucText textName;
        private hMailServer.Administrator.Controls.ucCheckbox checkActive;
        private System.Windows.Forms.Label labelHostName;
        private hMailServer.Shared.ucText textHostName;
        private System.Windows.Forms.Label labelPort;
        private hMailServer.Shared.ucText textPort;
        private System.Windows.Forms.Label labelPriority;
        private hMailServer.Shared.ucText textPriority;
        private System.Windows.Forms.Label labelConnectionSecurity;
        private hMailServer.Administrator.Controls.ucComboBox comboConnectionSecurity;
        private hMailServer.Administrator.Controls.ucCheckbox checkRequiresAuthentication;
        private System.Windows.Forms.Label labelUsername;
        private hMailServer.Shared.ucText textUsername;
        private System.Windows.Forms.Label labelPassword;
        private hMailServer.Administrator.Controls.ucPassword textPassword;
    }
}

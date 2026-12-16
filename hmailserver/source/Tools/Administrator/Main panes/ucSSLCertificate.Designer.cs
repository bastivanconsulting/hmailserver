namespace hMailServer.Administrator
{
    partial class ucSSLCertificate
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
            this.labelPrivateKeyFile = new System.Windows.Forms.Label();
            this.labelCertificateFile = new System.Windows.Forms.Label();
            this.labelName = new System.Windows.Forms.Label();
            this.buttonSelectCertificate = new System.Windows.Forms.Button();
            this.buttonSelectKey = new System.Windows.Forms.Button();
            this.openFileDialog = new System.Windows.Forms.OpenFileDialog();
            this.textPrivateKeyFile = new hMailServer.Shared.ucText();
            this.textCertificateFile = new hMailServer.Shared.ucText();
            this.textName = new hMailServer.Shared.ucText();
            this.labelState = new System.Windows.Forms.Label();
            this.labelCreate = new System.Windows.Forms.Label();
            this.labelHostNames = new System.Windows.Forms.Label();
            this.textHostNames = new System.Windows.Forms.TextBox();
            this.buttonLetsEncrypt = new System.Windows.Forms.Button();
            this.labelLetsEncrypt = new System.Windows.Forms.Label();
            this.buttonSelfSigned = new System.Windows.Forms.Button();
            this.labelSelfSigned = new System.Windows.Forms.Label();
            this.labelFiles = new System.Windows.Forms.Label();
            this.buttonUseForAllPorts = new System.Windows.Forms.Button();
            this.SuspendLayout();
            // 
            // labelPrivateKeyFile
            // 
            this.labelPrivateKeyFile.AutoSize = true;
            this.labelPrivateKeyFile.Location = new System.Drawing.Point(5, 269);
            this.labelPrivateKeyFile.Name = "labelPrivateKeyFile";
            this.labelPrivateKeyFile.Size = new System.Drawing.Size(76, 13);
            this.labelPrivateKeyFile.TabIndex = 20;
            this.labelPrivateKeyFile.Text = "Private key file";
            // 
            // labelCertificateFile
            // 
            this.labelCertificateFile.AutoSize = true;
            this.labelCertificateFile.Location = new System.Drawing.Point(5, 226);
            this.labelCertificateFile.Name = "labelCertificateFile";
            this.labelCertificateFile.Size = new System.Drawing.Size(70, 13);
            this.labelCertificateFile.TabIndex = 18;
            this.labelCertificateFile.Text = "Certificate file";
            // 
            // labelName
            // 
            this.labelName.AutoSize = true;
            this.labelName.Location = new System.Drawing.Point(5, 8);
            this.labelName.Name = "labelName";
            this.labelName.Size = new System.Drawing.Size(35, 13);
            this.labelName.TabIndex = 16;
            this.labelName.Text = "Name";
            // 
            // buttonSelectCertificate
            // 
            this.buttonSelectCertificate.Location = new System.Drawing.Point(488, 241);
            this.buttonSelectCertificate.Name = "buttonSelectCertificate";
            this.buttonSelectCertificate.Size = new System.Drawing.Size(40, 23);
            this.buttonSelectCertificate.TabIndex = 21;
            this.buttonSelectCertificate.Text = "...";
            this.buttonSelectCertificate.UseVisualStyleBackColor = true;
            this.buttonSelectCertificate.Click += new System.EventHandler(this.buttonSelectCertificate_Click);
            // 
            // buttonSelectKey
            // 
            this.buttonSelectKey.Location = new System.Drawing.Point(488, 284);
            this.buttonSelectKey.Name = "buttonSelectKey";
            this.buttonSelectKey.Size = new System.Drawing.Size(40, 23);
            this.buttonSelectKey.TabIndex = 22;
            this.buttonSelectKey.Text = "...";
            this.buttonSelectKey.UseVisualStyleBackColor = true;
            this.buttonSelectKey.Click += new System.EventHandler(this.buttonSelectKey_Click);
            // 
            // textPrivateKeyFile
            // 
            this.textPrivateKeyFile.Location = new System.Drawing.Point(8, 285);
            this.textPrivateKeyFile.Name = "textPrivateKeyFile";
            this.textPrivateKeyFile.Number = 0;
            this.textPrivateKeyFile.Numeric = false;
            this.textPrivateKeyFile.Size = new System.Drawing.Size(472, 20);
            this.textPrivateKeyFile.TabIndex = 19;
            // 
            // textCertificateFile
            // 
            this.textCertificateFile.Location = new System.Drawing.Point(8, 242);
            this.textCertificateFile.Name = "textCertificateFile";
            this.textCertificateFile.Number = 0;
            this.textCertificateFile.Numeric = false;
            this.textCertificateFile.Size = new System.Drawing.Size(472, 20);
            this.textCertificateFile.TabIndex = 17;
            // 
            // textName
            // 
            this.textName.Location = new System.Drawing.Point(8, 24);
            this.textName.Name = "textName";
            this.textName.Number = 0;
            this.textName.Numeric = false;
            this.textName.Size = new System.Drawing.Size(320, 20);
            this.textName.TabIndex = 15;
            // 
            // labelState
            // 
            this.labelState.Location = new System.Drawing.Point(341, 27);
            this.labelState.AutoSize = true;
            this.labelState.Text = "";
            this.labelState.Name = "labelState";
            this.labelState.TabIndex = 30;
            // 
            // labelCreate
            // 
            this.labelCreate.Location = new System.Drawing.Point(5, 60);
            this.labelCreate.AutoSize = true;
            this.labelCreate.Font = new System.Drawing.Font("Microsoft Sans Serif", 8.25F, System.Drawing.FontStyle.Bold);
            this.labelCreate.Text = "Create a certificate";
            this.labelCreate.Name = "labelCreate";
            this.labelCreate.TabIndex = 31;
            // 
            // labelHostNames
            // 
            this.labelHostNames.Location = new System.Drawing.Point(5, 82);
            this.labelHostNames.AutoSize = true;
            this.labelHostNames.Text = "Host names (separated by commas)";
            this.labelHostNames.Name = "labelHostNames";
            this.labelHostNames.TabIndex = 32;
            // 
            // textHostNames
            // 
            this.textHostNames.Location = new System.Drawing.Point(8, 98);
            this.textHostNames.Size = new System.Drawing.Size(520, 20);
            this.textHostNames.Name = "textHostNames";
            this.textHostNames.TabIndex = 33;
            // 
            // buttonLetsEncrypt
            // 
            this.buttonLetsEncrypt.Location = new System.Drawing.Point(8, 128);
            this.buttonLetsEncrypt.Size = new System.Drawing.Size(160, 25);
            this.buttonLetsEncrypt.Text = "Let's Encrypt (free)";
            this.buttonLetsEncrypt.Name = "buttonLetsEncrypt";
            this.buttonLetsEncrypt.TabIndex = 34;
            this.buttonLetsEncrypt.UseVisualStyleBackColor = true;
            this.buttonLetsEncrypt.Click += new System.EventHandler(this.buttonLetsEncrypt_Click);
            // 
            // labelLetsEncrypt
            // 
            this.labelLetsEncrypt.Location = new System.Drawing.Point(178, 133);
            this.labelLetsEncrypt.AutoSize = true;
            this.labelLetsEncrypt.Text = "Trusted by all mail clients and renewed automatically.";
            this.labelLetsEncrypt.Name = "labelLetsEncrypt";
            this.labelLetsEncrypt.TabIndex = 35;
            // 
            // buttonSelfSigned
            // 
            this.buttonSelfSigned.Location = new System.Drawing.Point(8, 160);
            this.buttonSelfSigned.Size = new System.Drawing.Size(160, 25);
            this.buttonSelfSigned.Text = "Self-signed";
            this.buttonSelfSigned.Name = "buttonSelfSigned";
            this.buttonSelfSigned.TabIndex = 36;
            this.buttonSelfSigned.UseVisualStyleBackColor = true;
            this.buttonSelfSigned.Click += new System.EventHandler(this.buttonSelfSigned_Click);
            // 
            // labelSelfSigned
            // 
            this.labelSelfSigned.Location = new System.Drawing.Point(178, 165);
            this.labelSelfSigned.AutoSize = true;
            this.labelSelfSigned.Text = "For tests and internal networks. Mail clients show a warning.";
            this.labelSelfSigned.Name = "labelSelfSigned";
            this.labelSelfSigned.TabIndex = 37;
            // 
            // labelFiles
            // 
            this.labelFiles.Location = new System.Drawing.Point(5, 204);
            this.labelFiles.AutoSize = true;
            this.labelFiles.Font = new System.Drawing.Font("Microsoft Sans Serif", 8.25F, System.Drawing.FontStyle.Bold);
            this.labelFiles.Text = "Files";
            this.labelFiles.Name = "labelFiles";
            this.labelFiles.TabIndex = 38;
            // 
            // buttonUseForAllPorts
            // 
            this.buttonUseForAllPorts.Location = new System.Drawing.Point(8, 322);
            this.buttonUseForAllPorts.Size = new System.Drawing.Size(160, 25);
            this.buttonUseForAllPorts.Text = "Use for all ports...";
            this.buttonUseForAllPorts.Name = "buttonUseForAllPorts";
            this.buttonUseForAllPorts.TabIndex = 39;
            this.buttonUseForAllPorts.UseVisualStyleBackColor = true;
            this.buttonUseForAllPorts.Click += new System.EventHandler(this.buttonUseForAllPorts_Click);
            // 
            // ucSSLCertificate
            // 
            this.AutoScaleDimensions = new System.Drawing.SizeF(6F, 13F);
            this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
            this.Controls.Add(this.labelState);
            this.Controls.Add(this.labelCreate);
            this.Controls.Add(this.labelHostNames);
            this.Controls.Add(this.textHostNames);
            this.Controls.Add(this.buttonLetsEncrypt);
            this.Controls.Add(this.labelLetsEncrypt);
            this.Controls.Add(this.buttonSelfSigned);
            this.Controls.Add(this.labelSelfSigned);
            this.Controls.Add(this.labelFiles);
            this.Controls.Add(this.buttonUseForAllPorts);
            this.Controls.Add(this.buttonSelectKey);
            this.Controls.Add(this.buttonSelectCertificate);
            this.Controls.Add(this.labelPrivateKeyFile);
            this.Controls.Add(this.textPrivateKeyFile);
            this.Controls.Add(this.labelCertificateFile);
            this.Controls.Add(this.textCertificateFile);
            this.Controls.Add(this.labelName);
            this.Controls.Add(this.textName);
            this.Name = "ucSSLCertificate";
            this.Size = new System.Drawing.Size(560, 360);
            this.ResumeLayout(false);
            this.PerformLayout();

        }

        #endregion

       private System.Windows.Forms.Label labelState;
       private System.Windows.Forms.Label labelCreate;
       private System.Windows.Forms.Label labelHostNames;
       private System.Windows.Forms.TextBox textHostNames;
       private System.Windows.Forms.Button buttonLetsEncrypt;
       private System.Windows.Forms.Label labelLetsEncrypt;
       private System.Windows.Forms.Button buttonSelfSigned;
       private System.Windows.Forms.Label labelSelfSigned;
       private System.Windows.Forms.Label labelFiles;
       private System.Windows.Forms.Button buttonUseForAllPorts;
       private System.Windows.Forms.Label labelPrivateKeyFile;
       private hMailServer.Shared.ucText textPrivateKeyFile;
       private System.Windows.Forms.Label labelCertificateFile;
       private hMailServer.Shared.ucText textCertificateFile;
       private System.Windows.Forms.Label labelName;
       private hMailServer.Shared.ucText textName;
       private System.Windows.Forms.Button buttonSelectCertificate;
       private System.Windows.Forms.Button buttonSelectKey;
       private System.Windows.Forms.OpenFileDialog openFileDialog;
    }
}

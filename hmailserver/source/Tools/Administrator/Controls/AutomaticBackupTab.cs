// Copyright (c) 2026 Bastivan Consulting SAS.

using System;
using System.Drawing;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using hMailServer.Administrator.Utilities;
using hMailServer.Shared;

namespace hMailServer.Administrator.Controls
{
   /// <summary>
   ///    The content of the tab with the daily backup, and the encrypted copies on another server.
   ///    The controls are placed directly on the tab, so that changes are discovered and saved
   ///    together with the other backup settings.
   /// </summary>
   internal class AutomaticBackupTab
   {
      private const int Nowhere = 0;
      private const int Ftp = 1;
      private const int Sftp = 2;
      private const int S3 = 3;

      private const int EditLeft = 190;

      private readonly TabPage _page;
      private readonly Func<bool> _save;
      private readonly ucCheckbox _checkAutomatic = new ucCheckbox();
      private readonly ucText _textTime = new ucText();
      private readonly ucComboBox _comboType = new ucComboBox();
      private readonly Label _labelHost = new Label();
      private readonly ucText _textHost = new ucText();
      private readonly Label _labelPort = new Label();
      private readonly ucText _textPort = new ucText();
      private readonly Label _labelPath = new Label();
      private readonly ucText _textPath = new ucText();
      private readonly Label _labelSecurity = new Label();
      private readonly ucComboBox _comboSecurity = new ucComboBox();
      private readonly Label _labelKeyFile = new Label();
      private readonly ucText _textKeyFile = new ucText();
      private readonly Label _labelBucket = new Label();
      private readonly ucText _textBucket = new ucText();
      private readonly Label _labelRegion = new Label();
      private readonly ucText _textRegion = new ucText();
      private readonly Label _labelUser = new Label();
      private readonly ucText _textUser = new ucText();
      private readonly Label _labelPassword = new Label();
      private readonly ucPassword _textPassword = new ucPassword();
      private readonly Label _labelEncryption = new Label();
      private readonly ucPassword _textEncryption = new ucPassword();
      private readonly Label _labelEncryptionHelp = new Label();
      private readonly Label _labelKeep = new Label();
      private readonly ucText _textKeep = new ucText();
      private readonly Button _buttonTest = new Button();
      private readonly Label _labelStatus = new Label();

      private string _hostKey = "";
      private string _hostKeyServer = "";

      public AutomaticBackupTab(TabPage page, Func<bool> save)
      {
         _page = page;
         _save = save;

         _textPort.Numeric = true;
         _textKeep.Numeric = true;
         _comboType.DropDownStyle = ComboBoxStyle.DropDownList;
         _comboSecurity.DropDownStyle = ComboBoxStyle.DropDownList;

         Add(_checkAutomatic, "Make a backup every day at", 11, 14, 0);
         Add(_textTime, "", 300, 12, 50);

         AddRow(new Label(), "Send an encrypted copy to", _comboType, 44, 200);
         AddRow(_labelHost, "Host name", _textHost, 72, 200);
         Add(_labelPort, "Port", 398, 75, 0);
         Add(_textPort, "", 432, 72, 40);
         AddRow(_labelPath, "Directory", _textPath, 100, 200);
         AddRow(_labelSecurity, "Connection security", _comboSecurity, 128, 200);
         AddRow(_labelKeyFile, "Private key file (optional)", _textKeyFile, 128, 282);
         AddRow(_labelBucket, "Bucket", _textBucket, 128, 130);
         Add(_labelRegion, "Region", 332, 131, 0);
         Add(_textRegion, "", 382, 128, 90);
         AddRow(_labelUser, "User name", _textUser, 156, 200);
         AddRow(_labelPassword, "Password", _textPassword, 184, 200);
         AddRow(_labelEncryption, "Encryption password", _textEncryption, 212, 200);
         Add(_labelEncryptionHelp, "Keep this password in a safe place outside of this server. The copies can not be opened without it.", EditLeft, 236, 282);
         _labelEncryptionHelp.Height = 42;
         _labelEncryptionHelp.ForeColor = Theme.SecondaryText;
         AddRow(_labelKeep, "Copies to keep (0 = all)", _textKeep, 282, 50);

         Add(_buttonTest, "Test the connection", 11, 314, 150);
         Add(_labelStatus, "", EditLeft, 314, 282);
         _labelStatus.Height = 56;
         _labelStatus.ForeColor = Theme.SecondaryText;

         _checkAutomatic.CheckedChanged += delegate { EnableDisable(); };
         _comboType.SelectedIndexChanged += delegate { EnableDisable(); };
         _buttonTest.Click += OnTest;
      }

      /// <summary>
      ///    Called when the language is known.
      /// </summary>
      private void FillLists()
      {
         if (_comboType.Items.Count > 0)
            return;

         _comboType.AddItem(Strings.Localize("Nowhere"), Nowhere);
         _comboType.AddItem("FTP / FTPS", Ftp);
         _comboType.AddItem("SFTP", Sftp);
         _comboType.AddItem("S3", S3);

         _comboSecurity.AddItem("STARTTLS", 1);
         _comboSecurity.AddItem("SSL/TLS", 2);
         _comboSecurity.AddItem(Strings.Localize("None"), 0);
      }

      public void Load(hMailServer.BackupSettings settings)
      {
         FillLists();

         _checkAutomatic.Checked = settings.AutomaticEnabled;
         _textTime.Text = string.Format("{0:00}:{1:00}", settings.AutomaticTime / 60, settings.AutomaticTime % 60);
         _comboType.SelectedValue = settings.RemoteType;
         _textHost.Text = settings.RemoteHost;
         _textPort.Number = settings.RemotePort;
         _textPath.Text = settings.RemotePath;
         _comboSecurity.SelectedValue = settings.RemoteSecurity;
         _textKeyFile.Text = settings.RemoteKeyFile;
         _textBucket.Text = settings.RemoteBucket;
         _textRegion.Text = settings.RemoteRegion;
         _textUser.Text = settings.RemoteUsername;
         _textKeep.Number = settings.RemoteKeepCount;

         _hostKey = settings.RemoteHostKey;
         _hostKeyServer = GetServer();

         _labelStatus.Text = settings.RemoteStatus;

         EnableDisable();
      }

      /// <summary>
      ///    Returns false, and tells the user why, if the settings can't be used.
      /// </summary>
      public bool Save(hMailServer.BackupSettings settings)
      {
         DateTime time;
         if (!DateTime.TryParseExact(_textTime.Text, "H:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out time))
            return Fail("Enter the time as hours and minutes, for example 02:00.");

         int type = (int) _comboType.SelectedValue;

         try
         {
            if (_textEncryption.Dirty && _textEncryption.Password.Length > 0)
               settings.SetEncryptionPassword(_textEncryption.Password);
         }
         catch (COMException ex)
         {
            return Fail(ex.Message);
         }

         if (type != Nowhere && !settings.HasEncryptionPassword)
            return Fail("Enter an encryption password. Backups are never sent without encryption.");

         // A key is only approved for one server.
         if (GetServer() != _hostKeyServer)
            _hostKey = "";
         _hostKeyServer = GetServer();

         settings.AutomaticEnabled = _checkAutomatic.Checked;
         settings.AutomaticTime = time.Hour * 60 + time.Minute;
         settings.RemoteHost = _textHost.Text;
         settings.RemotePort = _textPort.Number;
         settings.RemotePath = _textPath.Text;
         settings.RemoteSecurity = (int) _comboSecurity.SelectedValue;
         settings.RemoteKeyFile = _textKeyFile.Text;
         settings.RemoteHostKey = _hostKey;
         settings.RemoteBucket = _textBucket.Text;
         settings.RemoteRegion = _textRegion.Text;
         settings.RemoteUsername = _textUser.Text;
         settings.RemoteKeepCount = _textKeep.Number;

         if (_textPassword.Dirty && _textPassword.Password.Length > 0)
            settings.SetRemotePassword(_textPassword.Password);

         settings.RemoteType = type;

         return true;
      }

      private string GetServer()
      {
         return _textHost.Text.ToLowerInvariant() + ":" + _textPort.Text;
      }

      private void OnTest(object sender, EventArgs e)
      {
         // The settings on the server are tested, so they are saved first.
         if (!_save())
            return;

         hMailServer.Settings settings = APICreator.Application.Settings;
         hMailServer.BackupSettings backupSettings = settings.Backup;

         try
         {
            if ((int) _comboType.SelectedValue == Sftp && !ApproveHostKey(backupSettings))
               return;

            string error;
            using (new WaitCursor())
               error = backupSettings.TestRemote();

            if (error.Length > 0)
               Fail(Strings.Localize("The test failed.") + Environment.NewLine + error);
            else
               MessageBox.Show(Strings.Localize("The connection works. A test file was sent and removed."), EnumStrings.hMailServerAdministrator, MessageBoxButtons.OK, MessageBoxIcon.Information);
         }
         catch (COMException ex)
         {
            Fail(ex.Message);
         }
         finally
         {
            Marshal.ReleaseComObject(backupSettings);
            Marshal.ReleaseComObject(settings);
         }
      }

      private bool ApproveHostKey(hMailServer.BackupSettings settings)
      {
         string key;
         using (new WaitCursor())
            key = settings.GetRemoteHostKey();

         if (key == _hostKey)
            return true;

         string question = _hostKey.Length == 0
            ? Strings.Localize("Compare the key of the server with the one your provider has given you. Do you trust it?")
            : Strings.Localize("WARNING: The key of the server has changed. Someone may be impersonating it. Do you trust the new key?");

         if (MessageBox.Show(question + Environment.NewLine + Environment.NewLine + "SHA256:" + key, EnumStrings.hMailServerAdministrator,
            MessageBoxButtons.YesNo, _hostKey.Length == 0 ? MessageBoxIcon.Question : MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
            return false;

         _hostKey = key;
         settings.RemoteHostKey = key;
         return true;
      }

      private void EnableDisable()
      {
         int type = _comboType.SelectedValue == null ? Nowhere : (int) _comboType.SelectedValue;

         _textTime.Enabled = _checkAutomatic.Checked;

         Show(type != Nowhere, _labelHost, _textHost, _labelPort, _textPort, _labelPath, _textPath, _labelUser, _textUser, _labelPassword, _textPassword,
            _labelEncryption, _textEncryption, _labelEncryptionHelp, _labelKeep, _textKeep, _buttonTest, _labelStatus);
         Show(type == Ftp, _labelSecurity, _comboSecurity);
         Show(type == Sftp, _labelKeyFile, _textKeyFile);
         Show(type == S3, _labelBucket, _textBucket, _labelRegion, _textRegion);

         _labelHost.Text = Strings.Localize(type == S3 ? "Server (empty = Amazon)" : "Host name");
         _labelUser.Text = Strings.Localize(type == S3 ? "Access key" : "User name");
         _labelPassword.Text = Strings.Localize(type == S3 ? "Secret key" : "Password");
      }

      private static void Show(bool visible, params Control[] controls)
      {
         foreach (Control control in controls)
            control.Visible = visible;
      }

      private static bool Fail(string message)
      {
         MessageBox.Show(Strings.Localize(message), EnumStrings.hMailServerAdministrator, MessageBoxButtons.OK, MessageBoxIcon.Warning);
         return false;
      }

      private void AddRow(Label label, string text, Control editor, int top, int width)
      {
         Add(label, text, 11, top + 3, 0);
         Add(editor, "", EditLeft, top, width);
      }

      private void Add(Control control, string text, int left, int top, int width)
      {
         if (!(control is ucPassword))
            control.Text = text;

         control.Location = new Point(left, top);

         if (width > 0)
            control.Width = width;
         else
            control.AutoSize = true;

         if (control is Button)
            control.Height = 25;

         _page.Controls.Add(control);
      }
   }
}

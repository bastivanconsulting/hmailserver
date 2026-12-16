// Copyright (c) 2010 Martin Knafve / hMailServer.com.
// http://www.hmailserver.com

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using hMailServer.Administrator.Controls;
using hMailServer.Administrator.Nodes;
using hMailServer.Administrator.Utilities;
using hMailServer.Shared;

namespace hMailServer.Administrator
{
    public partial class ucSSLCertificate : UserControl, ISettingsControl
    {
        private const string LetsEncryptTerms = "https://letsencrypt.org/repository/";

        private SSLCertificate _representedObject;

        public ucSSLCertificate(int certificateID)
        {
            InitializeComponent();

            if (certificateID > 0)
            {
                hMailServer.Settings settings = APICreator.Settings;
                hMailServer.SSLCertificates sslCertificates = settings.SSLCertificates;

                _representedObject = sslCertificates.get_ItemByDBID(certificateID);

                Marshal.ReleaseComObject(settings);
                Marshal.ReleaseComObject(sslCertificates);
            }


            DirtyChecker.SubscribeToChange(this, OnContentChanged);

            new TabOrderManager(this).SetTabOrder(TabOrderManager.TabScheme.AcrossFirst);
        }

        public void OnLeavePage()
        {

        }

        public bool Dirty
        {
            get
            {
                return DirtyChecker.IsDirty(this) &&
                       textCertificateFile.Text.Length > 0 &&
                       textName.Text.Length > 0;
            }
        }

        public void LoadData()
        {
            if (_representedObject != null)
            {
                textName.Text = _representedObject.Name;
                textCertificateFile.Text = _representedObject.CertificateFile;
                textPrivateKeyFile.Text = _representedObject.PrivateKeyFile;
                textHostNames.Text = _representedObject.Name;
            }
            else if (textHostNames.Text.Length == 0)
            {
                // The name which the server presents to others is what clients expect.
                hMailServer.Settings settings = APICreator.Settings;
                textHostNames.Text = settings.HostName;
                Marshal.ReleaseComObject(settings);
            }

            ShowState();
        }

        public bool SaveData()
        {
            bool newObject = CreateObject();

            _representedObject.Name = textName.Text;

            _representedObject.CertificateFile = textCertificateFile.Text;
            _representedObject.PrivateKeyFile = textPrivateKeyFile.Text;

            _representedObject.Save();

            ShowInTree(newObject);

            return true;
        }

        public void LoadResources()
        {
            // load the translated resources
        }

        /// <summary>
        ///    Returns true if there was none.
        /// </summary>
        private bool CreateObject()
        {
            if (_representedObject != null)
                return false;

            hMailServer.Settings settings = APICreator.Application.Settings;
            hMailServer.SSLCertificates sslCertificates = settings.SSLCertificates;

            _representedObject = sslCertificates.Add();

            Marshal.ReleaseComObject(settings);
            Marshal.ReleaseComObject(sslCertificates);

            return true;
        }

        private void ShowInTree(bool newObject)
        {
            // Refresh the node in the tree if the name has changed.
            IMainForm mainForm = Instances.MainForm;
            mainForm.RefreshCurrentNode(newObject ? null : textName.Text);

            // Set the object to clean.
            DirtyChecker.SetClean(this);

            if (newObject)
            {
                SearchNodeText crit = new SearchNodeText(_representedObject.Name);
                mainForm.SelectNode(crit);
            }
        }

        private void ShowState()
        {
            string expires = _representedObject == null ? "" : _representedObject.ExpiryDate;
            bool renewed = _representedObject != null && _representedObject.IsRenewedAutomatically;

            buttonUseForAllPorts.Enabled = expires.Length > 0;

            DateTime date;
            bool isExpiring = DateTime.TryParse(expires, out date) && date < DateTime.UtcNow.AddDays(14);

            labelState.ForeColor = isExpiring ? Theme.Red : Theme.Green;
            labelState.Text = expires.Length > 0
                ? Strings.Localize("Valid until") + " " + expires + (renewed ? " - " + Strings.Localize("renewed automatically") : "")
                : "";

            if (expires.Length == 0 && _representedObject != null)
            {
                labelState.ForeColor = Theme.Red;
                labelState.Text = Strings.Localize("The certificate file can't be read.");
            }
        }

        private void buttonLetsEncrypt_Click(object sender, EventArgs e)
        {
            string question = Strings.Localize("Let's Encrypt connects to the server on port 80 to verify the host names. They have to point to this server, and the port has to be open in the firewall and the router.") +
                              Environment.NewLine + Environment.NewLine +
                              Strings.Localize("The host names become public. Do you accept the terms of service of Let's Encrypt?") +
                              Environment.NewLine + LetsEncryptTerms;

            if (MessageBox.Show(question, EnumStrings.hMailServerAdministrator, MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                return;

            CreateCertificate(delegate { _representedObject.RequestFromLetsEncrypt(textHostNames.Text, true); });
        }

        private void buttonSelfSigned_Click(object sender, EventArgs e)
        {
            if (MessageBox.Show(Strings.Localize("Mail clients show a warning for a self-signed certificate until it's trusted. Do you want to create one?"),
                                EnumStrings.hMailServerAdministrator, MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                return;

            CreateCertificate(delegate { _representedObject.CreateSelfSigned(textHostNames.Text); });
        }

        private void CreateCertificate(Action create)
        {
            bool newObject = CreateObject();

            try
            {
                using (new WaitCursor())
                {
                    create();

                    if (textName.Text.Length > 0)
                        _representedObject.Name = textName.Text;

                    _representedObject.Save();
                }
            }
            catch (COMException ex)
            {
                if (newObject)
                {
                    Marshal.ReleaseComObject(_representedObject);
                    _representedObject = null;
                }

                MessageBox.Show(Strings.Localize("The certificate could not be created.") + Environment.NewLine + Environment.NewLine + Strings.Localize(ex.Message),
                                EnumStrings.hMailServerAdministrator, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            textName.Text = _representedObject.Name;
            textCertificateFile.Text = _representedObject.CertificateFile;
            textPrivateKeyFile.Text = _representedObject.PrivateKeyFile;

            ShowState();

            UseForAllPorts(Strings.Localize("The certificate has been created. Do you want to use it for all ports?"));

            ShowInTree(newObject);
        }

        private void buttonUseForAllPorts_Click(object sender, EventArgs e)
        {
            UseForAllPorts(Strings.Localize("Do you want to use this certificate for all ports?"));
        }

        private void UseForAllPorts(string question)
        {
            question += Environment.NewLine + Environment.NewLine +
                        Strings.Localize("Ports without encryption are changed to SSL/TLS (465, 993 and 995) or to optional STARTTLS (the others).");

            if (MessageBox.Show(question, EnumStrings.hMailServerAdministrator, MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                return;

            hMailServer.TCPIPPorts ports = APICreator.TCPIPPortsSettings;

            for (int i = 0; i < ports.Count; i++)
            {
                hMailServer.TCPIPPort port = ports[i];

                if (port.ConnectionSecurity == eConnectionSecurity.eCSNone)
                {
                    bool usesTLS = port.PortNumber == 465 || port.PortNumber == 993 || port.PortNumber == 995;

                    port.ConnectionSecurity = usesTLS ? eConnectionSecurity.eCSTLS : eConnectionSecurity.eCSSTARTTLSOptional;
                }

                port.SSLCertificateID = _representedObject.ID;
                port.Save();

                Marshal.ReleaseComObject(port);
            }

            Marshal.ReleaseComObject(ports);

            Utility.AskRestartServer();
        }

        private void buttonSelectCertificate_Click(object sender, EventArgs e)
        {
            openFileDialog.Title = Strings.Localize("Certificate file");
            openFileDialog.Filter = "*.*|*.*";
            if (openFileDialog.ShowDialog() == DialogResult.OK)
            {
                textCertificateFile.Text = openFileDialog.FileName;
            }
        }

        private void buttonSelectKey_Click(object sender, EventArgs e)
        {
            openFileDialog.Title = Strings.Localize("Private key file");
            openFileDialog.Filter = "*.*|*.*";
            if (openFileDialog.ShowDialog() == DialogResult.OK)
            {
                textPrivateKeyFile.Text = openFileDialog.FileName;
            }
        }
        private void OnContentChanged()
        {
            Instances.MainForm.OnContentChanged();
        }

        private void OnContentChanged(object sender, EventArgs e)
        {
            OnContentChanged();
        }


    }
}

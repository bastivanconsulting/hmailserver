// Copyright (c) 2010 Martin Knafve / hMailServer.com.  
// http://www.hmailserver.com

using System;
using System.Windows.Forms;
using hMailServer.Administrator.Utilities;
using hMailServer.Administrator.Nodes;
using System.Runtime.InteropServices;
using hMailServer.Shared;

namespace hMailServer.Administrator
{
    public partial class ucOutboundRelay : UserControl, ISettingsControl
    {
        hMailServer.OutboundRelay _representedObject;

        public ucOutboundRelay(int OutboundRelayID)
        {
            InitializeComponent();

            if (OutboundRelayID > 0)
            {
                hMailServer.Settings settings = APICreator.Settings;
                hMailServer.OutboundRelays OutboundRelays = settings.OutboundRelays;
                _representedObject = OutboundRelays.get_ItemByDBID(OutboundRelayID);
                Marshal.ReleaseComObject(OutboundRelays);
                Marshal.ReleaseComObject(settings);
            }

            comboConnectionSecurity.AddItems(ConnectionSecurityTypes.Get(true));
            comboConnectionSecurity.SelectedValue = eConnectionSecurity.eCSSTARTTLSRequired;
            checkActive.Checked = true;
            textPriority.Number = 10;
            textPort.Number = 587;
            EnableDisable();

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
                       textName.Text.Length > 0 &&
                       textHostName.Text.Length > 0;
            }
        }

        public void LoadData()
        {
            if (_representedObject == null)
                return;

            textName.Text = _representedObject.Name;
            checkActive.Checked = _representedObject.Active;
            textPriority.Number = _representedObject.Priority;
            textHostName.Text = _representedObject.HostName;
            textPort.Number = _representedObject.Port;
            comboConnectionSecurity.SelectedValue = _representedObject.ConnectionSecurity;
            checkRequiresAuthentication.Checked = _representedObject.RequiresAuthentication;
            textUsername.Text = _representedObject.Username;

            EnableDisable();
        }

        public bool SaveData()
        {
            bool newObject = false;
            if (_representedObject == null)
            {
                hMailServer.Application app = APICreator.Application;
                hMailServer.Settings settings = app.Settings;
                hMailServer.OutboundRelays OutboundRelays = settings.OutboundRelays;
                _representedObject = OutboundRelays.Add();

                newObject = true;

                Marshal.ReleaseComObject(settings);
                Marshal.ReleaseComObject(OutboundRelays);
            }

            _representedObject.Name = textName.Text;

            _representedObject.Active = checkActive.Checked;
            _representedObject.Priority = textPriority.Number;
            _representedObject.HostName = textHostName.Text;
            _representedObject.Port = textPort.Number;
            _representedObject.ConnectionSecurity = (eConnectionSecurity)comboConnectionSecurity.SelectedValue;
            _representedObject.RequiresAuthentication = checkRequiresAuthentication.Checked;
            _representedObject.Username = textUsername.Text;

            if (textPassword.Dirty)
                _representedObject.SetPassword(textPassword.Password);

            _representedObject.Save();

            // Refresh the node in the tree if the name has changed.
            IMainForm mainForm = Instances.MainForm;
            mainForm.RefreshCurrentNode(textName.Text);

            // Set the object to clean.
            DirtyChecker.SetClean(this);

            if (newObject)
            {
                SearchNodeText crit = new SearchNodeText(_representedObject.Name);
                mainForm.SelectNode(crit);
            }

            return true;
        }

        public void LoadResources()
        {
            // load the translated resources
        }


        private void EnableDisable()
        {
            textUsername.Enabled = checkRequiresAuthentication.Checked;
            textPassword.Enabled = checkRequiresAuthentication.Checked;
        }

        private void checkRequiresAuthentication_CheckedChanged(object sender, EventArgs e)
        {
            EnableDisable();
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

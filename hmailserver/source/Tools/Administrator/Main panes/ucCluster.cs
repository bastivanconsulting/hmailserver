// Copyright (c) 2026 Bastivan Consulting SAS.

using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using hMailServer.Administrator.Controls;
using hMailServer.Administrator.Utilities;
using hMailServer.Shared;

namespace hMailServer.Administrator
{
    /// <summary>
    ///    The cluster settings of this server, and the state of all servers in the cluster.
    /// </summary>
    [System.ComponentModel.DesignerCategory("Code")]
    internal class ucCluster : UserControl, ISettingsControl
    {
        private readonly Label _labelHelp = new Label();
        private readonly ucCheckbox _checkEnabled = new ucCheckbox();
        private readonly ucText _textName = new ucText();
        private readonly ucText _textAddress = new ucText();
        private readonly ucText _textPort = new ucText();
        private readonly Label _labelServers = new Label();
        private readonly ListView _listNodes = new ListView();
        private readonly Button _buttonRefresh = new Button();
        private readonly Button _buttonSwitchOver = new Button();

        public ucCluster()
        {
            Size = new Size(640, 447);

            _textPort.Numeric = true;

            Add(_labelHelp, "One server handles the mail, and the others copy the messages and take over if it stops. All servers need the same database, which must not be the built-in one, and the same version of hMail V2.", 10, 10, 600, 46);
            _labelHelp.ForeColor = Theme.SecondaryText;

            Add(_checkEnabled, "This server is part of a cluster", 10, 62, 0, 0);
            AddRow("Name of this server", _textName, 90, 220);
            AddRow("Address for the other servers", _textAddress, 118, 220);
            AddRow("Port between the servers", _textPort, 146, 60);

            Add(_labelServers, "Servers", 10, 184, 0, 0);
            _labelServers.Font = new Font("Microsoft Sans Serif", 8.25F, FontStyle.Bold);

            Add(_listNodes, "", 10, 204, 610, 150);
            _listNodes.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            _listNodes.View = View.Details;
            _listNodes.FullRowSelect = true;
            _listNodes.Columns.Add("Name", 120);
            _listNodes.Columns.Add("Status", 100);
            _listNodes.Columns.Add("Missing files", 110);
            _listNodes.Columns.Add("Last seen", 130);
            _listNodes.Columns.Add("Address", 150);

            Add(_buttonRefresh, "Refresh", 10, 364, 100, 25);
            Add(_buttonSwitchOver, "Let another server take over", 120, 364, 220, 25);
            _buttonRefresh.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
            _buttonSwitchOver.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;

            _checkEnabled.CheckedChanged += delegate { EnableDisable(); };
            _buttonRefresh.Click += delegate { ListNodes(); };
            _buttonSwitchOver.Click += OnSwitchOver;

            DirtyChecker.SubscribeToChange(this, delegate { Instances.MainForm.OnContentChanged(); });
        }

        public bool Dirty
        {
            get { return DirtyChecker.IsDirty(this); }
        }

        public void LoadData()
        {
            hMailServer.Application application = APICreator.Application;

            _checkEnabled.Checked = application.ClusterEnabled;
            _textName.Text = application.ClusterNodeName;
            _textAddress.Text = application.ClusterAddress;
            _textPort.Number = application.ClusterPort;

            EnableDisable();
            ListNodes();
        }

        public bool SaveData()
        {
            try
            {
                APICreator.Application.SetCluster(_checkEnabled.Checked, _textName.Text, _textAddress.Text, _textPort.Number);
            }
            catch (COMException ex)
            {
                MessageBox.Show(Strings.Localize(ex.Message), EnumStrings.hMailServerAdministrator, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }

            DirtyChecker.SetClean(this);
            Utility.AskRestartServer();
            ListNodes();

            return true;
        }

        public void LoadResources()
        {
        }

        public void OnLeavePage()
        {
        }

        private void EnableDisable()
        {
            _textName.Enabled = _checkEnabled.Checked;
            _textAddress.Enabled = _checkEnabled.Checked;
            _textPort.Enabled = _checkEnabled.Checked;
            _buttonSwitchOver.Enabled = _checkEnabled.Checked;
        }

        private void ListNodes()
        {
            _listNodes.BeginUpdate();
            _listNodes.Items.Clear();

            hMailServer.DiagnosticResults nodes = APICreator.Application.ClusterNodes;

            for (int i = 0; i < nodes.Count; i++)
            {
                hMailServer.DiagnosticResult node = nodes.get_Item(i);

                // Address, version, missing files and when the server was last seen.
                string[] details = node.ExecutionDetails.Split('\t');

                var item = new ListViewItem(node.Name) {UseItemStyleForSubItems = false};
                ListViewItem.ListViewSubItem state = item.SubItems.Add(Strings.Localize(node.Description));
                state.ForeColor = node.Status == 0 ? Theme.Green : node.Status == 1 ? Theme.Orange : Theme.Red;

                if (details.Length == 4)
                {
                    item.SubItems.Add(details[2]);
                    item.SubItems.Add(details[3]);
                    item.SubItems.Add(details[0]);
                }

                _listNodes.Items.Add(item);
                Marshal.ReleaseComObject(node);
            }

            Marshal.ReleaseComObject(nodes);
            _listNodes.EndUpdate();
        }

        private void OnSwitchOver(object sender, EventArgs e)
        {
            if (MessageBox.Show(Strings.Localize("All connections to this server are closed. Do you want another server to take over now?"), EnumStrings.hMailServerAdministrator,
                MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                return;

            try
            {
                APICreator.Application.ClusterSwitchOver();
                MessageBox.Show(Strings.Localize("Another server takes over within a few seconds."), EnumStrings.hMailServerAdministrator, MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (COMException ex)
            {
                MessageBox.Show(Strings.Localize(ex.Message), EnumStrings.hMailServerAdministrator, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }

            ListNodes();
        }

        private void AddRow(string text, Control editor, int top, int width)
        {
            Add(new Label(), text, 28, top + 3, 0, 0);
            Add(editor, "", 250, top, width, 20);
        }

        private void Add(Control control, string text, int left, int top, int width, int height)
        {
            control.Text = text;
            control.Location = new Point(left, top);

            if (width > 0)
                control.Size = new Size(width, height);
            else
                control.AutoSize = true;

            Controls.Add(control);
        }
    }
}

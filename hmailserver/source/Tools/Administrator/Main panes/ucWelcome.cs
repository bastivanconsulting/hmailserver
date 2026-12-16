// Copyright (c) 2010 Martin Knafve / hMailServer.com.  
// http://www.hmailserver.com

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using hMailServer.Administrator.Controls;
using hMailServer.Administrator.Nodes;
using hMailServer.Administrator.Utilities;
using hMailServer.Shared;

namespace hMailServer.Administrator
{
    public partial class ucWelcome : UserControl, ISettingsControl
    {
        // With more domains than this the list of domains is shown instead of a menu.
        private const int MaxDomainsInMenu = 20;

        public ucWelcome()
        {
            InitializeComponent();

            flowActions.Controls.AddRange(new Control[]
            {
                new ActionCard('\uE774', "Add a domain", "Receive mail for a new domain name.", OnAddDomain),
                new ActionCard('\uE77B', "Add an account", "Create a mailbox for a user.", OnAddAccount),
                new ActionCard('\uE8FB', "Sign with DKIM", "Help your messages reach the inbox.", OnDKIM),
                new ActionCard('\uE898', "Add an outbound relay", "Send mail through another server.", OnAddRelay),
                new ActionCard('\uE72E', "Add a certificate", "Encrypt the connections, free with Let's Encrypt.", OnAddCertificate),
                new ActionCard('\uE823', "Limit the sending rate", "Protect the server against abuse.", OnRateLimit),
                new ActionCard('\uE8A5', "View the live log", "See what the server is doing right now.", OnLog),
                new ActionCard('\uE95E', "Check the server", "Run diagnostics on this installation.", OnDiagnostics),
                new ActionCard('\uE74E', "Make a backup", "Save settings, domains and messages.", OnBackup)
            });
        }

        public void OnLeavePage()
        {

        }

        public bool Dirty
        {
            get { return false;  }
        }

        public void LoadData()
        {
            hMailServer.Application application = APICreator.Application;

            hMailServer.Status status = application.Status;
            hMailServer.Domains domains = application.Domains;

            int sessions = status.get_SessionCount(eSessionType.eSTSMTP) +
                           status.get_SessionCount(eSessionType.eSTPOP3) +
                           status.get_SessionCount(eSessionType.eSTIMAP);

            eServerState state = application.ServerState;
            bool running = state == eServerState.hStateRunning;

            flowStatus.Controls.Clear();
            AddTile(EnumStrings.GetStateString(state), "Server", running ? Theme.Green : Theme.Red);
            AddTile(domains.Count.ToString(), "Domains", Theme.Navy);
            AddTile(status.ProcessedMessages.ToString(), "Processed messages", Theme.Navy);
            AddTile(sessions.ToString(), "Open sessions", Theme.Navy);

            Marshal.ReleaseComObject(domains);
            Marshal.ReleaseComObject(status);
        }

        public bool SaveData()
        {
            // nothing to save
           return true;
        }

        public void LoadResources()
        {
            // load the translated resources
        }

        private void AddTile(string value, string title, Color color)
        {
            var tile = new Panel {Size = new Size(201, 66), Margin = new Padding(0, 0, 12, 12), BackColor = Theme.Sidebar};

            tile.Controls.Add(new Label
            {
                Text = Strings.Localize(value),
                Font = new Font("Segoe UI", 14F, FontStyle.Bold),
                ForeColor = color,
                Location = new Point(10, 7),
                AutoSize = true
            });

            tile.Controls.Add(new Label
            {
                Text = Strings.Localize(title),
                Font = new Font("Segoe UI", 8.25F),
                ForeColor = Theme.SecondaryText,
                Location = new Point(12, 39),
                AutoSize = true
            });

            flowStatus.Controls.Add(tile);
        }

        private static ISearchNodeCriteria Page<T>() where T : INode
        {
            return new SearchNodeType(typeof(T));
        }

        private void OnAddDomain(object sender, EventArgs e)
        {
            IMainForm mainForm = Instances.MainForm;

            if (mainForm.Navigate(Section.Domains, null, Page<NodeDomains>()))
                mainForm.ShowItem(new NodeDomain(mainForm, 0, null));
        }

        private void OnAddAccount(object sender, EventArgs e)
        {
            SelectDomain((Control) sender, delegate(int id, string name)
            {
                IMainForm mainForm = Instances.MainForm;

                if (mainForm.Navigate(Section.Domains, null, Page<NodeDomains>(), new SearchNodeText(name), Page<NodeAccounts>()))
                    mainForm.ShowItem(new NodeAccount(id, "", 0));
            });
        }

        private void OnDKIM(object sender, EventArgs e)
        {
            SelectDomain((Control) sender, delegate(int id, string name)
            {
                Instances.MainForm.Navigate(Section.Domains, "tabPageDKIM", Page<NodeDomains>(), new SearchNodeText(name));
            });
        }

        private void OnAddRelay(object sender, EventArgs e)
        {
            IMainForm mainForm = Instances.MainForm;

            if (mainForm.Navigate(Section.Mail, null, Page<NodeProtocols>(), Page<NodeProtocolSMTP>(), Page<NodeOutboundRelays>()))
                mainForm.ShowItem(new NodeOutboundRelay(0, ""));
        }

        private void OnAddCertificate(object sender, EventArgs e)
        {
            IMainForm mainForm = Instances.MainForm;

            if (mainForm.Navigate(Section.Security, null, Page<NodeSSLCertificates>()))
                mainForm.ShowItem(new NodeSSLCertificate(0, ""));
        }

        private void OnRateLimit(object sender, EventArgs e)
        {
            Instances.MainForm.Navigate(Section.Mail, "tabPage6", Page<NodeProtocols>(), Page<NodeProtocolSMTP>());
        }

        private void OnLog(object sender, EventArgs e)
        {
            Instances.MainForm.Navigate(Section.Server, "tabLogging", Page<NodeStatus>());
        }

        private void OnDiagnostics(object sender, EventArgs e)
        {
            Instances.MainForm.Navigate(Section.Server, null, Page<NodeDiagnostics>());
        }

        private void OnBackup(object sender, EventArgs e)
        {
            Instances.MainForm.Navigate(Section.Server, null, Page<NodeBackup>());
        }

        /// <summary>
        ///    Runs the action for the only domain, or lets the user choose one.
        /// </summary>
        private void SelectDomain(Control button, Action<int, string> action)
        {
            var domains = new List<KeyValuePair<int, string>>();

            foreach (string row in APICreator.Application.Domains.Names.Split(new[] {"\r\n"}, StringSplitOptions.RemoveEmptyEntries))
            {
                string[] columns = row.Split('\t');
                domains.Add(new KeyValuePair<int, string>(Convert.ToInt32(columns[0]), columns[1]));
            }

            if (domains.Count == 0)
            {
                MessageBox.Show(Strings.Localize("Add a domain first."), EnumStrings.hMailServerAdministrator, MessageBoxButtons.OK, MessageBoxIcon.Information);
                OnAddDomain(button, EventArgs.Empty);
                return;
            }

            if (domains.Count == 1)
            {
                action(domains[0].Key, domains[0].Value);
                return;
            }

            if (domains.Count > MaxDomainsInMenu)
            {
                Instances.MainForm.Navigate(Section.Domains, null, Page<NodeDomains>());
                return;
            }

            var menu = new ContextMenuStrip();

            foreach (var domain in domains)
            {
                var selected = domain;
                // An ampersand would otherwise be shown as a keyboard shortcut.
                menu.Items.Add(domain.Value.Replace("&", "&&"), null, delegate { action(selected.Key, selected.Value); });
            }

            // Disposing it here directly would prevent the click from being handled.
            menu.Closed += delegate { Instances.MainForm.BeginInvoke(new Action(menu.Dispose)); };
            menu.Show(button, new Point(0, button.Height));
        }
    }
}

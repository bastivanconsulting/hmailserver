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
    ///    The public address, the blacklists and the DNS records of the domains, as they are seen
    ///    by other servers. The server checks them regularly.
    /// </summary>
    [System.ComponentModel.DesignerCategory("Code")]
    internal class ucServerCheck : UserControl, ISettingsControl
    {
        private const int Good = 0;
        private const int Warning = 1;
        private const int Error = 2;

        private readonly Panel _settings = new Panel();
        private readonly ucText _textHours = new ucText();
        private readonly ucText _textAddress = new ucText();
        private readonly ucText _textBlacklists = new ucText();
        private readonly Button _buttonCheck = new Button();
        private readonly Label _summary = new Label();
        private readonly Panel _rows = new Panel();

        public ucServerCheck()
        {
            Padding = new Padding(6, 10, 0, 0);
            Size = new Size(640, 447);

            _textHours.Numeric = true;

            _settings.Dock = DockStyle.Top;
            _settings.Height = 96;
            _settings.Width = 630;
            AddRow("Hours between the checks (0 = never)", _textHours, 2, 50);
            AddRow("Public IP address (empty = automatic)", _textAddress, 30, 150);
            AddRow("Blacklists, separated by commas", _textBlacklists, 58, 360);

            _buttonCheck.Text = "Check now";
            _buttonCheck.Size = new Size(120, 25);
            _buttonCheck.Location = new Point(490, 1);
            _buttonCheck.Click += OnCheck;
            _settings.Controls.Add(_buttonCheck);

            _summary.Dock = DockStyle.Top;
            _summary.Height = 34;
            _summary.Font = new Font("Segoe UI", 11.25F, FontStyle.Bold);

            _rows.Dock = DockStyle.Fill;
            _rows.AutoScroll = true;

            Controls.Add(_rows);
            Controls.Add(_summary);
            Controls.Add(_settings);

            DirtyChecker.SubscribeToChange(this, delegate { Instances.MainForm.OnContentChanged(); });
        }

        public bool Dirty
        {
            get { return DirtyChecker.IsDirty(this); }
        }

        public void LoadData()
        {
            hMailServer.Diagnostics diagnostics = APICreator.Application.Diagnostics;

            _textHours.Number = diagnostics.ServerCheckHours;
            _textAddress.Text = diagnostics.ServerCheckIPAddress;
            _textBlacklists.Text = diagnostics.ServerCheckBlacklists;

            hMailServer.DiagnosticResults results = diagnostics.ServerCheckResults;
            ShowResults(results, diagnostics.ServerCheckTime);

            Marshal.ReleaseComObject(results);
            Marshal.ReleaseComObject(diagnostics);
        }

        public bool SaveData()
        {
            hMailServer.Diagnostics diagnostics = APICreator.Application.Diagnostics;

            diagnostics.ServerCheckHours = _textHours.Number;
            diagnostics.ServerCheckIPAddress = _textAddress.Text;
            diagnostics.ServerCheckBlacklists = _textBlacklists.Text;

            Marshal.ReleaseComObject(diagnostics);

            DirtyChecker.SetClean(this);
            return true;
        }

        public void LoadResources()
        {
        }

        public void OnLeavePage()
        {
        }

        private void OnCheck(object sender, EventArgs e)
        {
            if (!SaveData())
                return;

            using (new WaitCursor())
            {
                hMailServer.Diagnostics diagnostics = APICreator.Application.Diagnostics;
                hMailServer.DiagnosticResults results = diagnostics.RunServerCheck();

                ShowResults(results, diagnostics.ServerCheckTime);

                Marshal.ReleaseComObject(results);
                Marshal.ReleaseComObject(diagnostics);
            }
        }

        private void ShowResults(hMailServer.DiagnosticResults results, string time)
        {
            while (_rows.Controls.Count > 0)
                _rows.Controls[0].Dispose();

            int problems = 0;

            // A docked control is placed above those which were added before it.
            for (int i = results.Count - 1; i >= 0; i--)
            {
                hMailServer.DiagnosticResult result = results.get_Item(i);

                if (result.Status == Warning || result.Status == Error)
                    problems++;

                _rows.Controls.Add(CreateRow(result));
                Marshal.ReleaseComObject(result);
            }

            if (time.Length == 0)
                _summary.Text = Strings.Localize("No check has been made since the server was started.");
            else if (problems == 0)
                _summary.Text = Strings.Localize("No problems were found.") + " (" + time + ")";
            else
                _summary.Text = Strings.Localize("Points to improve:") + " " + problems + " (" + time + ")";
        }

        private static Control CreateRow(hMailServer.DiagnosticResult result)
        {
            Color color = Theme.SecondaryText;
            char symbol = '';

            switch (result.Status)
            {
                case Good:
                    color = Theme.Green;
                    symbol = '';
                    break;
                case Warning:
                    color = Theme.Orange;
                    symbol = '';
                    break;
                case Error:
                    color = Theme.Red;
                    symbol = '';
                    break;
            }

            string title = Strings.Localize(result.Name);
            if (result.Description.Length > 0)
                title += "  " + result.Description;

            // A fixed text, followed by the values.
            string[] details = result.ExecutionDetails.Split(new[] {'\t'}, 2);
            string text = Strings.Localize(details[0]) + (details.Length > 1 ? " " + details[1] : "");

            return ucSecurityCheck.CreateRow(color, symbol, title, text, null);
        }

        private void AddRow(string text, Control editor, int top, int width)
        {
            _settings.Controls.Add(new Label {Text = text, Location = new Point(4, top + 3), AutoSize = true});
            editor.Location = new Point(250, top);
            editor.Width = width;
            _settings.Controls.Add(editor);
        }
    }
}

// Copyright (c) 2026 Bastivan Consulting SAS.

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using hMailServer.Administrator.Controls;
using hMailServer.Administrator.Utilities;
using hMailServer.Shared;

namespace hMailServer.Administrator
{
    /// <summary>
    ///    Lists the result of the security check, with a button to the page of each setting.
    /// </summary>
    [System.ComponentModel.DesignerCategory("Code")]
    internal class ucSecurityCheck : UserControl, ISettingsControl
    {
        private const int RowHeight = 64;

        private readonly Label _summary = new Label();
        private readonly Panel _rows = new Panel();

        public ucSecurityCheck()
        {
            Padding = new Padding(6, 10, 0, 0);
            Size = new Size(640, 447);

            _summary.Dock = DockStyle.Top;
            _summary.Height = 34;
            _summary.Font = new Font("Segoe UI", 11.25F, FontStyle.Bold);

            _rows.Dock = DockStyle.Fill;
            _rows.AutoScroll = true;

            Controls.Add(_rows);
            Controls.Add(_summary);
        }

        public bool Dirty
        {
            get { return false; }
        }

        public void LoadData()
        {
            List<SecurityResult> results = SecurityCheck.Run();

            int problems = results.FindAll(result => result.Level != SecurityLevel.Good).Count;

            _summary.Text = problems == 0
                ? Strings.Localize("All recommended settings are in place.")
                : Strings.Localize("Points to improve:") + " " + problems;

            while (_rows.Controls.Count > 0)
                _rows.Controls[0].Dispose();

            // A docked control is placed above those which were added before it.
            for (int i = results.Count - 1; i >= 0; i--)
                _rows.Controls.Add(CreateRow(results[i]));
        }

        public bool SaveData()
        {
            return true;
        }

        public void LoadResources()
        {
        }

        public void OnLeavePage()
        {
        }

        private static Control CreateRow(SecurityResult result)
        {
            bool good = result.Level == SecurityLevel.Good;
            Color color = good ? Theme.Green : result.Level == SecurityLevel.Critical ? Theme.Red : Theme.Orange;

            if (good)
                return CreateRow(color, '\uE8FB', Strings.Localize(result.Title), "", null);

            string advice = Strings.Localize(result.Advice);
            if (result.Details.Length > 0)
                advice += " (" + result.Details + ")";

            return CreateRow(color, '\uE7BA', Strings.Localize(result.Title), advice, result.Open);
        }

        /// <summary>
        ///    A row with a symbol, a title, a text if there is one, and a button if there is something to open.
        /// </summary>
        internal static Control CreateRow(Color color, char symbol, string title, string text, Action open)
        {
            var row = new Panel {Dock = DockStyle.Top, Height = text.Length == 0 ? 36 : RowHeight, Width = 600, BackColor = Theme.Page};
            row.Paint += delegate(object sender, PaintEventArgs e)
            {
                using (var line = new Pen(Theme.Line))
                    e.Graphics.DrawLine(line, 0, row.Height - 1, row.Width, row.Height - 1);
            };

            Bitmap image = TreeIcons.Draw(symbol, color, 20);
            if (image != null)
            {
                var picture = new PictureBox {Image = image, Location = new Point(4, 8), Size = image.Size};
                picture.Disposed += delegate { image.Dispose(); };
                row.Controls.Add(picture);
            }

            row.Controls.Add(new Label
            {
                Text = title,
                Font = new Font("Segoe UI", 9F, FontStyle.Bold),
                ForeColor = Theme.Navy,
                Location = new Point(32, 9),
                AutoSize = true
            });

            if (text.Length == 0)
                return row;

            row.Controls.Add(new Label
            {
                Text = text,
                Font = new Font("Segoe UI", 8.25F),
                ForeColor = Theme.SecondaryText,
                Location = new Point(32, 28),
                Size = new Size(row.Width - 32 - (open == null ? 10 : 120), 32),
                Anchor = AnchorStyles.Left | AnchorStyles.Top | AnchorStyles.Right,
                AutoEllipsis = true,
                UseMnemonic = false
            });

            if (open == null)
                return row;

            var button = new Button
            {
                Text = Strings.Localize("Open"),
                Size = new Size(89, 25),
                Location = new Point(row.Width - 89 - 10, 19),
                Anchor = AnchorStyles.Top | AnchorStyles.Right
            };
            button.Click += delegate { open(); };
            row.Controls.Add(button);

            return row;
        }
    }
}

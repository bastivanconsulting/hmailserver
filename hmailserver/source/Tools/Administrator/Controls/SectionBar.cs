// Copyright (c) 2026 Bastivan Consulting SAS.

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using hMailServer.Administrator.Nodes;
using hMailServer.Administrator.Utilities;
using hMailServer.Shared;

namespace hMailServer.Administrator.Controls
{
   /// <summary>
   ///    One of the main tabs, with the pages which are listed in the tree when it is shown.
   /// </summary>
   internal class Section
   {
      public static readonly Section Home = new Section("Home", '\uE80F', () => new INode[] {new NodeWelcome()});

      public static readonly Section Domains = new Section("Domains", '\uE774', () => new INode[]
      {
         new NodeDomains(Instances.MainForm), new NodeGlobalRules()
      });

      public static readonly Section Mail = new Section("Mail", '\uE715', () => new INode[]
      {
         new NodeProtocols(), new NodeTCPIPPorts(), new NodeIncomingRelays(), new NodeMirror(), new NodeServerMessages()
      });

      public static readonly Section Security = new Section("Security", '\uEA18', () => new INode[]
      {
         new NodeSecurityCheck(), new NodeServerCheck(), new NodeAntiSpam(), new NodeAntiVirus(), new NodeSslTls(), new NodeSSLCertificates(), new NodeAutoBan(),
         new NodeIPRanges(), new NodePasswordHashing()
      });

      public static readonly Section Server = new Section("Server", '\uE713', () => new INode[]
      {
         new NodeStatus(), new NodeLogging(), new NodeBackup(), new NodeCluster(), new NodeDiagnostics(), new NodeMXQuery(),
         new NodeServerSendout(), new NodePerformance(), new NodeScripts(), new NodeAdvanced()
      });

      public static readonly Section[] All = {Home, Domains, Mail, Security, Server};

      private readonly Func<INode[]> _createPages;

      private Section(string title, char symbol, Func<INode[]> createPages)
      {
         Title = title;
         Symbol = symbol;
         _createPages = createPages;
      }

      public string Title { get; private set; }

      public char Symbol { get; private set; }

      public INode[] CreatePages()
      {
         return _createPages();
      }
   }

   /// <summary>
   ///    The top of the main window: the name of the product followed by the main tabs.
   /// </summary>
   internal class SectionBar : Panel
   {
      public const int BarHeight = 58;

      private readonly Dictionary<Section, SectionTab> _tabs = new Dictionary<Section, SectionTab>();

      public SectionBar(Action<Section> onClick)
      {
         Dock = DockStyle.Top;
         Height = BarHeight;
         BackColor = Theme.Navy;

         var brand = new BrandPanel {Dock = DockStyle.None, Size = new Size(225, BarHeight)};
         Controls.Add(brand);

         int left = brand.Width;

         foreach (Section section in Section.All)
         {
            Section clicked = section;

            var tab = new SectionTab(Strings.Localize(section.Title), section.Symbol) {Left = left};
            tab.Click += delegate { onClick(clicked); };

            left += tab.Width;

            Controls.Add(tab);
            _tabs.Add(section, tab);
         }
      }

      public Section Selected
      {
         set
         {
            foreach (var entry in _tabs)
               entry.Value.Checked = entry.Key == value;
         }
      }

      private class SectionTab : RadioButton
      {
         private readonly Bitmap _icon;
         private bool _hover;

         public SectionTab(string text, char symbol)
         {
            AutoCheck = false;
            AutoSize = false;
            Text = text;
            Font = new Font("Segoe UI", 9.75F);

            _icon = TreeIcons.Draw(symbol, Color.White, 20);

            Size = new Size(TextRenderer.MeasureText(text, Font).Width + 52, BarHeight);
         }

         protected override void Dispose(bool disposing)
         {
            if (disposing && _icon != null)
               _icon.Dispose();

            base.Dispose(disposing);
         }

         protected override void OnMouseEnter(EventArgs e)
         {
            _hover = true;
            Invalidate();
            base.OnMouseEnter(e);
         }

         protected override void OnMouseLeave(EventArgs e)
         {
            _hover = false;
            Invalidate();
            base.OnMouseLeave(e);
         }

         protected override void OnPaint(PaintEventArgs e)
         {
            var graphics = e.Graphics;
            graphics.Clear(Checked ? Theme.BlueDark : _hover ? Theme.NavyLight : Theme.Navy);

            if (Checked)
            {
               using (var accent = new SolidBrush(Theme.Cyan))
                  graphics.FillRectangle(accent, 0, Height - 3, Width, 3);
            }

            if (_icon != null)
               graphics.DrawImage(_icon, 14, (Height - _icon.Height) / 2);

            TextRenderer.DrawText(graphics, Text, Font, new Rectangle(38, 0, Width - 38, Height), Color.White,
               TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);

            if (Focused && ShowFocusCues)
               ControlPaint.DrawFocusRectangle(graphics, new Rectangle(3, 3, Width - 6, Height - 9), Color.White, Theme.Navy);
         }
      }
   }
}

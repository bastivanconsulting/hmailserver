// Copyright (c) 2026 Bastivan Consulting SAS.

using System;
using System.Drawing;
using System.Net;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using hMailServer.Shared;

namespace hMailServer.Administrator
{
   /// <summary>
   ///    Shows a message as plain text. Nothing in it is executed or downloaded, since the
   ///    messages to the service addresses come from strangers.
   /// </summary>
   [System.ComponentModel.DesignerCategory("Code")]
   internal class formReadMessage : ThemedForm
   {
      // More than this is not readable in a window, and a message could be made to take
      // a very long time to show.
      private const int MaxLength = 200000;
      private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(2);

      public formReadMessage(hMailServer.Message message)
      {
         Text = "Message";
         ClientSize = new Size(640, 480);
         MinimumSize = new Size(480, 360);
         StartPosition = FormStartPosition.CenterParent;
         MinimizeBox = false;
         ShowInTaskbar = false;

         var subject = new Label
         {
            Text = message.Subject,
            Font = new Font("Segoe UI", 11.25F, FontStyle.Bold),
            Location = new Point(12, 10),
            Size = new Size(616, 24),
            Anchor = AnchorStyles.Left | AnchorStyles.Top | AnchorStyles.Right,
            AutoEllipsis = true,
            UseMnemonic = false
         };

         string newLine = System.Environment.NewLine;
         var details = new Label
         {
            Text = Strings.Localize("From") + ": " + message.From + newLine +
                   Strings.Localize("To") + ": " + message.To + newLine +
                   Strings.Localize("Date") + ": " + message.Date,
            ForeColor = Theme.SecondaryText,
            Location = new Point(13, 38),
            Size = new Size(614, 46),
            Anchor = AnchorStyles.Left | AnchorStyles.Top | AnchorStyles.Right,
            AutoEllipsis = true,
            UseMnemonic = false
         };

         var body = new TextBox
         {
            Text = GetText(message),
            Location = new Point(14, 92),
            Size = new Size(612, 330),
            Anchor = AnchorStyles.Left | AnchorStyles.Top | AnchorStyles.Right | AnchorStyles.Bottom,
            Multiline = true,
            ReadOnly = true,
            ScrollBars = ScrollBars.Vertical
         };

         var separator = new GroupBox
         {
            Location = new Point(0, 432),
            Size = new Size(640, 4),
            Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Bottom
         };

         var close = new Button
         {
            Name = "btnClose",
            Text = Strings.Localize("&Close"),
            DialogResult = DialogResult.Cancel,
            Location = new Point(539, 445),
            Size = new Size(89, 25),
            Anchor = AnchorStyles.Right | AnchorStyles.Bottom
         };

         Controls.AddRange(new Control[] {subject, details, body, separator, close});

         AcceptButton = close;
         CancelButton = close;
         ActiveControl = close;
      }

      private static string GetText(hMailServer.Message message)
      {
         string text = message.Body;

         if (string.IsNullOrEmpty(text) || text.Trim().Length == 0)
            text = RemoveTags(message.HTMLBody ?? "");

         if (text.Length > MaxLength)
            text = text.Substring(0, MaxLength) + "\n\n[...]";

         // The text box only understands complete line breaks.
         return text.Replace("\r\n", "\n").Replace("\n", "\r\n");
      }

      private static string RemoveTags(string html)
      {
         const RegexOptions options = RegexOptions.IgnoreCase | RegexOptions.Singleline;

         if (html.Length > MaxLength)
            html = html.Substring(0, MaxLength);

         try
         {
            string text = Regex.Replace(html, @"<(script|style|head)\b.*?</\1\s*>", "", options, Timeout);
            text = Regex.Replace(text, @"\s+", " ", options, Timeout);
            text = Regex.Replace(text, @"<(br|/p|/div|/tr|/h\d|/li)\b[^<>]*>", "\n", options, Timeout);
            text = Regex.Replace(text, "<[^<>]*>", "", options, Timeout);

            return WebUtility.HtmlDecode(text).Trim();
         }
         catch (RegexMatchTimeoutException)
         {
            return html;
         }
      }
   }
}

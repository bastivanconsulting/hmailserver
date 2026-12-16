// Copyright (c) 2026 Bastivan Consulting SAS.

using System;
using System.Drawing;
using System.Windows.Forms;
using hMailServer.Administrator.Utilities;
using hMailServer.Shared;

namespace hMailServer.Administrator.Controls
{
   /// <summary>
   ///    A large button with an icon, a title and a short description.
   /// </summary>
   internal class ActionCard : Button
   {
      private readonly Bitmap _icon;
      private readonly string _description;
      private readonly Font _titleFont = new Font("Segoe UI", 9.75F, FontStyle.Bold);
      private readonly Font _descriptionFont = new Font("Segoe UI", 8.25F);
      private bool _hover;

      public ActionCard(char symbol, string title, string description, EventHandler onClick)
      {
         Text = Strings.Localize(title);
         _description = Strings.Localize(description);
         _icon = TreeIcons.Draw(symbol, Theme.Blue, 26);

         AccessibleDescription = _description;
         Size = new Size(272, 74);
         Margin = new Padding(0, 0, 12, 12);
         Click += onClick;
      }

      protected override void Dispose(bool disposing)
      {
         if (disposing)
         {
            if (_icon != null)
               _icon.Dispose();

            _titleFont.Dispose();
            _descriptionFont.Dispose();
         }

         base.Dispose(disposing);
      }

      protected override void OnMouseEnter(EventArgs e)
      {
         _hover = true;
         base.OnMouseEnter(e);
      }

      protected override void OnMouseLeave(EventArgs e)
      {
         _hover = false;
         base.OnMouseLeave(e);
      }

      protected override void OnPaint(PaintEventArgs e)
      {
         var graphics = e.Graphics;
         graphics.Clear(_hover ? Theme.Hover : Theme.Page);

         using (var border = new Pen(_hover || Focused ? Theme.Blue : Theme.Line))
            graphics.DrawRectangle(border, 0, 0, Width - 1, Height - 1);

         if (_icon != null)
            graphics.DrawImage(_icon, 14, (Height - _icon.Height) / 2);

         const int textLeft = 52;
         const TextFormatFlags flags = TextFormatFlags.Left | TextFormatFlags.NoPrefix | TextFormatFlags.WordBreak | TextFormatFlags.EndEllipsis;

         TextRenderer.DrawText(graphics, Text, _titleFont, new Rectangle(textLeft, 10, Width - textLeft - 6, 20), Theme.Navy, flags);
         TextRenderer.DrawText(graphics, _description, _descriptionFont, new Rectangle(textLeft, 31, Width - textLeft - 6, 36), Theme.SecondaryText, flags);
      }
   }
}

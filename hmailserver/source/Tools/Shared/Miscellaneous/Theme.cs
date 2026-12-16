// Copyright (c) 2026 Bastivan Consulting SAS.

using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace hMailServer.Shared
{
   /// <summary>
   ///    The colors and fonts of hMail V2. Applied to the controls when they are shown, so that
   ///    the designer files do not have to repeat them.
   /// </summary>
   public static class Theme
   {
      public static readonly Color Navy = Color.FromArgb(5, 12, 68);
      public static readonly Color NavyLight = Color.FromArgb(22, 34, 110);
      public static readonly Color Blue = Color.FromArgb(5, 73, 245);
      public static readonly Color BlueDark = Color.FromArgb(4, 56, 190);
      public static readonly Color Cyan = Color.FromArgb(0, 224, 232);
      public static readonly Color Green = Color.FromArgb(16, 132, 78);
      public static readonly Color Orange = Color.FromArgb(196, 110, 0);
      public static readonly Color Red = Color.FromArgb(200, 40, 60);
      public static readonly Color SecondaryText = Color.FromArgb(86, 96, 125);
      public static readonly Color Page = Color.White;
      public static readonly Color Sidebar = Color.FromArgb(245, 247, 252);
      public static readonly Color Line = Color.FromArgb(198, 208, 228);
      public static readonly Color Hover = Color.FromArgb(232, 239, 254);
      public static readonly Color Border = Color.FromArgb(176, 188, 214);
      public static readonly Color BorderStrong = Color.FromArgb(120, 134, 168);
      public static readonly Color DisabledBack = Color.FromArgb(240, 242, 247);
      public static readonly Color DisabledText = Color.FromArgb(140, 148, 170);

      private const string FontName = "Segoe UI";

      private static Icon _icon;

      /// <summary>
      ///    The system colors are left alone for users who depend on them.
      /// </summary>
      public static bool Enabled
      {
         get { return !SystemInformation.HighContrast; }
      }

      public static Icon ApplicationIcon
      {
         get
         {
            if (_icon == null)
               _icon = Icon.ExtractAssociatedIcon(System.Windows.Forms.Application.ExecutablePath);

            return _icon;
         }
      }

      public static void Apply(Control root)
      {
         if (!Enabled)
            return;

         var form = root as Form;
         if (form != null)
         {
            form.Icon = ApplicationIcon;
            form.BackColor = Page;
         }

         ApplyTo(root, form);
      }

      private static void ApplyTo(Control control, Form form)
      {
         // The size is kept, since the layout depends on it.
         if (control.Font.Name != FontName)
            control.Font = new Font(FontName, control.Font.Size, control.Font.Style);

         var button = control as Button;
         if (button != null)
            StyleButton(button, IsPrimary(button, form));
         else if (control is TreeView)
            StyleTree((TreeView) control);
         else if (control is ListView)
            SetWindowTheme(control.Handle, "explorer", null);
         else if (control is TextBox)
            ThemedControls.StyleTextBox((TextBox) control);
         else if (control is CheckBox)
            ThemedControls.StyleCheckBox((CheckBox) control);
         else if (control is RadioButton)
            ThemedControls.StyleRadioButton((RadioButton) control);
         else if (control is TabControl)
            ThemedControls.StyleTabControl((TabControl) control);
         else if (control is ToolStrip)
         {
            control.BackColor = Page;
            ((ToolStrip) control).Renderer = new ToolStripProfessionalRenderer(new MenuColors()) {RoundedEdges = false};
         }
         else if (control is LinkLabel)
            ((LinkLabel) control).LinkColor = Blue;
         else if (control is Label)
         {
            if (control.Font.Bold && control.ForeColor == SystemColors.ControlText)
               control.ForeColor = Navy;
         }
         else if (control is UserControl || control is Panel)
         {
            if (control.BackColor == SystemColors.Control)
               control.BackColor = Page;
         }

         // A copy, since the order of the controls may change.
         var children = new Control[control.Controls.Count];
         control.Controls.CopyTo(children, 0);

         foreach (Control child in children)
            ApplyTo(child, form);
      }

      private static bool IsPrimary(Button button, Form form)
      {
         if (form != null && form.AcceptButton == button)
            return true;

         return button.Name == "buttonSave" || button.Name == "btnOK" || button.Name == "btnSave";
      }

      private static void StyleButton(Button button, bool primary)
      {
         const int minHeight = 23;

         if (button.Height < minHeight)
         {
            button.Top -= (minHeight - button.Height) / 2;
            button.Height = minHeight;
         }

         // Translated texts can be longer than the original.
         int missingWidth = TextRenderer.MeasureText(button.Text, button.Font).Width + 12 - button.Width;
         if (missingWidth > 0 && button.Text.Length > 3)
         {
            if ((button.Anchor & AnchorStyles.Right) != 0)
               button.Left -= missingWidth;

            button.Width += missingWidth;
         }

         ThemedControls.StyleButton(button, primary);
      }

      private static void StyleTree(TreeView tree)
      {
         tree.BackColor = Sidebar;
         tree.BorderStyle = BorderStyle.None;
         tree.ShowLines = false;
         tree.FullRowSelect = true;
         tree.HideSelection = false;
         tree.ItemHeight = 25;
         tree.Indent = 18;

         SetWindowTheme(tree.Handle, "explorer", null);
      }

      [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
      private static extern int SetWindowTheme(IntPtr handle, string applicationName, string idList);

      private class MenuColors : ProfessionalColorTable
      {
         public override Color MenuStripGradientBegin { get { return Page; } }
         public override Color MenuStripGradientEnd { get { return Page; } }
         public override Color MenuItemSelected { get { return Hover; } }
         public override Color MenuItemSelectedGradientBegin { get { return Hover; } }
         public override Color MenuItemSelectedGradientEnd { get { return Hover; } }
         public override Color MenuItemPressedGradientBegin { get { return Hover; } }
         public override Color MenuItemPressedGradientEnd { get { return Hover; } }
         public override Color MenuItemBorder { get { return Line; } }
         public override Color MenuBorder { get { return Line; } }
         public override Color ToolStripDropDownBackground { get { return Page; } }
         public override Color ImageMarginGradientBegin { get { return Page; } }
         public override Color ImageMarginGradientMiddle { get { return Page; } }
         public override Color ImageMarginGradientEnd { get { return Page; } }
      }
   }

   /// <summary>
   ///    The base of all dialogs.
   /// </summary>
   public class ThemedForm : Form
   {
      private const int FooterMargin = 12;

      private Control _separator;

      internal bool IsInFooter(Control control)
      {
         return _separator != null && control.Top > _separator.Top;
      }

      protected override void OnLoad(EventArgs e)
      {
         Theme.Apply(this);

         if (Theme.Enabled)
            CreateFooter();

         base.OnLoad(e);
      }

      /// <summary>
      ///    The buttons at the bottom of the dialogs are separated from the rest by a thin group
      ///    box. It is replaced by a footer with another color.
      /// </summary>
      private void CreateFooter()
      {
         foreach (Control control in Controls)
         {
            if (control is GroupBox && control.Height < 10)
               _separator = control;
         }

         if (_separator == null)
            return;

         _separator.Visible = false;

         // Align the buttons to the right, if there is nothing else than buttons.
         int right = 0;
         foreach (Control control in Controls)
         {
            if (control.Top <= _separator.Top)
               continue;

            if (!(control is Button))
               return;

            right = Math.Max(right, control.Right);
         }

         foreach (Control control in Controls)
         {
            if (control.Top > _separator.Top)
               control.Left += ClientSize.Width - FooterMargin - right;
         }
      }

      protected override void OnResize(EventArgs e)
      {
         base.OnResize(e);

         if (_separator != null)
            Invalidate();
      }

      protected override void OnPaintBackground(PaintEventArgs e)
      {
         base.OnPaintBackground(e);

         if (_separator == null)
            return;

         using (var background = new SolidBrush(Theme.Sidebar))
            e.Graphics.FillRectangle(background, 0, _separator.Top, ClientSize.Width, ClientSize.Height - _separator.Top);

         using (var line = new Pen(Theme.Line))
            e.Graphics.DrawLine(line, 0, _separator.Top, ClientSize.Width, _separator.Top);
      }
   }

   /// <summary>
   ///    The logo and the name of the product, shown at the top of the main window.
   /// </summary>
   public class BrandPanel : Panel
   {
      public BrandPanel()
      {
         SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.UserPaint, true);
         Dock = DockStyle.Top;
         Height = 58;
      }

      protected override void OnPaint(PaintEventArgs e)
      {
         var graphics = e.Graphics;
         graphics.Clear(Theme.Navy);

         graphics.DrawIcon(Theme.ApplicationIcon, new Rectangle(12, 12, 32, 32));

         using (var title = new Font("Segoe UI", 12F, FontStyle.Bold))
            TextRenderer.DrawText(graphics, "hMail V2", title, new Point(51, 8), Color.White);

         using (var subtitle = new Font("Segoe UI", 8.25F))
            TextRenderer.DrawText(graphics, "by Bastivan Consulting", subtitle, new Point(52, 31), Color.FromArgb(190, 205, 240));
      }
   }
}

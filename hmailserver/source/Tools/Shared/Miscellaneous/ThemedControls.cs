// Copyright (c) 2026 Bastivan Consulting SAS.

using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace hMailServer.Shared
{
   /// <summary>
   ///    Draws the standard controls in the look of hMail V2. The controls themselves are kept,
   ///    so that they work as before, also for screen readers.
   /// </summary>
   internal static class ThemedControls
   {
      private const int Radius = 4;

      public static void StyleButton(Button button, bool primary)
      {
         bool hover = false;
         bool pressed = false;

         button.FlatStyle = FlatStyle.Flat;
         button.FlatAppearance.BorderSize = 0;
         button.UseVisualStyleBackColor = false;

         button.MouseEnter += delegate { hover = true; button.Invalidate(); };
         button.MouseLeave += delegate { hover = false; button.Invalidate(); };
         button.MouseDown += delegate { pressed = true; button.Invalidate(); };
         button.MouseUp += delegate { pressed = false; button.Invalidate(); };

         button.Paint += delegate(object sender, PaintEventArgs e)
         {
            Color back = primary ? Theme.Blue : Theme.Page;
            Color border = primary ? Theme.Blue : Theme.Line;
            Color text = primary ? Color.White : Theme.Navy;

            if (!button.Enabled)
            {
               back = border = Theme.DisabledBack;
               text = Theme.DisabledText;
            }
            else if (pressed)
               back = primary ? Theme.Navy : Theme.Line;
            else if (hover)
            {
               back = primary ? Theme.BlueDark : Theme.Hover;
               border = primary ? Theme.BlueDark : Theme.Blue;
            }

            if (button.Enabled && button.Focused && button.ContainsFocus && ShowsFocus(button))
               border = primary ? Theme.Navy : Theme.Blue;

            e.Graphics.Clear(GetBackColor(button));
            FillRounded(e.Graphics, new Rectangle(0, 0, button.Width - 1, button.Height - 1), back, border);

            TextRenderer.DrawText(e.Graphics, button.Text, button.Font, button.ClientRectangle, text,
               TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.HidePrefix);
         };
      }

      public static void StyleCheckBox(CheckBox box)
      {
         StyleOption(box, delegate(Graphics graphics, Rectangle area, Color color)
         {
            bool isChecked = box.CheckState != CheckState.Unchecked;

            FillRounded(graphics, area, isChecked ? color : Theme.Page, isChecked ? color : box.Enabled ? Theme.BorderStrong : Theme.Line);

            if (!isChecked)
               return;

            using (var pen = new Pen(Color.White, 1.8F) {StartCap = LineCap.Round, EndCap = LineCap.Round})
            {
               graphics.DrawLines(pen, new[]
               {
                  new PointF(area.Left + 3.2F, area.Top + 7.2F),
                  new PointF(area.Left + 5.8F, area.Top + 9.8F),
                  new PointF(area.Left + 10.8F, area.Top + 4.4F)
               });
            }
         });
      }

      public static void StyleRadioButton(RadioButton radio)
      {
         StyleOption(radio, delegate(Graphics graphics, Rectangle area, Color color)
         {
            using (var back = new SolidBrush(radio.Checked ? color : Theme.Page))
               graphics.FillEllipse(back, area);

            using (var border = new Pen(radio.Checked ? color : radio.Enabled ? Theme.BorderStrong : Theme.Line))
               graphics.DrawEllipse(border, area);

            if (radio.Checked)
               graphics.FillEllipse(Brushes.White, area.Left + 4.5F, area.Top + 4.5F, 5, 5);
         });
      }

      private static void StyleOption(ButtonBase control, Action<Graphics, Rectangle, Color> drawSymbol)
      {
         bool hover = false;

         control.MouseEnter += delegate { hover = true; control.Invalidate(); };
         control.MouseLeave += delegate { hover = false; control.Invalidate(); };

         control.Paint += delegate(object sender, PaintEventArgs e)
         {
            var graphics = e.Graphics;
            graphics.Clear(GetBackColor(control));

            var area = new Rectangle(0, (control.Height - 15) / 2, 14, 14);
            Color color = !control.Enabled ? Theme.DisabledText : hover ? Theme.BlueDark : Theme.Blue;

            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            drawSymbol(graphics, area, color);
            graphics.SmoothingMode = SmoothingMode.Default;

            var textArea = new Rectangle(18, 0, control.Width - 17, control.Height);
            TextRenderer.DrawText(graphics, control.Text, control.Font, textArea, control.Enabled ? SystemColors.ControlText : Theme.DisabledText,
               TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.HidePrefix);

            if (control.Focused && ShowsFocus(control))
               ControlPaint.DrawFocusRectangle(graphics, new Rectangle(16, 0, control.Width - 16, control.Height));
         };
      }

      /// <summary>
      ///    The frame is drawn on the parent, around a text box without a border of its own.
      /// </summary>
      public static void StyleTextBox(TextBox box)
      {
         Control parent = box.Parent;

         // These decide the position of the text box themselves.
         if (parent == null || box.Dock != DockStyle.None || parent is FlowLayoutPanel || parent is TableLayoutPanel || parent is SplitContainer)
         {
            box.BorderStyle = BorderStyle.FixedSingle;
            return;
         }

         if (box.BorderStyle == BorderStyle.None)
            return;

         Rectangle bounds = box.Bounds;
         box.BorderStyle = BorderStyle.None;

         const int marginX = 6;
         const int marginY = 4;

         // The labels are just above the text boxes, so the frame only grows downwards. The
         // height of a text box with a single line is decided by its font.
         box.SetBounds(bounds.Left + marginX, bounds.Top + 1 + marginY, bounds.Width - 2 * marginX,
            box.Multiline ? bounds.Height - 1 - 2 * marginY : box.Height);

         Func<Rectangle> getFrame = delegate
         {
            Rectangle frame = box.Bounds;
            frame.Inflate(marginX, marginY);
            return new Rectangle(frame.Left, frame.Top, frame.Width - 1, frame.Height - 1);
         };

         Action refresh = delegate
         {
            Rectangle frame = getFrame();
            frame.Inflate(2, 2);
            parent.Invalidate(frame);
         };

         Action update = delegate
         {
            box.BackColor = box.Enabled && !box.ReadOnly ? Theme.Page : Theme.DisabledBack;
            refresh();
         };

         box.Enter += delegate { refresh(); };
         box.Leave += delegate { refresh(); };
         box.EnabledChanged += delegate { update(); };
         box.ReadOnlyChanged += delegate { update(); };
         box.VisibleChanged += delegate { refresh(); };
         box.LocationChanged += delegate { parent.Invalidate(); };
         box.SizeChanged += delegate { parent.Invalidate(); };

         parent.Paint += delegate(object sender, PaintEventArgs e)
         {
            if (box.Visible && box.Parent == parent)
               FillRounded(e.Graphics, getFrame(), box.BackColor, box.Focused ? Theme.Blue : Theme.Border);
         };

         // A click on the frame is meant for the text box.
         parent.MouseDown += delegate(object sender, MouseEventArgs e)
         {
            if (box.Enabled && box.Visible && getFrame().Contains(e.Location))
               box.Focus();
         };

         update();
      }

      public static void StyleTabControl(TabControl tabs)
      {
         tabs.Padding = new Point(14, 6);

         foreach (TabPage page in tabs.TabPages)
         {
            page.UseVisualStyleBackColor = false;
            page.BackColor = Theme.Page;
         }

         var painter = new TabPainter(tabs);
         tabs.Disposed += delegate { painter.ReleaseHandle(); };
      }

      public static void FillRounded(Graphics graphics, Rectangle area, Color back, Color border)
      {
         SmoothingMode previous = graphics.SmoothingMode;
         graphics.SmoothingMode = SmoothingMode.AntiAlias;

         const int size = Radius * 2;

         using (var path = new GraphicsPath())
         using (var brush = new SolidBrush(back))
         using (var pen = new Pen(border))
         {
            path.AddArc(area.Left, area.Top, size, size, 180, 90);
            path.AddArc(area.Right - size, area.Top, size, size, 270, 90);
            path.AddArc(area.Right - size, area.Bottom - size, size, size, 0, 90);
            path.AddArc(area.Left, area.Bottom - size, size, size, 90, 90);
            path.CloseFigure();

            graphics.FillPath(brush, path);
            graphics.DrawPath(pen, path);
         }

         graphics.SmoothingMode = previous;
      }

      /// <summary>
      ///    The corners have to show what is behind the control.
      /// </summary>
      private static Color GetBackColor(Control control)
      {
         var form = control.Parent as ThemedForm;

         return form != null && form.IsInFooter(control) ? Theme.Sidebar : control.Parent == null ? Theme.Page : control.Parent.BackColor;
      }

      private static bool ShowsFocus(Control control)
      {
         const int queryState = 0x0129;
         const int hideFocus = 1;

         return (SendMessage(control.Handle, queryState, IntPtr.Zero, IntPtr.Zero).ToInt64() & hideFocus) == 0;
      }

      /// <summary>
      ///    Tab controls have no event for drawing everything but the pages.
      /// </summary>
      private class TabPainter : NativeWindow
      {
         private const int WM_PAINT = 0x000F;
         private const int WM_ERASEBKGND = 0x0014;
         private const int WM_PRINTCLIENT = 0x0318;

         private readonly TabControl _tabs;
         private int _hover = -1;

         public TabPainter(TabControl tabs)
         {
            _tabs = tabs;

            if (tabs.IsHandleCreated)
               AssignHandle(tabs.Handle);

            tabs.HandleCreated += delegate { AssignHandle(tabs.Handle); };
            tabs.MouseMove += delegate(object sender, MouseEventArgs e) { SetHover(GetTab(e.Location)); };
            tabs.MouseLeave += delegate { SetHover(-1); };
         }

         protected override void WndProc(ref System.Windows.Forms.Message m)
         {
            if (m.Msg == WM_ERASEBKGND)
            {
               m.Result = (IntPtr) 1;
               return;
            }

            // Used when the window is drawn to something else than the screen.
            if (m.Msg == WM_PRINTCLIENT)
            {
               using (var graphics = Graphics.FromHdc(m.WParam))
                  Draw(graphics);

               return;
            }

            if (m.Msg != WM_PAINT)
            {
               base.WndProc(ref m);
               return;
            }

            PaintStructure paint;
            IntPtr deviceContext = BeginPaint(Handle, out paint);

            using (var graphics = Graphics.FromHdc(deviceContext))
            using (var buffer = BufferedGraphicsManager.Current.Allocate(graphics, _tabs.ClientRectangle))
            {
               Draw(buffer.Graphics);
               buffer.Render();
            }

            EndPaint(Handle, ref paint);
            m.Result = IntPtr.Zero;
         }

         private void Draw(Graphics graphics)
         {
            graphics.Clear(Theme.Page);

            if (_tabs.TabCount == 0)
               return;

            int bottom = _tabs.DisplayRectangle.Top - 3;

            using (var line = new Pen(Theme.Line))
               graphics.DrawLine(line, 0, bottom, _tabs.Width, bottom);

            for (int i = 0; i < _tabs.TabCount; i++)
            {
               Rectangle area = _tabs.GetTabRect(i);
               bool selected = i == _tabs.SelectedIndex;

               Color color = selected ? Theme.Blue : _hover == i ? Theme.Navy : Theme.SecondaryText;

               if (_hover == i && !selected)
               {
                  using (var back = new SolidBrush(Theme.Hover))
                     graphics.FillRectangle(back, area.Left, area.Top, area.Width, bottom - area.Top);
               }

               TextRenderer.DrawText(graphics, _tabs.TabPages[i].Text, _tabs.Font, new Rectangle(area.Left, area.Top, area.Width, bottom - area.Top), color,
                  TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.HidePrefix);

               if (selected)
               {
                  using (var accent = new SolidBrush(Theme.Blue))
                     graphics.FillRectangle(accent, area.Left + 4, bottom - 1, area.Width - 8, 3);

                  if (_tabs.Focused && ShowsFocus(_tabs))
                     ControlPaint.DrawFocusRectangle(graphics, new Rectangle(area.Left + 3, area.Top + 2, area.Width - 6, bottom - area.Top - 5));
               }
            }
         }

         private int GetTab(Point location)
         {
            for (int i = 0; i < _tabs.TabCount; i++)
            {
               if (_tabs.GetTabRect(i).Contains(location))
                  return i;
            }

            return -1;
         }

         private void SetHover(int index)
         {
            if (_hover == index)
               return;

            _hover = index;
            _tabs.Invalidate();
         }
      }

      [StructLayout(LayoutKind.Sequential)]
      private struct PaintStructure
      {
         public IntPtr DeviceContext;
         public int Erase;
         public int Left, Top, Right, Bottom;
         public int Restore;
         public int IncludeUpdate;
         [MarshalAs(UnmanagedType.ByValArray, SizeConst = 32)] public byte[] Reserved;
      }

      [DllImport("user32.dll")]
      private static extern IntPtr BeginPaint(IntPtr window, out PaintStructure paint);

      [DllImport("user32.dll")]
      private static extern bool EndPaint(IntPtr window, ref PaintStructure paint);

      [DllImport("user32.dll")]
      private static extern IntPtr SendMessage(IntPtr window, int message, IntPtr wParam, IntPtr lParam);
   }
}

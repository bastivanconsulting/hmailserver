// Copyright (c) 2026 Bastivan Consulting SAS.

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using hMailServer.Administrator.Utilities;
using hMailServer.Shared;

namespace hMailServer.Administrator.Controls
{
   /// <summary>
   ///    The content of the tab with the service addresses of a domain. The controls are placed
   ///    directly on the tab, so that changes are discovered and saved together with the domain.
   /// </summary>
   internal class ServiceAddressesTab
   {
      // Loading a message means reading its file.
      private const int MaxMessages = 100;

      private readonly TabPage _page;
      private readonly Label _labelState = new Label();
      private readonly Button _buttonCreate = new Button();
      private readonly ucCheckbox _checkForward = new ucCheckbox();
      private readonly ucText _textForward = new ucText();
      private readonly ucCheckbox _checkKeepCopy = new ucCheckbox();
      private readonly Label _labelMessages = new Label();
      private readonly ListView _listMessages = new ListView();
      private readonly Button _buttonRead = new Button();
      private readonly Button _buttonDelete = new Button();
      private readonly Button _buttonRefresh = new Button();

      private hMailServer.Domain _domain;

      public ServiceAddressesTab(TabPage page)
      {
         _page = page;

         Add(_labelState, "", 11, 12, 420, 30);
         Add(_buttonCreate, "Create the addresses", 398, 12, 150, 23);

         Add(_checkForward, "Forward to", 14, 50, 0, 0);
         Add(_textForward, "", 150, 48, 240, 20);
         Add(_checkKeepCopy, "Keep a copy here", 398, 50, 0, 0);

         Add(_labelMessages, "Received messages", 8, 84, 0, 0);
         _labelMessages.Font = new Font("Microsoft Sans Serif", 8.25F, FontStyle.Bold);

         Add(_listMessages, "", 14, 104, 426, 236);
         _listMessages.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
         _listMessages.View = View.Details;
         _listMessages.FullRowSelect = true;
         _listMessages.HideSelection = false;
         _listMessages.Columns.Add("Date", 115);
         _listMessages.Columns.Add("From", 130);
         _listMessages.Columns.Add("Subject", 175);

         Add(_buttonRead, "Read", 448, 104, 100, 25);
         Add(_buttonDelete, "Remove", 448, 135, 100, 25);
         Add(_buttonRefresh, "Refresh", 448, 166, 100, 25);

         foreach (Button button in new[] {_buttonRead, _buttonDelete, _buttonRefresh})
            button.Anchor = AnchorStyles.Top | AnchorStyles.Right;

         _buttonCreate.Click += OnCreate;
         _buttonRead.Click += OnRead;
         _buttonDelete.Click += OnDelete;
         _buttonRefresh.Click += delegate { ListMessages(); };
         _listMessages.DoubleClick += OnRead;
         _listMessages.SelectedIndexChanged += delegate { EnableDisable(); };
         _checkForward.CheckedChanged += delegate { EnableDisable(); };
      }

      public bool IsValid
      {
         get { return !_checkForward.Checked || _textForward.Text.Contains("@"); }
      }

      /// <summary>
      ///    The domain is null until it has been saved.
      /// </summary>
      public void Load(hMailServer.Domain domain)
      {
         _domain = domain;

         bool hasMailbox = false;
         List<string> missing = new List<string>();

         if (domain != null)
         {
            missing = ServiceAddresses.GetMissing(domain);

            hMailServer.Account mailbox = ServiceAddresses.GetMailbox(domain);

            if (mailbox != null)
            {
               hasMailbox = true;

               _checkForward.Checked = mailbox.ForwardEnabled;
               _textForward.Text = mailbox.ForwardAddress;
               // Keeping a copy is suggested as long as nothing has been forwarded.
               _checkKeepCopy.Checked = mailbox.ForwardKeepOriginal || !mailbox.ForwardEnabled;

               Marshal.ReleaseComObject(mailbox);
            }
         }

         _labelState.Text = domain == null
            ? Strings.Localize("The addresses are created when the domain is saved.")
            : missing.Count > 0
               ? Strings.Localize("Missing addresses:") + " " + string.Join(", ", missing.ToArray())
               : Strings.Localize("Mail to abuse, hostmaster, security and webmaster is delivered to") + " " + ServiceAddresses.Mailbox + "@" + domain.Name + ".";

         _buttonCreate.Visible = domain != null && missing.Count > 0;
         // The text uses the space of the button when there is none.
         _labelState.Width = (_buttonCreate.Visible ? _buttonCreate.Left : _page.ClientSize.Width) - _labelState.Left - 8;

         _checkForward.Enabled = hasMailbox;
         _listMessages.Enabled = hasMailbox;
         _buttonRefresh.Enabled = hasMailbox;

         ListMessages();
      }

      public void Save()
      {
         hMailServer.Account mailbox = ServiceAddresses.GetMailbox(_domain);

         if (mailbox == null)
            return;

         // Keeping the copy has no meaning, and would be lost, if nothing is forwarded.
         if (mailbox.ForwardEnabled != _checkForward.Checked || mailbox.ForwardAddress != _textForward.Text ||
             (_checkForward.Checked && mailbox.ForwardKeepOriginal != _checkKeepCopy.Checked))
         {
            mailbox.ForwardEnabled = _checkForward.Checked;
            mailbox.ForwardAddress = _textForward.Text;
            mailbox.ForwardKeepOriginal = _checkKeepCopy.Checked;
            mailbox.Save();
         }

         Marshal.ReleaseComObject(mailbox);
      }

      private void ListMessages()
      {
         _listMessages.BeginUpdate();
         _listMessages.Items.Clear();

         WithMessages(delegate(hMailServer.Messages messages)
         {
            int first = messages.Count - 1;

            for (int i = first; i >= 0 && i > first - MaxMessages; i--)
            {
               hMailServer.Message message = messages[i];

               var item = new ListViewItem(message.InternalDate.ToString());
               item.SubItems.Add(message.From);
               item.SubItems.Add(message.Subject);
               item.Tag = message.ID;
               _listMessages.Items.Add(item);

               Marshal.ReleaseComObject(message);
            }
         });

         _listMessages.EndUpdate();
         EnableDisable();
      }

      private void WithMessages(Action<hMailServer.Messages> action)
      {
         hMailServer.Account mailbox = _domain == null ? null : ServiceAddresses.GetMailbox(_domain);

         if (mailbox == null)
            return;

         using (new WaitCursor())
         {
            hMailServer.Messages messages = mailbox.Messages;

            try
            {
               action(messages);
            }
            finally
            {
               Marshal.ReleaseComObject(messages);
               Marshal.ReleaseComObject(mailbox);
            }
         }
      }

      private void EnableDisable()
      {
         bool canForward = _checkForward.Enabled && _checkForward.Checked;

         _textForward.Enabled = canForward;
         _checkKeepCopy.Enabled = canForward;
         _buttonRead.Enabled = _listMessages.SelectedItems.Count == 1;
         _buttonDelete.Enabled = _listMessages.SelectedItems.Count > 0;
      }

      private void OnCreate(object sender, EventArgs e)
      {
         try
         {
            ServiceAddresses.Create(_domain);
         }
         catch (COMException ex)
         {
            MessageBox.Show(Strings.Localize(ex.Message), EnumStrings.hMailServerAdministrator, MessageBoxButtons.OK, MessageBoxIcon.Warning);
         }

         // Shows the new account and the aliases in the tree as well.
         Instances.MainForm.RefreshCurrentNode(null);
         Load(_domain);
      }

      private void OnRead(object sender, EventArgs e)
      {
         if (_listMessages.SelectedItems.Count != 1)
            return;

         long id = (long) _listMessages.SelectedItems[0].Tag;
         formReadMessage dialog = null;

         WithMessages(delegate(hMailServer.Messages messages)
         {
            hMailServer.Message message = messages.get_ItemByDBID(id);
            dialog = new formReadMessage(message);
            Marshal.ReleaseComObject(message);
         });

         if (dialog == null)
            return;

         using (dialog)
            dialog.ShowDialog();
      }

      private void OnDelete(object sender, EventArgs e)
      {
         if (!Utility.AskDeleteItems())
            return;

         WithMessages(delegate(hMailServer.Messages messages)
         {
            foreach (ListViewItem item in _listMessages.SelectedItems)
               messages.DeleteByDBID((long) item.Tag);
         });

         ListMessages();
      }

      private void Add(Control control, string text, int left, int top, int width, int height)
      {
         control.Text = text;
         control.Location = new Point(left, top);

         if (width > 0)
            control.Size = new Size(width, height);
         else
            control.AutoSize = true;

         _page.Controls.Add(control);
      }
   }
}

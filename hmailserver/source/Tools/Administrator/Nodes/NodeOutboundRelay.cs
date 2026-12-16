using System;
using System.Collections.Generic;
using System.Text;
using System.Windows.Forms;
using hMailServer.Administrator.Utilities;
using System.Runtime.InteropServices;

namespace hMailServer.Administrator.Nodes
{
    class NodeOutboundRelay : INode
    {
        private int _outboundRelayID = 0;
        private string _outboundRelayTitle = "";

        public NodeOutboundRelay(int outboundRelayID, string outboundRelayTitle)
        {
            _outboundRelayID = outboundRelayID;
            _outboundRelayTitle = outboundRelayTitle;
        }

        public System.Drawing.Color ForeColor { get { return System.Drawing.SystemColors.WindowText; } set { } }

        public bool IsUserCreated
        {
            get { return true; }
        }

        public string Title
        {
            get
            {
                return _outboundRelayTitle;
            }
            set
            {
                _outboundRelayTitle = value;
            }
        }

        public string Icon
        {
            get
            {
               return "arrow_out.ico";
            }
        }

        public UserControl CreateControl()
        {
            return new ucOutboundRelay(_outboundRelayID);
        }

        public List<INode> SubNodes
        {
            get
            {
                List<INode> subNodes = new List<INode>();
                return subNodes;
            }
        }

        public ContextMenuStrip CreateContextMenu()
        {
            ContextMenuStrip menu = new ContextMenuStrip();
            ToolStripItem itemAdd = menu.Items.Add(Strings.Localize("Remove"));
            itemAdd.Click += OnDeleteObject;

            return menu;
        }

        public void OnDeleteObject(object sender, EventArgs args)
        {
            if (!Utility.AskDeleteItem(_outboundRelayTitle))
               return;

            hMailServer.Settings settings = APICreator.Settings;
            hMailServer.OutboundRelays outboundRelays = settings.OutboundRelays;
            
            outboundRelays.DeleteByDBID(_outboundRelayID);
            Marshal.ReleaseComObject(outboundRelays);
            Marshal.ReleaseComObject(settings);

            Instances.MainForm.RefreshParentNode();
        }
    }
}

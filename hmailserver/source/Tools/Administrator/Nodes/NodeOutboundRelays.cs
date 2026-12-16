using System;
using System.Collections.Generic;
using System.Text;
using System.Windows.Forms;
using System.Runtime.InteropServices;

using hMailServer.Administrator.Utilities;

namespace hMailServer.Administrator.Nodes
{
    class NodeOutboundRelays : INode
    {
        public string Title
        {
            get
            {
                return "Outbound relays";
            }
            set { }
        }

        public System.Drawing.Color ForeColor { get { return System.Drawing.SystemColors.WindowText; } set { } } 
       public bool IsUserCreated
        {
            get { return false; }
        }

        public string Icon
        {
            get
            {
               return "folder.ico";
            }
        }

        public UserControl CreateControl()
        {
            return new ucOutboundRelays();
        }

        public List<INode> SubNodes
        {
            get
            {
                List<INode> subNodes = new List<INode>();

                hMailServer.Settings settings = APICreator.Settings;
                
                hMailServer.OutboundRelays outboundRelays = settings.OutboundRelays;
                for (int i = 0; i < outboundRelays.Count; i++)
                {
                    hMailServer.OutboundRelay outboundRelay = outboundRelays[i];
                    subNodes.Add(new NodeOutboundRelay(outboundRelay.ID, outboundRelay.Name));
                    Marshal.ReleaseComObject(outboundRelay);
                }

                Marshal.ReleaseComObject(outboundRelays);

                return subNodes;

            }
        }


        public ContextMenuStrip CreateContextMenu()
        {
            ContextMenuStrip menu = new ContextMenuStrip();
            ToolStripItem itemAdd = menu.Items.Add(Strings.Localize("Add..."));
            itemAdd.Click += new EventHandler(OnAddIPRange);
            return menu;
        }

        internal void OnAddIPRange(object sender, EventArgs e)
        {
            IMainForm mainForm = Instances.MainForm;
            NodeOutboundRelay newRouteNode = new NodeOutboundRelay(0, "");
            mainForm.ShowItem(newRouteNode);
        }
    }
}

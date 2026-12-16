// Copyright (c) 2026 Bastivan Consulting SAS.

using System.Collections.Generic;
using System.Windows.Forms;

namespace hMailServer.Administrator.Nodes
{
    class NodeServerCheck : INode
    {
        public string Title
        {
            get { return "IP and DNS check"; }
            set { }
        }

        public System.Drawing.Color ForeColor { get { return System.Drawing.SystemColors.WindowText; } set { } }

        public bool IsUserCreated
        {
            get { return false; }
        }

        public string Icon
        {
            get { return "information.ico"; }
        }

        public UserControl CreateControl()
        {
            return new ucServerCheck();
        }

        public List<INode> SubNodes
        {
            get { return null; }
        }

        public ContextMenuStrip CreateContextMenu()
        {
            return null;
        }
    }
}

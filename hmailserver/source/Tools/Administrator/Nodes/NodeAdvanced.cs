// Copyright (c) 2010 Martin Knafve / hMailServer.com.  
// http://www.hmailserver.com

using System;
using System.Collections.Generic;
using System.Text;
using System.Windows.Forms;


namespace hMailServer.Administrator.Nodes
{
    class NodeAdvanced : INode
    {
        public string Title
        {
            get
            {
                return "Advanced";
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
               return "understanding.ico";
            }
        }

        public UserControl CreateControl()
        {
            return new ucAdvanced();
        }

        public List<INode> SubNodes
        {
            get
            {
                return null;
            }
        }


       public ContextMenuStrip CreateContextMenu()
       {
          return null;
       }
    }
}

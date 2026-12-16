// Copyright (c) 2010 Martin Knafve / hMailServer.com.  
// http://www.hmailserver.com

using System;
using System.Collections.Generic;
using System.Text;
using System.Windows.Forms;

using hMailServer.Administrator.Controls;
using hMailServer.Administrator.Nodes;

namespace hMailServer.Administrator
{
    internal interface IMainForm
    {
        void ShowItem(INode node);


        void RefreshCurrentNode(System.Drawing.Color color, string newName);
        void RefreshCurrentNode(string newName);
        void RefreshParentNode();
        bool SelectNode(ISearchNodeCriteria criteria);

        /// <summary>
        ///    Shows the page at the end of the path, and the tab with the given name if any.
        ///    Returns false if the user chose to stay on the current page.
        /// </summary>
        bool Navigate(Section section, string tabPage, params ISearchNodeCriteria[] path);
        void OnContentChanged();
        INode GetCurrentNode();

        void Repaint();

        Cursor Cursor { set; get; }

        IAsyncResult BeginInvoke(Delegate method);

    }
}

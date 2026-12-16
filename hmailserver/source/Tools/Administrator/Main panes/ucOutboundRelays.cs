// Copyright (c) 2010 Martin Knafve / hMailServer.com.  
// http://www.hmailserver.com

using System;
using System.Collections.Generic;
using System.Windows.Forms;
using hMailServer.Administrator.Utilities;
using hMailServer.Administrator.Nodes;
using System.Runtime.InteropServices;
using hMailServer.Shared;

namespace hMailServer.Administrator
{
    public partial class ucOutboundRelays : ucItemsView
    {
        public ucOutboundRelays()
        {
            InitializeComponent();
            
            new TabOrderManager(this).SetTabOrder(TabOrderManager.TabScheme.AcrossFirst);
        }

        protected override void LoadList()
        {
            listObjects.Items.Clear();

            hMailServer.Application app = APICreator.Application;
            hMailServer.Settings settings = APICreator.Settings;

            hMailServer.OutboundRelays OutboundRelays = settings.OutboundRelays;

            for (int i = 0; i < OutboundRelays.Count; i++)
            {
                hMailServer.OutboundRelay OutboundRelay = OutboundRelays[i];

                ListViewItem item = listObjects.Items.Add(OutboundRelay.Name);
                item.SubItems.Add(OutboundRelay.HostName);
                item.SubItems.Add(OutboundRelay.Priority.ToString());
                item.Tag = OutboundRelay.ID;


                Marshal.ReleaseComObject(OutboundRelay);
            }

            Marshal.ReleaseComObject(settings);
            Marshal.ReleaseComObject(OutboundRelays);
        }

        protected override ListView GetListView()
        {
            return listObjects;
        }

        protected override void DeleteItems(List<ListViewItem> items)
        {
            hMailServer.Settings settings = APICreator.Settings;
            hMailServer.OutboundRelays OutboundRelays = settings.OutboundRelays;

            foreach (var item in items)
            {
                int id = Convert.ToInt32(item.Tag);
                OutboundRelays.DeleteByDBID(id);
            }

            Marshal.ReleaseComObject(settings);
            Marshal.ReleaseComObject(OutboundRelays);
        }

        protected override void AddItem()
        {
            IMainForm mainForm = Instances.MainForm;

            // Show the new account.
            NodeOutboundRelay newNode = new NodeOutboundRelay(0, "");
            mainForm.ShowItem(newNode);
        }

    }
}

// Copyright (c) 2010 Martin Knafve / hMailServer.com.  
// http://www.hmailserver.com

using System;
using System.Windows.Forms;
using hMailServer.Administrator.Utilities;

namespace hMailServer.Administrator
{
   public partial class formAbout : hMailServer.Shared.ThemedForm
   {
      public formAbout()
      {
         InitializeComponent();

         hMailServer.Application application = APICreator.Application;

         labelVersion.Text = "hMail V2 - " + application.Version;

         Strings.Localize(this);

         // Set afterwards, since localizing replaces the name of the original product.
         labelAttribution.Text = "Developed by Bastivan Consulting SAS.\r\nBased on hMailServer by Martin Knafve.\r\nOpen source, licensed under AGPLv3.";
      }

      private void linkVisitors_LinkClicked(object sender, LinkLabelLinkClickedEventArgs e)
      {
         string url = "https://github.com/bastivanconsulting/hmailserver";

         try
         {
            System.Diagnostics.Process.Start(url);
         }
         catch (Exception ex)
         {
            MessageBox.Show(Strings.Localize("Web browser could not be started.") + Environment.NewLine + ex.Message, EnumStrings.hMailServerAdministrator, MessageBoxButtons.OK, MessageBoxIcon.Warning);
         }
      }
   }
}
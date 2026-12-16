// Copyright (c) 2010 Martin Knafve / hMailServer.com.  
// http://www.hmailserver.com

using System;
using System.Windows.Forms;

namespace hMailServer.Administrator
{
    public partial class formApplication : hMailServer.Shared.ThemedForm
    {
        public formApplication()
        {
            InitializeComponent();
            Strings.Localize(this);
        }

        private void formApplication_Load(object sender, EventArgs e)
        {

        }

        
    }
}
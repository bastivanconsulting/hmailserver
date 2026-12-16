[Icons]
Name: "{group}\hMail V2 Database Setup"; Filename: "{app}\Bin\DBSetup.exe"; Components: server;
Name: "{group}\hMail V2 Administrator"; Filename: "{app}\Bin\hMailAdmin.exe"; IconFilename: "{app}\Bin\hMailV2.ico"; Components: admintools;
Name: "{group}\Addons\Data Directory Synchronizer"; Filename: "{app}\Addons\DataDirectorySynchronizer\DataDirectorySynchronizer.exe"; Components: server;
Name: "{group}\Installation\Uninstall hMail V2"; Filename: "{app}\unins000.exe"; Components: admintools server;
Name: "{group}\Service\Start service"; Filename: "{sys}\net.exe"; Parameters: "START hMailServer"; Components: server;
Name: "{group}\Service\Stop service"; Filename: "{sys}\net.exe"; Parameters: "STOP hMailServer"; Components: server;

[Setup]
AppName=hMail V2
; Kept from hMailServer, so that an existing installation is upgraded instead of installed
; a second time beside it. hMailServerInnoExtension.iss looks it up by this name as well.
AppId=hMailServer
AppPublisher=Bastivan Consulting SAS
AppPublisherURL=https://github.com/bastivanconsulting/hmailserver
AppSupportURL=https://github.com/bastivanconsulting/hmailserver
DefaultDirName={commonpf}\hMailServer
DefaultGroupName=hMailServer
PrivilegesRequired=admin
SolidCompression=yes
WizardImageFile=setup.bmp
SetupIconFile=setup.ico
UninstallDisplayIcon={app}\Bin\hMailV2.ico
; Makes Windows read the icons again, since those of the previous version are cached.
ChangesAssociations=yes
LicenseFile=license.rtf
AllowNoIcons=yes
Uninstallable=true
DirExistsWarning=no
CreateAppDir=true
; Windows 10 version 1607 and Windows Server 2016. Windows Server 2022 and 2025 are later
; builds of the same 10.0 version.
MinVersion=10.0.14393

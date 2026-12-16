// Copyright (c) 2010 Martin Knafve / hMailServer.com.  
// http://www.hmailserver.com

#include "stdafx.h"
#include "COMError.h"
#include "InterfaceBackupSettings.h"

#include "../Common/Application/IniFileSettings.h"
#include "../Common/Application/PropertySet.h"
#include "../Common/Application/RemoteBackup.h"

InterfaceBackupSettings::InterfaceBackupSettings() :
   config_(nullptr),
   ini_file_settings_(nullptr)
{

}

bool 
InterfaceBackupSettings::LoadSettings()
{
   if (!GetIsServerAdmin())
      return false;

   config_ = HM::Configuration::Instance();
   ini_file_settings_ = HM::IniFileSettings::Instance();

   return true;
}

STDMETHODIMP InterfaceBackupSettings::get_Destination(BSTR *pVal)
{
   try
   {
      if (!config_)
         return GetAccessDenied();

      *pVal = config_->GetBackupDestination().AllocSysString();
   
      return S_OK;
   }
   catch (...)
   {
      return COMError::GenerateGenericMessage();
   }
}

STDMETHODIMP InterfaceBackupSettings::put_Destination(BSTR newVal)
{
   try
   {
      if (!config_)
         return GetAccessDenied();

      config_->SetBackupDestination(newVal);
   
      return S_OK;
   }
   catch (...)
   {
      return COMError::GenerateGenericMessage();
   }
}

STDMETHODIMP InterfaceBackupSettings::get_LogFile(BSTR *pVal)
{
   try
   {
      if (!config_)
         return GetAccessDenied();

      HM::String sLogDir = ini_file_settings_->GetLogDirectory();
      if (sLogDir.Right(1) != _T("\\"))
         sLogDir += "\\";
   
      sLogDir += "hmailserver_backup.log";
   
      *pVal = sLogDir.AllocSysString();
      
      return S_OK;
   }
   catch (...)
   {
      return COMError::GenerateGenericMessage();
   }
}

STDMETHODIMP
InterfaceBackupSettings::get_BackupSettings(VARIANT_BOOL *pVal)
{
   try
   {
      if (!config_)
         return GetAccessDenied();

      *pVal = config_->GetBackupOption(HM::Backup::BOSettings) ? VARIANT_TRUE : VARIANT_FALSE;
      return S_OK;
   }
   catch (...)
   {
      return COMError::GenerateGenericMessage();
   }
}

STDMETHODIMP
InterfaceBackupSettings::put_BackupSettings(VARIANT_BOOL newVal)
{
   try
   {
      if (!config_)
         return GetAccessDenied();

      config_->SetBackupOption(HM::Backup::BOSettings, newVal == VARIANT_TRUE);
      return S_OK;
   }
   catch (...)
   {
      return COMError::GenerateGenericMessage();
   }
}

STDMETHODIMP
InterfaceBackupSettings::get_BackupDomains(VARIANT_BOOL *pVal)
{
   try
   {
      if (!config_)
         return GetAccessDenied();

      *pVal = config_->GetBackupOption(HM::Backup::BODomains) ? VARIANT_TRUE : VARIANT_FALSE;
      return S_OK;
   }
   catch (...)
   {
      return COMError::GenerateGenericMessage();
   }
}

STDMETHODIMP
InterfaceBackupSettings::put_BackupDomains(VARIANT_BOOL newVal)
{
   try
   {
      if (!config_)
         return GetAccessDenied();

      config_->SetBackupOption(HM::Backup::BODomains, newVal == VARIANT_TRUE);
      return S_OK;
   }
   catch (...)
   {
      return COMError::GenerateGenericMessage();
   }
}

STDMETHODIMP
InterfaceBackupSettings::get_BackupMessages(VARIANT_BOOL *pVal)
{
   try
   {
      if (!config_)
         return GetAccessDenied();

      *pVal = config_->GetBackupOption(HM::Backup::BOMessages) ? VARIANT_TRUE : VARIANT_FALSE;
      return S_OK;
   }
   catch (...)
   {
      return COMError::GenerateGenericMessage();
   }
}

STDMETHODIMP
InterfaceBackupSettings::put_BackupMessages(VARIANT_BOOL newVal)
{
   try
   {
      if (!config_)
         return GetAccessDenied();

      config_->SetBackupOption(HM::Backup::BOMessages, newVal == VARIANT_TRUE);
      return S_OK;
   }
   catch (...)
   {
      return COMError::GenerateGenericMessage();
   }
}

STDMETHODIMP
InterfaceBackupSettings::get_CompressDestinationFiles(VARIANT_BOOL *pVal)
{
   try
   {
      if (!config_)
         return GetAccessDenied();

      *pVal = config_->GetBackupOption(HM::Backup::BOCompression) ? VARIANT_TRUE : VARIANT_FALSE;
      return S_OK;
   }
   catch (...)
   {
      return COMError::GenerateGenericMessage();
   }
}

STDMETHODIMP
InterfaceBackupSettings::put_CompressDestinationFiles(VARIANT_BOOL newVal)
{
   try
   {
      if (!config_)
         return GetAccessDenied();

      config_->SetBackupOption(HM::Backup::BOCompression, newVal == VARIANT_TRUE);
      return S_OK;
   }
   catch (...)
   {
      return COMError::GenerateGenericMessage();
   }
}

STDMETHODIMP InterfaceBackupSettings::get_AutomaticEnabled(VARIANT_BOOL *pVal)
{
   return COMError::Guard("InterfaceBackupSettings::get_AutomaticEnabled", [&]() -> HRESULT
   {
      if (!config_)
         return GetAccessDenied();

      auto settings = HM::Configuration::Instance()->GetSettings();
      *pVal = settings->GetBool(PROPERTY_BACKUP_AUTOMATIC) ? VARIANT_TRUE : VARIANT_FALSE;
      return S_OK;
   });
}

STDMETHODIMP InterfaceBackupSettings::put_AutomaticEnabled(VARIANT_BOOL newVal)
{
   return COMError::Guard("InterfaceBackupSettings::put_AutomaticEnabled", [&]() -> HRESULT
   {
      if (!config_)
         return GetAccessDenied();

      auto settings = HM::Configuration::Instance()->GetSettings();
      settings->SetBool(PROPERTY_BACKUP_AUTOMATIC, newVal == VARIANT_TRUE);
      return S_OK;
   });
}

STDMETHODIMP InterfaceBackupSettings::get_AutomaticTime(long *pVal)
{
   return COMError::Guard("InterfaceBackupSettings::get_AutomaticTime", [&]() -> HRESULT
   {
      if (!config_)
         return GetAccessDenied();

      auto settings = HM::Configuration::Instance()->GetSettings();
      *pVal = settings->GetLong(PROPERTY_BACKUP_AUTOMATICTIME);
      return S_OK;
   });
}

STDMETHODIMP InterfaceBackupSettings::put_AutomaticTime(long newVal)
{
   return COMError::Guard("InterfaceBackupSettings::put_AutomaticTime", [&]() -> HRESULT
   {
      if (!config_)
         return GetAccessDenied();

      auto settings = HM::Configuration::Instance()->GetSettings();
      settings->SetLong(PROPERTY_BACKUP_AUTOMATICTIME, newVal);
      return S_OK;
   });
}

STDMETHODIMP InterfaceBackupSettings::get_RemoteType(long *pVal)
{
   return COMError::Guard("InterfaceBackupSettings::get_RemoteType", [&]() -> HRESULT
   {
      if (!config_)
         return GetAccessDenied();

      auto settings = HM::Configuration::Instance()->GetSettings();
      *pVal = settings->GetLong(PROPERTY_BACKUP_REMOTETYPE);
      return S_OK;
   });
}

STDMETHODIMP InterfaceBackupSettings::put_RemoteType(long newVal)
{
   return COMError::Guard("InterfaceBackupSettings::put_RemoteType", [&]() -> HRESULT
   {
      if (!config_)
         return GetAccessDenied();

      auto settings = HM::Configuration::Instance()->GetSettings();
      settings->SetLong(PROPERTY_BACKUP_REMOTETYPE, newVal);
      return S_OK;
   });
}

STDMETHODIMP InterfaceBackupSettings::get_RemoteHost(BSTR *pVal)
{
   return COMError::Guard("InterfaceBackupSettings::get_RemoteHost", [&]() -> HRESULT
   {
      if (!config_)
         return GetAccessDenied();

      auto settings = HM::Configuration::Instance()->GetSettings();
      *pVal = settings->GetString(PROPERTY_BACKUP_REMOTEHOST).AllocSysString();
      return S_OK;
   });
}

STDMETHODIMP InterfaceBackupSettings::put_RemoteHost(BSTR newVal)
{
   return COMError::Guard("InterfaceBackupSettings::put_RemoteHost", [&]() -> HRESULT
   {
      if (!config_)
         return GetAccessDenied();

      auto settings = HM::Configuration::Instance()->GetSettings();
      settings->SetString(PROPERTY_BACKUP_REMOTEHOST, newVal);
      return S_OK;
   });
}

STDMETHODIMP InterfaceBackupSettings::get_RemotePort(long *pVal)
{
   return COMError::Guard("InterfaceBackupSettings::get_RemotePort", [&]() -> HRESULT
   {
      if (!config_)
         return GetAccessDenied();

      auto settings = HM::Configuration::Instance()->GetSettings();
      *pVal = settings->GetLong(PROPERTY_BACKUP_REMOTEPORT);
      return S_OK;
   });
}

STDMETHODIMP InterfaceBackupSettings::put_RemotePort(long newVal)
{
   return COMError::Guard("InterfaceBackupSettings::put_RemotePort", [&]() -> HRESULT
   {
      if (!config_)
         return GetAccessDenied();

      auto settings = HM::Configuration::Instance()->GetSettings();
      settings->SetLong(PROPERTY_BACKUP_REMOTEPORT, newVal);
      return S_OK;
   });
}

STDMETHODIMP InterfaceBackupSettings::get_RemotePath(BSTR *pVal)
{
   return COMError::Guard("InterfaceBackupSettings::get_RemotePath", [&]() -> HRESULT
   {
      if (!config_)
         return GetAccessDenied();

      auto settings = HM::Configuration::Instance()->GetSettings();
      *pVal = settings->GetString(PROPERTY_BACKUP_REMOTEPATH).AllocSysString();
      return S_OK;
   });
}

STDMETHODIMP InterfaceBackupSettings::put_RemotePath(BSTR newVal)
{
   return COMError::Guard("InterfaceBackupSettings::put_RemotePath", [&]() -> HRESULT
   {
      if (!config_)
         return GetAccessDenied();

      auto settings = HM::Configuration::Instance()->GetSettings();
      settings->SetString(PROPERTY_BACKUP_REMOTEPATH, newVal);
      return S_OK;
   });
}

STDMETHODIMP InterfaceBackupSettings::get_RemoteSecurity(long *pVal)
{
   return COMError::Guard("InterfaceBackupSettings::get_RemoteSecurity", [&]() -> HRESULT
   {
      if (!config_)
         return GetAccessDenied();

      auto settings = HM::Configuration::Instance()->GetSettings();
      *pVal = settings->GetLong(PROPERTY_BACKUP_REMOTESECURITY);
      return S_OK;
   });
}

STDMETHODIMP InterfaceBackupSettings::put_RemoteSecurity(long newVal)
{
   return COMError::Guard("InterfaceBackupSettings::put_RemoteSecurity", [&]() -> HRESULT
   {
      if (!config_)
         return GetAccessDenied();

      auto settings = HM::Configuration::Instance()->GetSettings();
      settings->SetLong(PROPERTY_BACKUP_REMOTESECURITY, newVal);
      return S_OK;
   });
}

STDMETHODIMP InterfaceBackupSettings::get_RemoteUsername(BSTR *pVal)
{
   return COMError::Guard("InterfaceBackupSettings::get_RemoteUsername", [&]() -> HRESULT
   {
      if (!config_)
         return GetAccessDenied();

      auto settings = HM::Configuration::Instance()->GetSettings();
      *pVal = settings->GetString(PROPERTY_BACKUP_REMOTEUSER).AllocSysString();
      return S_OK;
   });
}

STDMETHODIMP InterfaceBackupSettings::put_RemoteUsername(BSTR newVal)
{
   return COMError::Guard("InterfaceBackupSettings::put_RemoteUsername", [&]() -> HRESULT
   {
      if (!config_)
         return GetAccessDenied();

      auto settings = HM::Configuration::Instance()->GetSettings();
      settings->SetString(PROPERTY_BACKUP_REMOTEUSER, newVal);
      return S_OK;
   });
}

STDMETHODIMP InterfaceBackupSettings::get_RemoteKeyFile(BSTR *pVal)
{
   return COMError::Guard("InterfaceBackupSettings::get_RemoteKeyFile", [&]() -> HRESULT
   {
      if (!config_)
         return GetAccessDenied();

      auto settings = HM::Configuration::Instance()->GetSettings();
      *pVal = settings->GetString(PROPERTY_BACKUP_REMOTEKEYFILE).AllocSysString();
      return S_OK;
   });
}

STDMETHODIMP InterfaceBackupSettings::put_RemoteKeyFile(BSTR newVal)
{
   return COMError::Guard("InterfaceBackupSettings::put_RemoteKeyFile", [&]() -> HRESULT
   {
      if (!config_)
         return GetAccessDenied();

      auto settings = HM::Configuration::Instance()->GetSettings();
      settings->SetString(PROPERTY_BACKUP_REMOTEKEYFILE, newVal);
      return S_OK;
   });
}

STDMETHODIMP InterfaceBackupSettings::get_RemoteHostKey(BSTR *pVal)
{
   return COMError::Guard("InterfaceBackupSettings::get_RemoteHostKey", [&]() -> HRESULT
   {
      if (!config_)
         return GetAccessDenied();

      auto settings = HM::Configuration::Instance()->GetSettings();
      *pVal = settings->GetString(PROPERTY_BACKUP_REMOTEHOSTKEY).AllocSysString();
      return S_OK;
   });
}

STDMETHODIMP InterfaceBackupSettings::put_RemoteHostKey(BSTR newVal)
{
   return COMError::Guard("InterfaceBackupSettings::put_RemoteHostKey", [&]() -> HRESULT
   {
      if (!config_)
         return GetAccessDenied();

      auto settings = HM::Configuration::Instance()->GetSettings();
      settings->SetString(PROPERTY_BACKUP_REMOTEHOSTKEY, newVal);
      return S_OK;
   });
}

STDMETHODIMP InterfaceBackupSettings::get_RemoteBucket(BSTR *pVal)
{
   return COMError::Guard("InterfaceBackupSettings::get_RemoteBucket", [&]() -> HRESULT
   {
      if (!config_)
         return GetAccessDenied();

      auto settings = HM::Configuration::Instance()->GetSettings();
      *pVal = settings->GetString(PROPERTY_BACKUP_REMOTEBUCKET).AllocSysString();
      return S_OK;
   });
}

STDMETHODIMP InterfaceBackupSettings::put_RemoteBucket(BSTR newVal)
{
   return COMError::Guard("InterfaceBackupSettings::put_RemoteBucket", [&]() -> HRESULT
   {
      if (!config_)
         return GetAccessDenied();

      auto settings = HM::Configuration::Instance()->GetSettings();
      settings->SetString(PROPERTY_BACKUP_REMOTEBUCKET, newVal);
      return S_OK;
   });
}

STDMETHODIMP InterfaceBackupSettings::get_RemoteRegion(BSTR *pVal)
{
   return COMError::Guard("InterfaceBackupSettings::get_RemoteRegion", [&]() -> HRESULT
   {
      if (!config_)
         return GetAccessDenied();

      auto settings = HM::Configuration::Instance()->GetSettings();
      *pVal = settings->GetString(PROPERTY_BACKUP_REMOTEREGION).AllocSysString();
      return S_OK;
   });
}

STDMETHODIMP InterfaceBackupSettings::put_RemoteRegion(BSTR newVal)
{
   return COMError::Guard("InterfaceBackupSettings::put_RemoteRegion", [&]() -> HRESULT
   {
      if (!config_)
         return GetAccessDenied();

      auto settings = HM::Configuration::Instance()->GetSettings();
      settings->SetString(PROPERTY_BACKUP_REMOTEREGION, newVal);
      return S_OK;
   });
}

STDMETHODIMP InterfaceBackupSettings::get_RemoteKeepCount(long *pVal)
{
   return COMError::Guard("InterfaceBackupSettings::get_RemoteKeepCount", [&]() -> HRESULT
   {
      if (!config_)
         return GetAccessDenied();

      auto settings = HM::Configuration::Instance()->GetSettings();
      *pVal = settings->GetLong(PROPERTY_BACKUP_REMOTEKEEP);
      return S_OK;
   });
}

STDMETHODIMP InterfaceBackupSettings::put_RemoteKeepCount(long newVal)
{
   return COMError::Guard("InterfaceBackupSettings::put_RemoteKeepCount", [&]() -> HRESULT
   {
      if (!config_)
         return GetAccessDenied();

      auto settings = HM::Configuration::Instance()->GetSettings();
      settings->SetLong(PROPERTY_BACKUP_REMOTEKEEP, newVal);
      return S_OK;
   });
}

STDMETHODIMP InterfaceBackupSettings::get_RemoteStatus(BSTR *pVal)
{
   return COMError::Guard("InterfaceBackupSettings::get_RemoteStatus", [&]() -> HRESULT
   {
      if (!config_)
         return GetAccessDenied();

      *pVal = config_->GetSettings()->GetString(PROPERTY_BACKUP_REMOTESTATUS).AllocSysString();
      return S_OK;
   });
}

STDMETHODIMP InterfaceBackupSettings::SetRemotePassword(BSTR newVal)
{
   return COMError::Guard("InterfaceBackupSettings::SetRemotePassword", [&]() -> HRESULT
   {
      if (!config_)
         return GetAccessDenied();

      config_->GetSettings()->SetString(PROPERTY_BACKUP_REMOTEPASSWORD, newVal);
      return S_OK;
   });
}

STDMETHODIMP InterfaceBackupSettings::SetEncryptionPassword(BSTR newVal)
{
   return COMError::Guard("InterfaceBackupSettings::SetEncryptionPassword", [&]() -> HRESULT
   {
      if (!config_)
         return GetAccessDenied();

      HM::String error = HM::RemoteBackup::CheckPassword(newVal);
      if (!error.IsEmpty())
         return COMError::GenerateError(error);

      config_->GetSettings()->SetString(PROPERTY_BACKUP_ENCRYPTIONPASSWORD, newVal);
      return S_OK;
   });
}

STDMETHODIMP InterfaceBackupSettings::get_HasEncryptionPassword(VARIANT_BOOL *pVal)
{
   return COMError::Guard("InterfaceBackupSettings::get_HasEncryptionPassword", [&]() -> HRESULT
   {
      if (!config_)
         return GetAccessDenied();

      *pVal = config_->GetSettings()->GetString(PROPERTY_BACKUP_ENCRYPTIONPASSWORD).IsEmpty() ? VARIANT_FALSE : VARIANT_TRUE;
      return S_OK;
   });
}

STDMETHODIMP InterfaceBackupSettings::TestRemote(BSTR *pVal)
{
   return COMError::Guard("InterfaceBackupSettings::TestRemote", [&]() -> HRESULT
   {
      if (!config_)
         return GetAccessDenied();

      HM::String message;
      HM::RemoteBackup::Test(message);
      *pVal = message.AllocSysString();
      return S_OK;
   });
}

STDMETHODIMP InterfaceBackupSettings::GetRemoteHostKey(BSTR *pVal)
{
   return COMError::Guard("InterfaceBackupSettings::GetRemoteHostKey", [&]() -> HRESULT
   {
      if (!config_)
         return GetAccessDenied();

      try
      {
         *pVal = HM::RemoteBackup::GetHostKey().AllocSysString();
      }
      catch (const std::runtime_error &error)
      {
         return COMError::GenerateError(HM::String(error.what()));
      }

      return S_OK;
   });
}

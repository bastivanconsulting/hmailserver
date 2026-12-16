// Copyright (c) 2026 Bastivan Consulting SAS.

#include "stdafx.h"

#include "AutomaticBackupTask.h"
#include "BackupManager.h"
#include "PropertySet.h"

#ifdef _DEBUG
#define DEBUG_NEW new(_NORMAL_BLOCK, __FILE__, __LINE__)
#define new DEBUG_NEW
#endif

namespace HM
{
   void
   AutomaticBackupTask::DoWork()
   {
      std::shared_ptr<PropertySet> settings = Configuration::Instance()->GetSettings();

      if (!settings->GetBool(PROPERTY_BACKUP_AUTOMATIC))
         return;

      SYSTEMTIME now;
      GetLocalTime(&now);

      if (now.wHour * 60 + now.wMinute < settings->GetLong(PROPERTY_BACKUP_AUTOMATICTIME))
         return;

      String today;
      today.Format(_T("%04d-%02d-%02d"), now.wYear, now.wMonth, now.wDay);

      if (settings->GetString(PROPERTY_BACKUP_LASTRUN) == today)
         return;

      // If a backup or restore is already running, this is tried again a minute later.
      std::shared_ptr<BackupManager> manager = Application::Instance()->GetBackupManager();
      if (!manager || manager->GetIsRunning())
         return;

      // Set before the backup starts, so that one which fails is not repeated every minute.
      settings->SetString(PROPERTY_BACKUP_LASTRUN, today);

      manager->StartBackup();
   }
}

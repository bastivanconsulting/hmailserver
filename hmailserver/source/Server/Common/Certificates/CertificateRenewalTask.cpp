// Copyright (c) 2026 Bastivan Consulting SAS.

#include "stdafx.h"

#include "CertificateRenewalTask.h"
#include "CertificateManager.h"

#include "../Threading/WorkQueue.h"

#ifdef _DEBUG
#define DEBUG_NEW new(_NORMAL_BLOCK, __FILE__, __LINE__)
#define new DEBUG_NEW
#endif

namespace HM
{
   void
   CertificateRenewalTask::DoWork()
   {
      // A renewal can take some minutes, during which the scheduler would run no other tasks.
      // It's therefore handed over to the work queue, as a task which is only run once.
      if (GetReoccurance() == RunInfinitely)
      {
         Application::Instance()->GetMaintenanceWorkQueue()->AddTask(std::shared_ptr<CertificateRenewalTask>(new CertificateRenewalTask));
         return;
      }

      CertificateManager::RenewCertificates();
   }
}

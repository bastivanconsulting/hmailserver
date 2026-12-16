// Copyright (c) 2026 Bastivan Consulting SAS.

#pragma once

#include "../BO/ScheduledTask.h"

namespace HM
{
   // Renews the certificates from Let's Encrypt in good time.
   class CertificateRenewalTask : public ScheduledTask
   {
   public:
      virtual void DoWork();
   };
}

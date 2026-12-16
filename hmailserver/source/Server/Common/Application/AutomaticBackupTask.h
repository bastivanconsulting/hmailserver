// Copyright (c) 2026 Bastivan Consulting SAS.

#pragma once

#include "../BO/ScheduledTask.h"

namespace HM
{
   // Starts the daily backup. A backup which was missed, because the server was not
   // running, is made as soon as possible on the same day.
   class AutomaticBackupTask : public ScheduledTask
   {
   public:
      virtual void DoWork();
   };
}

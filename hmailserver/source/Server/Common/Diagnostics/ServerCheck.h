// Copyright (c) 2026 Bastivan Consulting SAS.

#pragma once

#include "DiagnosticResult.h"
#include "../BO/ScheduledTask.h"

namespace HM
{
   class Domain;

   // Checks what other mail servers see: the public IP address, whether it's blacklisted, and
   // the MX, SPF and DKIM records of the domains. Nothing is changed.
   //
   // The details of a result are a fixed text, which Administrator translates, followed by a
   // tab and the values if there are any.
   class ServerCheck
   {
   public:

      // Runs the checks, unless they are already running, and remembers the results.
      static void Run();

      static std::vector<DiagnosticResult> GetLastResults();

      // Empty if the checks have not been run since the server started.
      static String GetLastRunTime();

      // Scheduled every minute. Runs the checks in the background when it's time.
      class Task : public ScheduledTask
      {
      public:
         virtual void DoWork();
      };

   private:

      static void CheckAddress_(std::vector<DiagnosticResult> &results, String &address);
      static void CheckBlacklists_(std::vector<DiagnosticResult> &results, const String &address);
      static void CheckReverseName_(std::vector<DiagnosticResult> &results, const String &address);
      static void CheckMX_(std::vector<DiagnosticResult> &results, const String &domain, const String &address);
      static void CheckSPF_(std::vector<DiagnosticResult> &results, const String &domain, const String &address, bool uses_relay);
      static void CheckDKIM_(std::vector<DiagnosticResult> &results, std::shared_ptr<Domain> domain);

      static void LogNewProblems_(const std::vector<DiagnosticResult> &previous, const std::vector<DiagnosticResult> &results);
   };
}

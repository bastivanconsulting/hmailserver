// Copyright (c) 2026 Bastivan Consulting SAS.

#pragma once

#include "ClusterReplicator.h"
#include "../Diagnostics/DiagnosticResult.h"

#include <boost/thread.hpp>

namespace HM
{
   class ClusterServer;

   // Several servers with the same database, of which one is active. The others copy the
   // message files and take over if the active one stops.
   //
   // The active server holds a lease in the database, which it renews all the time. Another
   // server can take the lease when it has not been renewed for a minute. A server which can't
   // renew its lease stops before that, so that there are never two active servers.
   class ClusterManager : public Singleton<ClusterManager>
   {
   public:
      ClusterManager();
      ~ClusterManager();

      struct Settings
      {
         bool enabled;
         String node_name;
         // How the other servers reach this one.
         String address;
         int port;
      };

      static const int DefaultPort = 14390;

      // Stored in the ini file, since they are different for every server.
      static Settings GetSettings();
      // Returns an empty string if the settings were saved.
      static String SaveSettings(const Settings &settings);

      static bool GetIsEnabled();

      // Starts waiting for the lease. The SMTP, POP3 and IMAP servers are started when this
      // server becomes the active one.
      bool Start();

      // Another server takes over at once if the lease is released.
      void Stop(bool release_lease);

      bool GetIsRunning() const {return is_running_; }

      // Lets another server take over, while this one becomes passive.
      // Returns an empty string if there is a server which is ready.
      String SwitchOver();

      // Returns true if the file exists, or could be fetched from another server.
      bool EnsureFile(const String &file_name);

      // One result for each server: the name, its state and details.
      std::vector<DiagnosticResult> GetNodes();

   private:

      enum class LeaseResult { Mine, Other, Failure };

      void LeaseLoop_();
      void StateLoop_();

      bool UpdateNode_();
      LeaseResult UpdateLease_();
      void ReleaseLease_();
      bool GetMayTakeOver_();
      void ReadPeers_();

      bool GetShouldBeActive_() const;
      void Activate_();
      void Deactivate_();

      static std::string GetKey_();

      Settings settings_;

      // Unique for the process, since two servers could be given the same name by mistake.
      String token_;

      boost::mutex start_mutex_;
      std::atomic<bool> is_running_;
      std::atomic<bool> is_active_;

      // In milliseconds since Windows started. Zero if this server does not hold the lease.
      std::atomic<ULONGLONG> lease_renewed_;
      std::atomic<ULONGLONG> passive_until_;

      boost::mutex replicator_mutex_;
      std::shared_ptr<ClusterReplicator> replicator_;
      std::unique_ptr<ClusterServer> server_;

      boost::thread lease_thread_;
      boost::thread state_thread_;
      boost::thread replicator_thread_;
   };
}

// Copyright (c) 2026 Bastivan Consulting SAS.

#include "stdafx.h"

#include "ClusterManager.h"
#include "ClusterChannel.h"

#include "../Application/PropertySet.h"
#include "../Cache/CacheContainer.h"
#include "../SQL/DALConnection.h"
#include "../Threading/WorkQueue.h"
#include "../Util/FileUtilities.h"
#include "../Util/GUIDCreator.h"

#include <openssl/rand.h>

#include <set>
#include <stdexcept>

#ifdef _DEBUG
#define DEBUG_NEW new(_NORMAL_BLOCK, __FILE__, __LINE__)
#define new DEBUG_NEW
#endif

namespace HM
{
   namespace
   {
      // The lease can be taken after a minute, measured by the database. The margin is for the
      // time it takes to stop.
      const ULONGLONG LeaseMilliseconds = 40 * 1000;
      const int SecondsBetweenRenewals = 5;

      // After SwitchOver, so that another server has the time to take the lease.
      const ULONGLONG PassiveMilliseconds = 2 * 60 * 1000;

      String ReadSetting(const wchar_t *name, const String &default_value)
      {
         wchar_t value[256];
         GetPrivateProfileStringW(L"Cluster", name, default_value.c_str(), value, 256, IniFileSettings::GetInitializationFile().c_str());
         return value;
      }

      String GetComputerName(COMPUTER_NAME_FORMAT format)
      {
         wchar_t name[256] = {};
         DWORD size = 256;
         return GetComputerNameExW(format, name, &size) ? String(name) : String("localhost");
      }

      bool GetSupportsCluster()
      {
         // The built-in database is a file which only one server can open.
         DatabaseSettings::SQLDBType type = IniFileSettings::Instance()->GetDatabaseType();
         return type != DatabaseSettings::TypeMSSQLCompactEdition && type != DatabaseSettings::TypeUnknown && !IniFileSettings::Instance()->GetIsInternalDatabase();
      }

      std::shared_ptr<DALRecordset> Open(const SQLCommand &command)
      {
         return Application::Instance()->GetDBManager()->OpenRecordset(command);
      }
   }

   ClusterManager::ClusterManager() :
      token_(GUIDCreator::GetGUID()),
      is_running_(false),
      is_active_(false),
      lease_renewed_(0),
      passive_until_(0)
   {
      settings_.enabled = false;
      settings_.port = DefaultPort;
   }

   ClusterManager::~ClusterManager()
   {
   }

   ClusterManager::Settings
   ClusterManager::GetSettings()
   {
      Settings settings;
      settings.enabled = ReadSetting(L"Enabled", "0") == _T("1");
      settings.node_name = ReadSetting(L"NodeName", GetComputerName(ComputerNamePhysicalDnsHostname));
      settings.address = ReadSetting(L"Address", GetComputerName(ComputerNamePhysicalDnsFullyQualified));
      settings.port = _ttoi(ReadSetting(L"Port", StringParser::IntToString(DefaultPort)));
      return settings;
   }

   String
   ClusterManager::SaveSettings(const Settings &settings)
   {
      if (settings.enabled && !GetSupportsCluster())
         return "A cluster requires a PostgreSQL, MySQL, MariaDB or Microsoft SQL Server database which all servers can reach. The built-in database can not be used.";

      if (settings.node_name.IsEmpty() || settings.node_name.GetLength() > 100 || settings.address.IsEmpty() || settings.address.GetLength() > 250)
         return "Enter the name and the address of this server.";

      if (settings.port < 1 || settings.port > 65535)
         return "The port must be between 1 and 65535.";

      const String file = IniFileSettings::GetInitializationFile();

      bool saved = WritePrivateProfileStringW(L"Cluster", L"NodeName", settings.node_name.c_str(), file.c_str()) &&
         WritePrivateProfileStringW(L"Cluster", L"Address", settings.address.c_str(), file.c_str()) &&
         WritePrivateProfileStringW(L"Cluster", L"Port", StringParser::IntToString(settings.port).c_str(), file.c_str()) &&
         WritePrivateProfileStringW(L"Cluster", L"Enabled", settings.enabled ? L"1" : L"0", file.c_str());

      return saved ? "" : "The settings could not be written to " + file;
   }

   bool
   ClusterManager::GetIsEnabled()
   {
      if (!GetSettings().enabled)
         return false;

      if (GetSupportsCluster())
         return true;

      ErrorManager::Instance()->ReportError(ErrorManager::High, 5741, "ClusterManager::GetIsEnabled", "The cluster is not used, since the built-in database can not be shared between servers.");
      return false;
   }

   std::string
   ClusterManager::GetKey_()
   {
      unsigned char random[32];
      if (RAND_bytes(random, sizeof(random)) != 1)
         return "";

      String new_key;
      for (unsigned char value : random)
      {
         String digits;
         digits.Format(_T("%02x"), value);
         new_key += digits;
      }

      // The first server creates the key, and the others read it from the database.
      String key = Configuration::Instance()->GetSettings()->InitializeStringIfEmpty(PROPERTY_CLUSTER_KEY, new_key);
      return std::string(AnsiString(key).c_str());
   }

   bool
   ClusterManager::Start()
   {
      boost::lock_guard<boost::mutex> guard(start_mutex_);

      if (is_running_)
         return true;

      settings_ = GetSettings();

      const std::string key = GetKey_();
      if (key.size() != 64)
      {
         ErrorManager::Instance()->ReportError(ErrorManager::Critical, 5742, "ClusterManager::Start", "The key of the cluster could not be read from the database.");
         return false;
      }

      try
      {
         server_.reset(new ClusterServer(settings_.port, key));
      }
      catch (const std::runtime_error &error)
      {
         // The other servers can't read the files of this one, but it can still be used.
         ErrorManager::Instance()->ReportError(ErrorManager::High, 5743, "ClusterManager::Start", error.what());
      }

      {
         boost::lock_guard<boost::mutex> replicator_guard(replicator_mutex_);
         replicator_ = std::shared_ptr<ClusterReplicator>(new ClusterReplicator(key));
      }

      lease_renewed_ = 0;
      is_running_ = true;

      LOG_APPLICATION(Formatter::Format("Cluster: {0} has joined the cluster, and waits until it should be active.", settings_.node_name));

      std::shared_ptr<ClusterReplicator> replicator = replicator_;
      lease_thread_ = boost::thread([this] { LeaseLoop_(); });
      state_thread_ = boost::thread([this] { StateLoop_(); });
      replicator_thread_ = boost::thread([replicator] { replicator->Run(); });

      return true;
   }

   void
   ClusterManager::Stop(bool release_lease)
   {
      boost::lock_guard<boost::mutex> guard(start_mutex_);

      if (!is_running_)
         return;

      // The state can't change after this. The lease is renewed until the servers have stopped.
      state_thread_.interrupt();
      state_thread_.join();

      if (is_active_)
         Deactivate_();

      for (boost::thread *thread : {&lease_thread_, &replicator_thread_})
         thread->interrupt();

      lease_thread_.join();
      replicator_thread_.join();

      server_.reset();

      {
         boost::lock_guard<boost::mutex> replicator_guard(replicator_mutex_);
         replicator_.reset();
      }

      if (release_lease)
         ReleaseLease_();

      is_running_ = false;
   }

   void
   ClusterManager::LeaseLoop_()
   {
      for (;;)
      {
         try
         {
            UpdateNode_();
            ReadPeers_();

            const bool wants_lease = is_active_ || (GetTickCount64() >= passive_until_ && GetMayTakeOver_());

            if (wants_lease)
            {
               // Measured from before the database is asked, so that the time here is never
               // longer than that in the database.
               const ULONGLONG started = GetTickCount64();

               switch (UpdateLease_())
               {
               case LeaseResult::Mine:
                  lease_renewed_ = started;
                  break;
               case LeaseResult::Other:
                  lease_renewed_ = 0;
                  break;
               case LeaseResult::Failure:
                  // Remains active until the lease has expired.
                  break;
               }
            }
         }
         catch (const std::exception &error)
         {
            LOG_APPLICATION("Cluster: " + String(error.what()));
         }

         boost::this_thread::sleep_for(boost::chrono::seconds(SecondsBetweenRenewals));
      }
   }

   void
   ClusterManager::StateLoop_()
   {
      for (;;)
      {
         boost::this_thread::sleep_for(boost::chrono::milliseconds(500));

         const bool should_be_active = GetShouldBeActive_();
         if (should_be_active == is_active_)
            continue;

         // Half-started servers would be worse than a delay.
         boost::this_thread::disable_interruption disabled;

         if (should_be_active)
         {
            Activate_();
         }
         else
         {
            Deactivate_();
            lease_renewed_ = 0;
            ReleaseLease_();
         }
      }
   }

   bool
   ClusterManager::GetShouldBeActive_() const
   {
      const ULONGLONG now = GetTickCount64();
      const ULONGLONG renewed = lease_renewed_;

      return renewed != 0 && now - renewed < LeaseMilliseconds && now >= passive_until_;
   }

   void
   ClusterManager::Activate_()
   {
      LOG_APPLICATION(Formatter::Format("Cluster: {0} is now the active server.", settings_.node_name));

      // The other server may have changed anything while this one was waiting.
      CacheContainer::Instance()->Clear();

      if (!Configuration::Instance()->Load() || !Application::Instance()->StartServersNow())
      {
         ErrorManager::Instance()->ReportError(ErrorManager::Critical, 5744, "ClusterManager::Activate_", "The server could not be started, and leaves the work to another server of the cluster.");

         passive_until_ = GetTickCount64() + PassiveMilliseconds;
         lease_renewed_ = 0;
         Application::Instance()->StopServersNow();
         ReleaseLease_();
         return;
      }

      is_active_ = true;
      replicator_->SetIsActive(true);
   }

   void
   ClusterManager::Deactivate_()
   {
      LOG_APPLICATION(Formatter::Format("Cluster: {0} is no longer the active server.", settings_.node_name));

      // If the lease could not be renewed, the database can't be reached either.
      const bool lease_expired = lease_renewed_ != 0 && GetTickCount64() - lease_renewed_ >= LeaseMilliseconds;
      DALConnection::SetFailFast(lease_expired);

      Application::Instance()->StopServersNow();

      DALConnection::SetFailFast(false);

      if (lease_expired && WorkQueue::GetHasAbandonedThreads())
      {
         // Threads which still wait for the database could continue their work once another
         // server is active. Windows starts the service again.
         ErrorManager::Instance()->ReportError(ErrorManager::Critical, 5745, "ClusterManager::Deactivate_", "The server could not be stopped in time after the connection to the database was lost. The service is restarted.");
         TerminateProcess(GetCurrentProcess(), 1);
      }

      is_active_ = false;
      replicator_->SetIsActive(false);
   }

   bool
   ClusterManager::UpdateNode_()
   {
      std::shared_ptr<DatabaseConnectionManager> database = Application::Instance()->GetDBManager();

      SQLCommand select("select nodename from hm_cluster_nodes where nodename = @NODENAME");
      select.AddParameter("@NODENAME", settings_.node_name);
      std::shared_ptr<DALRecordset> records = Open(select);
      if (!records)
         return false;

      const bool exists = !records->IsEOF();
      records.reset();

      // The active server is the one the others copy from.
      SQLStatement statement(exists ? SQLStatement::STUpdate : SQLStatement::STInsert, "hm_cluster_nodes");
      if (exists)
         statement.SetWhereClause("nodename = '" + SQLStatement::Escape(settings_.node_name) + "'");
      else
         statement.AddColumn("nodename", settings_.node_name);

      statement.AddColumn("nodeaddress", settings_.address);
      statement.AddColumn("nodeport", (long) settings_.port);
      statement.AddColumn("nodeversion", Application::Instance()->GetVersionNumber());
      statement.AddColumn("nodesynced", (long) (is_active_ || replicator_->GetIsSynchronized() ? 1 : 0));
      statement.AddColumn("nodemissing", (long) replicator_->GetMissingCount());
      statement.AddColumnCommand("nodelastseen", SQLStatement::GetCurrentTimestamp());

      return database->Execute(statement);
   }

   void
   ClusterManager::ReadPeers_()
   {
      SQLCommand command(Formatter::Format("select * from hm_cluster_nodes where nodename <> @NODENAME and nodelastseen > {0}", SQLStatement::GetCurrentTimestampPlusMinutes(-1)));
      command.AddParameter("@NODENAME", settings_.node_name);

      std::shared_ptr<DALRecordset> records = Open(command);
      if (!records)
         return;

      std::vector<ClusterPeer> peers;
      for (; !records->IsEOF(); records->MoveNext())
      {
         ClusterPeer peer;
         peer.name = records->GetStringValue("nodename");
         peer.address = records->GetStringValue("nodeaddress");
         peer.port = records->GetLongValue("nodeport");
         peers.push_back(peer);
      }

      replicator_->SetPeers(peers);
   }

   bool
   ClusterManager::GetMayTakeOver_()
   //---------------------------------------------------------------------------()
   // DESCRIPTION:
   // A new server without the messages must not take over because the other one is
   // being restarted. After ten minutes, it's better than nothing.
   //---------------------------------------------------------------------------()
   {
      if (replicator_->GetIsSynchronized() || replicator_->GetWasSynchronized())
         return true;

      SQLCommand command(Formatter::Format("select count(*) as c from hm_cluster_nodes where nodename <> @NODENAME and nodesynced = 1 and nodelastseen > {0}", SQLStatement::GetCurrentTimestampPlusMinutes(-10)));
      command.AddParameter("@NODENAME", settings_.node_name);

      std::shared_ptr<DALRecordset> records = Open(command);
      return records && !records->IsEOF() && records->GetLongValue("c") == 0;
   }

   ClusterManager::LeaseResult
   ClusterManager::UpdateLease_()
   {
      // One statement, so that only one server can succeed.
      SQLCommand update(Formatter::Format("update hm_cluster_lease set leaseholder = @HOLDER, leasetoken = @NEWTOKEN, leaserenewed = {0} "
         "where leaseid = 1 and (leasetoken = @TOKEN or leasetoken = '' or leaserenewed < {1})",
         SQLStatement::GetCurrentTimestamp(), SQLStatement::GetCurrentTimestampPlusMinutes(-1)));
      update.AddParameter("@HOLDER", settings_.node_name);
      update.AddParameter("@NEWTOKEN", token_);
      update.AddParameter("@TOKEN", token_);

      if (!Application::Instance()->GetDBManager()->Execute(update))
         return LeaseResult::Failure;

      SQLCommand select("select leasetoken from hm_cluster_lease where leaseid = 1");
      std::shared_ptr<DALRecordset> records = Open(select);

      if (!records || records->IsEOF())
         return LeaseResult::Failure;

      return records->GetStringValue("leasetoken") == token_ ? LeaseResult::Mine : LeaseResult::Other;
   }

   void
   ClusterManager::ReleaseLease_()
   {
      SQLCommand command("update hm_cluster_lease set leaseholder = '', leasetoken = '' where leaseid = 1 and leasetoken = @TOKEN");
      command.AddParameter("@TOKEN", token_);
      Application::Instance()->GetDBManager()->Execute(command);
   }

   String
   ClusterManager::SwitchOver()
   {
      if (!is_active_)
         return "This server is not the active one.";

      SQLCommand command(Formatter::Format("select count(*) as c from hm_cluster_nodes where nodename <> @NODENAME and nodesynced = 1 and nodemissing = 0 and nodelastseen > {0}", SQLStatement::GetCurrentTimestampPlusMinutes(-1)));
      command.AddParameter("@NODENAME", settings_.node_name);

      std::shared_ptr<DALRecordset> records = Open(command);
      if (!records || records->IsEOF() || records->GetLongValue("c") == 0)
         return "No other server is ready to take over.";

      passive_until_ = GetTickCount64() + PassiveMilliseconds;
      return "";
   }

   bool
   ClusterManager::EnsureFile(const String &file_name)
   {
      if (FileUtilities::Exists(file_name))
         return true;

      std::shared_ptr<ClusterReplicator> replicator;
      {
         boost::lock_guard<boost::mutex> guard(replicator_mutex_);
         replicator = replicator_;
      }

      return replicator && replicator->Fetch(file_name);
   }

   std::vector<DiagnosticResult>
   ClusterManager::GetNodes()
   {
      std::vector<DiagnosticResult> results;

      SQLCommand lease_command(Formatter::Format("select leaseholder from hm_cluster_lease where leaseid = 1 and leasetoken <> '' and leaserenewed > {0}", SQLStatement::GetCurrentTimestampPlusMinutes(-1)));
      std::shared_ptr<DALRecordset> lease = Open(lease_command);
      const String holder = lease && !lease->IsEOF() ? lease->GetStringValue("leaseholder") : String();

      std::set<String> online;
      SQLCommand online_command(Formatter::Format("select nodename from hm_cluster_nodes where nodelastseen > {0}", SQLStatement::GetCurrentTimestampPlusMinutes(-1)));
      std::shared_ptr<DALRecordset> online_records = Open(online_command);
      for (; online_records && !online_records->IsEOF(); online_records->MoveNext())
         online.insert(online_records->GetStringValue("nodename"));

      SQLCommand command("select * from hm_cluster_nodes order by nodename");
      std::shared_ptr<DALRecordset> records = Open(command);

      for (; records && !records->IsEOF(); records->MoveNext())
      {
         const String name = records->GetStringValue("nodename");
         const long missing = records->GetLongValue("nodemissing");
         const bool is_online = online.find(name) != online.end();

         String state = "Passive";
         DiagnosticResult::Status status = DiagnosticResult::Good;

         if (!is_online)
         {
            state = "Offline";
            status = DiagnosticResult::Error;
         }
         else if (name == holder)
         {
            state = "Active";
            status = missing > 0 ? DiagnosticResult::Warning : DiagnosticResult::Good;
         }
         else if (records->GetLongValue("nodesynced") != 1)
         {
            state = "Copying";
            status = DiagnosticResult::Warning;
         }
         else if (missing > 0)
         {
            status = DiagnosticResult::Warning;
         }

         // Address, version, missing files and when the server was last seen.
         const String details = Formatter::Format("{0}:{1}\t{2}\t{3}\t{4}", records->GetStringValue("nodeaddress"), (int) records->GetLongValue("nodeport"),
            records->GetStringValue("nodeversion"), (int) missing, records->GetStringValue("nodelastseen"));

         DiagnosticResult result(name, state, status == DiagnosticResult::Good, details);
         result.SetStatus(status);
         results.push_back(result);
      }

      return results;
   }
}

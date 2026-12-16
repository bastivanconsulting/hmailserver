// Copyright (c) 2026 Bastivan Consulting SAS.

#include "stdafx.h"

#include "ClusterReplicator.h"
#include "ClusterChannel.h"

#include "../Util/FileUtilities.h"
#include "../../IMAP/IMAPConfiguration.h"

#include <boost/filesystem.hpp>

#include <stdexcept>

#ifdef _DEBUG
#define DEBUG_NEW new(_NORMAL_BLOCK, __FILE__, __LINE__)
#define new DEBUG_NEW
#endif

namespace HM
{
   namespace
   {
      const int SecondsBetweenRuns = 2;
      const ULONGLONG SynchronizeInterval = 60 * 60 * 1000;
      const ULONGLONG FirstSynchronizeInterval = 30 * 1000;
      const ULONGLONG KeysInterval = 60 * 1000;
      const ULONGLONG RetryInterval = 15 * 1000;
      const ULONGLONG QueueCheckDelay = 30 * 1000;
      const ULONGLONG IdleTime = 8 * 1000;
      const ULONGLONG UnreachableDelay = 15 * 1000;

      const __int64 WindowSize = 5000;
      // A message can become visible after one with a higher ID, if it was saved more slowly.
      const __int64 Overlap = 200;

      const int DeliveredType = 2;

      // Written when all messages have been copied. It's in the data directory, so that it's gone
      // if the disk has been replaced.
      const wchar_t *MarkerFile = L"cluster-synchronized.txt";
      const __int64 MarkerDays = 7;

      // Messages in the process of being saved have no row in the database yet.
      const __int64 MinHoursBeforeRemoval = 24;

      size_t GetHash(String relative_path)
      {
         relative_path.ToLower();
         return std::hash<std::wstring>()(std::wstring(relative_path.c_str()));
      }

      bool GetIsKey(const String &relative_path)
      {
         return relative_path.Right(4).CompareNoCase(_T(".eml")) != 0;
      }

      bool GetLocalInfo(const String &file_name, __int64 &size, __int64 &time, __int64 *created = nullptr)
      {
         WIN32_FILE_ATTRIBUTE_DATA data;
         if (!GetFileAttributesExW(file_name.c_str(), GetFileExInfoStandard, &data))
            return false;

         if (created)
            *created = ((__int64) data.ftCreationTime.dwHighDateTime << 32) | data.ftCreationTime.dwLowDateTime;

         size = ((__int64) data.nFileSizeHigh << 32) | data.nFileSizeLow;
         time = ((__int64) data.ftLastWriteTime.dwHighDateTime << 32) | data.ftLastWriteTime.dwLowDateTime;
         return true;
      }
   }

   ClusterReplicator::ClusterReplicator(const std::string &key) :
      key_(key),
      last_id_(-1),
      peer_failed_(false),
      is_active_(false),
      is_synchronized_(false),
      missing_count_(0)
   {
   }

   ClusterReplicator::~ClusterReplicator()
   {
   }

   void
   ClusterReplicator::SetPeers(const std::vector<ClusterPeer> &peers)
   {
      boost::lock_guard<boost::mutex> guard(peers_mutex_);
      peers_ = peers;
   }

   bool
   ClusterReplicator::GetWasSynchronized() const
   {
      __int64 size = 0, time = 0;
      if (!GetLocalInfo(GetFullPath_(MarkerFile), size, time))
         return false;

      FILETIME now;
      GetSystemTimeAsFileTime(&now);
      return (((__int64) now.dwHighDateTime << 32) | now.dwLowDateTime) - time < MarkerDays * 24 * 3600 * 10000000;
   }

   std::vector<ClusterPeer>
   ClusterReplicator::GetPeers_()
   {
      boost::lock_guard<boost::mutex> guard(peers_mutex_);
      return peers_;
   }

   String
   ClusterReplicator::GetFullPath_(const String &relative_path)
   {
      return FileUtilities::Combine(IniFileSettings::Instance()->GetDataDirectory(), relative_path);
   }

   void
   ClusterReplicator::Run()
   {
      ULONGLONG next_synchronize = 0;
      ULONGLONG next_keys = 0;
      ULONGLONG next_retry = 0;

      for (;;)
      {
         try
         {
            ULONGLONG now = GetTickCount64();

            // The certificates are needed before the first connection is accepted.
            if (now >= next_keys)
            {
               CopyKeys_();
               // The other servers are not known yet just after the start.
               next_keys = GetPeers_().empty() ? 0 : now + KeysInterval;
            }

            if (now >= next_synchronize)
            {
               Synchronize_();
               next_synchronize = GetTickCount64() + (is_synchronized_ || is_active_ ? SynchronizeInterval : FirstSynchronizeInterval);
            }

            // The active server creates the messages itself.
            if (!is_active_)
            {
               CopyNewMessages_();
               CheckQueue_();
            }

            if (now >= next_retry)
            {
               RetryMissing_();
               next_retry = GetTickCount64() + RetryInterval;
            }

            missing_count_ = (int) missing_.size();
         }
         catch (const std::exception &error)
         {
            LOG_APPLICATION("Cluster: " + String(error.what()));
         }

         boost::this_thread::sleep_for(boost::chrono::seconds(SecondsBetweenRuns));
      }
   }

   ClusterClient *
   ClusterReplicator::GetClient_(const ClusterPeer &peer)
   {
      const ULONGLONG now = GetTickCount64();
      std::unique_ptr<ClusterClient> &client = clients_[peer.name];
      ULONGLONG &last_used = last_used_[peer.name];

      // The other server closes connections which are not used.
      if (now - last_used > IdleTime)
         client.reset();
      last_used = now;

      if (client)
         return client.get();

      ULONGLONG &unreachable_until = unreachable_until_[peer.name];
      if (GetTickCount64() < unreachable_until)
         return nullptr;

      try
      {
         client.reset(new ClusterClient(peer.address, peer.port, key_));
      }
      catch (const std::runtime_error &error)
      {
         unreachable_until = GetTickCount64() + UnreachableDelay;
         LOG_APPLICATION(Formatter::Format("Cluster: No connection to {0} ({1}, port {2}). {3}", peer.name, peer.address, peer.port, String(error.what())));
      }

      return client.get();
   }

   bool
   ClusterReplicator::Download_(const String &relative_path, bool replace)
   {
      const std::vector<ClusterPeer> peers = GetPeers_();
      if (peers.empty())
         peer_failed_ = true;

      for (const ClusterPeer &peer : peers)
      {
         boost::this_thread::interruption_point();

         bool answered = false;

         // The other server may have closed a connection which has not been used for a while.
         for (int attempt = 0; attempt < 2; attempt++)
         {
            ClusterClient *client = GetClient_(peer);
            if (!client)
               break;

            try
            {
               if (client->Download(relative_path, GetFullPath_(relative_path), replace, GetIsKey(relative_path)))
                  return true;
               answered = true;
               break;
            }
            catch (const std::runtime_error &)
            {
               clients_[peer.name].reset();
            }
         }

         if (!answered)
            peer_failed_ = true;
      }

      return false;
   }

   bool
   ClusterReplicator::Fetch(const String &file_name)
   {
      const String data_directory = IniFileSettings::Instance()->GetDataDirectory() + "\\";

      if (file_name.Left(data_directory.GetLength()).CompareNoCase(data_directory) != 0)
         return false;

      const String relative_path = file_name.Mid(data_directory.GetLength());

      if (!ClusterServer::GetIsAllowed(relative_path))
         return false;

      // Another connection than that of Run, which can be busy with a large file.
      for (const ClusterPeer &peer : GetPeers_())
      {
         try
         {
            ClusterClient client(peer.address, peer.port, key_);
            if (client.Download(relative_path, file_name, false, false))
               return true;
         }
         catch (const std::runtime_error &)
         {
            // Try the next one.
         }
      }

      return false;
   }

   ClusterReplicator::ReadResult
   ClusterReplicator::ReadLastID_(__int64 &last_id)
   {
      SQLCommand command("select max(messageid) as maxid from hm_messages");
      std::shared_ptr<DALRecordset> records = Application::Instance()->GetDBManager()->OpenRecordset(command);

      if (!records)
         return ReadResult::Failure;

      last_id = records->IsEOF() || records->GetIsNull("maxid") ? 0 : records->GetInt64Value("maxid");
      return ReadResult::Success;
   }

   ClusterReplicator::ReadResult
   ClusterReplicator::ReadAccounts_()
   {
      SQLCommand command("select accountid, accountaddress from hm_accounts");
      std::shared_ptr<DALRecordset> records = Application::Instance()->GetDBManager()->OpenRecordset(command);

      if (!records)
         return ReadResult::Failure;

      accounts_.clear();
      for (; !records->IsEOF(); records->MoveNext())
         accounts_[records->GetInt64Value("accountid")] = records->GetStringValue("accountaddress");

      return ReadResult::Success;
   }

   ClusterReplicator::ReadResult
   ClusterReplicator::ReadMessages_(__int64 after_id, __int64 last_id, std::vector<MessageFile> &messages)
   {
      SQLCommand command("select messageid, messageaccountid, messagefolderid, messagefilename, messagetype from hm_messages where messageid > @AFTERID and messageid <= @LASTID order by messageid");
      command.AddParameter("@AFTERID", after_id);
      command.AddParameter("@LASTID", last_id);

      std::shared_ptr<DALRecordset> records = Application::Instance()->GetDBManager()->OpenRecordset(command);
      if (!records)
         return ReadResult::Failure;

      bool accounts_read = false;

      for (; !records->IsEOF(); records->MoveNext())
      {
         const String name = records->GetStringValue("messagefilename");
         const __int64 account_id = records->GetInt64Value("messageaccountid");

         // Messages from very old installations can have full paths. These are not copied.
         if (name.GetLength() < 4 || FileUtilities::IsFullPath(name))
            continue;

         MessageFile message;
         message.id = records->GetInt64Value("messageid");
         message.is_delivered = records->GetLongValue("messagetype") == DeliveredType;

         // The same locations as in PersistentMessage::GetFileName.
         if (account_id > 0)
         {
            auto account = accounts_.find(account_id);

            if (account == accounts_.end() && !accounts_read)
            {
               accounts_read = true;
               if (ReadAccounts_() == ReadResult::Failure)
                  return ReadResult::Failure;
               account = accounts_.find(account_id);
            }

            // The account has just been deleted.
            if (account == accounts_.end())
               continue;

            message.relative_path = StringParser::ExtractDomain(account->second) + "\\" + StringParser::ExtractAddress(account->second) + "\\" + name.Mid(1, 2) + "\\" + name;
         }
         else if (records->GetInt64Value("messagefolderid") > 0)
         {
            message.relative_path = String(IMAPConfiguration::GetPublicFolderDiskName()) + "\\" + name.Mid(1, 2) + "\\" + name;
         }
         else
         {
            message.relative_path = name;
         }

         messages.push_back(message);
      }

      return ReadResult::Success;
   }

   void
   ClusterReplicator::Ensure_(const MessageFile &message)
   {
      if (FileUtilities::Exists(GetFullPath_(message.relative_path)) || Download_(message.relative_path, false))
         missing_.erase(message.id);
      else
         missing_[message.id] = message.relative_path;
   }

   void
   ClusterReplicator::CopyNewMessages_()
   {
      __int64 last_id = 0;
      if (last_id_ < 0 || ReadLastID_(last_id) == ReadResult::Failure)
         return;

      for (__int64 start = std::max<__int64>(0, last_id_ - Overlap); start < last_id; start += WindowSize)
      {
         std::vector<MessageFile> messages;
         if (ReadMessages_(start, start + WindowSize, messages) == ReadResult::Failure)
            return;

         for (const MessageFile &message : messages)
         {
            boost::this_thread::interruption_point();
            Ensure_(message);

            // The file of a message in the queue can still be changed or moved.
            if (!message.is_delivered && queue_.find(message.id) == queue_.end() && message.id > last_id_)
               queue_[message.id] = GetTickCount64() + QueueCheckDelay;
         }
      }

      last_id_ = std::max(last_id_, last_id);
   }

   void
   ClusterReplicator::CheckQueue_()
   {
      const ULONGLONG now = GetTickCount64();

      for (auto iterator = queue_.begin(); iterator != queue_.end();)
      {
         if (now < iterator->second)
         {
            iterator++;
            continue;
         }

         boost::this_thread::interruption_point();

         const __int64 id = iterator->first;
         std::vector<MessageFile> messages;
         if (ReadMessages_(id - 1, id, messages) == ReadResult::Failure)
            return;

         iterator = queue_.erase(iterator);

         if (messages.empty())
         {
            missing_.erase(id);
            continue;
         }

         const MessageFile &message = messages[0];
         Ensure_(message);

         if (message.is_delivered)
            continue;

         // Rules, virus scanners and spam filters can have changed the message.
         __int64 local_size = 0, local_time = 0;
         if (!GetLocalInfo(GetFullPath_(message.relative_path), local_size, local_time))
            continue;

         for (const ClusterPeer &peer : GetPeers_())
         {
            ClusterClient *client = GetClient_(peer);
            if (!client)
               continue;

            try
            {
               __int64 size = 0, time = 0;
               if (client->GetInfo(message.relative_path, size, time) && time > local_time)
                  Download_(message.relative_path, true);
            }
            catch (const std::runtime_error &)
            {
               clients_[peer.name].reset();
            }
         }
      }
   }

   void
   ClusterReplicator::RetryMissing_()
   {
      for (auto iterator = missing_.begin(); iterator != missing_.end();)
      {
         if (FileUtilities::Exists(GetFullPath_(iterator->second)) || Download_(iterator->second, false))
            iterator = missing_.erase(iterator);
         else
            iterator++;
      }
   }

   void
   ClusterReplicator::CopyKeys_()
   {
      // The newest file is used on all servers, whichever of them created it.
      for (const ClusterPeer &peer : GetPeers_())
      {
         ClusterClient *client = GetClient_(peer);
         if (!client)
            continue;

         try
         {
            for (const String &relative_path : client->ListKeys())
            {
               __int64 size = 0, time = 0, local_size = 0, local_time = 0;

               if (!client->GetInfo(relative_path, size, time))
                  continue;

               const String file_name = GetFullPath_(relative_path);
               if (!GetLocalInfo(file_name, local_size, local_time) || time > local_time)
                  client->Download(relative_path, file_name, true, true);
            }
         }
         catch (const std::runtime_error &error)
         {
            clients_[peer.name].reset();
            LOG_APPLICATION(Formatter::Format("Cluster: The certificates and DKIM keys could not be copied from {0}. {1}", peer.name, String(error.what())));
         }
      }
   }

   void
   ClusterReplicator::Synchronize_()
   {
      __int64 last_id = 0;
      if (ReadLastID_(last_id) == ReadResult::Failure || ReadAccounts_() == ReadResult::Failure)
         return;

      std::unordered_set<size_t> expected;
      missing_.clear();
      peer_failed_ = false;

      // Messages which arrive in the meantime are copied as usual.
      if (last_id_ < 0)
         last_id_ = last_id;

      for (__int64 start = 0; start < last_id; start += WindowSize)
      {
         std::vector<MessageFile> messages;

         // Files must never be removed because of an incomplete list.
         if (ReadMessages_(start, start + WindowSize, messages) == ReadResult::Failure)
            return;

         for (const MessageFile &message : messages)
         {
            boost::this_thread::interruption_point();

            Ensure_(message);
            expected.insert(GetHash(message.relative_path));
         }

         missing_count_ = (int) missing_.size();

         if (!is_active_)
            CopyNewMessages_();
      }

      // Files which no server has can't be copied, but that has to be certain: a new server
      // which has not reached the others yet must not look as if it were ready.
      if (missing_.empty() || !peer_failed_)
      {
         is_synchronized_ = true;
         FileUtilities::WriteToFile(GetFullPath_(MarkerFile), AnsiString("This server has the messages of the cluster."));
      }

      if (!is_active_ && is_synchronized_)
         RemoveDeleted_(expected);
   }

   void
   ClusterReplicator::RemoveDeleted_(const std::unordered_set<size_t> &expected)
   //---------------------------------------------------------------------------()
   // DESCRIPTION:
   // Messages which users have deleted must not remain on the other servers. Only
   // files named like messages are considered, and nothing is removed if it looks as
   // if the data directory belongs to another database.
   //---------------------------------------------------------------------------()
   {
      const boost::filesystem::path data_directory(IniFileSettings::Instance()->GetDataDirectory().c_str());
      const size_t prefix_length = data_directory.native().size() + 1;

      FILETIME now;
      GetSystemTimeAsFileTime(&now);
      const __int64 newest = (((__int64) now.dwHighDateTime << 32) | now.dwLowDateTime) - MinHoursBeforeRemoval * 3600 * 10000000;

      std::vector<String> deleted;
      size_t count = 0;

      boost::system::error_code error;
      boost::filesystem::recursive_directory_iterator iterator(data_directory, error), end;

      for (; !error && iterator != end; iterator.increment(error))
      {
         boost::this_thread::interruption_point();

         const String file_name = String(iterator->path().c_str());
         const String relative_path = file_name.Mid((int) prefix_length);

         if (GetIsKey(relative_path) || !ClusterServer::GetIsAllowed(relative_path))
            continue;

         count++;

         // A copied message keeps the time of the original, so only the creation time tells
         // since when the file has been here.
         __int64 size = 0, time = 0, created = 0;
         if (expected.find(GetHash(relative_path)) == expected.end() && GetLocalInfo(file_name, size, time, &created) && created < newest)
            deleted.push_back(file_name);
      }

      if (deleted.empty())
         return;

      if (deleted.size() > 100 && deleted.size() > count / 2)
      {
         ErrorManager::Instance()->ReportError(ErrorManager::High, 5740, "ClusterReplicator::RemoveDeleted_",
            Formatter::Format("More than half of the message files on this server, {0} of {1}, are missing in the database. Nothing was removed. Check that the data directory belongs to this cluster.", (int) deleted.size(), (int) count));
         return;
      }

      for (const String &file_name : deleted)
      {
         // The role can change at any time.
         if (is_active_)
            return;

         DeleteFileW(file_name.c_str());
      }

      LOG_APPLICATION(Formatter::Format("Cluster: {0} files of deleted messages were removed from this server.", (int) deleted.size()));
   }
}

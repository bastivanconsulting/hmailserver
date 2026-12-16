// Copyright (c) 2026 Bastivan Consulting SAS.

#pragma once

#include <atomic>
#include <map>
#include <memory>
#include <string>
#include <unordered_set>
#include <vector>

namespace HM
{
   class ClusterClient;

   struct ClusterPeer
   {
      String name;
      String address;
      int port;
   };

   // Copies the files which are missing on this server from the other ones. The database is
   // shared, so it tells which messages there should be. Every server does this, also the active
   // one: after a failure, the last messages may only exist on the server which failed, and are
   // fetched when it's back.
   class ClusterReplicator
   {
   public:
      explicit ClusterReplicator(const std::string &key);
      ~ClusterReplicator();

      // Runs until the thread is interrupted.
      void Run();

      void SetPeers(const std::vector<ClusterPeer> &peers);
      void SetIsActive(bool is_active) {is_active_ = is_active; }

      // All files have been compared with the database at least once.
      bool GetIsSynchronized() const {return is_synchronized_; }
      // The same within the last days, also before the server was restarted. Only the latest
      // messages can be missing.
      bool GetWasSynchronized() const;
      int GetMissingCount() const {return missing_count_; }

      // Fetches one file at once, for a client or a delivery which is waiting for it.
      bool Fetch(const String &file_name);

   private:

      struct MessageFile
      {
         __int64 id;
         String relative_path;
         bool is_delivered;
      };

      enum class ReadResult { Success, Failure };

      void CopyNewMessages_();
      void CheckQueue_();
      void RetryMissing_();
      void CopyKeys_();
      void Synchronize_();
      void RemoveDeleted_(const std::unordered_set<size_t> &expected);

      void Ensure_(const MessageFile &message);
      bool Download_(const String &relative_path, bool replace);

      ReadResult ReadMessages_(__int64 after_id, __int64 last_id, std::vector<MessageFile> &messages);
      ReadResult ReadLastID_(__int64 &last_id);
      ReadResult ReadAccounts_();

      ClusterClient *GetClient_(const ClusterPeer &peer);
      std::vector<ClusterPeer> GetPeers_();

      static String GetFullPath_(const String &relative_path);

      std::string key_;

      boost::mutex peers_mutex_;
      std::vector<ClusterPeer> peers_;

      // Only used by the thread of Run.
      std::map<String, std::unique_ptr<ClusterClient> > clients_;
      std::map<String, ULONGLONG> last_used_;
      std::map<String, ULONGLONG> unreachable_until_;
      std::map<__int64, String> accounts_;
      std::map<__int64, String> missing_;
      // The messages in the queue, and when they are compared with the active server.
      std::map<__int64, ULONGLONG> queue_;
      __int64 last_id_;
      // A server could not be asked, so a missing file may still exist there.
      bool peer_failed_;

      std::atomic<bool> is_active_;
      std::atomic<bool> is_synchronized_;
      std::atomic<int> missing_count_;
   };
}

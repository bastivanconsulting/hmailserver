// Copyright (c) 2010 Martin Knafve / hMailServer.com.
// http://www.hmailserver.com

#pragma once

#include <map>
#include <mutex>
#include <string>

namespace HM
{
   // Counts events per key and refuses those which exceed a limit within a time window.
   //
   // The count is a sliding window estimate: the events of the current window, plus the
   // share of the previous window which is still within reach. This costs one small entry
   // per key no matter how many events there are, and unlike a counter which is reset at
   // every window boundary, it does not let twice the limit through around the boundary.
   //
   // Carries no Windows dependency and does not read the clock, so that it can be tested
   // in the portable build.
   class RateLimiter
   {
   public:

      RateLimiter(long long window_seconds, size_t max_keys);

      // Registers an event, unless the limit has been reached. Returns true if the event
      // is allowed. Refused events are not counted, so a client which keeps on trying is
      // let in again as soon as its earlier events are old enough. A limit of 0 or less
      // means no limit.
      bool TryAcquire(const std::string &key, long limit, long long now_seconds);

      void Clear();

      size_t GetKeyCount() const;

   private:

      struct Counter
      {
         long long window = 0;
         long long current = 0;
         long long previous = 0;
      };

      void RemoveExpired_(long long window);

      const long long window_seconds_;
      const size_t max_keys_;

      long long last_cleanup_window_;

      std::map<std::string, Counter> counters_;
      mutable std::mutex mutex_;
   };
}

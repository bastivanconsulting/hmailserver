// Copyright (c) 2010 Martin Knafve / hMailServer.com.
// http://www.hmailserver.com

#include "stdafx.h"

#include "RateLimiter.h"

#include <algorithm>

#ifdef _DEBUG
#define DEBUG_NEW new(_NORMAL_BLOCK, __FILE__, __LINE__)
#define new DEBUG_NEW
#endif

namespace HM
{
   RateLimiter::RateLimiter(long long window_seconds, size_t max_keys) :
      window_seconds_(window_seconds),
      max_keys_(max_keys),
      last_cleanup_window_(0)
   {

   }

   bool
   RateLimiter::TryAcquire(const std::string &key, long limit, long long now_seconds)
   {
      if (limit <= 0)
         return true;

      std::lock_guard<std::mutex> guard(mutex_);

      // The time was read before the lock was taken, so another thread can have come here first
      // with a later time. Going back to the previous window would clear the counts.
      now_seconds = (std::max)(now_seconds, last_cleanup_window_ * window_seconds_);

      const long long window = now_seconds / window_seconds_;

      // Once per window is enough to keep only the keys which can still affect a count.
      if (window != last_cleanup_window_)
      {
         RemoveExpired_(window);
         last_cleanup_window_ = window;
      }

      auto iter = counters_.find(key);

      if (iter == counters_.end())
      {
         // Memory is bounded. Should someone manage to use this many keys in one window,
         // mail from new keys is let through rather than refused: turning everyone away
         // would let the attacker block legitimate senders.
         if (counters_.size() >= max_keys_)
            return true;

         iter = counters_.emplace(key, Counter()).first;
         iter->second.window = window;
      }

      Counter &counter = iter->second;

      if (counter.window != window)
      {
         counter.previous = counter.window == window - 1 ? counter.current : 0;
         counter.current = 0;
         counter.window = window;
      }

      // Rounded up, so that a client can not exceed the limit by the rounding.
      const long long remaining_of_previous = window_seconds_ - now_seconds % window_seconds_;
      const long long carried_over = (counter.previous * remaining_of_previous + window_seconds_ - 1) / window_seconds_;

      if (carried_over + counter.current >= limit)
         return false;

      counter.current++;

      return true;
   }

   void
   RateLimiter::RemoveExpired_(long long window)
   {
      for (auto iter = counters_.begin(); iter != counters_.end();)
      {
         if (iter->second.window < window - 1)
            iter = counters_.erase(iter);
         else
            ++iter;
      }
   }

   void
   RateLimiter::Clear()
   {
      std::lock_guard<std::mutex> guard(mutex_);

      counters_.clear();
      last_cleanup_window_ = 0;
   }

   size_t
   RateLimiter::GetKeyCount() const
   {
      std::lock_guard<std::mutex> guard(mutex_);

      return counters_.size();
   }
}

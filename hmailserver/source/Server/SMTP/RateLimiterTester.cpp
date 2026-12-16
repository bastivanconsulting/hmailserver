// Copyright (c) 2010 Martin Knafve / hMailServer.com.
// http://www.hmailserver.com

#include "stdafx.h"

#include "RateLimiterTester.h"
#include "RateLimiter.h"

#ifdef _DEBUG
#define DEBUG_NEW new(_NORMAL_BLOCK, __FILE__, __LINE__)
#define new DEBUG_NEW
#endif

namespace HM
{
   namespace
   {
      // The start of a window, for a window of 60 seconds.
      const long long Start = 60 * 1000;

      int CountAllowed(RateLimiter &limiter, const std::string &key, long limit, long long now, int attempts)
      {
         int allowed = 0;

         for (int i = 0; i < attempts; i++)
         {
            if (limiter.TryAcquire(key, limit, now))
               allowed++;
         }

         return allowed;
      }
   }

   std::vector<AnsiString>
   RateLimiterTester::Run()
   {
      failures_.clear();

      TestLimit_();
      TestNoLimit_();
      TestKeysAreIndependent_();
      TestSlidingWindow_();
      TestRefusedEventsAreNotCounted_();
      TestMemoryIsBounded_();

      return failures_;
   }

   void
   RateLimiterTester::Check_(bool condition, const AnsiString &what)
   {
      if (!condition)
         failures_.push_back(AnsiString("Rate limiter: ") + what);
   }

   void
   RateLimiterTester::TestLimit_()
   {
      RateLimiter limiter(60, 100);

      Check_(CountAllowed(limiter, "a", 5, Start, 20) == 5, "exactly the limit is allowed");
   }

   void
   RateLimiterTester::TestNoLimit_()
   {
      RateLimiter limiter(60, 100);

      Check_(CountAllowed(limiter, "a", 0, Start, 1000) == 1000, "0 means no limit");
      Check_(limiter.GetKeyCount() == 0, "nothing is stored when there is no limit");
   }

   void
   RateLimiterTester::TestKeysAreIndependent_()
   {
      RateLimiter limiter(60, 100);

      CountAllowed(limiter, "a", 5, Start, 20);

      Check_(CountAllowed(limiter, "b", 5, Start, 20) == 5, "one key does not use up the limit of another");
   }

   void
   RateLimiterTester::TestSlidingWindow_()
   {
      RateLimiter limiter(60, 100);

      CountAllowed(limiter, "a", 10, Start + 59, 10);

      Check_(CountAllowed(limiter, "a", 10, Start + 60, 10) == 0, "a window boundary does not reset the count");
      Check_(CountAllowed(limiter, "a", 10, Start + 90, 10) == 5, "half of the limit is back after half a window");
      Check_(CountAllowed(limiter, "a", 10, Start + 240, 20) == 10, "the full limit is back after a pause");
   }

   void
   RateLimiterTester::TestRefusedEventsAreNotCounted_()
   {
      RateLimiter limiter(60, 100);

      CountAllowed(limiter, "a", 10, Start, 1000);

      Check_(CountAllowed(limiter, "a", 10, Start + 90, 20) == 5, "refused events do not prolong the block");
   }

   void
   RateLimiterTester::TestMemoryIsBounded_()
   {
      RateLimiter limiter(60, 3);

      Check_(limiter.TryAcquire("a", 1, Start), "first key");
      Check_(limiter.TryAcquire("b", 1, Start), "second key");
      Check_(limiter.TryAcquire("c", 1, Start), "third key");
      Check_(limiter.TryAcquire("d", 1, Start), "a new key is let through when full");
      Check_(limiter.GetKeyCount() == 3, "no more keys than the maximum are stored");
      Check_(!limiter.TryAcquire("a", 1, Start), "stored keys are still limited when full");

      limiter.TryAcquire("e", 1, Start + 120);
      Check_(limiter.GetKeyCount() == 1, "expired keys are removed");
   }
}

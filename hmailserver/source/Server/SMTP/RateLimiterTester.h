// Copyright (c) 2010 Martin Knafve / hMailServer.com.
// http://www.hmailserver.com

#pragma once

namespace HM
{
   class RateLimiterTester
   {
   public:

      std::vector<AnsiString> Run();

   private:

      void Check_(bool condition, const AnsiString &what);

      void TestLimit_();
      void TestNoLimit_();
      void TestKeysAreIndependent_();
      void TestSlidingWindow_();
      void TestRefusedEventsAreNotCounted_();
      void TestMemoryIsBounded_();

      std::vector<AnsiString> failures_;
   };
}

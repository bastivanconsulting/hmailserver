// Copyright (c) 2010 Martin Knafve / hMailServer.com.
// http://www.hmailserver.com

#pragma once

#include "RateLimiter.h"

namespace HM
{
   // Applies the SMTP rate limits of the server settings.
   //
   // Clients which have not authenticated are counted by IP address, and those who have by
   // account, since many users may share an address and a stolen password may be used from
   // many addresses.
   class SMTPRateLimiter
   {
   public:

      static SMTPRateLimiter &Instance();

      bool AllowConnection(const IPAddress &address);

      // The account is empty if the client has not authenticated.
      bool AllowMessage(const IPAddress &address, const String &account);
      bool AllowRecipient(const String &account);

      void Clear();

   private:

      SMTPRateLimiter();

      static bool IsExempt_(const IPAddress &address);
      static std::string GetKey_(const IPAddress &address);
      static std::string GetKey_(const String &account);
      static long long GetSeconds_();

      RateLimiter connections_;
      RateLimiter messages_;
      RateLimiter account_messages_;
      RateLimiter account_recipients_;
   };
}

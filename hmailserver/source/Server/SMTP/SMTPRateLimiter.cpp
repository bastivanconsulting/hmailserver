// Copyright (c) 2010 Martin Knafve / hMailServer.com.
// http://www.hmailserver.com

#include "stdafx.h"

#include "SMTPRateLimiter.h"
#include "SMTPConfiguration.h"

#include "../Common/BO/IncomingRelays.h"

#include <chrono>

#ifdef _DEBUG
#define DEBUG_NEW new(_NORMAL_BLOCK, __FILE__, __LINE__)
#define new DEBUG_NEW
#endif

namespace HM
{
   namespace
   {
      const long long Minute = 60;
      const long long Hour = 60 * Minute;

      // An upper bound of the memory used, reached only if this many different addresses
      // or accounts are active within two windows.
      const size_t MaxKeys = 100000;

      boost::asio::ip::address Normalize(const IPAddress &address)
      {
         boost::asio::ip::address result = address.GetAddress();

         // An IPv4 client connected to an IPv6 socket. Without this, all of them would be
         // in the same /64 and share one limit.
         if (result.is_v6() && result.to_v6().is_v4_mapped())
            return boost::asio::ip::make_address_v4(boost::asio::ip::v4_mapped, result.to_v6());

         return result;
      }
   }

   SMTPRateLimiter::SMTPRateLimiter() :
      connections_(Minute, MaxKeys),
      messages_(Minute, MaxKeys),
      account_messages_(Hour, MaxKeys),
      account_recipients_(Hour, MaxKeys)
   {

   }

   SMTPRateLimiter &
   SMTPRateLimiter::Instance()
   {
      static SMTPRateLimiter instance;

      return instance;
   }

   bool
   SMTPRateLimiter::AllowConnection(const IPAddress &address)
   {
      std::shared_ptr<SMTPConfiguration> configuration = Configuration::Instance()->GetSMTPConfiguration();

      if (!configuration->GetRateLimitEnabled() || IsExempt_(address))
         return true;

      return connections_.TryAcquire(GetKey_(address), configuration->GetRateLimitConnections(), GetSeconds_());
   }

   bool
   SMTPRateLimiter::AllowMessage(const IPAddress &address, const String &account)
   {
      std::shared_ptr<SMTPConfiguration> configuration = Configuration::Instance()->GetSMTPConfiguration();

      if (!configuration->GetRateLimitEnabled())
         return true;

      if (!account.IsEmpty())
         return account_messages_.TryAcquire(GetKey_(account), configuration->GetRateLimitAccountMessages(), GetSeconds_());

      if (IsExempt_(address))
         return true;

      return messages_.TryAcquire(GetKey_(address), configuration->GetRateLimitMessages(), GetSeconds_());
   }

   bool
   SMTPRateLimiter::AllowRecipient(const String &account)
   {
      std::shared_ptr<SMTPConfiguration> configuration = Configuration::Instance()->GetSMTPConfiguration();

      if (!configuration->GetRateLimitEnabled() || account.IsEmpty())
         return true;

      return account_recipients_.TryAcquire(GetKey_(account), configuration->GetRateLimitAccountRecipients(), GetSeconds_());
   }

   void
   SMTPRateLimiter::Clear()
   {
      connections_.Clear();
      messages_.Clear();
      account_messages_.Clear();
      account_recipients_.Clear();
   }

   bool
   SMTPRateLimiter::IsExempt_(const IPAddress &address)
   {
      // Programs on the server itself, such as web mail, and the servers which the
      // administrator has set up to forward mail from everyone else.
      if (Normalize(address).is_loopback())
         return true;

      return Configuration::Instance()->GetSMTPConfiguration()->GetIncomingRelays()->IsIncomingRelay(address);
   }

   std::string
   SMTPRateLimiter::GetKey_(const IPAddress &address)
   {
      boost::asio::ip::address normalized = Normalize(address);

      if (normalized.is_v4())
         return normalized.to_string();

      // A single IPv6 client normally has a /64 at its disposal, so count by that.
      boost::asio::ip::address_v6::bytes_type bytes = normalized.to_v6().to_bytes();

      return "v6:" + std::string(reinterpret_cast<const char*>(bytes.data()), 8);
   }

   std::string
   SMTPRateLimiter::GetKey_(const String &account)
   {
      String lower_case = account;
      lower_case.MakeLower();

      return std::string(AnsiString(lower_case).c_str());
   }

   long long
   SMTPRateLimiter::GetSeconds_()
   {
      // Not the wall clock, which may be set back.
      return std::chrono::duration_cast<std::chrono::seconds>(std::chrono::steady_clock::now().time_since_epoch()).count();
   }
}

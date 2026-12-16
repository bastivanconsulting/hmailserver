// Copyright (c) 2026 Bastivan Consulting SAS.

#include "stdafx.h"

#include "ServerCheck.h"

#include "../AntiSpam/DKIM/DKIMKey.h"
#include "../Application/PropertySet.h"
#include "../BO/Domain.h"
#include "../BO/Domains.h"
#include "../BO/OutboundRelays.h"
#include "../TCPIP/DNSResolver.h"
#include "../TCPIP/HostNameAndIpAddress.h"
#include "../Threading/WorkQueue.h"
#include "../Util/CurlSession.h"
#include "../Util/Time.h"
#include "../Util/Utilities.h"

#include "../../SMTP/BLCheck.h"
#include "../../SMTP/SMTPConfiguration.h"
#include "../../SMTP/SPF/SPF.h"

#include <windns.h>

#include <algorithm>
#include <atomic>
#include <stdexcept>

#ifdef _DEBUG
#define DEBUG_NEW new(_NORMAL_BLOCK, __FILE__, __LINE__)
#define new DEBUG_NEW
#endif

namespace HM
{
   namespace
   {
      boost::mutex results_mutex;
      std::vector<DiagnosticResult> last_results;
      String last_run_time;
      ULONGLONG last_run_tick = 0;

      std::atomic<bool> is_running(false);

      void Add(std::vector<DiagnosticResult> &results, const String &name, const String &subject, DiagnosticResult::Status status, const String &text, const String &values = "")
      {
         DiagnosticResult result(name, subject, status == DiagnosticResult::Good, values.IsEmpty() ? text : text + "\t" + values);
         result.SetStatus(status);
         results.push_back(result);
      }

      // 10/8, 172.16/12, 192.168/16, 100.64/10, 169.254/16 and 127/8.
      bool GetIsPublicIPv4(const String &text)
      {
         boost::system::error_code error;
         boost::asio::ip::address_v4 address = boost::asio::ip::make_address_v4(std::string(AnsiString(text).c_str()), error);
         if (error)
            return false;

         unsigned int value = address.to_uint();

         return (value >> 24) != 10 && (value >> 24) != 127 && (value >> 24) != 0 && (value >> 24) < 224 &&
                (value >> 20) != 0xAC1 && (value >> 16) != 0xC0A8 && (value >> 22) != 0x191 && (value >> 16) != 0xA9FE;
      }

      std::vector<String> GetLocalAddresses()
      {
         std::vector<String> addresses;
         boost::system::error_code error;
         boost::asio::io_context context;
         boost::asio::ip::tcp::resolver resolver(context);

         for (const auto &entry : resolver.resolve(boost::asio::ip::tcp::v4(), boost::asio::ip::host_name(error), "", error))
            addresses.push_back(String(entry.endpoint().address().to_string().c_str()));

         return addresses;
      }

      bool Contains(const std::vector<String> &values, const String &value)
      {
         return std::any_of(values.begin(), values.end(), [&](const String &item) { return item.CompareNoCase(value) == 0; });
      }

      // The value of a tag in a DKIM record. White space has no meaning in the key.
      String GetTag(const String &record, const String &tag)
      {
         for (String part : StringParser::SplitString(record, ";"))
         {
            int position = part.Find(_T("="));
            if (position < 0)
               continue;

            String name = part.Left(position);
            name.Trim();

            if (name.CompareNoCase(tag) == 0)
            {
               String value = part.Mid(position + 1);
               value.Replace(_T(" "), _T(""));
               value.Replace(_T("\t"), _T(""));
               return value;
            }
         }

         return "";
      }
   }

   std::vector<DiagnosticResult>
   ServerCheck::GetLastResults()
   {
      boost::lock_guard<boost::mutex> guard(results_mutex);
      return last_results;
   }

   String
   ServerCheck::GetLastRunTime()
   {
      boost::lock_guard<boost::mutex> guard(results_mutex);
      return last_run_time;
   }

   void
   ServerCheck::Task::DoWork()
   {
      // DNS lookups can take minutes, during which the scheduler would run no other tasks.
      if (GetReoccurance() == RunInfinitely)
      {
         int hours = Configuration::Instance()->GetSettings()->GetLong(PROPERTY_SERVERCHECK_HOURS);
         if (hours <= 0 || is_running)
            return;

         {
            boost::lock_guard<boost::mutex> guard(results_mutex);
            if (last_run_tick != 0 && GetTickCount64() - last_run_tick < (ULONGLONG) hours * 3600 * 1000)
               return;
         }

         Application::Instance()->GetMaintenanceWorkQueue()->AddTask(std::shared_ptr<Task>(new Task));
         return;
      }

      ServerCheck::Run();
   }

   void
   ServerCheck::Run()
   {
      if (is_running.exchange(true))
         return;

      struct Finished { ~Finished() { is_running = false; } } finished;

      std::vector<DiagnosticResult> results;
      String address;

      CheckAddress_(results, address);

      if (!address.IsEmpty())
      {
         CheckBlacklists_(results, address);
         CheckReverseName_(results, address);
      }

      OutboundRelays relays;
      relays.Refresh();
      bool uses_relay = !relays.GetDeliveryOrder().empty() || !Configuration::Instance()->GetSMTPConfiguration()->GetSMTPRelayer().IsEmpty();

      Domains domains;
      domains.Refresh();

      for (std::shared_ptr<Domain> domain : domains.GetSnapshot())
      {
         if (!domain->GetIsActive())
            continue;

         boost::this_thread::interruption_point();

         CheckMX_(results, domain->GetName(), address);
         CheckSPF_(results, domain->GetName(), address, uses_relay);
         CheckDKIM_(results, domain);
      }

      LogNewProblems_(GetLastResults(), results);

      boost::lock_guard<boost::mutex> guard(results_mutex);
      last_results = results;
      last_run_time = Time::GetCurrentDateTime();
      last_run_tick = GetTickCount64();
   }

   void
   ServerCheck::CheckAddress_(std::vector<DiagnosticResult> &results, String &address)
   {
      const String name = "Public IP address";
      std::shared_ptr<PropertySet> settings = Configuration::Instance()->GetSettings();

      address = settings->GetString(PROPERTY_SERVERCHECK_IPADDRESS);

      if (address.IsEmpty())
      {
         String service = settings->GetString(PROPERTY_SERVERCHECK_IPSERVICE);

         if (service.IsEmpty())
         {
            Add(results, name, "", DiagnosticResult::Unknown, "Enter the public IP address of the server, or a service which tells it.");
            return;
         }

         try
         {
            CurlSession session(std::string(AnsiString(service).c_str()), "https");
            session.Set(CURLOPT_IPRESOLVE, (long) CURL_IPRESOLVE_V4);
            session.Set(CURLOPT_TIMEOUT, 30L);

            address = String(session.Perform(256).c_str());
            address.Trim();

            if (session.GetResponseCode() != 200 || !GetIsPublicIPv4(address))
               throw std::runtime_error("The service did not answer with a public IP address.");
         }
         catch (const std::runtime_error &error)
         {
            address = "";
            Add(results, name, "", DiagnosticResult::Unknown, "The public IP address could not be determined.", error.what());
            return;
         }
      }
      else if (!GetIsPublicIPv4(address))
      {
         Add(results, name, address, DiagnosticResult::Error, "This is not a public IPv4 address.");
         address = "";
         return;
      }

      if (Contains(GetLocalAddresses(), address))
         Add(results, name, address, DiagnosticResult::Good, "The server has this public address itself.");
      else
         Add(results, name, address, DiagnosticResult::Good, "The server is behind a router or firewall with this public address.");
   }

   void
   ServerCheck::CheckBlacklists_(std::vector<DiagnosticResult> &results, const String &address)
   {
      const String name = "Blacklists";
      const String reversed = BLCheck::GetRevertedIP(address);

      std::vector<String> listed, clean, unavailable;

      for (String list : StringParser::SplitString(Configuration::Instance()->GetSettings()->GetString(PROPERTY_SERVERCHECK_BLACKLISTS), ","))
      {
         list.Trim();
         if (list.IsEmpty())
            continue;

         boost::this_thread::interruption_point();

         DNSResolver resolver;
         std::vector<String> answers, test_answers;

         // RFC 5782: every list contains 127.0.0.2. Lists which have been closed, or which refuse
         // the DNS server, would otherwise make every address look clean.
         bool usable = resolver.GetIpAddressesWithRetry("2.0.0.127." + list, test_answers, false) &&
            std::any_of(test_answers.begin(), test_answers.end(), [](const String &answer) { return answer.Left(6) == _T("127.0."); });

         if (!usable || !resolver.GetIpAddressesWithRetry(reversed + "." + list, answers, false))
         {
            unavailable.push_back(list);
            continue;
         }

         // 127.255.255.x are errors, and answers outside of 127.0.0.0/16 come from a DNS server
         // which answers for names which don't exist.
         std::vector<String> codes;
         for (const String &answer : answers)
         {
            if (answer.Left(6) == _T("127.0."))
               codes.push_back(answer);
         }

         if (!codes.empty())
            listed.push_back(list + " (" + StringParser::JoinVector(codes, ", ") + ")");
         else if (answers.empty())
            clean.push_back(list);
         else
            unavailable.push_back(list);
      }

      if (!listed.empty())
         Add(results, name, address, DiagnosticResult::Error, "The address is blacklisted. Ask the lists to remove it once the cause has been solved:", StringParser::JoinVector(listed, ", "));
      else if (!clean.empty())
         Add(results, name, address, DiagnosticResult::Good, "The address is not blacklisted by:", StringParser::JoinVector(clean, ", "));

      if (!unavailable.empty())
         Add(results, name, address, DiagnosticResult::Unknown, "These lists did not answer. Some refuse public DNS servers, such as 8.8.8.8:", StringParser::JoinVector(unavailable, ", "));
   }

   void
   ServerCheck::CheckReverseName_(std::vector<DiagnosticResult> &results, const String &address)
   {
      const String name = "Reverse DNS (PTR)";

      DNSResolver resolver;
      std::vector<String> names;

      if (!resolver.GetPTRRecords(address, names))
      {
         Add(results, name, address, DiagnosticResult::Unknown, "The DNS lookup failed.");
         return;
      }

      if (names.empty())
      {
         Add(results, name, address, DiagnosticResult::Error, "The address has no name. Ask your Internet provider to add one, since many servers refuse mail without it.");
         return;
      }

      for (const String &host : names)
      {
         std::vector<String> addresses;
         if (resolver.GetIpAddresses(host, addresses, true) && Contains(addresses, address))
         {
            Add(results, name, address, DiagnosticResult::Good, "The name of the address is:", host);
            return;
         }
      }

      Add(results, name, address, DiagnosticResult::Warning, "The name of the address does not point back to it:", StringParser::JoinVector(names, ", "));
   }

   void
   ServerCheck::CheckMX_(std::vector<DiagnosticResult> &results, const String &domain, const String &address)
   {
      const String name = "MX";

      DNSResolver resolver;
      std::vector<String> hosts;

      // Other record types than MX are not considered, since a domain should have one.
      if (!resolver.GetRecordsOfType(domain, DNS_TYPE_MX, hosts))
      {
         Add(results, name, domain, DiagnosticResult::Unknown, "The DNS lookup failed.");
         return;
      }

      if (hosts.empty())
      {
         Add(results, name, domain, DiagnosticResult::Error, "The domain has no MX record, so it may not receive any mail.");
         return;
      }

      // RFC 7505.
      if (hosts.size() == 1 && (hosts[0] == _T(".") || hosts[0].IsEmpty()))
      {
         Add(results, name, domain, DiagnosticResult::Error, "The MX record says that the domain does not receive any mail.");
         return;
      }

      std::vector<String> addresses;
      for (const String &host : hosts)
      {
         std::vector<String> host_addresses;
         if (!resolver.GetIpAddresses(host, host_addresses, true) || host_addresses.empty())
         {
            Add(results, name, domain, DiagnosticResult::Error, "The mail server in the MX record does not exist in DNS:", host);
            return;
         }

         addresses.insert(addresses.end(), host_addresses.begin(), host_addresses.end());
      }

      const String list = StringParser::JoinVector(hosts, ", ");

      if (address.IsEmpty())
         Add(results, name, domain, DiagnosticResult::Unknown, "The MX record exists, but could not be compared with the address of the server:", list);
      else if (Contains(addresses, address))
         Add(results, name, domain, DiagnosticResult::Good, "The MX record points to this server:", list);
      else
         Add(results, name, domain, DiagnosticResult::Warning, "The MX record points to another server. This is correct if you use a filter in front of this server:", list);
   }

   void
   ServerCheck::CheckSPF_(std::vector<DiagnosticResult> &results, const String &domain, const String &address, bool uses_relay)
   {
      const String name = "SPF";

      DNSResolver resolver;
      std::vector<String> texts;

      if (!resolver.GetTXTRecords(domain, texts))
      {
         Add(results, name, domain, DiagnosticResult::Unknown, "The DNS lookup failed.");
         return;
      }

      std::vector<String> records;
      for (const String &text : texts)
      {
         if (text.CompareNoCase(_T("v=spf1")) == 0 || text.Left(7).CompareNoCase(_T("v=spf1 ")) == 0)
            records.push_back(text);
      }

      if (records.empty())
      {
         if (address.IsEmpty() || uses_relay)
            Add(results, name, domain, DiagnosticResult::Error, "The domain has no SPF record.");
         else
            Add(results, name, domain, DiagnosticResult::Error, "The domain has no SPF record. Publish this TXT record:", "v=spf1 mx ip4:" + address + " -all");
         return;
      }

      if (records.size() > 1)
      {
         Add(results, name, domain, DiagnosticResult::Error, "The domain has several SPF records, which makes all of them invalid. Keep only one.");
         return;
      }

      // The relay is what other servers see, and its address is not known here.
      if (uses_relay)
      {
         Add(results, name, domain, DiagnosticResult::Good, "The SPF record exists. Check that it contains your outbound relay:", records[0]);
         return;
      }

      if (address.IsEmpty())
      {
         Add(results, name, domain, DiagnosticResult::Unknown, "The SPF record exists, but could not be compared with the address of the server:", records[0]);
         return;
      }

      String explanation;
      switch (SPF::Instance()->Test(address, "postmaster@" + domain, Utilities::ComputerName(), explanation))
      {
      case SPFResult::Pass:
         Add(results, name, domain, DiagnosticResult::Good, "The SPF record allows this server:", records[0]);
         break;
      case SPFResult::Fail:
      case SPFResult::SoftFail:
      case SPFResult::Neutral:
         Add(results, name, domain, DiagnosticResult::Error, "The SPF record does not allow this server. Add ip4: and its public address:", records[0]);
         break;
      case SPFResult::TempError:
         Add(results, name, domain, DiagnosticResult::Unknown, "The DNS lookup failed.");
         break;
      default:
         Add(results, name, domain, DiagnosticResult::Error, "The SPF record contains an error:", records[0]);
         break;
      }
   }

   void
   ServerCheck::CheckDKIM_(std::vector<DiagnosticResult> &results, std::shared_ptr<Domain> domain)
   {
      const String name = "DKIM";

      if (!domain->GetDKIMEnabled())
      {
         Add(results, name, domain->GetName(), DiagnosticResult::Warning, "Outgoing messages are not signed. Turn on DKIM for the domain.");
         return;
      }

      const String expected = DKIMKey::GetDNSRecord(domain->GetDKIMPrivateKeyFile());
      if (expected.IsEmpty())
      {
         Add(results, name, domain->GetName(), DiagnosticResult::Error, "The private key can not be read:", domain->GetDKIMPrivateKeyFile());
         return;
      }

      const String host = String(domain->GetDKIMSelector()) + "._domainkey." + domain->GetName();

      DNSResolver resolver;
      std::vector<String> records;

      if (!resolver.GetTXTRecords(host, records))
      {
         Add(results, name, domain->GetName(), DiagnosticResult::Unknown, "The DNS lookup failed.");
         return;
      }

      // Base64 is case sensitive.
      const String key = GetTag(expected, "p");
      for (const String &record : records)
      {
         if (GetTag(record, "p").Compare(key) == 0)
         {
            Add(results, name, domain->GetName(), DiagnosticResult::Good, "The published key is that of the server:", host);
            return;
         }
      }

      if (records.empty())
         Add(results, name, domain->GetName(), DiagnosticResult::Error, "The key has not been published. The record is shown on the DKIM tab of the domain:", host);
      else
         Add(results, name, domain->GetName(), DiagnosticResult::Error, "The published key is not that of the server, so the signatures are invalid:", host);
   }

   void
   ServerCheck::LogNewProblems_(const std::vector<DiagnosticResult> &previous, const std::vector<DiagnosticResult> &results)
   {
      for (const DiagnosticResult &result : results)
      {
         if (result.GetStatus() != DiagnosticResult::Error)
            continue;

         bool known = std::any_of(previous.begin(), previous.end(), [&](const DiagnosticResult &item)
         {
            return item.GetName() == result.GetName() && item.GetDescription() == result.GetDescription() && item.GetDetails() == result.GetDetails();
         });

         if (known)
            continue;

         String details = result.GetDetails();
         details.Replace(_T("\t"), _T(" "));
         LOG_APPLICATION("Server check: " + result.GetName() + ", " + result.GetDescription() + ": " + details);
      }
   }
}

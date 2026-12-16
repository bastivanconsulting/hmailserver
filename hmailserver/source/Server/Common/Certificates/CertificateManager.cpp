// Copyright (c) 2026 Bastivan Consulting SAS.

#include "stdafx.h"

#include "CertificateManager.h"

#include "AcmeClient.h"
#include "CertificateFile.h"
#include "PrivateFile.h"

#include "../BO/SSLCertificate.h"
#include "../BO/SSLCertificates.h"
#include "../TCPIP/IOService.h"
#include "../Util/FileUtilities.h"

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
      // Clients which have been told to trust a certificate refuse it if it lasts longer.
      const int SelfSignedDays = 825;

      // Port 80 and the account key can only be used by one request at a time.
      boost::mutex request_mutex;

      std::string ToText(const String &value)
      {
         AnsiString text = value;
         return std::string(text.c_str(), text.GetLength());
      }

      String ToString(const std::string &value)
      {
         return String(value.c_str());
      }
   }

   String
   CertificateManager::GetDirectory_(const String &name)
   {
      String directory = FileUtilities::Combine(IniFileSettings::Instance()->GetDataDirectory(), "Certificates");

      PrivateFile::EnsureDirectory(directory);

      if (name.IsEmpty())
         return directory;

      directory = FileUtilities::Combine(directory, name);
      PrivateFile::EnsureDirectory(directory);

      return directory;
   }

   String
   CertificateManager::CreateSelfSigned(const String &host_names)
   {
      std::vector<std::string> names = CertificateFile::ParseHostNames(ToText(host_names));

      String file_name = FileUtilities::Combine(GetDirectory_("SelfSigned"), ToString(names[0]) + ".pem");
      PrivateFile::Write(file_name, CertificateFile::CreateSelfSigned(names, SelfSignedDays));

      ReloadCertificates_();

      return file_name;
   }

   String
   CertificateManager::RequestFromLetsEncrypt(const String &host_names)
   {
      String file_name = RequestCertificate_(CertificateFile::ParseHostNames(ToText(host_names)));

      ReloadCertificates_();

      return file_name;
   }

   String
   CertificateManager::RequestCertificate_(const std::vector<std::string> &host_names)
   {
      boost::lock_guard<boost::mutex> guard(request_mutex);

      String account_file = FileUtilities::Combine(GetDirectory_(""), "letsencrypt-account.pem");
      String file_name = FileUtilities::Combine(GetDirectory_("LetsEncrypt"), ToString(host_names[0]) + ".pem");

      std::string account_key = PrivateFile::Read(account_file);

      if (account_key.empty())
      {
         account_key = AcmeClient::CreateAccountKey();
         PrivateFile::Write(account_file, account_key);
      }

      AcmeClient::Options options;
      options.directory_url = ToText(IniFileSettings::Instance()->GetAcmeDirectoryURL());
      options.challenge_url = ToText(IniFileSettings::Instance()->GetAcmeChallengeURL());
      // Throws boost::thread_interrupted if the server is being stopped.
      options.wait = [](int milliseconds) { boost::this_thread::sleep_for(boost::chrono::milliseconds(milliseconds)); };

      LOG_APPLICATION("Requesting a certificate for " + ToString(host_names[0]) + ".");

      // The certificate and the key are in the same file, so that they can't come from different
      // requests if the server stops in between.
      AcmeClient client(options, account_key);
      PrivateFile::Write(file_name, client.RequestCertificate(host_names));

      LOG_APPLICATION("Received a certificate for " + ToString(host_names[0]) + ".");

      return file_name;
   }

   String
   CertificateManager::GetExpiryDate(const String &file_name)
   {
      time_t start = 0;
      time_t expiry = 0;

      if (!CertificateFile::GetValidity(PrivateFile::Read(file_name), start, expiry))
         return "";

      tm time = {};
      char text[16] = {};

      if (gmtime_s(&time, &expiry) != 0 || strftime(text, sizeof(text), "%Y-%m-%d", &time) == 0)
         return "";

      return text;
   }

   bool
   CertificateManager::IsFromLetsEncrypt(const String &file_name)
   {
      String directory = FileUtilities::Combine(FileUtilities::Combine(IniFileSettings::Instance()->GetDataDirectory(), "Certificates"), "LetsEncrypt");

      return !file_name.IsEmpty() && FileUtilities::GetFilePath(file_name).CompareNoCase(directory) == 0;
   }

   void
   CertificateManager::RenewCertificates()
   {
      std::set<String> file_names;

      for (std::shared_ptr<SSLCertificate> certificate : Configuration::Instance()->GetSSLCertificates()->GetSnapshot())
      {
         if (IsFromLetsEncrypt(certificate->GetCertificateFile()))
            file_names.insert(certificate->GetCertificateFile());
      }

      bool renewed = false;

      for (const String &file_name : file_names)
      {
         const std::string content = PrivateFile::Read(file_name);

         time_t start = 0;
         time_t expiry = 0;
         std::vector<std::string> host_names;

         if (!CertificateFile::GetValidity(content, start, expiry) || !CertificateFile::GetHostNames(content, host_names) || host_names.empty())
         {
            ErrorManager::Instance()->ReportError(ErrorManager::High, 5720, "CertificateManager::RenewCertificates", "The certificate could not be read. File: " + file_name);
            continue;
         }

         // The lifetime is decided by the authority, and is expected to become shorter.
         if (time(nullptr) < expiry - (expiry - start) / 3)
            continue;

         try
         {
            // The authority may have sorted the names, while the file is named after the first one.
            std::string first_name = ToText(FileUtilities::GetFileNameFromFullPath(file_name));
            first_name = first_name.substr(0, first_name.rfind('.'));

            auto position = std::find(host_names.begin(), host_names.end(), first_name);
            if (position != host_names.end())
               std::iter_swap(host_names.begin(), position);

            RequestCertificate_(host_names);
            renewed = true;
         }
         catch (const std::exception &error)
         {
            ErrorManager::Instance()->ReportError(ErrorManager::High, 5721, "CertificateManager::RenewCertificates",
               "The certificate could not be renewed. File: " + file_name + ", Error: " + ToString(error.what()));
         }
      }

      if (renewed)
         ReloadCertificates_();
   }

   void
   CertificateManager::ReloadCertificates_()
   {
      std::shared_ptr<IOService> io_service = Application::Instance()->GetIOService();

      if (io_service)
         io_service->ReloadCertificates();
   }
}

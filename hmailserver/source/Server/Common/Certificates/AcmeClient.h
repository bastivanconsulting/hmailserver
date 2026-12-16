// Copyright (c) 2026 Bastivan Consulting SAS.

#pragma once

#include <functional>
#include <map>
#include <memory>
#include <string>
#include <vector>

#include <boost/property_tree/ptree.hpp>

typedef struct evp_pkey_st EVP_PKEY;

namespace HM
{
   // Requests certificates from Let's Encrypt, or another authority which supports ACME
   // (RFC 8555). The authority verifies the host names by connecting to them on port 80
   // (the http-01 challenge). Errors are reported as std::runtime_error.
   class AcmeClient
   {
   public:

      // Windows only lets the service answer on this address if it has been reserved for it,
      // which the installation does.
      static const char *const DefaultChallengeUrl;

      struct Options
      {
         // Address of the directory of the authority.
         std::string directory_url;

         // Where the challenges are answered, for example http://+:80/.well-known/acme-challenge/
         std::string challenge_url;

         // Waits for the given number of milliseconds. May throw to stop the request.
         std::function<void(int)> wait;
      };

      // The key of the account, in PEM format. A new account is created the first time it's used.
      static std::string CreateAccountKey();

      AcmeClient(const Options &options, const std::string &account_key);
      ~AcmeClient();

      // Returns the certificate chain followed by its private key, in PEM format.
      std::string RequestCertificate(const std::vector<std::string> &host_names);

   private:

      struct Response
      {
         int status = 0;
         std::string location;
         std::string nonce;
         std::string body;
      };

      AcmeClient(const AcmeClient &) = delete;
      AcmeClient &operator=(const AcmeClient &) = delete;

      Response Send_(const std::string &method, const std::string &url, const std::string &body);
      static Response SendAndWait_(void *session, const std::string &method, const std::string &url, const std::string &body);
      Response Post_(const std::string &url, const std::string &payload);
      boost::property_tree::ptree WaitForStatus_(const std::string &url, const std::string &expected);

      std::string GetKeyParameter_(const char *name) const;
      std::string Sign_(const std::string &data) const;

      Options options_;
      std::unique_ptr<EVP_PKEY, void (*)(EVP_PKEY *)> account_key_;

      std::string public_key_;
      std::string account_url_;
      std::string nonce_url_;
      std::string nonce_;
   };
}

// Copyright (c) 2026 Bastivan Consulting SAS.

#pragma once

#include <ctime>
#include <string>
#include <vector>

typedef struct evp_pkey_st EVP_PKEY;

namespace HM
{
   // Creates and reads certificates. Errors are reported as std::runtime_error.
   class CertificateFile
   {
   public:

      // The certificate followed by its private key, in PEM format.
      static std::string CreateSelfSigned(const std::vector<std::string> &host_names, int days);

      // Returns the request in DER format. The private key is returned in PEM format.
      static std::string CreateSigningRequest(const std::vector<std::string> &host_names, std::string &private_key);

      // True if the first certificate belongs to the private key.
      static bool IsMatchingKey(const std::string &certificate, const std::string &private_key);

      // Both return false if the content isn't a certificate.
      static bool GetValidity(const std::string &certificate, time_t &start_time, time_t &expiry_time);
      static bool GetHostNames(const std::string &certificate, std::vector<std::string> &host_names);

      // Accepts names separated by commas, semicolons or spaces, and returns them in lower case.
      // Addresses and wildcards are refused.
      static std::vector<std::string> ParseHostNames(const std::string &text);
   };
}

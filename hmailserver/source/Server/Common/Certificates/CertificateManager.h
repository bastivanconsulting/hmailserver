// Copyright (c) 2026 Bastivan Consulting SAS.

#pragma once

namespace HM
{
   // Creates the certificates which the server uses, and keeps those from Let's Encrypt valid.
   // They are stored below the data directory, together with their private keys.
   // Errors are reported as std::runtime_error.
   class CertificateManager
   {
   public:

      // Both return the path of the new file. More than one host name can be given.
      static String CreateSelfSigned(const String &host_names);
      static String RequestFromLetsEncrypt(const String &host_names);

      // Returns the date on the format yyyy-mm-dd, or an empty string if the file can't be read.
      static String GetExpiryDate(const String &file_name);

      static bool IsFromLetsEncrypt(const String &file_name);

      // Replaces the certificates which have passed two thirds of their lifetime.
      static void RenewCertificates();

      // Uses the current certificates for new connections.
      static void ReloadCertificates();

   private:

      static String GetDirectory_(const String &name);
      static String RequestCertificate_(const std::vector<std::string> &host_names);
   };
}

// Copyright (c) 2026 Bastivan Consulting SAS. Based on hMailServer,
// Copyright (c) 2010 Martin Knafve / hMailServer.com.

#pragma once

namespace HM
{
   // Reads and generates the private keys used for DKIM signing.
   class DKIMKey
   {
   public:

      enum Type
      {
         RSA2048 = 1,
         Ed25519 = 2
      };

      // Returns null if the key can not be read. The caller frees the key.
      static EVP_PKEY *Load(const String &file_name);

      // Creates a new key file. An existing file is never overwritten.
      static bool Generate(const String &file_name, Type type, String &error_message);

      // The content of the DNS record which publishes the public part of the key.
      // Empty if the key can not be read.
      static AnsiString GetDNSRecord(const String &file_name);
   };
}

// Copyright (c) 2026 Bastivan Consulting SAS.

#pragma once

#include <memory>
#include <string>
#include <vector>

namespace HM
{
   class CurlSession;

   // A directory on an FTP or SFTP server, or in an S3 bucket.
   // Errors are reported as std::runtime_error.
   class RemoteStorage
   {
   public:

      enum Type
      {
         None = 0,
         FTP = 1,
         SFTP = 2,
         S3 = 3
      };

      enum Security
      {
         Unencrypted = 0,
         ExplicitTLS = 1,
         ImplicitTLS = 2
      };

      struct Settings
      {
         int type = None;
         std::string host;
         int port = 0;
         std::string path;
         int security = ExplicitTLS;
         std::string user;
         std::string password;
         // SFTP: a private key to log on with. The password then protects the key.
         std::string key_file;
         // SFTP: SHA-256 of the key of the server, in base64 without padding.
         std::string host_key;
         std::string bucket;
         std::string region;
      };

      explicit RemoteStorage(const Settings &settings);

      // The file gets its name when it's complete.
      void Upload(const String &file_name, const std::string &name);

      std::vector<std::string> List();

      void Delete(const std::string &name);

      // Reads the key of the SFTP server, without logging on.
      std::string GetHostKey();

   private:

      std::unique_ptr<CurlSession> Open_(const std::string &name);
      std::string GetDirectoryURL_() const;
      std::string GetRemotePath_(const std::string &name) const;

      void VerifyUpload_(const std::string &name, __int64 expected_size);

      Settings settings_;
   };
}

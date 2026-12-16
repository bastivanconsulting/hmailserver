// Copyright (c) 2026 Bastivan Consulting SAS.

#include "stdafx.h"

#include "RemoteStorage.h"
#include "CurlSession.h"

#include <openssl/evp.h>

#include <boost/filesystem.hpp>

#include <algorithm>
#include <stdexcept>

#ifdef _DEBUG
#define DEBUG_NEW new(_NORMAL_BLOCK, __FILE__, __LINE__)
#define new DEBUG_NEW
#endif

namespace HM
{
   namespace
   {
      // Requests without content are signed with the hash of nothing.
      const char *EmptyHashHeader = "x-amz-content-sha256: e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855";

      std::string TrimSlashes(std::string text)
      {
         while (!text.empty() && text.front() == '/')
            text.erase(0, 1);
         while (!text.empty() && text.back() == '/')
            text.pop_back();
         return text;
      }

      std::string EscapePath(const std::string &path)
      {
         std::string result;

         for (size_t start = 0; start <= path.size();)
         {
            size_t end = std::min(path.find('/', start), path.size());

            result += CurlSession::Escape(path.substr(start, end - start));
            if (end < path.size())
               result += "/";

            start = end + 1;
         }

         return result;
      }

      // For the commands of SFTP in libcurl.
      std::string Quote(const std::string &path)
      {
         std::string result = "\"";
         for (char character : path)
         {
            if (character == '"' || character == '\\')
               result += '\\';
            result += character;
         }
         return result + "\"";
      }

      // Returns the next element after the position, which is npos when there are no more.
      std::string GetElement(const std::string &xml, const std::string &name, size_t &position)
      {
         size_t start = xml.find("<" + name + ">", position);
         position = start == std::string::npos ? start : xml.find("</" + name + ">", start);

         if (position == std::string::npos)
            return "";

         start += name.size() + 2;
         return xml.substr(start, position - start);
      }

      std::string PerformS3(CurlSession &session)
      {
         std::string answer = session.Perform();
         long code = session.GetResponseCode();

         if (code < 200 || code > 299)
         {
            size_t position = 0;
            std::string reason = GetElement(answer, "Code", position);
            throw std::runtime_error("The S3 server answered " + std::to_string(code) + (reason.empty() ? "" : " (" + reason + ")") + ".");
         }

         return answer;
      }

      std::string GetFileHash(const String &file_name)
      {
         std::unique_ptr<FILE, int (*)(FILE *)> file(_wfsopen(file_name.c_str(), L"rb", _SH_DENYWR), fclose);
         if (!file)
            throw std::runtime_error("The file to send could not be opened.");

         std::unique_ptr<EVP_MD_CTX, void (*)(EVP_MD_CTX *)> context(EVP_MD_CTX_new(), EVP_MD_CTX_free);
         EVP_DigestInit_ex(context.get(), EVP_sha256(), nullptr);

         std::vector<unsigned char> buffer(1024 * 1024);
         size_t length;
         while ((length = fread(buffer.data(), 1, buffer.size(), file.get())) > 0)
         {
            boost::this_thread::interruption_point();
            EVP_DigestUpdate(context.get(), buffer.data(), length);
         }

         if (ferror(file.get()))
            throw std::runtime_error("The file to send could not be read.");

         unsigned char hash[EVP_MAX_MD_SIZE];
         unsigned int hash_length = 0;
         EVP_DigestFinal_ex(context.get(), hash, &hash_length);

         static const char digits[] = "0123456789abcdef";
         std::string result;
         for (unsigned int i = 0; i < hash_length; i++)
         {
            result += digits[hash[i] >> 4];
            result += digits[hash[i] & 15];
         }

         return result;
      }

      int OnHostKey(void *data, int, const char *key, size_t length)
      {
         unsigned char hash[EVP_MAX_MD_SIZE];
         unsigned int hash_length = 0;
         EVP_Digest(key, length, hash, &hash_length, EVP_sha256(), nullptr);

         // Base64 without padding, as it's written by OpenSSH.
         unsigned char text[64] = {};
         EVP_EncodeBlock(text, hash, (int) hash_length);

         std::string result = (const char *) text;
         while (!result.empty() && result.back() == '=')
            result.pop_back();

         *static_cast<std::string *>(data) = result;

         // Nothing is sent to a server which has not been approved yet.
         return CURLKHMATCH_MISMATCH;
      }
   }

   RemoteStorage::RemoteStorage(const Settings &settings) :
      settings_(settings)
   {
      if (settings_.type != S3 && settings_.host.empty())
         throw std::runtime_error("Enter the host name of the backup server.");

      if (settings_.type == S3 && settings_.bucket.empty())
         throw std::runtime_error("Enter the name of the S3 bucket.");

      if (settings_.region.empty())
         settings_.region = "us-east-1";

      if (settings_.type == S3 && settings_.host.empty())
         settings_.host = "s3." + settings_.region + ".amazonaws.com";
   }

   std::string
   RemoteStorage::GetDirectoryURL_() const
   {
      std::string port = settings_.port > 0 ? ":" + std::to_string(settings_.port) : "";
      bool absolute = !settings_.path.empty() && settings_.path[0] == '/';

      std::string directory = EscapePath(TrimSlashes(settings_.path));
      if (!directory.empty())
         directory += "/";

      switch (settings_.type)
      {
      case FTP:
         return (settings_.security == ImplicitTLS ? "ftps://" : "ftp://") + settings_.host + port + "/" + (absolute ? "%2F" : "") + directory;
      case SFTP:
         return "sftp://" + settings_.host + port + (absolute ? "/" : "/~/") + directory;
      case S3:
         // Encryption is used unless the administrator has explicitly written http://.
         return (settings_.host.find("://") == std::string::npos ? "https://" : "") + settings_.host + port + "/" + CurlSession::Escape(settings_.bucket) + "/";
      default:
         throw std::runtime_error("Choose where the backups should be copied to.");
      }
   }

   std::string
   RemoteStorage::GetRemotePath_(const std::string &name) const
   {
      std::string directory = TrimSlashes(settings_.path);
      if (!directory.empty())
         directory += "/";

      if (settings_.type != S3 && !settings_.path.empty() && settings_.path[0] == '/')
         directory = "/" + directory;

      return directory + name;
   }

   std::unique_ptr<CurlSession>
   RemoteStorage::Open_(const std::string &name)
   {
      std::string url = GetDirectoryURL_();

      if (settings_.type != S3)
         url += CurlSession::Escape(name);
      else if (!name.empty())
         url += EscapePath(GetRemotePath_(name));

      const char *protocols = settings_.type == FTP ? "ftp,ftps" : settings_.type == SFTP ? "sftp" : "http,https";
      std::unique_ptr<CurlSession> session(new CurlSession(url, protocols));

      session->Set(CURLOPT_USERNAME, settings_.user.c_str());

      switch (settings_.type)
      {
      case SFTP:
         if (settings_.host_key.empty())
            throw std::runtime_error("The key of the SFTP server has not been approved. Test the connection to see the key.");

         session->Set(CURLOPT_SSH_HOST_PUBLIC_KEY_SHA256, settings_.host_key.c_str());
         session->Set(CURLOPT_FTP_CREATE_MISSING_DIRS, (long) CURLFTP_CREATE_DIR);

         if (!settings_.key_file.empty())
         {
            session->Set(CURLOPT_SSH_AUTH_TYPES, (long) CURLSSH_AUTH_PUBLICKEY);
            session->Set(CURLOPT_SSH_PRIVATE_KEYFILE, settings_.key_file.c_str());
            session->Set(CURLOPT_KEYPASSWD, settings_.password.c_str());
            return session;
         }

         session->Set(CURLOPT_SSH_AUTH_TYPES, (long) (CURLSSH_AUTH_PASSWORD | CURLSSH_AUTH_KEYBOARD));
         break;

      case FTP:
         session->Set(CURLOPT_FTP_CREATE_MISSING_DIRS, (long) CURLFTP_CREATE_DIR);
         if (settings_.security != Unencrypted)
            session->Set(CURLOPT_USE_SSL, (long) CURLUSESSL_ALL);
         break;

      case S3:
         session->Set(CURLOPT_AWS_SIGV4, ("aws:amz:" + settings_.region + ":s3").c_str());
         break;
      }

      session->Set(CURLOPT_PASSWORD, settings_.password.c_str());

      return session;
   }

   void
   RemoteStorage::Upload(const String &file_name, const std::string &name)
   {
      __int64 size = (__int64) boost::filesystem::file_size(file_name.c_str());

      if (settings_.type == S3)
      {
         std::unique_ptr<CurlSession> session = Open_(name);
         session->AddHeader("x-amz-content-sha256: " + GetFileHash(file_name));
         session->AddHeader("Content-Type: application/octet-stream");
         session->UploadFile(file_name);
         PerformS3(*session);
      }
      else
      {
         // An interrupted transfer must not look like a backup.
         std::string temporary = name + ".part";
         std::unique_ptr<CurlSession> session = Open_(temporary);
         session->UploadFile(file_name);

         if (settings_.type == FTP)
         {
            session->AddCommand("RNFR " + temporary);
            session->AddCommand("RNTO " + name);
         }
         else
         {
            session->AddCommand("rename " + Quote(GetRemotePath_(temporary)) + " " + Quote(GetRemotePath_(name)));
         }

         session->Perform();
      }

      VerifyUpload_(name, size);
   }

   void
   RemoteStorage::VerifyUpload_(const std::string &name, __int64 expected_size)
   {
      if (settings_.type == SFTP)
      {
         // The server has confirmed every block, so only the new name remains to be checked.
         std::vector<std::string> names = List();
         if (std::find(names.begin(), names.end(), name) == names.end())
            throw std::runtime_error("The file was sent, but it's missing on the server.");
         return;
      }

      std::unique_ptr<CurlSession> session = Open_(name);
      session->Set(CURLOPT_NOBODY, 1L);

      if (settings_.type == S3)
      {
         session->AddHeader(EmptyHashHeader);
         PerformS3(*session);
      }
      else
      {
         session->Perform();
      }

      // -1 if the FTP server does not tell the size.
      __int64 size = session->GetContentLength();
      if (size >= 0 && size != expected_size)
         throw std::runtime_error("The file on the server does not have the right size.");
   }

   std::vector<std::string>
   RemoteStorage::List()
   {
      std::vector<std::string> names;

      if (settings_.type == S3)
      {
         const std::string prefix = GetRemotePath_("");
         std::string token;

         // The server returns at most 1000 names at a time.
         do
         {
            std::string url = GetDirectoryURL_() + "?";
            if (!token.empty())
               url += "continuation-token=" + CurlSession::Escape(token) + "&";
            url += "list-type=2&prefix=" + CurlSession::Escape(prefix);

            std::unique_ptr<CurlSession> session = Open_("");
            session->Set(CURLOPT_URL, url.c_str());
            session->AddHeader(EmptyHashHeader);
            std::string answer = PerformS3(*session);

            for (size_t position = 0;;)
            {
               std::string key = GetElement(answer, "Key", position);
               if (position == std::string::npos)
                  break;

               if (key.compare(0, prefix.size(), prefix) == 0)
                  names.push_back(key.substr(prefix.size()));
            }

            size_t position = 0;
            token = GetElement(answer, "NextContinuationToken", position);
         }
         while (!token.empty());

         return names;
      }

      std::unique_ptr<CurlSession> session = Open_("");
      session->Set(CURLOPT_DIRLISTONLY, 1L);
      const std::string answer = session->Perform();

      for (size_t start = 0; start < answer.size();)
      {
         size_t end = std::min(answer.find('\n', start), answer.size());
         std::string name = answer.substr(start, end - start);

         while (!name.empty() && name.back() == '\r')
            name.pop_back();

         // Some FTP servers include the directory.
         size_t slash = name.rfind('/');
         if (slash != std::string::npos)
            name.erase(0, slash + 1);

         if (!name.empty())
            names.push_back(name);

         start = end + 1;
      }

      return names;
   }

   void
   RemoteStorage::Delete(const std::string &name)
   {
      if (settings_.type == S3)
      {
         std::unique_ptr<CurlSession> session = Open_(name);
         session->Set(CURLOPT_CUSTOMREQUEST, "DELETE");
         session->AddHeader(EmptyHashHeader);
         PerformS3(*session);
         return;
      }

      std::unique_ptr<CurlSession> session = Open_("");
      session->Set(CURLOPT_NOBODY, 1L);
      session->AddCommand(settings_.type == FTP ? "DELE " + name : "rm " + Quote(GetRemotePath_(name)));
      session->Perform();
   }

   std::string
   RemoteStorage::GetHostKey()
   {
      if (settings_.type != SFTP)
         return "";

      std::string key;

      CurlSession session(GetDirectoryURL_(), "sftp");
      session.Set(CURLOPT_USERNAME, settings_.user.c_str());
      session.Set(CURLOPT_SSH_HOSTKEYFUNCTION, &OnHostKey);
      session.Set(CURLOPT_SSH_HOSTKEYDATA, (void *) &key);

      try
      {
         session.Perform();
      }
      catch (const std::runtime_error &)
      {
         // The connection is always refused once the key is known.
         if (key.empty())
            throw;
      }

      return key;
   }
}

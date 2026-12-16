// Copyright (c) 2026 Bastivan Consulting SAS.

#include "stdafx.h"

#include "ClusterChannel.h"

#include "../Certificates/PrivateFile.h"
#include "../Util/FileUtilities.h"
#include "../Util/Unicode.h"

#include <ws2tcpip.h>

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
      const char *Identity = "hmail-cluster";
      const size_t KeyLength = 32;
      const size_t MaxLineLength = 2048;
      const DWORD TimeoutMilliseconds = 15000;
      const int MaxConnections = 16;

      int GetKeyIndex()
      {
         static const int index = SSL_get_ex_new_index(0, nullptr, nullptr, nullptr, nullptr);
         return index;
      }

      unsigned int CopyKey(SSL *ssl, unsigned char *psk, unsigned int max_length)
      {
         const std::string *key = static_cast<const std::string *>(SSL_get_ex_data(ssl, GetKeyIndex()));
         if (!key || key->size() != KeyLength || max_length < KeyLength)
            return 0;

         memcpy(psk, key->data(), KeyLength);
         return (unsigned int) KeyLength;
      }

      unsigned int OnClientKey(SSL *ssl, const char *, char *identity, unsigned int max_identity, unsigned char *psk, unsigned int max_psk)
      {
         if (strcpy_s(identity, max_identity, Identity) != 0)
            return 0;

         return CopyKey(ssl, psk, max_psk);
      }

      unsigned int OnServerKey(SSL *ssl, const char *identity, unsigned char *psk, unsigned int max_psk)
      {
         return identity && strcmp(identity, Identity) == 0 ? CopyKey(ssl, psk, max_psk) : 0;
      }

      std::string DecodeKey(const std::string &text)
      {
         std::string result;
         for (size_t i = 0; i + 1 < text.size(); i += 2)
            result += (char) strtoul(text.substr(i, 2).c_str(), nullptr, 16);
         return result;
      }

      std::string ToUtf8(const String &text)
      {
         AnsiString result;
         Unicode::WideToMultiByte(text, result);
         return std::string(result.c_str());
      }

      String ToWide(const std::string &text)
      {
         String result;
         Unicode::MultiByteToWide(AnsiString(text.c_str()), result);
         return result;
      }

      __int64 GetTime(const FILETIME &time)
      {
         return ((__int64) time.dwHighDateTime << 32) | time.dwLowDateTime;
      }

      struct FileHandle
      {
         explicit FileHandle(HANDLE handle) : value(handle) {}
         ~FileHandle() { Close(); }

         void Close()
         {
            if (value != INVALID_HANDLE_VALUE)
               CloseHandle(value);
            value = INVALID_HANDLE_VALUE;
         }

         HANDLE value;
      };

      void SetTimeouts(SOCKET socket)
      {
         setsockopt(socket, SOL_SOCKET, SO_RCVTIMEO, (const char *) &TimeoutMilliseconds, sizeof(TimeoutMilliseconds));
         setsockopt(socket, SOL_SOCKET, SO_SNDTIMEO, (const char *) &TimeoutMilliseconds, sizeof(TimeoutMilliseconds));
      }
   }

   ClusterConnection::ClusterConnection(SOCKET socket, bool is_server, const std::string &key) :
      socket_(socket),
      context_(nullptr),
      ssl_(nullptr)
   {
      std::string binary_key = DecodeKey(key);

      context_ = SSL_CTX_new(is_server ? TLS_server_method() : TLS_client_method());
      if (context_)
      {
         SSL_CTX_set_min_proto_version(context_, TLS1_3_VERSION);
         // The key is used with SHA-256.
         SSL_CTX_set_ciphersuites(context_, "TLS_AES_128_GCM_SHA256");
         SSL_CTX_set_session_cache_mode(context_, SSL_SESS_CACHE_OFF);
         SSL_CTX_set_num_tickets(context_, 0);
         // No authorities are trusted, so a server with a certificate instead of the key is refused.
         SSL_CTX_set_verify(context_, is_server ? SSL_VERIFY_NONE : SSL_VERIFY_PEER, nullptr);

         if (is_server)
            SSL_CTX_set_psk_server_callback(context_, OnServerKey);
         else
            SSL_CTX_set_psk_client_callback(context_, OnClientKey);

         ssl_ = SSL_new(context_);
      }

      bool connected = false;
      if (ssl_ && binary_key.size() == KeyLength)
      {
         SSL_set_ex_data(ssl_, GetKeyIndex(), &binary_key);
         SSL_set_fd(ssl_, (int) socket_);

         // A connection with a pre-shared key is reported as a resumed session.
         connected = (is_server ? SSL_accept(ssl_) : SSL_connect(ssl_)) == 1 && SSL_session_reused(ssl_) == 1;

         SSL_set_ex_data(ssl_, GetKeyIndex(), nullptr);
      }

      OPENSSL_cleanse(&binary_key[0], binary_key.size());
      ERR_clear_error();

      if (!connected)
      {
         Close_();
         throw std::runtime_error("The servers of the cluster could not authenticate each other.");
      }
   }

   ClusterConnection::~ClusterConnection()
   {
      if (ssl_)
         SSL_shutdown(ssl_);

      Close_();
   }

   void
   ClusterConnection::Close_()
   {
      SSL_free(ssl_);
      SSL_CTX_free(context_);
      closesocket(socket_);
      ERR_clear_error();

      ssl_ = nullptr;
      context_ = nullptr;
      socket_ = INVALID_SOCKET;
   }

   void
   ClusterConnection::Read(char *data, size_t length)
   {
      while (length > 0)
      {
         size_t received = 0;
         if (SSL_read_ex(ssl_, data, length, &received) != 1)
            throw std::runtime_error("The connection to the other server was lost.");

         data += received;
         length -= received;
      }
   }

   std::string
   ClusterConnection::ReadLine()
   {
      std::string line;

      for (;;)
      {
         char character;
         Read(&character, 1);

         if (character == '\n')
            return line;

         if (line.size() >= MaxLineLength)
            throw std::runtime_error("The other server sent an invalid answer.");

         line += character;
      }
   }

   void
   ClusterConnection::Write(const char *data, size_t length)
   {
      size_t sent = 0;
      if (length > 0 && SSL_write_ex(ssl_, data, length, &sent) != 1)
         throw std::runtime_error("The connection to the other server was lost.");
   }

   void
   ClusterConnection::WriteLine(const std::string &line)
   {
      std::string text = line + "\n";
      Write(text.data(), text.size());
   }

   ClusterServer::ClusterServer(int port, const std::string &key) :
      socket_(INVALID_SOCKET),
      key_(key),
      connections_(0)
   {
      socket_ = socket(AF_INET6, SOCK_STREAM, IPPROTO_TCP);

      sockaddr_storage address = {};
      int length = 0;

      if (socket_ != INVALID_SOCKET)
      {
         // Accepts IPv4 as well.
         DWORD only_v6 = 0;
         setsockopt(socket_, IPPROTO_IPV6, IPV6_V6ONLY, (const char *) &only_v6, sizeof(only_v6));

         sockaddr_in6 *v6 = (sockaddr_in6 *) &address;
         v6->sin6_family = AF_INET6;
         v6->sin6_port = htons((u_short) port);
         length = sizeof(sockaddr_in6);
      }
      else
      {
         // IPv6 has been removed from Windows.
         socket_ = socket(AF_INET, SOCK_STREAM, IPPROTO_TCP);

         sockaddr_in *v4 = (sockaddr_in *) &address;
         v4->sin_family = AF_INET;
         v4->sin_port = htons((u_short) port);
         length = sizeof(sockaddr_in);
      }

      // No other program can take over the port.
      BOOL exclusive = TRUE;
      setsockopt(socket_, SOL_SOCKET, SO_EXCLUSIVEADDRUSE, (const char *) &exclusive, sizeof(exclusive));

      if (bind(socket_, (sockaddr *) &address, length) != 0 || listen(socket_, SOMAXCONN) != 0)
      {
         int error = WSAGetLastError();
         closesocket(socket_);
         throw std::runtime_error("The port of the cluster, " + std::to_string(port) + ", could not be opened. Windows error code: " + std::to_string(error));
      }

      listener_ = boost::thread([this] { Listen_(); });
   }

   ClusterServer::~ClusterServer()
   {
      listener_.interrupt();
      listener_.join();
      closesocket(socket_);

      // A connection waits at most 15 seconds for the next request.
      for (boost::thread &thread : connection_threads_)
         thread.interrupt();
      for (boost::thread &thread : connection_threads_)
         thread.join();
   }

   void
   ClusterServer::Listen_()
   {
      for (;;)
      {
         boost::this_thread::interruption_point();

         fd_set sockets;
         FD_ZERO(&sockets);
         FD_SET(socket_, &sockets);
         timeval timeout = {0, 500 * 1000};

         if (select(0, &sockets, nullptr, nullptr, &timeout) != 1)
            continue;

         SOCKET client = accept(socket_, nullptr, nullptr);
         if (client == INVALID_SOCKET)
            continue;

         if (connections_ >= MaxConnections)
         {
            closesocket(client);
            continue;
         }

         SetTimeouts(client);
         connections_++;

         connection_threads_.remove_if([](boost::thread &thread) { return thread.try_join_for(boost::chrono::milliseconds(0)); });
         connection_threads_.emplace_back([this, client]
         {
            struct Finished { std::atomic<int> &count; ~Finished() { count--; } } finished = {connections_};

            try
            {
               Serve_(client);
            }
            catch (const std::exception &)
            {
               // The other server has closed the connection, or does not have the key.
            }
         });
      }
   }

   bool
   ClusterServer::GetIsAllowed(const String &relative_path)
   {
      if (relative_path.IsEmpty() || relative_path.GetLength() > 500 || relative_path.Left(1) == _T("\\"))
         return false;

      // Also excludes other drives, streams and wildcards.
      if (relative_path.Find(_T("..")) >= 0 || relative_path.FindOneOf(_T("/:*?\"<>|\r\n")) >= 0)
         return false;

      if (relative_path.Left(13).CompareNoCase(_T("Certificates\\")) == 0 || relative_path.Left(5).CompareNoCase(_T("DKIM\\")) == 0)
         return relative_path.Right(5).CompareNoCase(_T(".part")) != 0;

      String name = FileUtilities::GetFileNameFromFullPath(relative_path);
      return name.Left(1) == _T("{") && name.Right(4).CompareNoCase(_T(".eml")) == 0;
   }

   void
   ClusterServer::Serve_(SOCKET socket)
   {
      ClusterConnection connection(socket, true, key_);

      const boost::filesystem::path data_directory(IniFileSettings::Instance()->GetDataDirectory().c_str());
      std::vector<char> buffer(64 * 1024);

      for (;;)
      {
         boost::this_thread::interruption_point();

         const std::string line = connection.ReadLine();
         const size_t space = line.find(' ');
         const std::string command = line.substr(0, space);

         if (command == "KEYS")
         {
            for (const wchar_t *directory : {L"Certificates", L"DKIM"})
            {
               boost::system::error_code error;
               boost::filesystem::recursive_directory_iterator iterator(data_directory / directory, error), end;

               for (; !error && iterator != end; iterator.increment(error))
               {
                  if (boost::filesystem::is_regular_file(iterator->path(), error))
                     connection.WriteLine(ToUtf8(String(iterator->path().c_str() + data_directory.native().size() + 1)));
               }
            }

            connection.WriteLine("");
            continue;
         }

         const String relative_path = space == std::string::npos ? String() : ToWide(line.substr(space + 1));

         if ((command != "GET" && command != "INFO") || !GetIsAllowed(relative_path))
         {
            connection.WriteLine("NO");
            continue;
         }

         FileHandle file(CreateFileW((data_directory / relative_path.c_str()).c_str(), GENERIC_READ, FILE_SHARE_READ | FILE_SHARE_WRITE | FILE_SHARE_DELETE,
            nullptr, OPEN_EXISTING, FILE_FLAG_SEQUENTIAL_SCAN, nullptr));

         LARGE_INTEGER size = {};
         FILETIME time = {};
         if (file.value == INVALID_HANDLE_VALUE || !GetFileSizeEx(file.value, &size) || !GetFileTime(file.value, nullptr, nullptr, &time))
         {
            connection.WriteLine("NO");
            continue;
         }

         connection.WriteLine("OK " + std::to_string(size.QuadPart) + " " + std::to_string(GetTime(time)));

         if (command != "GET")
            continue;

         for (__int64 remaining = size.QuadPart; remaining > 0;)
         {
            DWORD length = 0;
            if (!ReadFile(file.value, buffer.data(), (DWORD) std::min<__int64>(remaining, buffer.size()), &length, nullptr) || length == 0)
               throw std::runtime_error("The file could not be read.");

            connection.Write(buffer.data(), length);
            remaining -= length;
         }
      }
   }

   ClusterClient::ClusterClient(const String &address, int port, const std::string &key)
   {
      ADDRINFOW hints = {};
      hints.ai_socktype = SOCK_STREAM;
      ADDRINFOW *addresses = nullptr;

      if (GetAddrInfoW(address.c_str(), std::to_wstring(port).c_str(), &hints, &addresses) != 0)
         throw std::runtime_error("The address of the other server was not found.");

      SOCKET connected = INVALID_SOCKET;

      for (ADDRINFOW *item = addresses; item && connected == INVALID_SOCKET; item = item->ai_next)
      {
         SOCKET candidate = socket(item->ai_family, item->ai_socktype, item->ai_protocol);
         if (candidate == INVALID_SOCKET)
            continue;

         // A server which is turned off would otherwise take 20 seconds.
         u_long non_blocking = 1;
         ioctlsocket(candidate, FIONBIO, &non_blocking);
         connect(candidate, item->ai_addr, (int) item->ai_addrlen);

         fd_set writable;
         FD_ZERO(&writable);
         FD_SET(candidate, &writable);
         timeval timeout = {3, 0};

         if (select(0, nullptr, &writable, nullptr, &timeout) == 1)
         {
            non_blocking = 0;
            ioctlsocket(candidate, FIONBIO, &non_blocking);
            SetTimeouts(candidate);
            connected = candidate;
         }
         else
         {
            closesocket(candidate);
         }
      }

      FreeAddrInfoW(addresses);

      if (connected == INVALID_SOCKET)
         throw std::runtime_error("The other server could not be reached.");

      connection_.reset(new ClusterConnection(connected, false, key));
   }

   bool
   ClusterClient::Request_(const std::string &command, const String &relative_path, __int64 &size, __int64 &time)
   {
      connection_->WriteLine(command + " " + ToUtf8(relative_path));
      const std::string answer = connection_->ReadLine();

      if (answer == "NO")
         return false;

      if (sscanf_s(answer.c_str(), "OK %lld %lld", &size, &time) != 2 || size < 0)
         throw std::runtime_error("The other server sent an invalid answer.");

      return true;
   }

   bool
   ClusterClient::GetInfo(const String &relative_path, __int64 &size, __int64 &time)
   {
      return Request_("INFO", relative_path, size, time);
   }

   bool
   ClusterClient::Download(const String &relative_path, const String &file_name, bool replace, bool is_private)
   {
      __int64 size = 0;
      __int64 time = 0;

      if (!Request_("GET", relative_path, size, time))
         return false;

      boost::system::error_code ignored;
      const boost::filesystem::path directory = boost::filesystem::path(file_name.c_str()).parent_path();

      if (is_private)
      {
         // Every directory below the data directory gets the permissions, not only the last one.
         boost::filesystem::path current(IniFileSettings::Instance()->GetDataDirectory().c_str());
         for (const boost::filesystem::path &part : boost::filesystem::path(relative_path.c_str()).parent_path())
         {
            current /= part;
            PrivateFile::EnsureDirectory(String(current.c_str()));
         }
      }
      else
         boost::filesystem::create_directories(directory, ignored);

      // Two threads can ask for the same file, so the temporary name is unique.
      static std::atomic<int> counter(0);
      String temporary_name;
      temporary_name.Format(_T("%s.%d.part"), file_name.c_str(), ++counter);

      FileHandle file(CreateFileW(temporary_name.c_str(), GENERIC_WRITE, 0, nullptr, CREATE_ALWAYS, FILE_ATTRIBUTE_NORMAL, nullptr));
      bool written = file.value != INVALID_HANDLE_VALUE;

      try
      {
         // The whole file is read even if it can't be written, to keep the connection usable.
         std::vector<char> buffer(64 * 1024);
         for (__int64 remaining = size; remaining > 0;)
         {
            size_t length = (size_t) std::min<__int64>(remaining, buffer.size());
            connection_->Read(buffer.data(), length);

            DWORD count = 0;
            written = written && WriteFile(file.value, buffer.data(), (DWORD) length, &count, nullptr) && count == length;
            remaining -= length;
         }
      }
      catch (const std::runtime_error &)
      {
         file.Close();
         DeleteFileW(temporary_name.c_str());
         throw;
      }

      FILETIME file_time = {(DWORD) (time & 0xFFFFFFFF), (DWORD) (time >> 32)};
      written = written && SetFileTime(file.value, nullptr, nullptr, &file_time);
      file.Close();

      if (written && MoveFileExW(temporary_name.c_str(), file_name.c_str(), replace ? MOVEFILE_REPLACE_EXISTING : 0))
         return true;

      DeleteFileW(temporary_name.c_str());

      // Another thread may have been faster.
      return !replace && FileUtilities::Exists(file_name);
   }

   std::vector<String>
   ClusterClient::ListKeys()
   {
      std::vector<String> keys;
      connection_->WriteLine("KEYS");

      for (;;)
      {
         const std::string line = connection_->ReadLine();
         if (line.empty())
            return keys;

         // The other server is trusted, but a path is checked anyway before it's written to.
         const String relative_path = ToWide(line);
         if (ClusterServer::GetIsAllowed(relative_path))
            keys.push_back(relative_path);
      }
   }
}

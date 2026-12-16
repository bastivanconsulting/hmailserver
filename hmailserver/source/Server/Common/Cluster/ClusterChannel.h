// Copyright (c) 2026 Bastivan Consulting SAS.

#pragma once

#include <atomic>
#include <list>
#include <memory>
#include <string>
#include <vector>

#include <openssl/ssl.h>

#include <boost/thread.hpp>

namespace HM
{
   // The servers of a cluster read message files, certificates and DKIM keys from each other.
   // The connection uses TLS 1.3 with a key which only the servers know (PSK), so both sides are
   // authenticated without certificates. Nothing can be changed over the connection.
   class ClusterConnection
   {
   public:
      // The key is 64 hexadecimal digits.
      ClusterConnection(SOCKET socket, bool is_server, const std::string &key);
      ~ClusterConnection();

      ClusterConnection(const ClusterConnection &) = delete;
      ClusterConnection &operator=(const ClusterConnection &) = delete;

      // These throw std::runtime_error if the connection is lost.
      std::string ReadLine();
      void Read(char *data, size_t length);
      void Write(const char *data, size_t length);
      void WriteLine(const std::string &line);

   private:

      void Close_();

      SOCKET socket_;
      SSL_CTX *context_;
      SSL *ssl_;
   };

   class ClusterServer
   {
   public:
      // Throws std::runtime_error if the port can't be used.
      ClusterServer(int port, const std::string &key);
      ~ClusterServer();

      // Only message files, certificates and DKIM keys in the data directory can be read.
      static bool GetIsAllowed(const String &relative_path);

   private:

      void Listen_();
      void Serve_(SOCKET socket);

      SOCKET socket_;
      std::string key_;
      std::atomic<int> connections_;
      // Only used by the listener, until it has stopped.
      std::list<boost::thread> connection_threads_;
      boost::thread listener_;
   };

   class ClusterClient
   {
   public:
      // Throws std::runtime_error if the server can't be reached, or has another key.
      ClusterClient(const String &address, int port, const std::string &key);

      // Returns false if the server does not have the file.
      bool GetInfo(const String &relative_path, __int64 &size, __int64 &time);

      // The file gets its name when it's complete.
      bool Download(const String &relative_path, const String &file_name, bool replace, bool is_private);

      // The certificates and DKIM keys.
      std::vector<String> ListKeys();

   private:

      bool Request_(const std::string &command, const String &relative_path, __int64 &size, __int64 &time);

      std::unique_ptr<ClusterConnection> connection_;
   };
}

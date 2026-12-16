// Copyright (c) 2026 Bastivan Consulting SAS.

#pragma once

#include <string>

#include <curl/curl.h>

namespace HM
{
   // One transfer with libcurl. Errors are reported as std::runtime_error, without passwords.
   class CurlSession
   {
   public:
      CurlSession(const std::string &url, const char *protocols);
      ~CurlSession();

      CurlSession(const CurlSession &) = delete;
      CurlSession &operator=(const CurlSession &) = delete;

      template <class T> void Set(CURLoption option, T value)
      {
         Check_(curl_easy_setopt(handle_, option, value));
      }

      void AddHeader(const std::string &header);

      // Commands which are sent to the server after the transfer.
      void AddCommand(const std::string &command);

      void UploadFile(const String &file_name);

      // Returns what the server sent. A larger answer than max_size is an error.
      std::string Perform(size_t max_size = 4 * 1024 * 1024);

      long GetResponseCode() const;
      __int64 GetContentLength() const;

      static std::string Escape(const std::string &text);

   private:

      void Check_(CURLcode result) const;

      static size_t OnRead_(char *buffer, size_t size, size_t count, void *session);
      static size_t OnWrite_(char *data, size_t size, size_t count, void *session);
      static int OnSeek_(void *session, curl_off_t offset, int origin);
      static int OnProgress_(void *, curl_off_t, curl_off_t, curl_off_t, curl_off_t);

      CURL *handle_;
      curl_slist *headers_;
      curl_slist *commands_;
      char error_[CURL_ERROR_SIZE];

      FILE *file_;
      std::string answer_;
      size_t max_size_;
   };
}

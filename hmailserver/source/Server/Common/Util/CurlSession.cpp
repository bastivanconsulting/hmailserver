// Copyright (c) 2026 Bastivan Consulting SAS.

#include "stdafx.h"

#include "CurlSession.h"

#include <mutex>
#include <stdexcept>

#ifdef _DEBUG
#define DEBUG_NEW new(_NORMAL_BLOCK, __FILE__, __LINE__)
#define new DEBUG_NEW
#endif

namespace HM
{
   CurlSession::CurlSession(const std::string &url, const char *protocols) :
      handle_(nullptr),
      headers_(nullptr),
      commands_(nullptr),
      file_(nullptr),
      max_size_(0)
   {
      static std::once_flag initialized;
      std::call_once(initialized, [] { curl_global_init(CURL_GLOBAL_DEFAULT); });

      error_[0] = 0;
      handle_ = curl_easy_init();
      if (!handle_)
         throw std::runtime_error("The transfer could not be initialized.");

      Set(CURLOPT_ERRORBUFFER, error_);
      Set(CURLOPT_PROTOCOLS_STR, protocols);
      Set(CURLOPT_URL, url.c_str());
      Set(CURLOPT_NOSIGNAL, 1L);
      Set(CURLOPT_CONNECTTIMEOUT, 30L);

      // A large backup can take hours, so only a transfer which stands still is given up.
      Set(CURLOPT_LOW_SPEED_LIMIT, 1L);
      Set(CURLOPT_LOW_SPEED_TIME, 120L);

      // Certificates are always verified, against those which Windows trusts.
      Set(CURLOPT_SSLVERSION, (long) CURL_SSLVERSION_TLSv1_2);
      Set(CURLOPT_SSL_OPTIONS, (long) CURLSSLOPT_NATIVE_CA);

      Set(CURLOPT_WRITEFUNCTION, &CurlSession::OnWrite_);
      Set(CURLOPT_WRITEDATA, (void *) this);
      Set(CURLOPT_NOPROGRESS, 0L);
      Set(CURLOPT_XFERINFOFUNCTION, &CurlSession::OnProgress_);
   }

   CurlSession::~CurlSession()
   {
      if (handle_)
         curl_easy_cleanup(handle_);

      curl_slist_free_all(headers_);
      curl_slist_free_all(commands_);

      if (file_)
         fclose(file_);
   }

   void
   CurlSession::Check_(CURLcode result) const
   {
      if (result == CURLE_OK)
         return;

      throw std::runtime_error(error_[0] ? error_ : curl_easy_strerror(result));
   }

   void
   CurlSession::AddHeader(const std::string &header)
   {
      headers_ = curl_slist_append(headers_, header.c_str());
   }

   void
   CurlSession::AddCommand(const std::string &command)
   {
      commands_ = curl_slist_append(commands_, command.c_str());
   }

   void
   CurlSession::UploadFile(const String &file_name)
   {
      file_ = _wfsopen(file_name.c_str(), L"rb", _SH_DENYWR);
      if (!file_)
         throw std::runtime_error("The file to send could not be opened.");

      _fseeki64(file_, 0, SEEK_END);
      __int64 size = _ftelli64(file_);
      _fseeki64(file_, 0, SEEK_SET);

      // A callback is needed, since a FILE can not be shared with the DLL.
      Set(CURLOPT_UPLOAD, 1L);
      Set(CURLOPT_INFILESIZE_LARGE, (curl_off_t) size);
      Set(CURLOPT_READFUNCTION, &CurlSession::OnRead_);
      Set(CURLOPT_READDATA, (void *) this);
      Set(CURLOPT_SEEKFUNCTION, &CurlSession::OnSeek_);
      Set(CURLOPT_SEEKDATA, (void *) this);
   }

   std::string
   CurlSession::Perform(size_t max_size)
   {
      max_size_ = max_size;
      answer_.clear();

      if (headers_)
         Set(CURLOPT_HTTPHEADER, headers_);
      if (commands_)
         Set(CURLOPT_POSTQUOTE, commands_);

      CURLcode result = curl_easy_perform(handle_);

      // Throws boost::thread_interrupted if the server is being stopped.
      boost::this_thread::interruption_point();

      Check_(result);

      return answer_;
   }

   long
   CurlSession::GetResponseCode() const
   {
      long code = 0;
      curl_easy_getinfo(handle_, CURLINFO_RESPONSE_CODE, &code);
      return code;
   }

   __int64
   CurlSession::GetContentLength() const
   {
      curl_off_t length = -1;
      curl_easy_getinfo(handle_, CURLINFO_CONTENT_LENGTH_DOWNLOAD_T, &length);
      return length;
   }

   std::string
   CurlSession::Escape(const std::string &text)
   {
      // A length of zero would mean that the length is unknown.
      char *escaped = text.empty() ? nullptr : curl_easy_escape(nullptr, text.c_str(), (int) text.size());
      if (!escaped)
         return "";

      std::string result = escaped;
      curl_free(escaped);
      return result;
   }

   size_t
   CurlSession::OnRead_(char *buffer, size_t size, size_t count, void *session)
   {
      FILE *file = static_cast<CurlSession *>(session)->file_;

      size_t length = fread(buffer, 1, size * count, file);
      return ferror(file) ? CURL_READFUNC_ABORT : length;
   }

   int
   CurlSession::OnSeek_(void *session, curl_off_t offset, int origin)
   {
      return _fseeki64(static_cast<CurlSession *>(session)->file_, offset, origin) == 0 ? CURL_SEEKFUNC_OK : CURL_SEEKFUNC_FAIL;
   }

   size_t
   CurlSession::OnWrite_(char *data, size_t size, size_t count, void *session)
   {
      CurlSession *self = static_cast<CurlSession *>(session);

      if (self->answer_.size() + size * count > self->max_size_)
         return 0;

      self->answer_.append(data, size * count);
      return size * count;
   }

   int
   CurlSession::OnProgress_(void *, curl_off_t, curl_off_t, curl_off_t, curl_off_t)
   {
      return boost::this_thread::interruption_requested() ? 1 : 0;
   }
}

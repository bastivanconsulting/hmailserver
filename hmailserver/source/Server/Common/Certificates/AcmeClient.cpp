// Copyright (c) 2026 Bastivan Consulting SAS.

#include "stdafx.h"

#include "AcmeClient.h"
#include "CertificateFile.h"

#include <chrono>
#include <future>
#include <sstream>
#include <stdexcept>
#include <thread>

#include <winhttp.h>
#include <http.h>

#include <boost/property_tree/json_parser.hpp>

#include <openssl/bn.h>
#include <openssl/core_names.h>
#include <openssl/ecdsa.h>
#include <openssl/evp.h>
#include <openssl/pem.h>
#include <openssl/sha.h>

#pragma comment(lib, "winhttp.lib")
#pragma comment(lib, "httpapi.lib")

#ifdef _DEBUG
#define DEBUG_NEW new(_NORMAL_BLOCK, __FILE__, __LINE__)
#define new DEBUG_NEW
#endif

namespace HM
{
   namespace
   {
      using boost::property_tree::ptree;

      // A chain of certificates is a few kilobytes.
      const size_t MaxResponseSize = 1024 * 1024;

      // What is used if a field is missing. A temporary object would not live long enough.
      const ptree NoChildren;

      std::string ToUtf8(const std::wstring &text)
      {
         int length = WideCharToMultiByte(CP_UTF8, 0, text.c_str(), (int) text.size(), nullptr, 0, nullptr, nullptr);
         std::string result(length, '\0');
         if (length > 0)
            WideCharToMultiByte(CP_UTF8, 0, text.c_str(), (int) text.size(), &result[0], length, nullptr, nullptr);
         return result;
      }

      std::wstring ToWide(const std::string &text)
      {
         int length = MultiByteToWideChar(CP_UTF8, 0, text.c_str(), (int) text.size(), nullptr, 0);
         std::wstring result(length, L'\0');
         if (length > 0)
            MultiByteToWideChar(CP_UTF8, 0, text.c_str(), (int) text.size(), &result[0], length);
         return result;
      }

      std::string EncodeBase64Url(const std::string &data)
      {
         std::string result((data.size() + 2) / 3 * 4 + 1, '\0');
         int length = EVP_EncodeBlock((unsigned char *) &result[0], (const unsigned char *) data.data(), (int) data.size());
         result.resize(length);

         while (!result.empty() && result.back() == '=')
            result.pop_back();

         for (char &character : result)
         {
            if (character == '+')
               character = '-';
            else if (character == '/')
               character = '_';
         }

         return result;
      }

      ptree ParseJson(const std::string &text)
      {
         ptree result;
         std::istringstream stream(text);

         try
         {
            boost::property_tree::read_json(stream, result);
         }
         catch (const boost::property_tree::json_parser_error &)
         {
            throw std::runtime_error("The certificate authority gave an answer which could not be understood.");
         }

         return result;
      }

      std::string GetValue(const ptree &tree, const char *name)
      {
         std::string value = tree.get<std::string>(name, "");
         if (value.empty())
            throw std::runtime_error(std::string("The answer of the certificate authority lacks the field ") + name + ".");
         return value;
      }

      std::string GetErrorText(const ptree &error)
      {
         std::string detail = error.get<std::string>("detail", "");
         return detail.empty() ? error.get<std::string>("type", "Unknown error") : detail;
      }

      struct InternetHandle
      {
         explicit InternetHandle(HINTERNET value) : handle(value) {}
         ~InternetHandle() { if (handle != nullptr) WinHttpCloseHandle(handle); }

         InternetHandle(const InternetHandle &) = delete;
         InternetHandle &operator=(const InternetHandle &) = delete;

         HINTERNET handle;
      };

      void CheckInternet(bool result, const std::string &url)
      {
         if (!result)
            throw std::runtime_error("Could not connect to " + url + ". Error code: " + std::to_string(GetLastError()));
      }

      std::string ReadHeader(HINTERNET request, const wchar_t *name)
      {
         wchar_t buffer[2048];
         DWORD size = sizeof(buffer);

         if (!WinHttpQueryHeaders(request, WINHTTP_QUERY_CUSTOM, name, buffer, &size, WINHTTP_NO_HEADER_INDEX))
            return "";

         return ToUtf8(std::wstring(buffer, size / sizeof(wchar_t)));
      }

      // Answers the requests by which the authority verifies the host names. Windows shares the
      // port with other programs which use the same interface, such as IIS.
      class ChallengeServer
      {
      public:
         ChallengeServer(const std::string &url, const std::map<std::string, std::string> &answers) :
            answers_(answers)
         {
            HTTPAPI_VERSION version = HTTPAPI_VERSION_2;

            Check_(HttpInitialize(version, HTTP_INITIALIZE_SERVER, nullptr));
            initialized_ = true;

            // The destructor isn't called if the constructor throws.
            try
            {
               Check_(HttpCreateServerSession(version, &session_, 0));
               Check_(HttpCreateUrlGroup(session_, &url_group_, 0));
               Check_(HttpCreateRequestQueue(version, nullptr, nullptr, 0, &queue_));

               HTTP_BINDING_INFO binding = {};
               binding.Flags.Present = 1;
               binding.RequestQueueHandle = queue_;
               Check_(HttpSetUrlGroupProperty(url_group_, HttpServerBindingProperty, &binding, sizeof(binding)));

               Check_(HttpAddUrlToUrlGroup(url_group_, ToWide(url).c_str(), 0, 0));

               thread_ = std::thread([this] { Run_(); });
            }
            catch (...)
            {
               Close_();
               throw;
            }
         }

         ~ChallengeServer()
         {
            Close_();
         }

         ChallengeServer(const ChallengeServer &) = delete;
         ChallengeServer &operator=(const ChallengeServer &) = delete;

      private:

         static void Check_(ULONG result)
         {
            if (result == NO_ERROR)
               return;

            if (result == ERROR_SHARING_VIOLATION || result == ERROR_ALREADY_EXISTS)
               throw std::runtime_error("Port 80 is used by another program. Stop it while the certificate is requested.");

            if (result == ERROR_ACCESS_DENIED)
               throw std::runtime_error("The service is not allowed to use port 80. It has to run as the local system account or as an administrator.");

            throw std::runtime_error("Port 80 could not be opened. Error code: " + std::to_string(result));
         }

         void Close_()
         {
            if (queue_ != nullptr)
               HttpShutdownRequestQueue(queue_);

            if (thread_.joinable())
               thread_.join();

            if (url_group_ != 0)
               HttpCloseUrlGroup(url_group_);
            if (queue_ != nullptr)
               HttpCloseRequestQueue(queue_);
            if (session_ != 0)
               HttpCloseServerSession(session_);
            if (initialized_)
               HttpTerminate(HTTP_INITIALIZE_SERVER, nullptr);
         }

         void Run_()
         {
            // Aligned, since the structure is at the beginning. Larger requests are refused.
            std::vector<ULONGLONG> buffer(16 * 1024 / sizeof(ULONGLONG));
            HTTP_REQUEST *request = (HTTP_REQUEST *) buffer.data();

            while (true)
            {
               HTTP_REQUEST_ID id = HTTP_NULL_ID;
               ULONG result = HttpReceiveHttpRequest(queue_, id, 0, request, (ULONG) (buffer.size() * sizeof(ULONGLONG)), nullptr, nullptr);

               if (result == NO_ERROR)
                  Answer_(*request);
               else if (result == ERROR_MORE_DATA)
                  SendAnswer_(request->RequestId, 400, "");
               else if (result != ERROR_CONNECTION_INVALID)
                  return;
            }
         }

         void Answer_(const HTTP_REQUEST &request)
         {
            std::string path;
            if (request.CookedUrl.pAbsPath != nullptr)
               path = ToUtf8(std::wstring(request.CookedUrl.pAbsPath, request.CookedUrl.AbsPathLength / sizeof(wchar_t)));

            auto answer = answers_.find(path.substr(path.rfind('/') + 1));

            if (answer == answers_.end() || request.Verb != HttpVerbGET)
               SendAnswer_(request.RequestId, 404, "");
            else
               SendAnswer_(request.RequestId, 200, answer->second);
         }

         void SendAnswer_(HTTP_REQUEST_ID id, USHORT status, const std::string &text)
         {
            const std::string type = "application/octet-stream";

            HTTP_RESPONSE response = {};
            response.StatusCode = status;
            response.pReason = status == 200 ? "OK" : "Not available";
            response.ReasonLength = (USHORT) strlen(response.pReason);
            response.Headers.KnownHeaders[HttpHeaderContentType].pRawValue = type.c_str();
            response.Headers.KnownHeaders[HttpHeaderContentType].RawValueLength = (USHORT) type.size();

            HTTP_DATA_CHUNK chunk = {};
            if (!text.empty())
            {
               chunk.DataChunkType = HttpDataChunkFromMemory;
               chunk.FromMemory.pBuffer = (PVOID) text.data();
               chunk.FromMemory.BufferLength = (ULONG) text.size();

               response.EntityChunkCount = 1;
               response.pEntityChunks = &chunk;
            }

            ULONG sent = 0;
            HttpSendHttpResponse(queue_, id, HTTP_SEND_RESPONSE_FLAG_DISCONNECT, &response, nullptr, &sent, nullptr, 0, nullptr, nullptr);
         }

         std::map<std::string, std::string> answers_;
         std::thread thread_;

         bool initialized_ = false;
         HTTP_SERVER_SESSION_ID session_ = 0;
         HTTP_URL_GROUP_ID url_group_ = 0;
         HANDLE queue_ = nullptr;
      };
   }

   const char *const AcmeClient::DefaultChallengeUrl = "http://+:80/.well-known/acme-challenge/";

   std::string
   AcmeClient::CreateAccountKey()
   {
      EVP_PKEY *key = EVP_PKEY_Q_keygen(nullptr, nullptr, "EC", "P-256");
      BIO *bio = BIO_new(BIO_s_mem());
      std::string result;

      if (key != nullptr && bio != nullptr && PEM_write_bio_PKCS8PrivateKey(bio, key, nullptr, nullptr, 0, nullptr, nullptr) == 1)
      {
         char *data = nullptr;
         long length = BIO_get_mem_data(bio, &data);
         result.assign(data, length);
      }

      BIO_free(bio);
      EVP_PKEY_free(key);

      if (result.empty())
         throw std::runtime_error("The account key could not be created.");

      return result;
   }

   AcmeClient::AcmeClient(const Options &options, const std::string &account_key) :
      options_(options),
      account_key_(nullptr, EVP_PKEY_free)
   {
      BIO *bio = BIO_new_mem_buf(account_key.data(), (int) account_key.size());
      account_key_.reset(PEM_read_bio_PrivateKey(bio, nullptr, nullptr, nullptr));
      BIO_free(bio);

      if (!account_key_ || EVP_PKEY_get_base_id(account_key_.get()) != EVP_PKEY_EC)
         throw std::runtime_error("The account key could not be read.");

      // The order of the fields is significant, since a hash of this text identifies the account.
      public_key_ = "{\"crv\":\"P-256\",\"kty\":\"EC\",\"x\":\"" + GetKeyParameter_(OSSL_PKEY_PARAM_EC_PUB_X) +
         "\",\"y\":\"" + GetKeyParameter_(OSSL_PKEY_PARAM_EC_PUB_Y) + "\"}";
   }

   AcmeClient::~AcmeClient()
   {
   }

   std::string
   AcmeClient::GetKeyParameter_(const char *name) const
   {
      BIGNUM *number = nullptr;
      if (EVP_PKEY_get_bn_param(account_key_.get(), name, &number) != 1)
         throw std::runtime_error("The account key could not be read.");

      unsigned char data[32];
      int length = BN_bn2binpad(number, data, sizeof(data));
      BN_free(number);

      if (length != sizeof(data))
         throw std::runtime_error("The account key could not be read.");

      return EncodeBase64Url(std::string((const char *) data, sizeof(data)));
   }

   std::string
   AcmeClient::Sign_(const std::string &data) const
   {
      unsigned char signature[256];
      size_t length = sizeof(signature);

      EVP_MD_CTX *context = EVP_MD_CTX_new();
      bool result = context != nullptr &&
         EVP_DigestSignInit(context, nullptr, EVP_sha256(), nullptr, account_key_.get()) == 1 &&
         EVP_DigestSign(context, signature, &length, (const unsigned char *) data.data(), data.size()) == 1;
      EVP_MD_CTX_free(context);

      // OpenSSL encodes the two numbers as ASN.1, while they are expected one after the other.
      unsigned char raw[64];

      if (result)
      {
         const unsigned char *position = signature;
         ECDSA_SIG *parsed = d2i_ECDSA_SIG(nullptr, &position, (long) length);

         result = parsed != nullptr &&
            BN_bn2binpad(ECDSA_SIG_get0_r(parsed), raw, 32) == 32 &&
            BN_bn2binpad(ECDSA_SIG_get0_s(parsed), raw + 32, 32) == 32;

         ECDSA_SIG_free(parsed);
      }

      if (!result)
         throw std::runtime_error("The request could not be signed.");

      return std::string((const char *) raw, sizeof(raw));
   }

   AcmeClient::Response
   AcmeClient::Send_(const std::string &method, const std::string &url, const std::string &body)
   //---------------------------------------------------------------------------()
   // DESCRIPTION:
   // Sends the request on a thread of its own, since it can take a minute before
   // it fails. Meanwhile this thread can be interrupted, for example since the
   // server is being stopped. The answer is then ignored.
   //---------------------------------------------------------------------------()
   {
      HINTERNET session = WinHttpOpen(L"hMailV2", WINHTTP_ACCESS_TYPE_AUTOMATIC_PROXY, WINHTTP_NO_PROXY_NAME, WINHTTP_NO_PROXY_BYPASS, 0);
      CheckInternet(session != nullptr, url);

      WinHttpSetTimeouts(session, 15000, 15000, 30000, 30000);

      // Shared, since the thread can outlive this function if it doesn't end in time.
      std::shared_ptr<std::promise<Response>> promise = std::make_shared<std::promise<Response>>();
      std::future<Response> future = promise->get_future();

      std::thread sender([promise, session, method, url, body]
      {
         try
         {
            promise->set_value(SendAndWait_(session, method, url, body));
         }
         catch (...)
         {
            promise->set_exception(std::current_exception());
         }

         WinHttpCloseHandle(session);
      });

      // Nothing in the thread refers to this object, so it does not have to be waited for.
      sender.detach();

      while (future.wait_for(std::chrono::milliseconds(0)) != std::future_status::ready)
         options_.wait(50);

      return future.get();
   }

   AcmeClient::Response
   AcmeClient::SendAndWait_(void *session, const std::string &method, const std::string &url, const std::string &body)
   {
      std::wstring wide_url = ToWide(url);

      URL_COMPONENTS parts = {};
      parts.dwStructSize = sizeof(parts);
      parts.dwHostNameLength = (DWORD) -1;
      parts.dwUrlPathLength = (DWORD) -1;
      parts.dwExtraInfoLength = (DWORD) -1;
      CheckInternet(WinHttpCrackUrl(wide_url.c_str(), 0, 0, &parts) == TRUE, url);

      std::wstring host(parts.lpszHostName, parts.dwHostNameLength);
      std::wstring path(parts.lpszUrlPath, parts.dwUrlPathLength + parts.dwExtraInfoLength);

      InternetHandle connection(WinHttpConnect(session, host.c_str(), parts.nPort, 0));
      CheckInternet(connection.handle != nullptr, url);

      InternetHandle request(WinHttpOpenRequest(connection.handle, ToWide(method).c_str(), path.c_str(), nullptr, WINHTTP_NO_REFERER,
         WINHTTP_DEFAULT_ACCEPT_TYPES, parts.nScheme == INTERNET_SCHEME_HTTPS ? WINHTTP_FLAG_SECURE : 0));
      CheckInternet(request.handle != nullptr, url);

      const wchar_t *headers = body.empty() ? WINHTTP_NO_ADDITIONAL_HEADERS : L"Content-Type: application/jose+json\r\n";

      CheckInternet(WinHttpSendRequest(request.handle, headers, (DWORD) -1L, body.empty() ? WINHTTP_NO_REQUEST_DATA : (LPVOID) body.data(),
         (DWORD) body.size(), (DWORD) body.size(), 0) == TRUE, url);
      CheckInternet(WinHttpReceiveResponse(request.handle, nullptr) == TRUE, url);

      Response response;

      DWORD status = 0;
      DWORD size = sizeof(status);
      CheckInternet(WinHttpQueryHeaders(request.handle, WINHTTP_QUERY_STATUS_CODE | WINHTTP_QUERY_FLAG_NUMBER, WINHTTP_HEADER_NAME_BY_INDEX,
         &status, &size, WINHTTP_NO_HEADER_INDEX) == TRUE, url);

      response.status = (int) status;
      response.location = ReadHeader(request.handle, L"Location");
      response.nonce = ReadHeader(request.handle, L"Replay-Nonce");

      char buffer[8192];
      DWORD read = 0;

      while (WinHttpReadData(request.handle, buffer, sizeof(buffer), &read) == TRUE && read > 0)
      {
         response.body.append(buffer, read);

         if (response.body.size() > MaxResponseSize)
            throw std::runtime_error("The answer of the certificate authority is too large.");
      }

      return response;
   }

   AcmeClient::Response
   AcmeClient::Post_(const std::string &url, const std::string &payload)
   {
      const int max_attempts = 4;

      for (int attempt = 1; ; attempt++)
      {
         if (nonce_.empty())
            nonce_ = Send_("HEAD", nonce_url_, "").nonce;

         // The account is identified by its key until it has an address.
         std::string account = account_url_.empty() ? "\"jwk\":" + public_key_ : "\"kid\":\"" + account_url_ + "\"";
         std::string header = EncodeBase64Url("{\"alg\":\"ES256\"," + account + ",\"nonce\":\"" + nonce_ + "\",\"url\":\"" + url + "\"}");
         std::string content = EncodeBase64Url(payload);

         Response response = Send_("POST", url, "{\"protected\":\"" + header + "\",\"payload\":\"" + content +
            "\",\"signature\":\"" + EncodeBase64Url(Sign_(header + "." + content)) + "\"}");

         // Every number may only be used once.
         nonce_ = response.nonce;

         if (response.status < 400)
            return response;

         ptree error = ParseJson(response.body);

         if (attempt < max_attempts && error.get<std::string>("type", "") == "urn:ietf:params:acme:error:badNonce")
            continue;

         throw std::runtime_error(GetErrorText(error));
      }
   }

   ptree
   AcmeClient::WaitForStatus_(const std::string &url, const std::string &expected)
   {
      const int max_attempts = 45;

      for (int attempt = 0; attempt < max_attempts; attempt++)
      {
         ptree result = ParseJson(Post_(url, "").body);
         std::string status = result.get<std::string>("status", "");

         if (status == expected || status == "valid")
            return result;

         if (status != "pending" && status != "processing")
         {
            // The reason is found in the challenge which failed, or in the order itself.
            for (const auto &challenge : result.get_child("challenges", NoChildren))
            {
               auto error = challenge.second.get_child_optional("error");
               if (error)
                  throw std::runtime_error(GetErrorText(*error));
            }

            throw std::runtime_error(GetErrorText(result.get_child("error", NoChildren)));
         }

         options_.wait(2000);
      }

      throw std::runtime_error("The certificate authority did not answer in time.");
   }

   std::string
   AcmeClient::RequestCertificate(const std::vector<std::string> &host_names)
   {
      Response directory_response = Send_("GET", options_.directory_url, "");
      if (directory_response.status != 200)
         throw std::runtime_error("The certificate authority is not available. Status: " + std::to_string(directory_response.status));

      ptree directory = ParseJson(directory_response.body);
      nonce_url_ = GetValue(directory, "newNonce");
      nonce_.clear();

      // Returns the existing account if there is one for the key.
      account_url_.clear();
      account_url_ = Post_(GetValue(directory, "newAccount"), "{\"termsOfServiceAgreed\":true}").location;

      std::string identifiers;
      for (const std::string &host_name : host_names)
         identifiers += (identifiers.empty() ? "" : ",") + std::string("{\"type\":\"dns\",\"value\":\"") + host_name + "\"}";

      Response order_response = Post_(GetValue(directory, "newOrder"), "{\"identifiers\":[" + identifiers + "]}");
      ptree order = ParseJson(order_response.body);

      if (account_url_.empty() || order_response.location.empty())
         throw std::runtime_error("The answer of the certificate authority lacks the address of the account or the order.");

      unsigned char digest[SHA256_DIGEST_LENGTH];
      SHA256((const unsigned char *) public_key_.data(), public_key_.size(), digest);
      const std::string thumbprint = EncodeBase64Url(std::string((const char *) digest, sizeof(digest)));

      std::map<std::string, std::string> answers;
      std::vector<std::string> challenge_urls;
      std::vector<std::string> authorization_urls;

      for (const auto &item : order.get_child("authorizations", NoChildren))
      {
         const std::string authorization_url = item.second.get_value<std::string>();
         ptree authorization = ParseJson(Post_(authorization_url, "").body);

         // The authority remembers names it has verified recently.
         if (authorization.get<std::string>("status", "") == "valid")
            continue;

         bool found = false;

         for (const auto &challenge : authorization.get_child("challenges", NoChildren))
         {
            if (challenge.second.get<std::string>("type", "") != "http-01")
               continue;

            const std::string token = GetValue(challenge.second, "token");
            answers[token] = token + "." + thumbprint;
            challenge_urls.push_back(GetValue(challenge.second, "url"));
            authorization_urls.push_back(authorization_url);
            found = true;
         }

         if (!found)
            throw std::runtime_error("The certificate authority can't verify this host name using port 80.");
      }

      if (!answers.empty())
      {
         ChallengeServer server(options_.challenge_url, answers);

         for (const std::string &url : challenge_urls)
            Post_(url, "{}");

         for (const std::string &url : authorization_urls)
            WaitForStatus_(url, "valid");
      }

      std::string private_key;
      const std::string signing_request = CertificateFile::CreateSigningRequest(host_names, private_key);

      WaitForStatus_(order_response.location, "ready");
      Post_(GetValue(order, "finalize"), "{\"csr\":\"" + EncodeBase64Url(signing_request) + "\"}");

      // An order which is still "ready" here has not been handled yet.
      ptree finished;
      for (int attempt = 0; attempt < 45; attempt++)
      {
         finished = WaitForStatus_(order_response.location, "ready");
         if (finished.get<std::string>("status", "") == "valid")
            break;

         options_.wait(2000);
      }

      const std::string certificate = Post_(GetValue(finished, "certificate"), "").body;

      if (!CertificateFile::IsMatchingKey(certificate, private_key))
         throw std::runtime_error("The certificate authority returned a certificate which does not belong to the request.");

      return certificate + (certificate.back() == '\n' ? "" : "\n") + private_key;
   }
}

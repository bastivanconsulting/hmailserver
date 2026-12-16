// Copyright (c) 2026 Bastivan Consulting SAS.

#include "stdafx.h"

#include "CertificateFile.h"

#include <algorithm>
#include <memory>
#include <stdexcept>

#include <openssl/bio.h>
#include <openssl/evp.h>
#include <openssl/pem.h>
#include <openssl/rand.h>
#include <openssl/x509.h>
#include <openssl/x509v3.h>

#ifdef _DEBUG
#define DEBUG_NEW new(_NORMAL_BLOCK, __FILE__, __LINE__)
#define new DEBUG_NEW
#endif

namespace HM
{
   namespace
   {
      typedef std::unique_ptr<BIO, decltype(&BIO_free_all)> BioPtr;
      typedef std::unique_ptr<EVP_PKEY, decltype(&EVP_PKEY_free)> KeyPtr;
      typedef std::unique_ptr<X509, decltype(&X509_free)> CertificatePtr;
      typedef std::unique_ptr<X509_REQ, decltype(&X509_REQ_free)> RequestPtr;

      void Check(bool result, const char *operation)
      {
         if (!result)
            throw std::runtime_error(std::string("OpenSSL failed: ") + operation);
      }

      BioPtr OpenText(const std::string &text)
      {
         BioPtr bio(BIO_new_mem_buf(text.data(), (int) text.size()), BIO_free_all);
         Check(bio != nullptr, "BIO_new_mem_buf");
         return bio;
      }

      std::string GetText(BIO *bio)
      {
         char *data = nullptr;
         long length = BIO_get_mem_data(bio, &data);
         return std::string(data, length);
      }

      KeyPtr CreateKey()
      {
         // RSA rather than an elliptic curve, since old mail clients only support RSA.
         KeyPtr key(EVP_PKEY_Q_keygen(nullptr, nullptr, "RSA", (size_t) 2048), EVP_PKEY_free);
         Check(key != nullptr, "EVP_PKEY_Q_keygen");
         return key;
      }

      std::string WriteKey(EVP_PKEY *key)
      {
         BioPtr bio(BIO_new(BIO_s_mem()), BIO_free_all);
         Check(bio && PEM_write_bio_PKCS8PrivateKey(bio.get(), key, nullptr, nullptr, 0, nullptr, nullptr) == 1, "PEM_write_bio_PKCS8PrivateKey");
         return GetText(bio.get());
      }

      CertificatePtr ReadCertificate(const std::string &text)
      {
         return CertificatePtr(PEM_read_bio_X509(OpenText(text).get(), nullptr, nullptr, nullptr), X509_free);
      }

      std::string GetAlternativeNames(const std::vector<std::string> &host_names)
      {
         std::string result;
         for (const std::string &host_name : host_names)
            result += (result.empty() ? "DNS:" : ",DNS:") + host_name;
         return result;
      }

      void SetCommonName(X509_NAME *name, const std::string &host_name)
      {
         // The field is limited to 64 characters. The alternative names are what counts.
         if (host_name.size() <= 64)
            Check(X509_NAME_add_entry_by_txt(name, "CN", MBSTRING_ASC, (const unsigned char *) host_name.c_str(), -1, -1, 0) == 1, "X509_NAME_add_entry_by_txt");
      }

      void AddExtension(X509 *certificate, int id, const std::string &value)
      {
         X509V3_CTX context;
         X509V3_set_ctx_nodb(&context);
         X509V3_set_ctx(&context, certificate, certificate, nullptr, nullptr, 0);

         X509_EXTENSION *extension = X509V3_EXT_conf_nid(nullptr, &context, id, value.c_str());
         Check(extension != nullptr, "X509V3_EXT_conf_nid");

         int result = X509_add_ext(certificate, extension, -1);
         X509_EXTENSION_free(extension);
         Check(result == 1, "X509_add_ext");
      }
   }

   std::string
   CertificateFile::CreateSelfSigned(const std::vector<std::string> &host_names, int days)
   {
      if (host_names.empty())
         throw std::runtime_error("No host name was given.");

      KeyPtr key = CreateKey();
      CertificatePtr certificate(X509_new(), X509_free);
      Check(certificate != nullptr, "X509_new");

      Check(X509_set_version(certificate.get(), X509_VERSION_3) == 1, "X509_set_version");

      // A random serial number, so that a new certificate for the same name isn't mistaken
      // for the previous one. The first bit is cleared since it has to be positive.
      unsigned char serial[16];
      Check(RAND_bytes(serial, sizeof(serial)) == 1, "RAND_bytes");
      serial[0] = (serial[0] & 0x7f) | 0x01;

      BIGNUM *number = BN_bin2bn(serial, sizeof(serial), nullptr);
      bool serial_set = number != nullptr && BN_to_ASN1_INTEGER(number, X509_get_serialNumber(certificate.get())) != nullptr;
      BN_free(number);
      Check(serial_set, "BN_to_ASN1_INTEGER");

      // An hour back, for clients whose clock is slow.
      Check(X509_gmtime_adj(X509_getm_notBefore(certificate.get()), -60 * 60) != nullptr, "X509_gmtime_adj");
      Check(X509_time_adj_ex(X509_getm_notAfter(certificate.get()), days, 0, nullptr) != nullptr, "X509_time_adj_ex");

      SetCommonName(X509_get_subject_name(certificate.get()), host_names[0]);
      Check(X509_set_issuer_name(certificate.get(), X509_get_subject_name(certificate.get())) == 1, "X509_set_issuer_name");
      Check(X509_set_pubkey(certificate.get(), key.get()) == 1, "X509_set_pubkey");

      AddExtension(certificate.get(), NID_basic_constraints, "critical,CA:FALSE");
      AddExtension(certificate.get(), NID_key_usage, "critical,digitalSignature,keyEncipherment");
      AddExtension(certificate.get(), NID_ext_key_usage, "serverAuth");
      AddExtension(certificate.get(), NID_subject_alt_name, GetAlternativeNames(host_names));

      Check(X509_sign(certificate.get(), key.get(), EVP_sha256()) > 0, "X509_sign");

      BioPtr bio(BIO_new(BIO_s_mem()), BIO_free_all);
      Check(bio && PEM_write_bio_X509(bio.get(), certificate.get()) == 1, "PEM_write_bio_X509");

      return GetText(bio.get()) + WriteKey(key.get());
   }

   std::string
   CertificateFile::CreateSigningRequest(const std::vector<std::string> &host_names, std::string &private_key)
   {
      KeyPtr key = CreateKey();
      RequestPtr request(X509_REQ_new(), X509_REQ_free);
      Check(request != nullptr, "X509_REQ_new");

      Check(X509_REQ_set_pubkey(request.get(), key.get()) == 1, "X509_REQ_set_pubkey");

      STACK_OF(X509_EXTENSION) *extensions = sk_X509_EXTENSION_new_null();
      X509_EXTENSION *names = X509V3_EXT_conf_nid(nullptr, nullptr, NID_subject_alt_name, GetAlternativeNames(host_names).c_str());

      bool added = extensions != nullptr && names != nullptr &&
         sk_X509_EXTENSION_push(extensions, names) > 0 &&
         X509_REQ_add_extensions(request.get(), extensions) == 1;

      if (extensions != nullptr)
         sk_X509_EXTENSION_free(extensions);
      X509_EXTENSION_free(names);
      Check(added, "X509_REQ_add_extensions");

      Check(X509_REQ_sign(request.get(), key.get(), EVP_sha256()) > 0, "X509_REQ_sign");

      unsigned char *data = nullptr;
      int length = i2d_X509_REQ(request.get(), &data);
      Check(length > 0, "i2d_X509_REQ");

      std::string result((const char *) data, length);
      OPENSSL_free(data);

      private_key = WriteKey(key.get());

      return result;
   }

   bool
   CertificateFile::IsMatchingKey(const std::string &certificate, const std::string &private_key)
   {
      CertificatePtr parsed = ReadCertificate(certificate);
      KeyPtr key(PEM_read_bio_PrivateKey(OpenText(private_key).get(), nullptr, nullptr, nullptr), EVP_PKEY_free);

      return parsed && key && X509_check_private_key(parsed.get(), key.get()) == 1;
   }

   bool
   CertificateFile::GetValidity(const std::string &certificate, time_t &start_time, time_t &expiry_time)
   {
      CertificatePtr parsed = ReadCertificate(certificate);
      if (!parsed)
         return false;

      tm start = {};
      tm expiry = {};
      if (ASN1_TIME_to_tm(X509_get0_notBefore(parsed.get()), &start) != 1 ||
          ASN1_TIME_to_tm(X509_get0_notAfter(parsed.get()), &expiry) != 1)
         return false;

      start_time = _mkgmtime(&start);
      expiry_time = _mkgmtime(&expiry);
      return true;
   }

   bool
   CertificateFile::GetHostNames(const std::string &certificate, std::vector<std::string> &host_names)
   {
      CertificatePtr parsed = ReadCertificate(certificate);
      if (!parsed)
         return false;

      GENERAL_NAMES *names = (GENERAL_NAMES *) X509_get_ext_d2i(parsed.get(), NID_subject_alt_name, nullptr, nullptr);

      for (int i = 0; i < sk_GENERAL_NAME_num(names); i++)
      {
         const GENERAL_NAME *name = sk_GENERAL_NAME_value(names, i);

         if (name->type == GEN_DNS)
            host_names.push_back(std::string((const char *) ASN1_STRING_get0_data(name->d.dNSName), ASN1_STRING_length(name->d.dNSName)));
      }

      GENERAL_NAMES_free(names);

      return true;
   }

   std::vector<std::string>
   CertificateFile::ParseHostNames(const std::string &text)
   {
      std::vector<std::string> result;
      std::string current;

      for (size_t i = 0; i <= text.size(); i++)
      {
         char character = i < text.size() ? text[i] : ',';

         if (character != ',' && character != ';' && character != ' ')
         {
            current += (char) tolower((unsigned char) character);
            continue;
         }

         if (current.empty())
            continue;

         // The name becomes a part of a file name and of the extension above, so nothing else
         // than letters, digits, hyphens and dots is accepted.
         bool valid = current.size() <= 253 && current.find('.') != std::string::npos &&
            current.find_first_not_of("abcdefghijklmnopqrstuvwxyz0123456789-.") == std::string::npos &&
            current.find_first_of("abcdefghijklmnopqrstuvwxyz", current.rfind('.') + 1) != std::string::npos;

         // Every part has between 1 and 63 characters, and no hyphen at its ends.
         for (size_t start = 0; valid && start <= current.size();)
         {
            size_t end = (std::min)(current.find('.', start), current.size());
            valid = end > start && end - start <= 63 && current[start] != '-' && current[end - 1] != '-';
            start = end + 1;
         }

         if (!valid)
            throw std::runtime_error("The host name is not valid: " + current);

         if (std::find(result.begin(), result.end(), current) == result.end())
            result.push_back(current);

         current.clear();
      }

      if (result.empty())
         throw std::runtime_error("Enter the host name of the server, for example mail.example.com.");

      return result;
   }
}

// Copyright (c) 2026 Bastivan Consulting SAS. Based on hMailServer,
// Copyright (c) 2010 Martin Knafve / hMailServer.com.

#include "stdafx.h"

#include "DKIMKey.h"

#include "../../Util/Encoding/Base64.h"
#include "../../Util/FileUtilities.h"

#include <openssl/evp.h>
#include <openssl/pem.h>
#include <openssl/rsa.h>
#include <openssl/x509.h>

#ifdef _DEBUG
#define DEBUG_NEW new(_NORMAL_BLOCK, __FILE__, __LINE__)
#define new DEBUG_NEW
#endif

namespace HM
{
   EVP_PKEY *
   DKIMKey::Load(const String &file_name)
   {
      if (!FileUtilities::Exists(file_name))
         return nullptr;

      AnsiString content = FileUtilities::ReadCompleteTextFile(file_name);

      BIO *bio = BIO_new_mem_buf(content.c_str(), content.GetLength());
      if (bio == nullptr)
         return nullptr;

      EVP_PKEY *key = PEM_read_bio_PrivateKey(bio, nullptr, nullptr, nullptr);
      BIO_free(bio);

      return key;
   }

   bool
   DKIMKey::Generate(const String &file_name, Type type, String &error_message)
   {
      if (FileUtilities::Exists(file_name))
      {
         error_message = "The key file already exists. Use another selector. File: " + file_name;
         return false;
      }

      String directory = FileUtilities::GetFilePath(file_name);
      if (!FileUtilities::Exists(directory) && !FileUtilities::CreateDirectory(directory))
      {
         error_message = "The directory of the key file could not be created. Directory: " + directory;
         return false;
      }

      EVP_PKEY *key = type == Ed25519 ?
         EVP_PKEY_Q_keygen(nullptr, nullptr, "ED25519") :
         EVP_PKEY_Q_keygen(nullptr, nullptr, "RSA", (size_t) 2048);

      if (key == nullptr)
      {
         error_message = "The key could not be generated.";
         return false;
      }

      bool result = false;

      BIO *bio = BIO_new(BIO_s_mem());
      if (bio != nullptr)
      {
         if (PEM_write_bio_PKCS8PrivateKey(bio, key, nullptr, nullptr, 0, nullptr, nullptr) == 1)
         {
            char *data = nullptr;
            long length = BIO_get_mem_data(bio, &data);

            AnsiString content;
            content.append(data, length);

            result = FileUtilities::WriteToFile(file_name, content);
         }

         BIO_free(bio);
      }

      EVP_PKEY_free(key);

      if (!result)
         error_message = "The key file could not be written. File: " + file_name;

      return result;
   }

   AnsiString
   DKIMKey::GetDNSRecord(const String &file_name)
   {
      EVP_PKEY *key = Load(file_name);
      if (key == nullptr)
         return "";

      AnsiString result;

      if (EVP_PKEY_get_base_id(key) == EVP_PKEY_ED25519)
      {
         // RFC 8463, 4.2: the key itself, without the ASN.1 structure used for RSA.
         unsigned char data[32];
         size_t length = sizeof(data);

         if (EVP_PKEY_get_raw_public_key(key, data, &length) == 1)
            result = AnsiString("v=DKIM1; k=ed25519; p=") + Base64::Encode((const char*) data, (int) length);
      }
      else if (EVP_PKEY_get_base_id(key) == EVP_PKEY_RSA)
      {
         unsigned char *data = nullptr;
         int length = i2d_PUBKEY(key, &data);

         if (length > 0)
            result = AnsiString("v=DKIM1; k=rsa; p=") + Base64::Encode((const char*) data, length);

         OPENSSL_free(data);
      }

      EVP_PKEY_free(key);

      return result;
   }
}

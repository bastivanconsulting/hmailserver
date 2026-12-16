// Copyright (c) 2026 Bastivan Consulting SAS.

#include "stdafx.h"

#include "RemoteBackup.h"
#include "PropertySet.h"

#include "../Certificates/PrivateFile.h"
#include "../Util/Compression.h"
#include "../Util/FileUtilities.h"
#include "../Util/GUIDCreator.h"
#include "../Util/Time.h"
#include "../Util/Unicode.h"
#include "../Util/Utilities.h"

#include <boost/filesystem.hpp>

#include <algorithm>
#include <set>
#include <stdexcept>

#ifdef _DEBUG
#define DEBUG_NEW new(_NORMAL_BLOCK, __FILE__, __LINE__)
#define new DEBUG_NEW
#endif

namespace HM
{
   namespace
   {
      const int MinPasswordLength = 12;

      // The names are <prefix>YYYYMMDD-HHMMSS.encrypted.7z, and .001 and so on for the parts
      // of a large backup.
      const std::string Extension = ".encrypted.7z";
      const size_t TimeLength = 15;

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

      // Removed whichever way the backup ends, since it needs as much space as the backup.
      struct TemporaryDirectory
      {
         explicit TemporaryDirectory(const boost::filesystem::path &directory) : path(directory)
         {
            boost::filesystem::create_directories(path);
         }

         ~TemporaryDirectory()
         {
            boost::system::error_code error;
            boost::filesystem::remove_all(path, error);
         }

         boost::filesystem::path path;
      };

      boost::filesystem::path GetNewDirectory(const String &parent, const wchar_t *prefix)
      {
         return boost::filesystem::path(parent.c_str()) / (std::wstring(prefix) + GUIDCreator::GetGUID().c_str());
      }

      // Returns the name without the number of the part, or an empty string if the file is
      // something else than a backup with this prefix.
      std::string GetBackupName(const std::string &name, const std::string &prefix)
      {
         const size_t length = prefix.size() + TimeLength + Extension.size();

         if (name.size() < length || name.compare(0, prefix.size(), prefix) != 0 ||
             name.compare(prefix.size() + TimeLength, Extension.size(), Extension) != 0)
            return "";

         for (size_t i = 0; i < TimeLength; i++)
         {
            char character = name[prefix.size() + i];
            if (i == 8 ? character != '-' : (character < '0' || character > '9'))
               return "";
         }

         if (name.size() != length && (name.size() != length + 4 || name[length] != '.'))
            return "";

         return name.substr(0, length);
      }
   }

   bool
   RemoteBackup::GetIsEnabled()
   {
      return Configuration::Instance()->GetSettings()->GetLong(PROPERTY_BACKUP_REMOTETYPE) != RemoteStorage::None;
   }

   RemoteStorage::Settings
   RemoteBackup::GetSettings_()
   {
      std::shared_ptr<PropertySet> properties = Configuration::Instance()->GetSettings();

      RemoteStorage::Settings settings;
      settings.type = properties->GetLong(PROPERTY_BACKUP_REMOTETYPE);
      settings.host = ToUtf8(properties->GetString(PROPERTY_BACKUP_REMOTEHOST));
      settings.port = properties->GetLong(PROPERTY_BACKUP_REMOTEPORT);
      settings.path = ToUtf8(properties->GetString(PROPERTY_BACKUP_REMOTEPATH));
      settings.security = properties->GetLong(PROPERTY_BACKUP_REMOTESECURITY);
      settings.user = ToUtf8(properties->GetString(PROPERTY_BACKUP_REMOTEUSER));
      settings.password = ToUtf8(properties->GetString(PROPERTY_BACKUP_REMOTEPASSWORD));
      settings.key_file = ToUtf8(properties->GetString(PROPERTY_BACKUP_REMOTEKEYFILE));
      settings.host_key = ToUtf8(properties->GetString(PROPERTY_BACKUP_REMOTEHOSTKEY));
      settings.bucket = ToUtf8(properties->GetString(PROPERTY_BACKUP_REMOTEBUCKET));
      settings.region = ToUtf8(properties->GetString(PROPERTY_BACKUP_REMOTEREGION));

      return settings;
   }

   String
   RemoteBackup::CheckPassword(const String &password)
   {
      if (password.GetLength() < MinPasswordLength)
         return Formatter::Format("The encryption password must have at least {0} characters.", MinPasswordLength);

      // It has to be possible to enter the password in 7-Zip on any computer. Its command line
      // can't take a quotation mark.
      for (int i = 0; i < password.GetLength(); i++)
      {
         wchar_t character = password.GetAt(i);
         if (character <= ' ' || character > '~' || character == '"')
            return "The encryption password can only have letters without accents, digits and symbols, but no spaces or quotation marks.";
      }

      return "";
   }

   std::string
   RemoteBackup::GetPrefix_()
   {
      // The computer name separates servers which use the same directory.
      return "hMailV2-" + ToUtf8(Utilities::ComputerName()) + "-";
   }

   void
   RemoteBackup::SetStatus_(const String &status)
   {
      Configuration::Instance()->GetSettings()->SetString(PROPERTY_BACKUP_REMOTESTATUS, Time::GetCurrentDateTime() + " " + status.Left(1000));
   }

   bool
   RemoteBackup::Send(const String &backup_file, String &error_message)
   {
      try
      {
         // Backups are never sent without encryption.
         String password = Configuration::Instance()->GetSettings()->GetString(PROPERTY_BACKUP_ENCRYPTIONPASSWORD);
         String password_error = CheckPassword(password);
         if (!password_error.IsEmpty())
            throw std::runtime_error(ToUtf8(password_error));

         RemoteStorage storage(GetSettings_());

         TemporaryDirectory directory(GetNewDirectory(FileUtilities::GetFilePath(backup_file), L"Send-"));

         SYSTEMTIME now;
         GetLocalTime(&now);
         String time;
         time.Format(_T("%04d%02d%02d-%02d%02d%02d"), now.wYear, now.wMonth, now.wDay, now.wHour, now.wMinute, now.wSecond);
         const std::string backup_name = GetPrefix_() + ToUtf8(time) + Extension;

         Logger::Instance()->LogBackup("Encrypting the backup...");

         Compression compression;
         if (!compression.Encrypt(String((directory.path / backup_name).c_str()), backup_file, password))
            throw std::runtime_error("It could not be encrypted. Check that there is enough space on the disk.");

         std::vector<boost::filesystem::path> parts;
         for (const boost::filesystem::directory_entry &entry : boost::filesystem::directory_iterator(directory.path))
            parts.push_back(entry.path());
         std::sort(parts.begin(), parts.end());

         for (const boost::filesystem::path &part : parts)
         {
            Logger::Instance()->LogBackup("Sending " + String(part.filename().c_str()) + "...");
            storage.Upload(String(part.c_str()), part.filename().string());
         }

         String status = "The backup was sent: " + ToWide(backup_name);

         // The new backup is in place, so a problem with the old ones does not make it fail.
         try
         {
            RemoveOldCopies_(storage, backup_name);
         }
         catch (const std::exception &error)
         {
            String warning = "Old copies could not be removed. " + ToWide(error.what());
            Logger::Instance()->LogBackup("Warning: " + warning);
            status += ". " + warning;
         }

         SetStatus_(status);
         return true;
      }
      catch (const std::exception &error)
      {
         error_message = "The backup was created on this server, but not sent. " + ToWide(error.what());
         SetStatus_(error_message);
         return false;
      }
   }

   void
   RemoteBackup::RemoveOldCopies_(RemoteStorage &storage, const std::string &newest)
   {
      int keep = Configuration::Instance()->GetSettings()->GetLong(PROPERTY_BACKUP_REMOTEKEEP);
      if (keep <= 0)
         return;

      const std::string prefix = GetPrefix_();
      const std::vector<std::string> names = storage.List();

      // Sorted by time, since that's how the names begin after the prefix.
      std::set<std::string> backups;
      for (const std::string &name : names)
         backups.insert(GetBackupName(name, prefix));
      backups.erase("");

      while (backups.size() > (size_t) keep)
      {
         const std::string oldest = *backups.begin();
         backups.erase(backups.begin());

         // Could otherwise happen if the clock has been set back.
         if (oldest == newest)
            continue;

         for (const std::string &name : names)
         {
            if (GetBackupName(name, prefix) != oldest)
               continue;

            Logger::Instance()->LogBackup("Removing the old copy " + ToWide(name) + "...");
            storage.Delete(name);
         }
      }
   }

   bool
   RemoteBackup::Test(String &message)
   {
      try
      {
         RemoteStorage storage(GetSettings_());

         TemporaryDirectory directory(GetNewDirectory(IniFileSettings::Instance()->GetTempDirectory(), L"Test-"));
         const String file_name = String((directory.path / L"test.txt").c_str());
         const std::string name = GetPrefix_() + "test.txt";

         if (!FileUtilities::WriteToFile(file_name, AnsiString("Test of the backup settings of hMail V2.")))
            throw std::runtime_error("The test file could not be created.");

         storage.Upload(file_name, name);

         std::vector<std::string> names = storage.List();
         bool found = std::find(names.begin(), names.end(), name) != names.end();

         storage.Delete(name);

         if (!found)
            throw std::runtime_error("The test file was sent, but it's missing in the list of files.");

         return true;
      }
      catch (const std::exception &error)
      {
         message = ToWide(error.what());
         return false;
      }
   }

   String
   RemoteBackup::GetHostKey()
   {
      return ToWide(RemoteStorage(GetSettings_()).GetHostKey());
   }

   String
   RemoteBackup::Decrypt(const String &file_name, const String &password)
   {
      const boost::filesystem::path directory = GetNewDirectory(FileUtilities::GetFilePath(file_name), L"Decrypted-");

      boost::filesystem::create_directories(directory);
      PrivateFile::Protect(String(directory.c_str()));

      Compression compression;
      if (!password.IsEmpty() && compression.Decrypt(file_name, String(directory.c_str()), password))
      {
         for (const boost::filesystem::directory_entry &entry : boost::filesystem::directory_iterator(directory))
         {
            if (entry.path().extension() == L".7z")
               return String(entry.path().c_str());
         }
      }

      boost::system::error_code error;
      boost::filesystem::remove_all(directory, error);

      throw std::runtime_error("The backup could not be decrypted. Check the password, and that all parts of the backup are in the same directory.");
   }
}

// Copyright (c) 2026 Bastivan Consulting SAS.

#pragma once

#include "../Util/RemoteStorage.h"

namespace HM
{
   // Encrypts the backups and copies them to another server.
   class RemoteBackup
   {
   public:

      static bool GetIsEnabled();

      // Returns an empty string if the password can be used.
      static String CheckPassword(const String &password);

      // Encrypts the backup, sends it and removes the oldest copies.
      static bool Send(const String &backup_file, String &error_message);

      // Sends, lists and deletes a small file. The message tells what went wrong.
      static bool Test(String &message);

      // The key which the SFTP server presents, so that the administrator can approve it.
      // Throws std::runtime_error if the server can't be reached.
      static String GetHostKey();

      // Returns the name of the decrypted backup, in a new directory beside the encrypted one.
      // Throws std::runtime_error if the password is wrong.
      static String Decrypt(const String &file_name, const String &password);

   private:

      static RemoteStorage::Settings GetSettings_();
      static void RemoveOldCopies_(RemoteStorage &storage, const std::string &newest);
      static std::string GetPrefix_();
      static void SetStatus_(const String &status);
   };
}

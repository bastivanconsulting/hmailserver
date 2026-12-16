// Copyright (c) 2010 Martin Knafve / hMailServer.com.  
// http://www.hmailserver.com

#pragma once


namespace HM
{
   class Domain;
   class IMAPFolders;
   class IMAPFolder;
   class Messages;
   class Message;
   class BackupManager;

   class BackupExecuter
   {
   public:
      BackupExecuter();
      ~BackupExecuter(void);

      bool StartBackup(String &errorMessage);
      bool StartRestore(std::shared_ptr<Backup> pBackup, String &errorMessage);

      // The file which was created by StartBackup.
      String GetBackupFile() const {return backup_file_; }

   private:

      void LoadSettings_();

      bool BackupDomains_(XNode *pNode);
      bool BackupDataDirectory_(const String &sDataBackupDir);

      void RestoreDataDirectory_(std::shared_ptr<Backup> pBackup, XNode *pBackupNode);

      // Failing is not fatal, since the destination can be a disk without support for permissions.
      static void ProtectBackup_(const String &path);

      static void ReplaceDataDirectory_(const String &source, const String &data_directory);
      
      int backup_mode_;
      
      // Backup properties
      String destination_;
      String xmlfile_;
      String backup_file_;
   };
}
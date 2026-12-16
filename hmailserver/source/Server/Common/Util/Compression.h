// Copyright (c) 2010 Martin Knafve / hMailServer.com.  
// http://www.hmailserver.com

#pragma once

namespace HM
{
   class Compression
   {
   public:
      Compression();
      ~Compression(void);

      bool AddDirectory(const String &zipFile, const String &directoryToAdd);
      bool AddFile(const String &zipFile, const String &fileToAdd);

      bool Uncompress(const String &zipFile, const String &targetDirectory);
      bool Uncompress(const String &zipFile, const String &targetDirectory, const String &wildCard);

      // AES-256, which is also used for the names in the archive. The archive can be opened
      // with 7-Zip. One which is larger than 4 GB is divided into parts: .001, .002 and so on.
      bool Encrypt(const String &zipFile, const String &fileToAdd, const String &password);
      bool Decrypt(const String &zipFile, const String &targetDirectory, const String &password);

   private:
 
      bool LaunchCommand_(const String &commandLine);
      bool LaunchWithPassword_(const String &commandLine, const String &password);
      String GetExecutableFullPath_();
      String GetMultithreadingParameter_();

   };
}
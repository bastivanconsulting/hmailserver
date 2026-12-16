// Copyright (c) 2010 Martin Knafve / hMailServer.com.  
// http://www.hmailserver.com

#include "stdafx.h"

#include "Compression.h"
#include "ProcessLauncher.h"

#include <boost/filesystem.hpp>
#include <boost/thread/thread.hpp>

#ifdef _DEBUG
#define DEBUG_NEW new(_NORMAL_BLOCK, __FILE__, __LINE__)
#define new DEBUG_NEW
#endif

namespace HM
{

   Compression::Compression()
   {
      
   }

   Compression::~Compression(void)
   {

   }

   bool
   Compression::AddDirectory(const String &zipFile, const String &directoryToAdd)
   {
      // -r = recurse -t = type 7z -mmt = number of threads -mx1 = lowest compression
      String commandLine = Formatter::Format("\"{0}\" a \"{1}\" \"{2}\" -r -t7z {3} -mx1  -w\"{4}\"",
         GetExecutableFullPath_(), zipFile, directoryToAdd, GetMultithreadingParameter_(), IniFileSettings::Instance()->GetTempDirectory());

      return LaunchCommand_(commandLine);
   }

   bool
   Compression::AddFile(const String &zipFile, const String &fileToAdd)
   {
      // -t = type 7z -mmt = number of threads -mx1 = lowest compression
      String commandLine = Formatter::Format("\"{0}\" a \"{1}\" \"{2}\" -t7z {3} -mx1 -w\"{4}\"",
         GetExecutableFullPath_(), zipFile, fileToAdd, GetMultithreadingParameter_(), IniFileSettings::Instance()->GetTempDirectory());

      return LaunchCommand_(commandLine);
   }

   bool
   Compression::Uncompress(const String &zipFile, const String &targetDirectory)
   {
      return Uncompress(zipFile, targetDirectory, "*");
   }

   bool
   Compression::Uncompress(const String &zipFile, const String &targetDirectory, const String &wildCard)
   {
      // -o = output directory -mmt = number of threads -y = assume yes on all queries
      String commandLine = Formatter::Format("\"{0}\" x \"{1}\" \"{2}\" -o\"{3}\" {4} -y", 
         GetExecutableFullPath_(), zipFile, wildCard, targetDirectory, GetMultithreadingParameter_());

      return LaunchCommand_(commandLine);
   }

   bool 
   Compression::LaunchCommand_(const String &commandLine)
   {
      unsigned int exitCode = 0;
      ProcessLauncher processLauncher(commandLine);

      if (!processLauncher.Launch(exitCode))
         return false;

      if (exitCode != 0 && exitCode != 1)
         return false;

      return true;
   }

   bool
   Compression::Encrypt(const String &zipFile, const String &fileToAdd, const String &password)
   {
      const __int64 max_size = 4000LL * 1024 * 1024;

      boost::system::error_code error;
      uintmax_t size = boost::filesystem::file_size(fileToAdd.c_str(), error);
      if (error)
         return false;

      bool divide = size > (uintmax_t) max_size;

      // -mx0 = the backup is already compressed -mhe = encrypt the names -p = read the password -v = size of the parts
      String commandLine = Formatter::Format("\"{0}\" a \"{1}\" \"{2}\" -t7z {3} -mx0 -mhe=on -p{4}",
         GetExecutableFullPath_(), zipFile, fileToAdd, GetMultithreadingParameter_(), divide ? " -v4000m" : "");

      if (!LaunchWithPassword_(commandLine, password))
         return false;

      // Proves that the archive is complete, and can be opened with the password.
      commandLine = Formatter::Format("\"{0}\" t \"{1}\" {2}", GetExecutableFullPath_(), zipFile + (divide ? ".001" : ""), GetMultithreadingParameter_());

      return LaunchWithPassword_(commandLine, password);
   }

   bool
   Compression::Decrypt(const String &zipFile, const String &targetDirectory, const String &password)
   {
      String commandLine = Formatter::Format("\"{0}\" x \"{1}\" -o\"{2}\" {3} -y",
         GetExecutableFullPath_(), zipFile, targetDirectory, GetMultithreadingParameter_());

      return LaunchWithPassword_(commandLine, password);
   }

   bool
   Compression::LaunchWithPassword_(const String &commandLine, const String &password)
   {
      unsigned int exitCode = 0;
      ProcessLauncher processLauncher(commandLine);
      processLauncher.SetInput(AnsiString(password) + "\n");

      return processLauncher.Launch(exitCode) && exitCode == 0;
   }

   String
   Compression::GetMultithreadingParameter_()
   {
      // Backup and restore both run while the server is processing email, so 7za is given at most
      // half of the logical processors rather than all of them. This matters on restore too:
      // an archive written with several threads is split into blocks that 7za will otherwise
      // decode on every core at once.
      unsigned int processorCount = boost::thread::hardware_concurrency();
      unsigned int threadCount = processorCount / 2;

      if (threadCount < 2)
         return "-mmt=off";

      return Formatter::Format("-mmt={0}", threadCount);
   }

   String 
   Compression::GetExecutableFullPath_()
   {
      const String ZipExecutable = "7za.exe";

      String binDir = IniFileSettings::Instance()->GetBinDirectory();

      return FileUtilities::Combine(binDir, ZipExecutable);
   }
}
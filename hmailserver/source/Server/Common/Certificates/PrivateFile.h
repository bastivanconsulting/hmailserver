// Copyright (c) 2026 Bastivan Consulting SAS.

#pragma once

#include <string>

namespace HM
{
   // Files with private keys. Only administrators and the account of the service have access.
   // Errors are reported as std::runtime_error.
   class PrivateFile
   {
   public:

      // Creates the directory. The permissions are set on an existing directory as well, since
      // it may have been copied from a backup.
      static void EnsureDirectory(const String &path);

      // Gives an existing file or directory the same permissions.
      static void Protect(const String &path);

      // Replaces the file in one step, so that it's never incomplete.
      static void Write(const String &file_name, const std::string &content);

      // Returns an empty string if the file can't be read.
      static std::string Read(const String &file_name);
   };
}

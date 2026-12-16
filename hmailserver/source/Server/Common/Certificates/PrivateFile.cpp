// Copyright (c) 2026 Bastivan Consulting SAS.

#include "stdafx.h"

#include "PrivateFile.h"

#include <fstream>
#include <iterator>
#include <stdexcept>

#include <aclapi.h>
#include <sddl.h>

#ifdef _DEBUG
#define DEBUG_NEW new(_NORMAL_BLOCK, __FILE__, __LINE__)
#define new DEBUG_NEW
#endif

namespace HM
{
   namespace
   {
      void Fail(const String &text, const String &path)
      {
         int error = (int) GetLastError();

         String message;
         message.Format(_T("%s Path: %s, Error code: %d"), text.c_str(), path.c_str(), error);

         throw std::runtime_error(AnsiString(message).c_str());
      }

      // The service can be set up to run as another account than the local system.
      String GetCurrentAccount()
      {
         String result;
         HANDLE token = nullptr;

         if (!OpenProcessToken(GetCurrentProcess(), TOKEN_QUERY, &token))
            return result;

         BYTE buffer[sizeof(TOKEN_USER) + SECURITY_MAX_SID_SIZE];
         DWORD size = 0;

         if (GetTokenInformation(token, TokenUser, buffer, sizeof(buffer), &size))
         {
            LPWSTR text = nullptr;
            if (ConvertSidToStringSidW(((TOKEN_USER *) buffer)->User.Sid, &text))
            {
               result = text;
               LocalFree(text);
            }
         }

         CloseHandle(token);

         return result;
      }

      // The caller frees the result with LocalFree. Nothing is inherited from the directory
      // above, while the files in a directory inherit its permissions.
      PSECURITY_DESCRIPTOR CreatePermissions(const String &path, bool is_directory)
      {
         const String entry = is_directory ? _T("(A;OICI;FA;;;") : _T("(A;;FA;;;");

         String permissions = _T("D:P") + entry + _T("SY)") + entry + _T("BA)");

         String account = GetCurrentAccount();
         if (!account.IsEmpty())
            permissions += entry + account + _T(")");

         PSECURITY_DESCRIPTOR result = nullptr;
         if (!ConvertStringSecurityDescriptorToSecurityDescriptorW(permissions.c_str(), SDDL_REVISION_1, &result, nullptr))
            Fail("The permissions could not be created.", path);

         return result;
      }
   }

   void
   PrivateFile::EnsureDirectory(const String &path)
   {
      SECURITY_ATTRIBUTES attributes = {};
      attributes.nLength = sizeof(attributes);
      attributes.lpSecurityDescriptor = CreatePermissions(path, true);

      BOOL created = CreateDirectoryW(path.c_str(), &attributes);
      DWORD error = GetLastError();

      LocalFree(attributes.lpSecurityDescriptor);

      if (created)
         return;

      if (error != ERROR_ALREADY_EXISTS)
      {
         SetLastError(error);
         Fail("The directory could not be created.", path);
      }

      Protect(path);
   }

   void
   PrivateFile::Protect(const String &path)
   {
      DWORD file_attributes = GetFileAttributesW(path.c_str());
      if (file_attributes == INVALID_FILE_ATTRIBUTES)
         Fail("The permissions could not be changed.", path);

      PSECURITY_DESCRIPTOR descriptor = CreatePermissions(path, (file_attributes & FILE_ATTRIBUTE_DIRECTORY) != 0);

      BOOL present = FALSE;
      BOOL defaulted = FALSE;
      PACL list = nullptr;
      DWORD error = ERROR_INVALID_ACL;

      // Unlike SetFileSecurity, this also updates what the files in a directory inherit.
      if (GetSecurityDescriptorDacl(descriptor, &present, &list, &defaulted) && present)
      {
         error = SetNamedSecurityInfoW(const_cast<LPWSTR>(path.c_str()), SE_FILE_OBJECT,
            DACL_SECURITY_INFORMATION | PROTECTED_DACL_SECURITY_INFORMATION, nullptr, nullptr, list, nullptr);
      }

      LocalFree(descriptor);

      if (error != ERROR_SUCCESS)
      {
         SetLastError(error);
         Fail("The permissions could not be changed.", path);
      }
   }

   void
   PrivateFile::Write(const String &file_name, const std::string &content)
   {
      const String temporary_name = file_name + _T(".new");

      HANDLE file = CreateFileW(temporary_name.c_str(), GENERIC_WRITE, 0, nullptr, CREATE_ALWAYS, FILE_ATTRIBUTE_NORMAL, nullptr);
      if (file == INVALID_HANDLE_VALUE)
         Fail("The file could not be created.", temporary_name);

      DWORD written = 0;
      bool result = WriteFile(file, content.data(), (DWORD) content.size(), &written, nullptr) && written == content.size() && FlushFileBuffers(file);
      DWORD error = GetLastError();

      CloseHandle(file);

      if (!result)
      {
         DeleteFileW(temporary_name.c_str());
         SetLastError(error);
         Fail("The file could not be written.", temporary_name);
      }

      if (!MoveFileExW(temporary_name.c_str(), file_name.c_str(), MOVEFILE_REPLACE_EXISTING | MOVEFILE_WRITE_THROUGH))
         Fail("The file could not be replaced.", file_name);
   }

   std::string
   PrivateFile::Read(const String &file_name)
   {
      std::ifstream file(file_name.c_str(), std::ios::binary);

      return std::string(std::istreambuf_iterator<char>(file), std::istreambuf_iterator<char>());
   }
}

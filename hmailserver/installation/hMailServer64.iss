#define HMAILSERVERLIBS = GetEnv("hMailServerLibs")
#define OPENSSL_LIBS_PATH HMAILSERVERLIBS + "\openssl-3.5.10\out64\bin"
#define POSTGRESQL_LIBPQ_PATH HMAILSERVERLIBS + "\postgresql-15.20\Release\libpq"
#define MARIADB_LIBS_PATH HMAILSERVERLIBS + "\libmariadb-3.4.11\build64\libmariadb\RelWithDebInfo"
#define CURL_PATH HMAILSERVERLIBS + "\curl-8.24.0\out64"
#define SEVENZIP_PATH HMAILSERVERLIBS + "\7zip-26.05"

; The Visual C++ runtime shipped in Bin. The newest installed one is used, which is what
; Microsoft recommends. It must not be older than the v142 toolset that compiled
; hMailServer.exe. The build workflow passes it as /DVCREDIST_PATH, a local build sets the
; environment variable VCRedistPath instead. See build\Get-VCRedistPath.ps1.
#ifndef VCREDIST_PATH
  #define VCREDIST_PATH GetEnv("VCRedistPath")
#endif
#if VCREDIST_PATH == ""
  #error "VCREDIST_PATH is not set. Set the VCRedistPath environment variable to the output of 'Get-VCRedistPath -Newest', or pass /DVCREDIST_PATH to ISCC."
#endif

#include "section_setup.iss"
#include "section_setup_64.iss"
#include "section_custom_messages.iss"
#include "section_languages.iss"
#include "section_istool.iss"
#include "section_types.iss"
#include "section_components.iss"

#include "section_files_common.iss"

#include "section_files_64.iss"

#include "section_messages.iss"
#include "section_ini.iss"
#include "section_dirs.iss"
#include "section_run.iss"
#include "section_uninstallrun.iss"

#include "section_icons.iss"

#include "hMailServerInnoExtension.iss"


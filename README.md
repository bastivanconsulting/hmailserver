<p align="center">
  <img src="hmailserver/installation/logo.svg" alt="hMail V2 logo" width="140">
</p>

<h1 align="center">hMail V2</h1>

<p align="center">
  Open source email server for Windows, with SMTP, IMAP and POP3.<br>
  Developed by <a href="https://www.bastivan.consulting">Bastivan Consulting SAS</a>, based on <a href="https://www.hmailserver.com">hMailServer</a>.
</p>

<p align="center">
  <a href="hmailserver/installation/License.rtf"><img src="https://img.shields.io/badge/license-AGPLv3-blue" alt="License: AGPLv3"></a>
  <img src="https://img.shields.io/badge/Windows%20Server-2016%20to%202025-0549f5" alt="Windows Server 2016 to 2025">
  <img src="https://img.shields.io/badge/TLS-1.2%20%7C%201.3-00b8c4" alt="TLS 1.2 and 1.3">
</p>

> [!WARNING]
> hMail V2 is under test. It has been built and installed, but the regression tests have not passed on it yet, and Let's Encrypt has only been tested against a simulated authority. Do not use it in production, and back up your data before you upgrade an existing hMailServer.

## What is new

| Area | hMail V2 |
|---|---|
| **TLS** | TLS 1.2, TLS 1.3 or both. SSLv3, TLS 1.0 and TLS 1.1 can not be enabled. |
| **Rate limiting** | Limits of your choice for SMTP connections, messages and recipients, per IP address and per account. |
| **Outbound relays** | Any number of relays, with or without authentication. They are tried in order of priority, and the next one is used when one is not available. |
| **DKIM** | The server generates the key and shows the DNS record to publish. RSA and Ed25519 are supported. SHA-1 is not. |
| **Certificates** | Certificates from [Let's Encrypt](https://letsencrypt.org) in one click, renewed automatically without dropping connections. Self-signed certificates for tests and internal networks. |
| **Service addresses** | `postmaster`, `abuse`, `hostmaster`, `security` and `webmaster` are created for new domains, and delivered to one mailbox which can be read in Administrator and forwarded. |
| **Administrator** | New look with five main tabs, and a home page which leads to the most common tasks. Available in English, French and Swedish. |
| **Security check** | A page which compares the settings with what is recommended, and opens the page where each of them is changed. |
| **Security** | Cross-site scripting fixed in WebAdmin, and a safer session cookie. Saved administrator passwords are protected by Windows, and private keys can only be read by administrators and the service. |
| **Reliability** | Memory and handle leaks fixed in the server. |

<p align="center">
  <img src=".github/images/administrator-home.png" alt="The home page of hMail V2 Administrator, in French" width="49%">
  <img src=".github/images/administrator-service-addresses.png" alt="The service addresses of a domain, in French" width="49%">
</p>

It works with PostgreSQL, MySQL, MariaDB and Microsoft SQL Server. SQL Server Compact is included for small installations and tests, but Microsoft no longer maintains it.

### Certificates from Let's Encrypt

Open *Security*, *SSL certificates*, add a certificate and choose *Let's Encrypt*. The host names have to point to the server, and port 80 has to be open from Internet, both for the first request and for the renewals. The port can be shared with IIS. Another program which uses it has to be stopped while the certificate is requested.

### Service addresses

They are created when a domain is added in Administrator. For a domain which already exists, open its *Service addresses* tab and choose *Create the addresses*. Addresses which are already in use are not changed. WebAdmin does not create them.

## Requirements

- Windows Server 2016, 2019, 2022 or 2025, or Windows 10 version 1607 or later, 64-bit
- .NET Framework 4.8, which is included in Windows Server 2022 and 2025

## Upgrading from hMailServer

The Windows service, the COM API, the folders and the program files are still named hMailServer. This is on purpose: the installer upgrades an existing installation, and existing scripts keep working. Try it on a copy of your server first, since the database is upgraded and can not be downgraded.

Some things to know before upgrading:

- A server which supports nothing newer than TLS 1.1 gets its mail without encryption when *STARTTLS (Optional)* is used, and no mail at all when *STARTTLS (Required)* is used.
- The rate limits are on by default, with 500 messages per hour and account. Raise the limit if an account sends newsletters.

## Documentation

- [SMTP settings, outbound relays and rate limiting](hmailserver/documentation/book_configuration/reference_protocolsmtp.md)
- [SSL/TLS](hmailserver/documentation/book_configuration/reference_ssltls.md)
- [System requirements](hmailserver/documentation/book_installation/system_requirements.md)

## Contributing and security

Bug reports and pull requests are welcome in the [issues](https://github.com/bastivanconsulting/hmailserver/issues) of this repository. Do not report a security problem in a public issue. Write to contact@bastivan.com instead.

## Code signing policy

Free code signing provided by [SignPath.io](https://about.signpath.io), certificate by [SignPath Foundation](https://signpath.org). hMail V2 has not been accepted yet, so the installers are not signed for now. See the [code signing policy](CODE_SIGNING_POLICY.md), which also contains the privacy policy.

## License and credits

hMail V2 is licensed under the [GNU Affero General Public License, version 3](hmailserver/installation/License.rtf), as is hMailServer. If you let others use a modified version over a network, you have to offer them its source code.

- Original software: copyright (c) Martin Knafve / hMailServer.com
- Modifications since December 2026: copyright (c) 2026 Bastivan Consulting SAS

hMail V2 is not affiliated with or endorsed by the hMailServer project.

---

Building hMailServer
====================

Branches
--------

   * The master branch contains the latest development version of hMailServer. This version is typically not yet released for production usage. If you want to add new features to hMailServer, use this branch.
   
   * The x.y.z branches of the original project (for example 5.6.2) contain the code for the version with the same name. For example, branch 5.6.1 contains hMailServer version 5.6.1. These branches are typically only used for bugfixes or minor features.

Environment set up
---------------------

**Required software**

   * An installed version of hMailServer 5.7 (configured with a database)
   * Visual Studio 2026 Community edition with the v142 (VS2019) build tools
   * InnoSetup 6.2.2 (https://github.com/jrsoftware/issrc/releases/tag/is-6_2_2)
   * Perl 5 (https://strawberryperl.com/) - required by the OpenSSL and PostgreSQL library builds
   * CMake (https://cmake.org/download/) - unless Visual Studio's "C++ CMake tools for Windows" component is installed
   
**NOTE**

You should not be compiling hMailServer on a computer which already runs a production version of hMailServer. When compiling hMailServer, the compilation will stop any already running version of hMailServer, and will register the compiled version as the hMailServer version on the machine (configuring the Windows service). This means that if you are running a production version of hMailServer on the machine, this version will stop running if you compile hMailServer. If this happens, the easiest path is to reinstall the production version.

Installing Visual Studio
------------------------

hMailServer's C++ projects are built with the v142 platform toolset. Visual Studio 2026
provides it as an optional component, so it has to be selected during installation.

**Visual Studio 2026**

1. Download [Visual Studio 2026](https://visualstudio.microsoft.com/vs/) and launch the installation.
2. Select the following _Workloads_
  * .NET desktop development
  * Desktop development with C++
3. Select the following _Individual components_
  * MSVC v142 - VS 2019 C++ x64/x86 build tools
  * C++ v14.29 (16.11) ATL for v142 build tools (x86 & x64)

The build scripts locate the installed Visual Studio automatically and select the v142
compiler out of it.

3rd party libraries
-------------------

Some 3rd party libraries which hMailServer relies on are large and updated frequently. Rather than including these large libraries into the hMailServer git repository, they have to be downloaded and built, currently manually. When you build hMailServer, Visual Studio will use a system environment variable, named hMailServerLibs, to locate these libraries.

Create an environment variable named hMailServerLibs pointing at a folder where you will store hMailServer libraries, such as C:\Dev\hMailLibs.

Building OpenSSL
----------------
OpenSSL 3.5.x is built by the `libraries\build-openssl.ps1` script, which downloads the
requested version into %hMailServerLibs%\openssl-&lt;Version&gt; and builds it into an `out64`
install prefix (headers, import libs and `libcrypto-3-x64.dll` / `libssl-3-x64.dll`).

Prerequisites:
- The environment variable hMailServerLibs (see above).
- Perl (e.g. [Strawberry Perl](https://strawberryperl.com/)) on PATH - required by OpenSSL's Configure.
- Visual Studio 2026 with the x64 C++ build tools (the script locates vcvars64.bat automatically).

Run, from the repository root:

   <pre>
   powershell.exe -NoProfile -ExecutionPolicy Bypass -File libraries\build-openssl.ps1 -Version 3.5.x
   </pre>

Only OpenSSL 3.5.x is supported; the build recipe for 3.0.x and 4.x differs.

Building PostgreSQL
-------------------
hMailServer talks to PostgreSQL through libpq. libpq is built by the `libraries\build-pgsql.ps1`
script, which downloads the requested version into %hMailServerLibs%\postgresql-&lt;Version&gt;,
generates the `src\tools\msvc\config.pl` that links libpq against a previously built OpenSSL, and
builds `libpq.dll` / `libpq.lib` into `postgresql-&lt;Version&gt;\Release\libpq`.

Prerequisites:
- The environment variable hMailServerLibs (see above).
- A matching OpenSSL build (`openssl-&lt;Version&gt;\out64`) already present - build it first with the OpenSSL script above.
- Perl (e.g. [Strawberry Perl](https://strawberryperl.com/)) on PATH - required by PostgreSQL's build.pl.
- Visual Studio 2026 with the x64 C++ build tools.

Run, from the repository root:

   <pre>
   powershell.exe -NoProfile -ExecutionPolicy Bypass -File libraries\build-pgsql.ps1 -Version 15.20
   </pre>

The script auto-detects the OpenSSL version to link against from the hMailServer project; pass
`-OpenSSLVersion 3.5.x` to override it. Only PostgreSQL 15.x and 16.x are supported (17 removed
the `src\tools\msvc\build.pl` build system this relies on).

Building MariaDB Connector/C
----------------------------
hMailServer talks to MySQL and MariaDB through MariaDB Connector/C, and ships its
`libmariadb.dll` in the Bin directory. It is built by the `libraries\build-mariadb.ps1` script,
which downloads the requested version into %hMailServerLibs%\libmariadb-&lt;Version&gt;, configures it
with CMake against a previously built OpenSSL, and builds
`libmariadb.dll` into `libmariadb-&lt;Version&gt;\build64\libmariadb\RelWithDebInfo`. The authentication
plugins are compiled into the DLL, so no plugin files have to be shipped alongside it.

Prerequisites:
- The environment variable hMailServerLibs (see above).
- A matching OpenSSL build (`openssl-&lt;Version&gt;\out64`) already present - build it first with the OpenSSL script above.
- CMake - either on PATH, or Visual Studio's "C++ CMake tools for Windows" component. MariaDB Connector/C has no other build system.
- Visual Studio 2026 with the x64 C++ build tools.

Run, from the repository root:

   <pre>
   powershell.exe -NoProfile -ExecutionPolicy Bypass -File libraries\build-mariadb.ps1 -Version 3.4.11
   </pre>

The script auto-detects the OpenSSL version to link against from the hMailServer project; pass
`-OpenSSLVersion 3.5.x` to override it. Only MariaDB Connector/C 3.4.x is supported.

Building Boost
--------------
hMailServer links statically against a handful of compiled Boost libraries (thread, filesystem,
regex, chrono, atomic; Boost.System is header-only as of Boost 1.92). Boost is built by the
`libraries\build-boost.ps1` script, which
downloads the requested version into %hMailServerLibs%\boost_&lt;Version&gt; (e.g. `boost_1_92_0`),
bootstraps `b2`, and builds the static, multithreaded x64 libraries into `stage\lib`.

Prerequisites:
- The environment variable hMailServerLibs (see above).
- Visual Studio 2026 with the "MSVC v142 build tools" component (the
  script locates vcvars64.bat automatically and drives `b2` with the msvc-14.2 toolset, which is
  the toolset hMailServer itself is built with).

Run, from the repository root:

   <pre>
   powershell.exe -NoProfile -ExecutionPolicy Bypass -File libraries\build-boost.ps1 -Version 1.92.0
   </pre>

Pass `-Toolset &lt;name&gt;` to override the default `msvc-14.2`, or `-Jobs &lt;n&gt;` to change the
number of parallel compilations (defaults to the number of logical processors). Only Boost 1.x is
supported.

Fetching 7-Zip
--------------
The backup and restore feature launches the 7-Zip command line tool to compress and read
backup archives. It is a prebuilt binary rather than something hMailServer compiles, so the
`libraries\build-7zip.ps1` script downloads the "7-Zip Extra" package into
%hMailServerLibs%\7zip-&lt;Version&gt; (e.g. `7zip-26.05`) and keeps the x64 `7za.exe` and its
LGPL license text.

Prerequisites:
- The environment variable hMailServerLibs (see above).

Run, from the repository root:

   <pre>
   powershell.exe -NoProfile -ExecutionPolicy Bypass -File libraries\build-7zip.ps1 -Version 26.05
   </pre>

The package is a .7z, so the script also downloads `7zr.exe` from the same release and uses
it to unpack the archive.

Both downloads are checked against SHA-256 values pinned in the script, so only versions
listed there are accepted. To move to a newer 7-Zip, record its hashes in `$ArchiveHashes`
and `$BootstrapHashes` and update the `7zip-&lt;Version&gt;` folder name in `post-build.bat` and
`hMailServer64.iss`.

Building hMailServer
--------------------

Visual Studio must be started with _Run as Administrator_.

1. Download the source code from this Git repository.
2. Compile the solution hmailserver\source\Server\hMailServer\hMailServer.sln.
   This will build the hMailServer server-part (hMailServer.exe)
3. Compile the solution hmailserver\source\Tools\hMailServer Tools.sln.
   This will build hMailServer related tools, such as hMailServer Administrator and hMailServer DB Setup.
4. Compile hmailserver\installation\hMailServer64.iss (using InnoSetup)
   This will build the hMailServer installation program.

   The installer ships the Visual C++ runtime beside hMailServer.exe. Point the environment
   at the newest installed one first:

   ```
   . build\Get-VCRedistPath.ps1
   $env:VCRedistPath = Get-VCRedistPath -Newest
   ```

Running in Debug
----------------

If you want to run hMailServer in debug mode in Visual Studio, add the command argument /debug. You find this setting in the Project properties, under Configuration Properties -> Debugging.

Running tests
-------------

hMailServer source code contains a number of automated tests which excercises the basic functionality. When adding new features or fixing bugs, corresponding tests should be added. hMailServer tests are implemented using NUnit. To run them in Visual Studio, follow these steps:

NOTE: When running tests, your local hMailServer installation will be updated with test accounts. Existing domains and accounts are deleted. Each tests prepares the server configuration in different ways. In other words, do not run the automated tests in an environment where you need to preserve hMailServer data.

1. Make sure hMailServer.exe is built and can be run. The tests will launch the service.
2. Open the test solution, `\hmailserver\test\hMailServer Tests.sln`
3. In Visual Studio, select Test Explorer from the View-menu. 
4. Locate a test to run under "RegressionTests"
5. Right-click on a test or test category and select "Run".

You can also navigate to the source code for a test, right-click anywhere and select "Run Test(s)" to run it.

Releasing hMailServer
=====================

Without finding any serious issues:

1. Run all integration tests on supported versions of Windows and the different supported databases. 
2. Run all server stress tests
3. Run the page heap tests to check for memory issues, using the VM test runner: `--test "Windows 10 - Page heap: Regression tests"` and `--test "Windows 10 - Page heap: Volume tests"`
4. Run for at least 1 week in production
5. Wait for at least 500 downloads of the beta version

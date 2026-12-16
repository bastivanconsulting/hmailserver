<#
.SYNOPSIS
    Builds libcurl.dll, with libssh2 linked into it, for hMailServer.

.DESCRIPTION
    Used to copy backups to FTP(S), SFTP and S3 servers. libssh2 is built as a static library
    and ends up inside libcurl.dll. TLS and SSH both use the OpenSSL which hMailServer ships.
    Only the protocols hMailServer needs are compiled in.

    The result is %hMailServerLibs%\curl-<Version>\out64, with bin\libcurl.dll,
    lib\libcurl_imp.lib and include\curl.

    libssh2 is pinned to a commit rather than to a release: 1.11.1, the latest release, has
    ten known vulnerabilities (CVE-2025-15661, CVE-2026-7598, CVE-2026-55199, CVE-2026-55200,
    CVE-2026-58050, CVE-2026-58051 and CVE-2026-66032 to CVE-2026-66035). All of them are
    fixed in the pinned commit. Change to the next release as soon as there is one.

.EXAMPLE
    powershell.exe -NoProfile -ExecutionPolicy Bypass -File libraries\build-curl.ps1 -Version 8.24.0
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [ValidatePattern('^\d+\.\d+\.\d+$')]
    [string]$Version
)

$ErrorActionPreference = "Stop"

# SHA-256 of the curl archives, as published by GitHub for each release.
$CurlHashes = @{
    "8.24.0" = "879678355ABA249BFF88332D297DAE28C606DBD435720FAA52D166C2ABF15EF4"
}

$Libssh2Commit = "c21c2cba650e25e7b0c810927f66924feaebd09b"
$Libssh2Hash = "0ED0D5B2A3043D6FEEA9941DCE95445DC363F00D88160240C170DD40EB1E570D"

. (Join-Path -Path $PSScriptRoot -ChildPath "build-common.ps1")

$logPath = Join-Path -Path $PSScriptRoot -ChildPath "build-curl.log"
Start-BuildLog -LogPath $logPath -Title "curl $Version build log"

if (-not $CurlHashes.ContainsKey($Version))
{
    Throw "No pinned SHA-256 is recorded for curl $Version. Add it to `$CurlHashes in $PSCommandPath."
}

$libsPath = Resolve-HMailServerLibs
$curlDir = Join-Path -Path $libsPath -ChildPath "curl-$Version"
$curlOut = Join-Path -Path $curlDir -ChildPath "out64"
$sshDir = Join-Path -Path $libsPath -ChildPath "libssh2-$Libssh2Commit"
$sshOut = Join-Path -Path $sshDir -ChildPath "out64"

# The same OpenSSL as the rest of hMailServer.
$vcxproj = Join-Path -Path $PSScriptRoot -ChildPath "..\hmailserver\source\Server\hMailServer\hMailServer.vcxproj"
$match = Select-String -Path $vcxproj -Pattern 'openssl-(\d+\.\d+\.\d+)' | Select-Object -First 1
$openSslOut = Join-Path -Path $libsPath -ChildPath "openssl-$($match.Matches[0].Groups[1].Value)\out64"
if (!(Test-Path $openSslOut))
{
    Throw "OpenSSL was not found at $openSslOut. Build it first with build-openssl.ps1."
}

[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12

Get-SourceArchive -Url "https://github.com/curl/curl/releases/download/curl-$($Version -replace '\.', '_')/curl-$Version.tar.gz" `
    -SrcDir $curlDir -LibsPath $libsPath -Sha256 $CurlHashes[$Version]
Get-SourceArchive -Url "https://github.com/libssh2/libssh2/archive/$Libssh2Commit.tar.gz" `
    -SrcDir $sshDir -LibsPath $libsPath -Sha256 $Libssh2Hash

$vsInstall = Resolve-VcVars64
Import-VsEnvironment -VsInstall $vsInstall

# Prefer the CMake shipped with that Visual Studio: an older one may not know its generator.
$vsCMakeBin = Join-Path -Path $vsInstall.InstallPath -ChildPath "Common7\IDE\CommonExtensions\Microsoft\CMake\CMake\bin"
if (Test-Path (Join-Path -Path $vsCMakeBin -ChildPath "cmake.exe"))
{
    $env:PATH = "$vsCMakeBin;$env:PATH"
}

$generator = switch ($vsInstall.MajorVersion)
{
    { $_ -ge 18 } { "Visual Studio 18 2026"; break }
    17            { "Visual Studio 17 2022"; break }
    default       { "Visual Studio 16 2019" }
}

function Build-Project([string]$Name, [string]$Source, [string]$Output, [string[]]$Options)
{
    $buildDir = Join-Path -Path $Source -ChildPath "build64"
    $arguments = @("-S", $Source, "-B", $buildDir, "-G", $generator, "-A", "x64",
        "-DCMAKE_INSTALL_PREFIX=$Output", "-DOPENSSL_ROOT_DIR=$openSslOut") + $Options

    Invoke-BuildStep "Configuring $Name" { cmake @arguments }
    if ($LastExitCode -ne 0) { Throw "Configuring $Name failed with exit code $LastExitCode. See $logPath." }

    Invoke-BuildStep "Compiling $Name" { cmake --build $buildDir --config RelWithDebInfo --target install }
    if ($LastExitCode -ne 0) { Throw "Building $Name failed with exit code $LastExitCode. See $logPath." }
}

Build-Project "libssh2" $sshDir $sshOut @(
    "-DBUILD_SHARED_LIBS=OFF", "-DBUILD_STATIC_LIBS=ON", "-DCRYPTO_BACKEND=OpenSSL",
    "-DENABLE_ZLIB_COMPRESSION=OFF", "-DBUILD_EXAMPLES=OFF", "-DBUILD_TESTING=OFF")

Build-Project "libcurl" $curlDir $curlOut @(
    "-DBUILD_CURL_EXE=OFF", "-DBUILD_SHARED_LIBS=ON", "-DBUILD_STATIC_LIBS=OFF", "-DBUILD_TESTING=OFF",
    "-DBUILD_LIBCURL_DOCS=OFF", "-DBUILD_MISC_DOCS=OFF", "-DENABLE_CURL_MANUAL=OFF",
    "-DCURL_USE_OPENSSL=ON", "-DCURL_USE_LIBSSH2=ON", "-DCMAKE_PREFIX_PATH=$sshOut",
    "-DCURL_ZLIB=OFF", "-DCURL_BROTLI=OFF", "-DCURL_ZSTD=OFF", "-DUSE_NGHTTP2=OFF",
    "-DCURL_USE_LIBPSL=OFF", "-DUSE_LIBIDN2=OFF", "-DUSE_WIN32_IDN=ON", "-DENABLE_UNICODE=ON",
    "-DCURL_DISABLE_DICT=ON", "-DCURL_DISABLE_FILE=ON", "-DCURL_DISABLE_GOPHER=ON",
    "-DCURL_DISABLE_IMAP=ON", "-DCURL_DISABLE_LDAP=ON", "-DCURL_DISABLE_LDAPS=ON",
    "-DCURL_DISABLE_MQTT=ON", "-DCURL_DISABLE_POP3=ON", "-DCURL_DISABLE_RTSP=ON",
    "-DCURL_DISABLE_SMB=ON", "-DCURL_DISABLE_SMTP=ON", "-DCURL_DISABLE_TELNET=ON",
    "-DCURL_DISABLE_TFTP=ON", "-DCURL_DISABLE_WEBSOCKETS=ON", "-DCURL_DISABLE_IPFS=ON",
    "-DCURL_DISABLE_NTLM=ON", "-DCURL_DISABLE_NETRC=ON")

$dllPath = Join-Path -Path $curlOut -ChildPath "bin\libcurl.dll"
foreach ($item in @($dllPath, (Join-Path $curlOut "lib\libcurl_imp.lib"), (Join-Path $curlOut "include\curl\curl.h")))
{
    if (!(Test-Path $item)) { Throw "Build completed but expected output was missing: $item" }
}

# Both licenses have to be shipped with the DLL.
Copy-Item (Join-Path $curlDir "COPYING") (Join-Path $curlOut "curl.license.txt")
Copy-Item (Join-Path $sshDir "COPYING") (Join-Path $curlOut "libssh2.license.txt")

$dependents = & dumpbin /nologo /dependents $dllPath
if (($dependents | Select-String -SimpleMatch "libssl-3-x64.dll" -Quiet) -ne $true)
{
    Throw "$dllPath does not import libssl-3-x64.dll, so it was not built against $openSslOut."
}

Write-Log "curl $Version built successfully into $curlOut"

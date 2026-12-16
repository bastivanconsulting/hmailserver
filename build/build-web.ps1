<#
.SYNOPSIS
    Publishes the web interface, which the installer packs.

.DESCRIPTION
    Needs the .NET SDK 10 or later. The packages are restored in locked mode: the build fails if
    they are not the ones in packages.lock.json. The ASP.NET Core runtime is not included. It is
    installed separately on the server, so that Windows Update keeps it up to date.

.PARAMETER Version
    Four-part product version. 1.0.0.0 if it is left out.
#>
[CmdletBinding()]
param(
    [ValidatePattern('^\d+\.\d+\.\d+\.\d+$')]
    [string] $Version = '1.0.0.0'
)

$ErrorActionPreference = 'Stop'

$project = Join-Path (Get-Item $PSScriptRoot).Parent.FullName 'hmailserver\source\Web\hMailWeb'
$output = Join-Path $project 'bin\Release\net10.0\publish'

# Files of an earlier build would be packed as well.
if (Test-Path -LiteralPath $output) {
    Remove-Item -LiteralPath $output -Recurse -Force
}

& dotnet publish (Join-Path $project 'hMailWeb.csproj') -c Release -o $output --nologo -p:RestoreLockedMode=true `
    -p:FileVersion=$Version -p:InformationalVersion=$Version -p:IncludeSourceRevisionInInformationalVersion=false
if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed with exit code $LASTEXITCODE" }

if (-not (Test-Path -LiteralPath (Join-Path $output 'hMailWeb.exe'))) { throw "hMailWeb.exe was not published." }

[CmdletBinding()]
param(
    [string]$NsisCompiler,
    [string]$RelayAddress
)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
if (!$NsisCompiler) {
    $NsisCompiler = (Get-Command makensis.exe -ErrorAction SilentlyContinue).Source
    if (!$NsisCompiler) { $NsisCompiler = Join-Path $root 'build/nsis/nsis-3.13/makensis.exe' }
}
$NsisCompiler = (Get-Item -LiteralPath $NsisCompiler).FullName
$nsisLicense = Join-Path (Split-Path -Parent $NsisCompiler) 'COPYING'
if (!(Test-Path -LiteralPath $nsisLicense -PathType Leaf)) { throw 'NSIS license file COPYING is missing.' }

& (Join-Path $PSScriptRoot 'build.ps1') -RelayAddress $RelayAddress
$client = Get-Item -LiteralPath (Join-Path $root 'dist/RabbitDesk.exe')
$version = $client.VersionInfo.ProductVersion
if ($version -notmatch '^\d+\.\d+\.\d+$') { throw 'Invalid client version.' }
$name = "RabbitDesk-Setup-$version-x64.exe"
$setup = Join-Path $root "build/$name"
$script = Join-Path $root 'installer/RabbitDesk.nsi'
$installerIcon = Join-Path $root 'src/RabbitDesk.ico'
& $NsisCompiler /WX /INPUTCHARSET UTF8 "/DAPP_VERSION=$version" "/DAPP_EXE=$($client.FullName)" "/DSETUP_EXE=$setup" "/DNSIS_LICENSE=$nsisLicense" "/DAPP_ICON=$installerIcon" $script
if ($LASTEXITCODE -ne 0) { throw "NSIS build failed ($LASTEXITCODE)." }
$release = Join-Path $root "dist/$name"
Copy-Item -LiteralPath $setup -Destination $release -Force
$hash = (Get-FileHash -Algorithm SHA256 -LiteralPath $release).Hash.ToLowerInvariant()
[IO.File]::WriteAllText("$release.sha256", "$hash  $name`n", [Text.Encoding]::ASCII)
Write-Output "$release  SHA-256 $hash"

[CmdletBinding()]
param([string]$RelayAddress)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$framework = Split-Path -Parent $compiler
$buildDir = Join-Path $root 'build'
$distDir = Join-Path $root 'dist'
$null = New-Item -ItemType Directory -Force -Path $buildDir, $distDir
$exe = Join-Path $buildDir 'RabbitDesk.exe'
$sources = @(Get-ChildItem -File -LiteralPath (Join-Path $root 'src') -Filter '*.cs' | Sort-Object Name | ForEach-Object FullName)
$references = @('System.dll', 'System.Core.dll', 'System.Drawing.dll', 'System.Windows.Forms.dll', 'System.Security.dll') |
    ForEach-Object { '/reference:' + (Join-Path $framework $_) }
$manifest = Join-Path $root 'src/RabbitDesk.manifest'
$icon = Join-Path $root 'src/RabbitDesk.ico'
$resources = @()
if ($RelayAddress) {
    $parameter = $RelayAddress.Trim()
    if ($parameter -notmatch '^[a-zA-Z0-9.-]+:[1-9][0-9]{0,4}(#[0-9a-fA-F]{64})?$' -or
        [int]($parameter.Split(':')[1].Split('#')[0]) -gt 65535) { throw 'Invalid relay address. Use host:port with an optional #SHA256 pin.' }
    $relayConfig = Join-Path $buildDir 'relay-address.txt'
    [IO.File]::WriteAllText($relayConfig, $parameter, [Text.Encoding]::ASCII)
    $resources += "/resource:$relayConfig,RabbitDesk.DefaultRelay"
}
& $compiler /nologo /target:winexe /platform:x64 /optimize+ /unsafe+ /utf8output /codepage:65001 /warnaserror+ "/out:$exe" "/win32manifest:$manifest" "/win32icon:$icon" @resources @references @sources
if ($LASTEXITCODE -ne 0) { throw "C# build failed ($LASTEXITCODE)." }
$release = Join-Path $distDir 'RabbitDesk.exe'
Copy-Item -LiteralPath $exe -Destination $release -Force
$hash = (Get-FileHash -Algorithm SHA256 -LiteralPath $release).Hash.ToLowerInvariant()
[IO.File]::WriteAllText((Join-Path $distDir 'RabbitDesk.exe.sha256'), "$hash  RabbitDesk.exe`n", [Text.Encoding]::ASCII)
Write-Output "$release  SHA-256 $hash"

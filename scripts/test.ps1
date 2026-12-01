[CmdletBinding()]
param([switch]$Desktop, [switch]$Relay, [switch]$Layout, [switch]$Benchmark)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$framework = Split-Path -Parent $compiler
$buildDir = Join-Path $root 'build'
$null = New-Item -ItemType Directory -Force -Path $buildDir
$exe = Join-Path $buildDir 'RabbitDesk.Tests.exe'
$sources = @(Get-ChildItem -File -LiteralPath (Join-Path $root 'src') -Filter '*.cs' | Sort-Object Name | ForEach-Object FullName)
$test = Join-Path $root 'tests/Smoke.cs'
$benchmarkSource = Join-Path $root 'benchmarks/CodecBenchmark.cs'
$manifest = Join-Path $root 'src/RabbitDesk.manifest'
$icon = Join-Path $root 'src/RabbitDesk.ico'
$references = @('System.dll', 'System.Core.dll', 'System.Drawing.dll', 'System.Windows.Forms.dll', 'System.Security.dll') |
    ForEach-Object { '/reference:' + (Join-Path $framework $_) }
& $compiler /nologo /target:exe /main:RabbitDesk.Smoke /platform:x64 /optimize+ /unsafe+ /codepage:65001 /warnaserror+ "/out:$exe" "/win32manifest:$manifest" "/win32icon:$icon" @references @sources $test $benchmarkSource
if ($LASTEXITCODE -ne 0) { throw "Test build failed ($LASTEXITCODE)." }
if ($Benchmark) {
    & $exe --benchmark
    if ($LASTEXITCODE -ne 0) { throw "Benchmark failed ($LASTEXITCODE)." }
    return
}
$testArgs = @()
if ($Desktop) { $testArgs += '--desktop' }
if ($Layout) { $testArgs += '--layout' }
$relayProcess = $null
try {
    if ($Relay) {
        $openssl = (Get-Command openssl -ErrorAction SilentlyContinue).Source
        if (!$openssl) { $openssl = Join-Path $env:ProgramFiles 'Git/usr/bin/openssl.exe' }
        $python = (Get-Command python -ErrorAction Stop).Source
        $certificate = Join-Path $buildDir 'loopback-test.pem'
        $key = Join-Path $buildDir 'loopback-test.key'
        $der = Join-Path $buildDir 'loopback-test.der'
        & $openssl req -x509 -newkey rsa:2048 -nodes -days 1 -subj '/CN=localhost' -out $certificate -keyout $key 2> (Join-Path $buildDir 'openssl.log')
        if ($LASTEXITCODE -ne 0) { throw "OpenSSL failed to create the loopback test certificate." }
        & $openssl x509 -in $certificate -outform DER -out $der
        if ($LASTEXITCODE -ne 0) { throw "OpenSSL failed to export the loopback test certificate." }
        $pin = (Get-FileHash -Algorithm SHA256 -LiteralPath $der).Hash
        $relayLog = Join-Path $buildDir 'loopback-relay.log'
        $relayProcess = Start-Process -FilePath $python -WorkingDirectory $root -WindowStyle Hidden -PassThru -RedirectStandardError $relayLog -ArgumentList @(
            '-B', 'relay/relay.py', '--port', '0', '--cert', 'build/loopback-test.pem', '--key', 'build/loopback-test.key'
        )
        $relayPort = $null
        for ($i = 0; $i -lt 50; $i++) {
            $relayProcess.Refresh()
            if ($relayProcess.HasExited) { throw (Get-Content -Raw -LiteralPath $relayLog) }
            $startup = Get-Content -Raw -LiteralPath $relayLog
            if ($startup -match 'Relay listening on 127\.0\.0\.1:(\d+)') { $relayPort = $Matches[1]; break }
            Start-Sleep -Milliseconds 100
        }
        if (!$relayPort) { throw "Loopback relay startup timed out." }
        $testArgs += '--relay', "127.0.0.1:${relayPort}#$pin"
    }
    & $exe @testArgs
    if ($LASTEXITCODE -ne 0) { throw "Test run failed ($LASTEXITCODE)." }
}
finally {
    if ($relayProcess -and !$relayProcess.HasExited) { Stop-Process -InputObject $relayProcess }
    foreach ($testCredential in @($certificate, $key, $der)) {
        if ($testCredential -and (Test-Path -LiteralPath $testCredential)) { Remove-Item -LiteralPath $testCredential }
    }
}

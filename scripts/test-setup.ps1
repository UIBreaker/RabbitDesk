[CmdletBinding()]
param()
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$client = Get-Item -LiteralPath (Join-Path $root 'dist/RabbitDesk.exe')
$version = $client.VersionInfo.ProductVersion
$setup = Get-Item -LiteralPath (Join-Path $root "dist/RabbitDesk-Setup-$version-x64.exe")
$digest = (Get-FileHash -Algorithm SHA256 -LiteralPath $setup.FullName).Hash.ToLowerInvariant()
$publishedChecksum = (Get-Content -Raw -LiteralPath "$($setup.FullName).sha256").Trim()
if ($publishedChecksum -ne "$digest  $($setup.Name)") { throw 'Setup checksum mismatch.' }
$registration = 'HKCU:/Software/Microsoft/Windows/CurrentVersion/Uninstall/RabbitDesk'
$shortcut = Join-Path ([Environment]::GetFolderPath('Programs')) 'RabbitDesk.lnk'
if ((Get-Item -LiteralPath $registration -ErrorAction SilentlyContinue) -or (Test-Path -LiteralPath $shortcut)) {
    throw 'This account already has a RabbitDesk registration or shortcut. Run this test with a clean account.'
}
$target = Join-Path $root ('build/setup-test-' + [Guid]::NewGuid().ToString('N'))
$installed = Join-Path $target 'RabbitDesk.exe'
$uninstaller = Join-Path $target 'Uninstall.exe'
$shortcutCopy = "$target.lnk"
try {
    $installProcess = Start-Process -FilePath $setup.FullName -ArgumentList @('/S', "/D=$target") -WindowStyle Hidden -PassThru -Wait
    if ($installProcess.ExitCode -ne 0) { throw "Setup failed ($($installProcess.ExitCode))." }
    if (!(Test-Path -LiteralPath $uninstaller) -or !(Test-Path -LiteralPath $shortcut)) { throw 'Setup did not create uninstall and Start menu entries.' }
    $metadata = Get-ItemProperty -LiteralPath $registration
    if ($metadata.DisplayVersion -ne $version -or $metadata.InstallLocation -ne $target -or
        $metadata.UninstallString -ne ('"' + $uninstaller + '"')) { throw 'Invalid per-user uninstall registration.' }
    $installedHash = (Get-FileHash -Algorithm SHA256 -LiteralPath $installed).Hash
    if ($installedHash -ne (Get-FileHash -Algorithm SHA256 -LiteralPath $client.FullName).Hash) { throw 'Installed client hash mismatch.' }
    Copy-Item -LiteralPath $shortcut -Destination $shortcutCopy
    $shell = New-Object -ComObject WScript.Shell
    $linkTarget = $shell.CreateShortcut($shortcutCopy).TargetPath
    if ($linkTarget -ne $installed) { throw "Start menu target '$linkTarget' does not match '$installed'." }
    Write-Output "PASS installed EXE, version, Start menu shortcut and uninstall registration."
}
finally {
    if (Test-Path -LiteralPath $shortcutCopy) { Remove-Item -LiteralPath $shortcutCopy }
    if (Test-Path -LiteralPath $uninstaller) {
        $uninstallProcess = Start-Process -FilePath $uninstaller -ArgumentList '/S' -WindowStyle Hidden -PassThru -Wait
        if ($uninstallProcess.ExitCode -ne 0) { throw "Uninstall failed ($($uninstallProcess.ExitCode))." }
    }
    $remaining = @()
    for ($i = 0; $i -lt 30; $i++) {
        $remaining = @($target, $shortcut, $registration | Where-Object { Test-Path -LiteralPath $_ })
        if (!$remaining) { break }
        Start-Sleep -Milliseconds 100
    }
    if ($remaining) {
        throw "Setup test data still present after uninstall: $($remaining -join ', ')"
    }
}
Write-Output 'PASS removal of installed EXE, shortcut and per-user registration.'

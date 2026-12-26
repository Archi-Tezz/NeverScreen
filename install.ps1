$ErrorActionPreference = 'Stop'
$destination = Join-Path $env:LOCALAPPDATA 'Programs\NeverScreen'
$exe = Join-Path $destination 'NeverScreen.exe'
$source = Join-Path $PSScriptRoot 'NeverScreen.exe'
if (-not (Test-Path -LiteralPath $source)) { & (Join-Path $PSScriptRoot 'build.ps1') }
New-Item -ItemType Directory -Force -Path $destination | Out-Null
if ((Test-Path -LiteralPath $exe) -and (Get-Process NeverScreen -ErrorAction SilentlyContinue | Where-Object Path -eq $exe)) {
    if ((Get-FileHash $source).Hash -ne (Get-FileHash $exe).Hash) { throw 'Exit NeverScreen from the tray before updating.' }
} else { Copy-Item -LiteralPath $source -Destination $exe -Force }
$startup = [Environment]::GetFolderPath('Startup')
$legacyExe = Join-Path $env:LOCALAPPDATA 'Programs\LumaShot\LumaShot.exe'
$legacy = Get-Process -Name LumaShot -ErrorAction SilentlyContinue | Where-Object Path -eq $legacyExe
if ($legacy | Where-Object MainWindowHandle -ne 0) { throw 'Close open LumaShot editors and rerun setup.' }
$legacyKey = 'HKCU:\Software\LumaShot'
if ((Test-Path $legacyKey) -and -not (Test-Path 'HKCU:\Software\NeverScreen')) {
    Copy-Item -LiteralPath $legacyKey -Destination 'HKCU:\Software\NeverScreen'
}
$link = (New-Object -ComObject WScript.Shell).CreateShortcut((Join-Path $startup 'NeverScreen.lnk'))
$link.TargetPath = $exe
$link.WorkingDirectory = $destination
$link.Description = 'NeverScreen'
$link.Save()
if ($legacy) { $legacy | Stop-Process; $legacy | ForEach-Object { $_.WaitForExit(5000) | Out-Null } }
try {
    Start-Process -FilePath $exe -WindowStyle Hidden
    $ready = $null
    for ($i=0; $i -lt 30 -and -not $ready; $i++) {
        foreach ($mode in 'PrintScreen','Hook','Fallback','Tray') {
            try { $ready=[Threading.EventWaitHandle]::OpenExisting("Local\NeverScreen.Ready.$mode"); break } catch [Threading.WaitHandleCannotBeOpenedException] {}
        }
        if (-not $ready) { Start-Sleep -Milliseconds 100 }
    }
    if (-not $ready) { throw 'NeverScreen did not signal readiness.' }
    $ready.Dispose()
} catch {
    if ($legacy) { Start-Process -FilePath $legacyExe -WindowStyle Hidden }
    throw
}
$legacyLink = Join-Path $startup 'LumaShot.lnk'
if ((Test-Path -LiteralPath $legacyLink) -and ((New-Object -ComObject WScript.Shell).CreateShortcut($legacyLink).TargetPath -eq $legacyExe)) {
    Remove-Item -LiteralPath $legacyLink
}
Write-Output "Hotkey mode: $mode"
Write-Output $exe

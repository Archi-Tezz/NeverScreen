$ErrorActionPreference = 'Stop'
$compiler = Join-Path ([Runtime.InteropServices.RuntimeEnvironment]::GetRuntimeDirectory()) 'csc.exe'
Push-Location $PSScriptRoot
try {
    $metadata = Join-Path $env:windir 'System32\WinMetadata'
    if (-not [Environment]::Is64BitProcess -and [Environment]::Is64BitOperatingSystem) { $metadata = Join-Path $env:windir 'Sysnative\WinMetadata' }
    $refs = 'Media','Foundation','Graphics','Globalization','Storage' | ForEach-Object { "/reference:$metadata\Windows.$_.winmd" }
    & $compiler /nologo /target:winexe /win32icon:NeverScreen.ico /optimize+ /codepage:65001 /out:NeverScreen.exe $refs /reference:System.Runtime.dll /reference:System.Runtime.WindowsRuntime.dll /reference:System.Net.Http.dll /reference:System.Web.Extensions.dll /reference:System.Drawing.dll /reference:System.Windows.Forms.dll App.cs Editor.cs Imaging.cs ToolButton.cs FrameGrip.cs Translation.cs
    if ($LASTEXITCODE -ne 0) { throw 'Compilation failed.' }
} finally { Pop-Location }

$ErrorActionPreference = 'Stop'
$compiler = Join-Path ([Runtime.InteropServices.RuntimeEnvironment]::GetRuntimeDirectory()) 'csc.exe'
Push-Location $PSScriptRoot
try {
    & $compiler /nologo /target:winexe /win32icon:NeverScreen.ico /optimize+ /codepage:65001 /out:NeverScreen.exe /reference:System.Drawing.dll /reference:System.Windows.Forms.dll App.cs Editor.cs Imaging.cs ToolButton.cs FrameGrip.cs
    if ($LASTEXITCODE -ne 0) { throw 'Compilation failed.' }
} finally { Pop-Location }

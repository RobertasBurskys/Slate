$ErrorActionPreference='Stop'
Push-Location -LiteralPath $PSScriptRoot
try {
    $compiler=Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe'
    if (!(Test-Path -LiteralPath $compiler)) { throw 'Requires Windows with .NET Framework 4.8.' }
    New-Item -ItemType Directory -Force -Path bin | Out-Null
    & $compiler /nologo /noconfig /nostdlib+ /r:mscorlib.dll /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /codepage:65001 /optimize+ /platform:x86 /target:winexe /win32icon:Slate.ico /win32manifest:Slate.manifest /resource:Sample.txt,Apple /out:bin\Slate.exe *.cs
    if ($LASTEXITCODE -ne 0) { throw 'Slate build failed.' }
    Get-Item -LiteralPath bin\Slate.exe | Select-Object FullName,Length
} finally { Pop-Location }

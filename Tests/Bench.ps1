$ErrorActionPreference='Stop'
Push-Location -LiteralPath (Split-Path -Parent $PSScriptRoot)
try {
    $csc=Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe'
    New-Item -ItemType Directory -Force -Path bin\Tests | Out-Null
    & $csc /nologo /codepage:65001 /optimize+ /platform:x86 /target:exe /main:Slate.Desk /win32icon:Slate.ico /win32manifest:Slate.manifest /resource:Sample.txt,Apple /out:bin\Tests\Bench.exe *.cs Tests\Bench.cs
    if ($LASTEXITCODE -ne 0) { throw 'Compile failed' }
    & .\bin\Tests\Bench.exe
    if ($LASTEXITCODE -ne 0) { throw 'Benchmark failed' }
} finally { Pop-Location }

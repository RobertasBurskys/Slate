$ErrorActionPreference='Stop'
Push-Location -LiteralPath (Split-Path -Parent $PSScriptRoot)
try {
    $csc=Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe'
    New-Item -ItemType Directory -Force -Path bin\Tests | Out-Null
    & $csc /nologo /codepage:65001 /optimize+ /platform:x86 /target:exe /main:Slate.Smoke /win32icon:Slate.ico /win32manifest:Slate.manifest /resource:Sample.txt,Apple /out:bin\Tests\Test.exe *.cs Tests\Smoke.cs Tests\WatchTests.cs Tests\PriceWindowTests.cs
    if ($LASTEXITCODE -ne 0) { throw 'Compile failed' }
    & .\bin\Tests\Test.exe
    if ($LASTEXITCODE -ne 0) { throw 'Smoke tests failed' }
} finally { Pop-Location }

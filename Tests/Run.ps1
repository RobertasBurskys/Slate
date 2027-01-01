$ErrorActionPreference='Stop'
Push-Location -LiteralPath (Split-Path -Parent $PSScriptRoot)
try {
    $csc=Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe'
    New-Item -ItemType Directory -Force -Path bin\Tests | Out-Null
    function Invoke-SlateTest ([string]$Name, [string[]]$Sources) {
        & $csc /nologo /codepage:65001 /optimize+ /platform:x86 /target:exe "/out:bin\Tests\$Name.exe" @Sources
        if ($LASTEXITCODE -ne 0) { throw "$Name failed to compile" }
        & ".\bin\Tests\$Name.exe"
        if ($LASTEXITCODE -ne 0) { throw "$Name failed" }
    }
    Invoke-SlateTest Indicators @('Market.cs','Feed.cs','Studies.cs','Tests\StudiesTests.cs')
    Invoke-SlateTest Csv @('CsvBars.cs','Tests\CsvTest.cs')
    Invoke-SlateTest MarketData @('Feed.cs','Tests\Tester.cs')
    Invoke-SlateTest Yahoo @('/define:TEST_SOCKET','YahooLive.cs','Tests\YahooLiveTests.cs','Tests\MockYahooSocket.cs')
    Invoke-SlateTest Crypto @('/define:MOCK','Feed.cs','KrakenLive.cs','Tests\WSTest.cs')
    Invoke-SlateTest Quotes @('Market.cs','Feed.cs','Biquote.cs','Tests\Tests.cs')
    Invoke-SlateTest Socket @('Market.cs','Feed.cs','Biquote.cs','Tests\Wire.cs')
    if (Get-Command python -ErrorAction SilentlyContinue) {
        & python Tests\mock.py
        if ($LASTEXITCODE -ne 0) { throw 'HTTP fixture test failed' }
    }
    & .\Tests\Smoke.ps1
} finally { Pop-Location }

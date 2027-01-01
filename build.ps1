$ErrorActionPreference='Stop'
Push-Location -LiteralPath $PSScriptRoot
try {
    & .\build.cmd
    if ($LASTEXITCODE -ne 0) { throw 'Slate build failed.' }
    Get-Item -LiteralPath bin\Slate.exe | Select-Object FullName,Length
} finally { Pop-Location }

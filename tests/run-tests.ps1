# Compile and run the headless unit tests (no UI required; CI-safe).
$ErrorActionPreference = 'Stop'

$root = Split-Path -Parent $MyInvocation.MyCommand.Path
Push-Location $root
try {
    dotnet build TuckDock.Tests.csproj -c Release -v minimal
    if ($LASTEXITCODE -ne 0) {
        throw "test build failed with exit code $LASTEXITCODE"
    }

    $exe = Join-Path $root 'bin\TuckDock.Tests.exe'
    if (-not (Test-Path $exe)) {
        throw "test runner not found at $exe"
    }

    & $exe
    if ($LASTEXITCODE -ne 0) {
        throw "tests failed with exit code $LASTEXITCODE"
    }

    Write-Output 'TESTS OK'
}
finally {
    Pop-Location
}

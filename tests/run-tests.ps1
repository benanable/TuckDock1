# Compile and run the headless unit tests (no UI required; CI-safe).
$ErrorActionPreference = 'Stop'

$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$proj = Split-Path -Parent $root
$csc = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$exe = Join-Path $root 'TestRunner.exe'

& $csc /nologo /platform:x64 /target:exe /codepage:65001 "/out:$exe" `
    (Join-Path $proj 'src\Models\DockItem.cs') `
    (Join-Path $proj 'src\Services\DockConfigService.cs') `
    (Join-Path $root 'TestRunner.cs')
if ($LASTEXITCODE -ne 0) {
    throw "test compile failed with exit code $LASTEXITCODE"
}

& $exe
if ($LASTEXITCODE -ne 0) {
    throw "tests failed with exit code $LASTEXITCODE"
}
Write-Output 'TESTS OK'

# TuckDock build script: compiles the WPF app with the .NET SDK.
# Target framework is net48, so the produced exe runs on any Windows 10/11
# machine with the built-in .NET Framework 4.8 — nothing to install.
$ErrorActionPreference = 'Stop'

$root = Split-Path -Parent $MyInvocation.MyCommand.Path
Push-Location $root
try {
    $output = if ($env:TUCKDOCK_OUTPUT) { $env:TUCKDOCK_OUTPUT } else { Join-Path $root 'bin' }
    dotnet build TuckDock.csproj -c Release -v minimal -o $output
    if ($LASTEXITCODE -ne 0) {
        throw "dotnet build failed with exit code $LASTEXITCODE"
    }

    dotnet build updater\TuckDock.Updater.csproj -c Release -v minimal -o $output
    if ($LASTEXITCODE -ne 0) { throw "updater build failed with exit code $LASTEXITCODE" }
    $exe = Join-Path $output 'TuckDock.exe'
    if (-not (Test-Path $exe)) {
        throw "build succeeded but TuckDock.exe was not found at $exe"
    }

    $size = (Get-Item $exe).Length
    if ($size -le 0) {
        throw "TuckDock.exe is empty"
    }

    Write-Output "BUILD OK: $exe ($size bytes)"
}
finally {
    Pop-Location
}

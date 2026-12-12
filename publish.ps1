# TuckDock publish script: builds a portable release folder and a zip.
# Output: dist\TuckDock-<version>\ and dist\TuckDock-<version>.zip
# The Inno Setup installer (installer.iss) needs Inno Setup 6 installed and is
# built separately; this script only produces the portable package.
# NOTE: keep this file pure ASCII (PowerShell 5.1 reads BOM-less scripts as ANSI).
$ErrorActionPreference = 'Stop'

$root = Split-Path -Parent $MyInvocation.MyCommand.Path
Push-Location $root
try {
    $exe = Join-Path $root 'bin\TuckDock.exe'
    if (-not (Test-Path $exe)) {
        throw "TuckDock.exe not found; run build.ps1 first"
    }

    $version = (Get-Item $exe).VersionInfo.FileVersion
    if ([string]::IsNullOrWhiteSpace($version)) {
        $version = '0.1.0'
    }

    $dist = Join-Path $root 'dist'
    $target = Join-Path $dist ("TuckDock-" + $version)
    if (Test-Path $target) {
        Remove-Item $target -Recurse -Force
    }
    New-Item -ItemType Directory -Path $target -Force | Out-Null

    Copy-Item $exe $target
    Copy-Item (Join-Path $root 'README.md') $target -ErrorAction SilentlyContinue
    Copy-Item (Join-Path $root 'LICENSE') $target -ErrorAction SilentlyContinue

    $readme = @"
TuckDock $version - portable build

1. Run TuckDock.exe.
2. The dock appears at the bottom of the screen.
3. Tray icon menu: show/hide dock, auto-hide, desktop icons, settings, exit.
4. Settings -> General -> "Start with Windows" is OFF by default; turn it on yourself
   if you want auto-start. Turning it off removes the startup entry.
5. Exit from the tray menu. Desktop icons are restored automatically.

Uninstall (portable): delete this folder, then remove the startup entry from
Settings if you enabled it. Configuration lives in %APPDATA%\TuckDock (or .\data).
"@
    Set-Content -Path (Join-Path $target 'READ-ME.txt') -Value $readme -Encoding UTF8

    $zip = Join-Path $dist ("TuckDock-" + $version + '.zip')
    if (Test-Path $zip) {
        Remove-Item $zip -Force
    }
    Compress-Archive -Path $target -DestinationPath $zip -Force

    $size = (Get-Item $zip).Length
    Write-Output "DIST OK: $target"
    Write-Output "ZIP  OK: $zip ($size bytes)"
}
finally {
    Pop-Location
}

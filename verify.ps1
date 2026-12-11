# Verify: launch TuckDock, ask it to render only its own window to PNG, then exit.
# The window is rendered in-process; the screen is never captured, so no desktop
# or browser content can leak into the image.
$ErrorActionPreference = 'Stop'

$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$exe = Join-Path $root 'bin\TuckDock.exe'
$shot = Join-Path $root 'docs\dock-window.png'

if (-not (Test-Path $exe)) {
    throw "TuckDock.exe not found at $exe. Run build.ps1 first."
}

$p = Start-Process $exe -ArgumentList '--screenshot', $shot -PassThru
if (-not $p.WaitForExit(30000)) {
    $p.Kill()
    throw 'TuckDock did not exit after rendering the screenshot'
}

if ($p.ExitCode -ne 0) {
    throw "TuckDock exited with code $($p.ExitCode)"
}

if (-not (Test-Path $shot)) {
    throw "screenshot was not produced: $shot"
}

Write-Output "SHOT SAVED: $shot ($((Get-Item $shot).Length) bytes)"
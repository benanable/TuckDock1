# Verify: launch TuckDock, ask it to render only its own window to PNG, then exit.
# The window is rendered in-process; the screen is never captured, so no desktop
# or browser content can leak into the image.
$ErrorActionPreference = 'Stop'

$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$output = if ($env:TUCKDOCK_OUTPUT) { $env:TUCKDOCK_OUTPUT } else { Join-Path $root 'bin' }
$exe = Join-Path $output 'TuckDock.exe'
$shot = Join-Path $root 'docs\dock-window.png'

if (-not (Test-Path $exe)) {
    throw "TuckDock.exe not found at $exe. Run build.ps1 first."
}

# A console-subsystem application can open Windows Terminal even if it hides
# the legacy console handle. Require IMAGE_SUBSYSTEM_WINDOWS_GUI.
$binary = [IO.File]::ReadAllBytes($exe)
$header = [BitConverter]::ToInt32($binary, 0x3c)
$subsystem = [BitConverter]::ToUInt16($binary, $header + 24 + 68)
if ($subsystem -ne 2) { throw "Expected Windows GUI subsystem 2, found $subsystem" }
Write-Output 'GUI OK: Windows GUI subsystem 2'

$start = [DateTime]::UtcNow
$p = Start-Process $exe -ArgumentList '--screenshot', ('"' + $shot + '"') -PassThru -WindowStyle Hidden
if (-not $p.WaitForExit(30000)) {
    $p.Kill()
    throw 'TuckDock did not exit after rendering the screenshot'
}

if ($p.ExitCode -ne 0) {
    throw "TuckDock exited with code $($p.ExitCode)"
}

if (-not (Test-Path $shot) -or (Get-Item $shot).LastWriteTimeUtc -lt $start) {
    throw "screenshot was not produced: $shot"
}

foreach ($path in @($shot, [IO.Path]::ChangeExtension($shot,'status.png'), [IO.Path]::ChangeExtension($shot,'settings.png'),
    [IO.Path]::ChangeExtension($shot,'animation.png'), [IO.Path]::ChangeExtension($shot,'apps.png'),
    [IO.Path]::ChangeExtension($shot,'desktop.png'))) {
    $image = Get-Item -LiteralPath $path
    if ($image.LastWriteTimeUtc -lt $start -or $image.Length -eq 0) { throw "Invalid preview $path" }
    Write-Output "SHOT SAVED: $path ($($image.Length) bytes)"
}

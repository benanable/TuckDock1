# Verify: launch TuckDock, ask it to render only its own window to PNG, then exit.
# This never captures the screen or the desktop, so there is no privacy leakage.
$ErrorActionPreference = 'Stop'

$exe = 'D:\deepseek_harness\desktop\tuckdock\bin\TuckDock.exe'
$shot = 'D:\deepseek_harness\desktop\tuckdock\docs\dock-window.png'

$p = Start-Process $exe -ArgumentList '--screenshot', $shot -PassThru
if (-not $p.WaitForExit(30000)) {
    $p.Kill()
    throw 'TuckDock did not exit after rendering the screenshot'
}
if (-not (Test-Path $shot)) {
    throw "screenshot was not produced: $shot"
}
Write-Output "SHOT SAVED: $shot ($((Get-Item $shot).Length) bytes)"

# Verify: launch TuckDock, wait, screenshot the whole screen, close it.
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Windows.Forms
Add-Type -AssemblyName System.Drawing

$exe = 'D:\deepseek_harness\desktop\tuckdock\bin\TuckDock.exe'
$shot = 'D:\deepseek_harness\desktop\tuckdock\docs\verify-dock.png'
$docs = Split-Path -Parent $shot
New-Item -ItemType Directory -Path $docs -Force | Out-Null

$p = Start-Process $exe -PassThru
Start-Sleep -Seconds 6

$bmp = New-Object System.Drawing.Bitmap(2560, 1440)
$g = [System.Drawing.Graphics]::FromImage($bmp)
$g.CopyFromScreen(0, 0, 0, 0, (New-Object System.Drawing.Size(2560, 1440)))
$bmp.Save($shot, [System.Drawing.Imaging.ImageFormat]::Png)
$g.Dispose()
$bmp.Dispose()
Write-Output "SHOT SAVED: $shot"

if (-not $p.HasExited) { $p.Kill() }
Write-Output "closed"

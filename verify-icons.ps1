# c3 桌面图标隐藏/恢复 —— 验收取证脚本
#
# 重要：请在「资源管理器里双击这个脚本」或在普通 PowerShell 窗口里运行。
#       不要通过 AI 会话 / 受限沙箱启动，否则子进程会被降为 Low 完整性，
#       系统会静默阻止它对 explorer 的窗口操作（表现为“调用成功但图标没变”）。
#
# 流程：
#   1. 记录当前壁纸 → 换成程序生成的纯色底图（避免截图出现隐私内容）
#   2. 显示桌面（Win+D）
#   3. 启动 TuckDock --icons hide --hold 6（隐藏 6 秒后自动恢复）
#   4. 隐藏期间截一张、恢复后再截一张 → docs\desktop-hidden.png / desktop-restored.png
#   5. 换回原壁纸
#
# 产物：docs\desktop-hidden.png、docs\desktop-restored.png + 控制台结论

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Windows.Forms
Add-Type -AssemblyName System.Drawing

Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
public class Desk {
    [DllImport("user32.dll", CharSet=CharSet.Unicode)]
    public static extern bool SystemParametersInfo(uint action, uint param, string vparam, uint winIni);
    [DllImport("user32.dll")] public static extern void keybd_event(byte bVk, byte bScan, uint flags, UIntPtr extra);
    [DllImport("user32.dll", CharSet=CharSet.Unicode)] public static extern IntPtr FindWindow(string c, IntPtr w);
    [DllImport("user32.dll", CharSet=CharSet.Unicode)] public static extern IntPtr FindWindowEx(IntPtr p, IntPtr a, string c, IntPtr w);
    [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
}
'@

$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$exe = Join-Path $root 'bin\TuckDock.exe'
$docs = Join-Path $root 'docs'
$hiddenShot = Join-Path $docs 'desktop-hidden.png'
$restoredShot = Join-Path $docs 'desktop-restored.png'
$testWallpaper = Join-Path $env:TEMP 'tuckdock-test-wallpaper.png'

if (-not (Test-Path $exe)) { throw "找不到 $exe，请先运行 build.ps1" }
if (-not (Test-Path $docs)) { New-Item -ItemType Directory -Path $docs | Out-Null }

# ---- 1) 记录原壁纸 ----
$wallpaperKey = 'HKCU:\Control Panel\Desktop'
$originalWallpaper = (Get-ItemProperty -Path $wallpaperKey -Name Wallpaper -ErrorAction SilentlyContinue).Wallpaper
Write-Output "原壁纸：$originalWallpaper"

# ---- 2) 生成纯色测试壁纸（不含任何隐私内容）----
$screen = [System.Windows.Forms.Screen]::PrimaryScreen.Bounds
$bmp = New-Object System.Drawing.Bitmap($screen.Width, $screen.Height)
$g = [System.Drawing.Graphics]::FromImage($bmp)
$g.Clear([System.Drawing.Color]::FromArgb(24, 26, 32))
$font = New-Object System.Drawing.Font('Segoe UI', 28, [System.Drawing.FontStyle]::Bold)
$brush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(90, 200, 210))
$g.DrawString('TUCKDOCK c3 TEST DESKTOP', $font, $brush, 80, 80)
$g.Dispose()
$bmp.Save($testWallpaper, [System.Drawing.Imaging.ImageFormat]::Png)
$bmp.Dispose()

# ---- 3) 换壁纸并显示桌面 ----
[Desk]::SystemParametersInfo(0x0014, 0, $testWallpaper, 0x01 -bor 0x02) | Out-Null
Start-Sleep -Milliseconds 800
[Desk]::keybd_event(0x5B, 0, 0, [UIntPtr]::Zero)   # LWin down
[Desk]::keybd_event(0x44, 0, 0, [UIntPtr]::Zero)   # D
[Desk]::keybd_event(0x44, 0, 2, [UIntPtr]::Zero)   # D up
[Desk]::keybd_event(0x5B, 0, 2, [UIntPtr]::Zero)   # LWin up
Start-Sleep -Milliseconds 900

function Save-Screenshot([string]$path) {
    $b = [System.Windows.Forms.Screen]::PrimaryScreen.Bounds
    $img = New-Object System.Drawing.Bitmap($b.Width, $b.Height)
    $gr = [System.Drawing.Graphics]::FromImage($img)
    $gr.CopyFromScreen($b.X, $b.Y, 0, 0, $img.Size)
    $gr.Dispose()
    $img.Save($path, [System.Drawing.Imaging.ImageFormat]::Png)
    $img.Dispose()
}

try {
    # ---- 4) 隐藏 6 秒后自动恢复 ----
    $p = Start-Process $exe -ArgumentList '--icons', 'hide', '--hold', '6' -PassThru `
        -RedirectStandardOutput (Join-Path $env:TEMP 'tuckdock-hide-out.txt') `
        -RedirectStandardError (Join-Path $env:TEMP 'tuckdock-hide-err.txt')

    Start-Sleep -Milliseconds 2000
    Save-Screenshot $hiddenShot
    $stateDuringHide = & $exe --icons state 2>&1

    if (-not $p.WaitForExit(30000)) { $p.Kill(); throw '隐藏进程 30 秒未退出' }
    Start-Sleep -Milliseconds 1200
    Save-Screenshot $restoredShot
    $stateAfterRestore = & $exe --icons state 2>&1

    Write-Output ''
    Write-Output "隐藏期间状态：$stateDuringHide（期望 hidden；如果是 visible，说明进程被降权，见文件头说明）"
    Write-Output "恢复后状态　：$stateAfterRestore（期望 visible）"
    Write-Output "截图：$hiddenShot"
    Write-Output "截图：$restoredShot"
    Write-Output ''
    Write-Output '请打开两张截图人工确认：第一张桌面无图标、只剩纯色底图；第二张图标已回来。'
}
finally {
    # ---- 5) 无条件换回原壁纸 ----
    if ($originalWallpaper -and (Test-Path $originalWallpaper)) {
        [Desk]::SystemParametersInfo(0x0014, 0, $originalWallpaper, 0x01 -bor 0x02) | Out-Null
        Write-Output "已恢复原壁纸：$originalWallpaper"
    } else {
        Write-Output "未记录到原壁纸，请自行在 设置 → 个性化 里恢复"
    }
    if (Test-Path $testWallpaper) { Remove-Item $testWallpaper -Force -ErrorAction SilentlyContinue }
}

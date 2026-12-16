# Interactive desktop required. Exercise the actual WPF controls in a temporary profile.
param([Parameter(Mandatory=$true)][string]$Exe)
$ErrorActionPreference = 'Stop'
if (Get-Process -Name TuckDock -ErrorAction SilentlyContinue) { throw 'Exit TuckDock before this probe.' }
Add-Type -AssemblyName PresentationFramework
Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
public static class AreaProbe {
    [StructLayout(LayoutKind.Sequential)]
    public struct Rect {
        public int Left,Top,Right,Bottom;
        public override string ToString(){return string.Join(",", Left, Top, Right, Bottom);}
    }
    [DllImport("user32.dll")] static extern bool SystemParametersInfo(int a, int b, out Rect c, int d);
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out Rect r);
    [DllImport("user32.dll")] static extern IntPtr FindWindow(string cls, string title);
    [DllImport("user32.dll")] public static extern int GetSystemMetrics(int id);
    public static Rect Read() {
        Rect r;
        if (!SystemParametersInfo(48,0,out r,0)) throw new Exception("SPI_GETWORKAREA failed");
        return r;
    }
    public static Rect Tray() {
        Rect r;
        if (!GetWindowRect(FindWindow("Shell_TrayWnd",null),out r)) throw new Exception("Taskbar not found");
        return r;
    }
}
'@
$null = [Reflection.Assembly]::LoadFrom((Resolve-Path $Exe))
$dir = Join-Path ([IO.Path]::GetTempPath()) ("TuckDock-visibility-" + [guid]::NewGuid().ToString('N'))
[void][IO.Directory]::CreateDirectory($dir)
$app = [Windows.Application]::new()
$app.ShutdownMode = 'OnExplicitShutdown'
$flags = [Reflection.BindingFlags]'NonPublic,Instance'
function New-ProbeDock {
    $window = [TuckDock.Views.DockWindow]::new($dir)
    $window.Opacity = 0
    $window.Settings = [TuckDock.Services.AppSettings]::new($dir)
    $window.Settings.Load()
    $window.Settings.Status = $false
    $window.Settings.ShowDesktopToggle = $true
    $window.Settings.ShowTaskbarToggle = $true
    $window.Show()
    $window.RenderDock()
    return $window
}
function Invoke-DockButton([string]$name) {
    $panel = $dock.GetType().GetField('_panel',$flags).GetValue($dock)
    $button = $panel.Children | Where-Object Name -eq $name
    if (!$button) { throw "No button $name" }
    $click = [Windows.Input.MouseButtonEventArgs]::new([Windows.Input.Mouse]::PrimaryDevice,0,[Windows.Input.MouseButton]::Left)
    $click.RoutedEvent = [Windows.UIElement]::MouseLeftButtonUpEvent
    $button.RaiseEvent($click)
}
function Confirm-Visibility([bool]$expected) {
    $taskbar=$icons=$true
    if (![TuckDock.Services.TaskbarService]::TryGetVisible([ref]$taskbar) -or
        ![TuckDock.Services.DesktopIconService]::TryGetVisible([ref]$icons) -or
        $taskbar -ne $expected -or $icons -ne $expected) { throw "Unexpected visibility tray=$taskbar icons=$icons" }
    Write-Output "PASS visible=$expected"
}
$before = [AreaProbe]::Read()
$height = [AreaProbe]::GetSystemMetrics(1)
$tray = [AreaProbe]::Tray()
Write-Output "before=$before tray=$tray height=$height"
try {
    Confirm-Visibility $true
    $dock = New-ProbeDock
    Invoke-DockButton 'DesktopToggle'
    Invoke-DockButton 'TaskbarToggle'
    Confirm-Visibility $false
    for ($i = 0; $i -lt 3; $i++) {
        Start-Sleep -Seconds 2
        $dock.Taskbar.SyncToDesired()
        $dock.Icons.SyncToDesired()
        Confirm-Visibility $false
    }
    $during = [AreaProbe]::Read()
    Write-Output "during=$during"
    # Simulate the next startup after a crash using the flags just written.
    $pause = [TuckDock.Services.VisibilityController].GetMethod('PauseAfterCrash',[Reflection.BindingFlags]'Static,NonPublic')
    if (!$pause.Invoke($null,@($dir.PSObject.BaseObject,$null))) { throw 'Missing recovery guard' }
    [TuckDock.Services.IconVisibilityController]::RecoverStaleState($dir)
    [TuckDock.Services.TaskbarVisibilityController]::RecoverStaleState($dir)
    Confirm-Visibility $true
    if ([IO.Directory]::GetFiles($dir,'*.flag').Length) { throw 'Recovery markers still present' }
    Write-Output 'PASS startup recovery with simulated interrupted session'
    $dock.Icons.RestoreOnExit()
    $dock.Taskbar.RestoreOnExit()
    $dock.Close()
    Confirm-Visibility $true
    $dock = New-ProbeDock
    if (!$dock.Settings.HideDesktop -or !$dock.Settings.HideTaskbar) { throw 'Missing preferences' }
    $dock.GetType().GetMethod('ApplyVisibility',$flags).Invoke($dock,@())
    Confirm-Visibility $false
    Invoke-DockButton 'TaskbarToggle'
    if (!$dock.Taskbar.DesiredVisible -or $dock.Icons.DesiredVisible) { throw 'Independent visibility failed' }
    Write-Output 'PASS taskbar restored independently'
    Invoke-DockButton 'TaskbarToggle'
    $editor = [TuckDock.Views.SettingsWindow]::new($dock.Settings,$dock,[Action]{})
    $editor.ShowActivated = $false
    $editor.Opacity = 0
    $editor.Show()
    $lock = [IO.File]::Open($dock.Settings.FilePath,'Open','Read','Read')
    try {
        $dock.Restore()
        Confirm-Visibility $true
        $notice = $editor.GetType().GetField('_notice',$flags).GetValue($editor)
        if (!$notice.IsVisible) { throw 'Expected save warning' }
        Write-Output 'PASS restore before saving while preferences are locked'
    } finally { $lock.Dispose() }
    $notice.Child.Children[0].RaiseEvent([Windows.RoutedEventArgs]::new([Windows.Controls.Primitives.ButtonBase]::ClickEvent))
    $editor.Close()
    $saved = [TuckDock.Services.AppSettings]::new($dir)
    $saved.Load()
    if ($saved.HideDesktop -or $saved.HideTaskbar) { throw 'Restore did not reset preferences' }
    Write-Output 'PASS reload and restore'
} finally {
    if ($dock) {
        $dock.Icons.RestoreOnExit()
        $dock.Taskbar.RestoreOnExit()
        $dock.Close()
    }
    $app.Shutdown()
    $after = [AreaProbe]::Read()
    Write-Output "after=$after"
    if ($after.ToString() -ne $before.ToString()) { throw 'Work area restoration failed' }
    foreach ($file in 'settings.txt','settings.txt.bak') {
        [IO.File]::Delete((Join-Path $dir $file))
    }
    if ([IO.Directory]::GetFileSystemEntries($dir).Length -eq 0) { [IO.Directory]::Delete($dir) }
}
if ($during.Bottom -ne $height -and ($tray.Top -eq $before.Bottom -or $before.Bottom -eq $height)) { throw 'Bottom space still reserved' }

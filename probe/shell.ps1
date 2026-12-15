param([Parameter(Mandatory=$true)][string]$Exe)
$ErrorActionPreference='Stop'
Add-Type -AssemblyName PresentationFramework,UIAutomationClient,UIAutomationTypes
$null=[Reflection.Assembly]::LoadFrom((Resolve-Path $Exe))
$null=[Windows.SystemParameters]::PrimaryScreenHeight
Add-Type -TypeDefinition @"
using System;
using System.Runtime.InteropServices;
public static class Geo {
[DllImport("user32.dll",CharSet=CharSet.Unicode)] private static extern IntPtr FindWindow(string c,string t);
public static IntPtr Find(string c){return FindWindow(c,null);}
[DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr w);
[DllImport("user32.dll")] public static extern bool IsZoomed(IntPtr w);
[DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr w, [Out] int[] r);
[DllImport("user32.dll")] public static extern int GetSystemMetrics(int i);
[DllImport("user32.dll")] public static extern bool SystemParametersInfo(int a,int b,[Out] int[] r,int d);
[DllImport("dwmapi.dll")] public static extern int DwmGetWindowAttribute(IntPtr w,int a,[Out] int[] r,int size);
public static string Rect(IntPtr h) {
var r=new int[4];
if(h==IntPtr.Zero)SystemParametersInfo(48,0,r,0);
else if(DwmGetWindowAttribute(h,9,r,16)!=0)GetWindowRect(h,r);
return string.Join(",",r);
}
}
"@
$tray=[Geo]::Find("Shell_TrayWnd")

if(![Geo]::IsWindowVisible($tray) -or (Get-Process TuckDock -ErrorAction SilentlyContinue)){throw "skip"}
$before=[Geo]::Rect(0)
$dir=Join-Path $env:TEMP ('TuckDock-check-'+[guid]::NewGuid())
$app=[Windows.Application]::new()
$app.ShutdownMode='OnExplicitShutdown'
$dock=[TuckDock.Views.DockWindow]::new($dir)
$dock.Settings=[TuckDock.Services.AppSettings]::new($dir)
$dock.Settings.Status=$false
$c=$dock.Taskbar
$toggle=$dock.GetType().GetMethod('RevealTray',[Reflection.BindingFlags]'NonPublic,Instance')
function Test-Overflow {
  foreach($cls in 'TopLevelWindowForOverflowXamlIsland','NotifyIconOverflowWindow'){
    if([Geo]::IsWindowVisible([Geo]::Find($cls))){return $true}
  }
  return $false
}
if(Test-Overflow){throw 'Close the overflow popup first'}
function New-TestWindow {
  $w=[Windows.Window]::new()
  $w.Opacity=0
  $w.ShowInTaskbar=$false
  $w.ShowActivated=$true
  $w.WindowState='Maximized'
  $w.Show()
  $w
}
function Get-TestRect($w){[Geo]::Rect([Windows.Interop.WindowInteropHelper]::new($w).Handle)}
function Wait-Ui([int]$ms) {
  $until=[datetime]::UtcNow.AddMilliseconds($ms)
  do { [Windows.Threading.Dispatcher]::CurrentDispatcher.Invoke([action]{},[Windows.Threading.DispatcherPriority]::Background);Start-Sleep -Milliseconds 20 } while ([datetime]::UtcNow -lt $until)
}
$w=New-TestWindow
"before zoomed WPF $(Get-TestRect $w)"
try {
  $static=[Reflection.BindingFlags]'NonPublic,Static'
  $instance=[Reflection.BindingFlags]'NonPublic,Instance'
  $assembly=$dock.GetType().Assembly
  $session=$assembly.GetType('TuckDock.Services.LogonSession').GetMethod('StartUtc',$static).Invoke($null,@())
  if (!$session -or $session -gt [DateTime]::UtcNow) { throw 'No valid logon time' }
  $dock.Settings.RememberVisibility=$true
  $dock.Settings.HideTaskbar=$true
  $dock.Settings.Save()
  $dock.Settings=[TuckDock.Services.AppSettings]::new($dir)
  $dock.Settings.Load()
  if(!$dock.Settings.RememberVisibility -or !$dock.Settings.HideTaskbar -or $dock.Settings.HideDesktop){throw 'Startup preference round trip failed'}
  'PASS read saved hide preference'
  $dock.GetType().GetMethod('ApplyVisibility',$instance).Invoke($dock,@())
  if ($c.DesiredVisible -or [Geo]::IsWindowVisible($tray)) { throw 'Startup did not hide taskbar' }
  'PASS remembered hide on startup'
  "hidden work=$([Geo]::Rect(0))"
  Wait-Ui 400
  $w2=New-TestWindow
  "after old=$(Get-TestRect $w) new=$(Get-TestRect $w2)"

  Wait-Ui 350
  $height=[Geo]::GetSystemMetrics(1)
  $width=[Geo]::GetSystemMetrics(0)
  if($before -ne "0,0,$width,$height" -and [Geo]::Rect($tray) -ne "0,$($before.Split(',')[3]),$width,$height"){ throw 'Incompatible layout' }
  foreach($rect in [Geo]::Rect(0),(Get-TestRect $w),(Get-TestRect $w2)){
    if($rect.Split(',')[3] -ne $height){ throw "Bottom gap at $rect, expected $height" }
  }
  'PASS work area and existing/new maximized windows'
  foreach($expected in $true,$false){
    $toggle.Invoke($dock,@())
    Wait-Ui 700
    "popup=$(Test-Overflow) tray=$([Geo]::IsWindowVisible($tray)) area=$([Geo]::Rect(0))"
    if([Geo]::IsWindowVisible($tray) -or (Test-Overflow) -ne $expected -or [Geo]::Rect(0).Split(',')[3] -ne $height){throw "Native popup expected=$expected without revealing taskbar"}
    "PASS native overflow visible=$expected, taskbar hidden"
  }
} finally {
  if(Test-Overflow){$toggle.Invoke($dock,@()); Wait-Ui 200}
  $dock.GetType().GetMethod('RestoreForExit',[Reflection.BindingFlags]'NonPublic,Instance').Invoke($dock,@())
  $dock.Close()
  $app.Shutdown()
  Wait-Ui 300
  $after=[Geo]::Rect(0)
  $restored=Get-TestRect $w
  if($w){$w.Close()}
  if($w2){$w2.Close()}
  "restored=$after window=$restored"
  if(![Geo]::IsWindowVisible($tray) -or $after -ne $before -or $restored -ne $before){throw "restore failed"}
  [IO.File]::Delete((Join-Path $dir 'settings.txt'))
  if([IO.Directory]::Exists($dir) -and ![IO.Directory]::GetFileSystemEntries($dir).Length){[IO.Directory]::Delete($dir)}
}

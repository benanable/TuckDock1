param([Parameter(Mandatory=$true)][string]$Exe)
$ErrorActionPreference='Stop'
Add-Type -AssemblyName PresentationFramework,UIAutomationClient,UIAutomationTypes
$null=[Reflection.Assembly]::LoadFrom((Resolve-Path $Exe))
$null=[Windows.SystemParameters]::PrimaryScreenHeight
Add-Type -TypeDefinition @"
using System;
using System.Runtime.InteropServices;
public static class Geo {
[DllImport("user32.dll")] public static extern IntPtr FindWindow(string c,string t);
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
$tray=[Geo]::FindWindow("Shell_TrayWnd",$null)

if(![Geo]::IsWindowVisible($tray) -or (Get-Process TuckDock -ErrorAction SilentlyContinue)){throw "skip"}
$before=[Geo]::Rect(0)
$dir=Join-Path $env:TEMP ('TuckDock-check-'+[guid]::NewGuid())
$c=[TuckDock.Services.TaskbarVisibilityController]::new($dir)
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
  $e=''
  if(!$c.SetVisible($false,[ref]$e)){throw $e}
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
} finally {
  $c.RestoreOnExit()
  Wait-Ui 300
  $after=[Geo]::Rect(0)
  $restored=Get-TestRect $w
  if($w){$w.Close()}
  if($w2){$w2.Close()}
  "restored=$after window=$restored"
  if(![Geo]::IsWindowVisible($tray) -or $after -ne $before -or $restored -ne $before){throw "restore failed"}
  if([IO.Directory]::Exists($dir) -and ![IO.Directory]::GetFileSystemEntries($dir).Length){[IO.Directory]::Delete($dir)}
}

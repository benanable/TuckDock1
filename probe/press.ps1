# WPF input hit testing and routed events against a windowless test program, no cursor movement.
param([Parameter(Mandatory=$true)][string]$Exe, [string]$PressShot)
$ErrorActionPreference='Stop'
Add-Type -AssemblyName PresentationFramework
$asm=[Reflection.Assembly]::LoadFrom((Resolve-Path $Exe))
$flags=[Reflection.BindingFlags]'NonPublic,Instance'
$dir=Join-Path ([IO.Path]::GetTempPath()) ('TuckDockPress-'+[guid]::NewGuid().ToString('N'))
$null=[IO.Directory]::CreateDirectory($dir)
$helper=Join-Path $dir 'PressSample.exe'
$counter=Join-Path $dir 'count'
$app=[Windows.Application]::new()
$app.ShutdownMode='OnExplicitShutdown'
function Wait-Frames([int]$ms) {
    $end=[datetime]::UtcNow.AddMilliseconds($ms)
    do {
        [Windows.Threading.Dispatcher]::CurrentDispatcher.Invoke([action]{},[Windows.Threading.DispatcherPriority]::Background)
        Start-Sleep -Milliseconds 12
    } while([datetime]::UtcNow -lt $end)
}
function Confirm-Press($ok,$name) {
    if (!$ok) { throw "FAILED $name" }
    "PASS $name"
}
function Get-Hit($owner, $x, $y) {
    $pt=$owner.TranslatePoint([Windows.Point]::new($x,$y),$dock)
    $dock.InputHitTest($pt)
}
function Send-Button($target,$eventId) {
    $eventArgs=[Windows.Input.MouseButtonEventArgs]::new([Windows.Input.Mouse]::PrimaryDevice,0,[Windows.Input.MouseButton]::Left)
    $eventArgs.RoutedEvent=$eventId
    $target.RaiseEvent($eventArgs)
}
try {
    Add-Type -OutputAssembly $helper -OutputType WindowsApplication -TypeDefinition @'
using System;
using System.IO;
public class PressSample {
    public static void Main() {
        File.AppendAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "count"), "1");
    }
}
'@
    $dock=[TuckDock.Views.DockWindow]::new($dir)
    $dock.Opacity=0
    $dock.IsHitTestVisible=$true
    $prefs=[TuckDock.Services.AppSettings]::new($dir)
    $prefs.Running=$false
    $prefs.Status=$false
    $prefs.Alpha=0
    $prefs.Gap=10
    $prefs.Zoom=150
    $prefs.GetType().GetProperty('Lift',$flags).SetValue($prefs,16)
    $dock.Settings=$prefs
    $item=[TuckDock.Models.DockItem]::new()
    $item.Name='Sample'
    $item.Path=$helper
    $dock.GetType().GetField('_items',$flags).GetValue($dock).Insert(1,$item)
    $panel=$dock.GetType().GetField('_panel',$flags).GetValue($dock)
    $dock.Show()
    if (![Windows.SystemParameters]::ClientAreaAnimation) { throw 'Requires Windows animations' }
    foreach ($size in 40,52) {
        $prefs.Size=$size
        $dock.RenderDock()
        $tile=$panel.Children | Where-Object Tag -eq $item
        $art=$tile.Child.Child
        $x=$size/2
        $panel.SetPointer($tile.TranslatePoint([Windows.Point]::new($x,0),$panel).X)
        Wait-Frames 600
        $lift=$art.RenderTransform.Children[1]
        $scale=$art.RenderTransform.Children[0]
        Confirm-Press ($lift.Y -lt -15 -and $scale.ScaleX -gt 1.1) "Raised sample at size $size"
        $hit=Get-Hit $art ($art.RenderSize.Width/2) 3
        $onTile=$hit -eq $tile -or ($hit -and $tile.IsAncestorOf($hit))
        $point=$art.TranslatePoint([Windows.Point]::new($art.RenderSize.Width/2,3),$tile)
        Confirm-Press ($point.Y -lt -8) 'Probe point is above the original slot'
        $empty=Get-Hit $tile $x -32
        Confirm-Press (!$empty -or ($empty -ne $tile -and !$tile.IsAncestorOf($empty))) 'No click target in unused headroom'
        $neighbor=Get-Hit $tile ($size+10+$x) $x
        Confirm-Press ($neighbor -ne $tile -and !$tile.IsAncestorOf($neighbor)) 'The adjacent slot still has its own target'
        $fixed=Get-Hit $tile $x ($size-3)
        Confirm-Press ($fixed -eq $tile -or $tile.IsAncestorOf($fixed)) 'Original bottom target retained'
        $before=$lift.Y
        Send-Button $fixed ([Windows.Input.Mouse]::PreviewMouseDownEvent)
        $stable=($lift.Y -eq $before)
        "Raised region hit=$onTile, stable on press=$stable"
        Confirm-Press $stable 'Preview press keeps the icon in place'
        Confirm-Press $onTile 'The raised artwork is clickable'
        Send-Button $hit ([Windows.Input.Mouse]::MouseDownEvent)
        Confirm-Press $tile.IsMouseCaptured 'Press captures the original app'
        Wait-Frames 140
        Confirm-Press ($lift.Y -eq $before) 'The original press does not sink'
        $tile.ReleaseMouseCapture()
        Send-Button $tile ([Windows.Input.Mouse]::MouseUpEvent)
        Wait-Frames 230
        Confirm-Press (![IO.File]::Exists($counter)) 'Lost capture cancels launch'
        if ($size -eq 52) {
            # Capturing and releasing outside the real pointer raises MouseLeave.
            # Hover again and hit-test the current frame before the second gesture.
            $panel.SetPointer($tile.TranslatePoint([Windows.Point]::new($x,0),$panel).X)
            Wait-Frames 600
            $hit=Get-Hit $art ($art.RenderSize.Width/2) 3
            Confirm-Press ($tile.IsAncestorOf($hit) -and $lift.Y -eq $before) 'Hit-test after re-entering'
            Send-Button $hit ([Windows.Input.Mouse]::PreviewMouseDownEvent)
            Send-Button $hit ([Windows.Input.Mouse]::MouseDownEvent)
            Wait-Frames 180
            Confirm-Press ($tile.IsMouseCaptured -and $lift.Y -eq $before) 'Held press stays on the raised app'
            if ($PressShot) {
                $dock.Opacity=1
                try { $asm.GetType('TuckDock.AppHost').GetMethod('SaveWindowRender',[Reflection.BindingFlags]'NonPublic,Static').Invoke($null,@($dock,$PressShot)) }
                finally { $dock.Opacity=0 }
            }
            Send-Button $tile ([Windows.Input.Mouse]::PreviewMouseUpEvent)
            Send-Button $tile ([Windows.Input.Mouse]::MouseUpEvent)
            Wait-Frames 900
            Confirm-Press (!$tile.IsMouseCaptured -and [IO.File]::ReadAllText($counter) -eq '1') 'Release starts exactly one sample'
        }
    }
    $apps=$dock.GetType().GetField('_windows',$flags).GetValue($dock)
    $sample=[Activator]::CreateInstance($asm.GetType('TuckDock.Services.AppWindow'),$true)
    $sample.GetType().GetField('Path',$flags).SetValue($sample,$Exe)
    $apps.Add($sample)
    $prefs.Running=$true
    $dock.RenderDock()
    $running=$panel.Children | Where-Object Tag -eq $Exe
    $grid=$running.Child.Child
    $dot=$grid.Children[1]
    $original=$dot.TranslatePoint([Windows.Point]::new(0,0),$panel)
    $panel.SetPointer($running.TranslatePoint([Windows.Point]::new($x,0),$panel).X)
    Wait-Frames 600
    Confirm-Press ($original -eq $dot.TranslatePoint([Windows.Point]::new(0,0),$panel)) 'Running dot does not move'
    $hit=Get-Hit $grid.Children[0] ($grid.Children[0].RenderSize.Width/2) 3
    Confirm-Press ($running.IsAncestorOf($hit)) 'Raised running icon is clickable'
    Send-Button $hit ([Windows.Input.Mouse]::MouseDownEvent)
    Confirm-Press $running.IsMouseCaptured 'Running app also owns its press'
    $running.ReleaseMouseCapture()
    $center=$panel.Children | Where-Object Name -eq 'AppCenter'
    $panel.SetPointer($center.TranslatePoint([Windows.Point]::new($x,0),$panel).X)
    Wait-Frames 600
    $surface=$center.Child.Child
    Confirm-Press ($surface.RenderSize -eq $surface.Child.RenderSize) 'The small grid only lifts its own footprint'
    $hit=Get-Hit $surface ($surface.ActualWidth/2) 2
    $owner=$panel.GetType().GetMethod('EntryFor',$flags).Invoke($panel,@($hit))
    Confirm-Press ($owner -eq $center) 'Raised grid routes to the original App Center button'
} finally {
    if ($dock) { $dock.Close() }
    $app.Shutdown()
    foreach ($path in $counter,$helper) { if ([IO.File]::Exists($path)) { [IO.File]::Delete($path) } }
    if (![IO.Directory]::GetFileSystemEntries($dir).Length) { [IO.Directory]::Delete($dir) }
}

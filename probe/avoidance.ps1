# Interactive smoke test. Requires a clear desktop; leave the cursor away from the bottom.
param([string]$Exe, [string]$Fixture, [int]$Offset=0, [int]$TestTop=-1)
$ErrorActionPreference='Stop'
Add-Type -AssemblyName PresentationFramework
function Wait-Ui([int]$ms) {
    $end=[datetime]::UtcNow.AddMilliseconds($ms)
    do {
        [Windows.Threading.Dispatcher]::CurrentDispatcher.Invoke([action]{},[Windows.Threading.DispatcherPriority]::Background)
        Start-Sleep -Milliseconds 15
    } while ([datetime]::UtcNow -lt $end)
}
if ($Fixture) {
    $next=[Threading.EventWaitHandle]::OpenExisting($Fixture)
    $ready=[Threading.EventWaitHandle]::OpenExisting($Fixture+'ready')
    $window=[Windows.Window]::new()
    $window.Title='TuckDock layout fixture'
    $window.ShowActivated=$false
    $window.Opacity=0
    $window.Width=310
    $window.Height=200
    $window.Top=[Windows.SystemParameters]::WorkArea.Bottom-210
    if($TestTop -ge 0){
        $window.Top=$TestTop
        $window.Height=80
    }
    $width=[Windows.SystemParameters]::PrimaryScreenWidth
    try {
        foreach($left in @(($width/2-155),($width-310),0)) {
            $window.Left=$left+$Offset
            if($left -eq 0){$window.Width=$width}
            $window.Show()
            Wait-Ui 100
            [void]$ready.Set()
            $limit=[datetime]::UtcNow.AddSeconds(8)
            while(!$next.WaitOne(0)){ Wait-Ui 40; if([datetime]::UtcNow -gt $limit){return} }
        }
    } finally { $window.Close(); [void]$ready.Set() }
    return
}
$null=[Reflection.Assembly]::LoadFrom((Resolve-Path $Exe))
$id='TuckDock-'+[guid]::NewGuid()
$next=[Threading.EventWaitHandle]::new($false,'AutoReset',$id)
$ready=[Threading.EventWaitHandle]::new($false,'AutoReset',$id+'ready')
$controllers=@()
$windows=@()
function Confirm-Layout($center,$right) {
    if(!$ready.WaitOne(6000)){throw 'Fixture timeout'}
    Wait-Ui 1450
    $seen="$($windows[0].IsVisible)/$($windows[1].IsVisible)"
    if($seen -ne "$center/$right"){throw "Expected center/right $center/$right, got $seen"}
    "PASS center/right $seen"
    [void]$next.Set()
}
try {
    foreach($right in @($false,$true)){
        $w=[Windows.Window]::new()
        $windows+=$w
        $w.Width=230
        $w.Height=70
        $w.WindowStyle='None'
        $w.ShowActivated=$w.ShowInTaskbar=$false
        $w.Opacity=.01
        $w.IsHitTestVisible=$false
        $w.Show()
        $ctrl=[TuckDock.Views.AutoHideController]::new($w)
        $controllers+=$ctrl
        $ctrl.AboveTaskbar=$true
        $ctrl.RightAligned=$right
        $ctrl.GetType().GetProperty('Smart',[Reflection.BindingFlags]'NonPublic,Instance').SetValue($ctrl,$true)
        $ctrl.PositionAtBottom()
        if($Offset -or $TestTop -ge 0){
            # Reapply the test position after each reveal without touching other apps.
            $position=[Action]{
                $w.Left+=$Offset
                if($TestTop -ge 0){
                    # A reveal normally slides from the screen bottom. Keep this fixture in its test strip.
                    $w.BeginAnimation([Windows.Window]::TopProperty,$null)
                    $w.Top=$TestTop
                }
            }.GetNewClosure()
            $position.Invoke()
            $ctrl.add_Expanded($position)
        }
    }
    $child=Start-Process -WindowStyle Hidden -PassThru -FilePath "$PSHOME\powershell.exe" -ArgumentList @('-NoProfile','-STA','-ExecutionPolicy','Bypass','-File',('"'+$PSCommandPath+'"'),'-Fixture',$id,'-Offset',$Offset,'-TestTop',$TestTop)
    Confirm-Layout $false $true
    Confirm-Layout $true $false
    Confirm-Layout $false $false
    Confirm-Layout $true $true
} finally {
    foreach($ctrl in $controllers){$ctrl.Dispose()}
    foreach($w in $windows){$w.Close()}
    $next.Dispose()
    $ready.Dispose()
}

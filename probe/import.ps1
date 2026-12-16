param([Parameter(Mandatory=$true)][string]$Exe, [string]$Shot)
# Preview 8 导入流程检查：预览默认勾选、分类筛选、导入分组、批次撤销、批量移除。隔离目录，不动系统界面。
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName PresentationFramework
Add-Type -MemberDefinition '[DllImport("user32.dll", CharSet=CharSet.Unicode)] public static extern IntPtr FindWindowW(string cls, string title); [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr h, uint msg, IntPtr w, IntPtr l);' -Name Mb -Namespace Probe
$assembly = [Reflection.Assembly]::LoadFrom((Resolve-Path $Exe))
$flags = [Reflection.BindingFlags]'NonPublic,Instance'
$sflags = [Reflection.BindingFlags]'NonPublic,Static'
$app = [Windows.Application]::new()
$app.ShutdownMode = 'OnExplicitShutdown'
$dir = Join-Path ([IO.Path]::GetTempPath()) ('TuckDock-import-' + [guid]::NewGuid().ToString('N'))
[void][IO.Directory]::CreateDirectory($dir)
$script:errors = [Collections.ArrayList]::new()
$script:results = [Collections.ArrayList]::new()
$script:state = @{}
$script:stepNo = 0
$script:trace = Join-Path $env:TEMP 'import-trace.log'
Set-Content -LiteralPath $script:trace -Value 'start'
function State { $script:state }
function T($m) { Add-Content -LiteralPath $script:trace -Value $m }
function Wrap($x) { $a = [object[]]::new(1); $a[0] = $x; return ,$a }
function Confirm-Import($ok, $message) {
    if ($ok) { [void]$script:results.Add("PASS $message") } else { [void]$script:results.Add("FAIL $message"); [void]$script:errors.Add($message) }
}
function Invoke-Click($button) { $button.RaiseEvent([Windows.RoutedEventArgs]::new([Windows.Controls.Primitives.ButtonBase]::ClickEvent)) }
function Close-MessageBox($title) {
    $h = [Probe.Mb]::FindWindowW('#32770', $title)
    if ($h -ne [IntPtr]::Zero) { [void][Probe.Mb]::PostMessage($h, 0x0010, [IntPtr]::Zero, [IntPtr]::Zero) }
}
$dock = $null; $frame = $null
function Finish { if ($frame) { $frame.Continue = $false } }
function Cleanup-Import {
    foreach ($w in @($app.Windows)) { if ($w -isnot [TuckDock.Views.DockWindow]) { try { $w.Close() } catch {} } }
    if ($dock) { try { $dock.Close() } catch {} }
    Finish
}
function Step([ScriptBlock]$body) {
    $script:stepNo++
    $n = $script:stepNo
    $wrapped = { T "STEP $n enter"; try { & $body; T "STEP $n done" } catch { T "STEP $n ERROR $($_.Exception.Message)"; [void]$script:results.Add("FAIL 异常: $($_.Exception.Message)"); [void]$script:errors.Add($_.Exception.Message); Cleanup-Import } }.GetNewClosure()
    [void]$dock.Dispatcher.BeginInvoke([Action]$wrapped)
}
try {
    $dock = [TuckDock.Views.DockWindow]::new($dir)
    $dock.Settings = [TuckDock.Services.AppSettings]::new($dir)
    $dock.Settings.Save()
    $dock.Show()
    $frame = [Windows.Threading.DispatcherFrame]::new()
    $entryType = $assembly.GetType('TuckDock.Services.ScanEntry')
    $catType = $assembly.GetType('TuckDock.Services.ScanCategory')
    $centerType = $assembly.GetType('TuckDock.Views.AppCenterWindow')
    $previewType = $assembly.GetType('TuckDock.Views.ImportPreviewWindow')
    $entries = [Activator]::CreateInstance([Collections.Generic.List`1].MakeGenericType($entryType))
    function New-Entry($name, $path, $rel, $cat) {
        $e = [Activator]::CreateInstance($entryType)
        $entryType.GetField('Name', $flags).SetValue($e, $name)
        $entryType.GetField('Path', $flags).SetValue($e, $path)
        $entryType.GetField('Menu', $flags).SetValue($e, '个人')
        $entryType.GetField('RelDir', $flags).SetValue($e, $rel)
        $entryType.GetField('Category', $flags).SetValue($e, [Enum]::Parse($catType, $cat))
        return $e
    }
    $goodExe = Join-Path $dir 'GoodApp.exe'; [IO.File]::WriteAllText($goodExe, 'x')
    $goodExe2 = Join-Path $dir 'GoodApp2.exe'; [IO.File]::WriteAllText($goodExe2, 'x')
    $entries.Add((New-Entry 'GoodApp' $goodExe 'Games' 'Recommended'))
    $entries.Add((New-Entry 'GoodApp2' $goodExe2 '' 'Recommended'))
    $entries.Add((New-Entry 'Uninstall GoodApp' (Join-Path $dir 'unins000.exe') '' 'Maintenance'))
    $entries.Add((New-Entry 'GoodApp Help' (Join-Path $dir 'help.pdf') '' 'Document'))
    (State).goodExe = $goodExe
    (State).entries = $entries
    (State).dir = $dir
    Step {
        $center = $centerType.GetConstructors($flags)[0].Invoke((Wrap $dock))
        (State).center = $center
        $center.Show()
        Step {
            T "s2 before ctor"; $ct = $previewType.GetConstructors($flags); T ("s2 ctor count " + $ct.Count); $aa = Wrap (State).entries; T ("s2 wrap len " + $aa.Count + " elem " + $aa[0].GetType().Name)
            $preview = $ct[0].Invoke($aa)
            T "s2 invoked"; (State).preview = $preview; T "s2 stored"; $preview.Owner = (State).center; T "s2 owner"
            (State).preview = $preview
            $preview.Owner = (State).center
            Step {
                $pv = (State).preview
                $cardView = $previewType.GetField('_cardView', $flags).GetValue($pv)
                $cards = $previewType.GetField('_cards', $flags).GetValue($pv)
                Confirm-Import ($cardView -and $cards.Children.Count -ge 1) 'Default view is category cards'
                $checked = $previewType.GetField('_checked', $flags).GetValue($pv)
                Confirm-Import ($checked.Count -eq 2 -and $checked.Contains((State).goodExe)) 'Preview defaults to recommended only'
                $filter = $previewType.GetField('_filter', $flags).GetValue($pv)
                $list = $previewType.GetField('_list', $flags).GetValue($pv)
                $filter.SelectedIndex = 1
                Confirm-Import ($list.Children.Count -eq 4) 'All-items filter shows every entry'
                $filter.SelectedIndex = 2
                Confirm-Import ($list.Children.Count -eq 1) 'Maintenance filter narrows list'
                $filter.SelectedIndex = 0
                if ($Shot) { $assembly.GetType('TuckDock.AppHost').GetMethod('SaveWindowRender', $sflags).Invoke($null, @($pv.Content, $Shot)) }
                Invoke-Click ($previewType.GetField('_import', $flags).GetValue($pv))
                Step {
                    $pv = (State).preview
                    Confirm-Import ($pv.DialogResult -eq $true) 'Import confirms dialog'
                    $selected = $previewType.GetProperty('Selected', $flags).GetValue($pv)
                    (State).selected = $selected
                    Confirm-Import ($selected.Count -eq 2) 'Only checked entries selected'
                    $count = $dock.GetType().GetMethod('ImportEntries', $flags).Invoke($dock, (Wrap $selected))
                    Confirm-Import ($count -eq 2) 'ImportEntries adds checked entries'
                    $catalog = $dock.GetType().GetProperty('Catalog', $flags).GetValue($dock)
                    $root = $catalog | Where-Object { $_.Name -eq '开始菜单' }
                    Confirm-Import ($null -ne $root -and $root.Children.Count -eq 2) 'Unified Start Menu group with hierarchy'
                    Confirm-Import ([IO.File]::Exists((Join-Path (State).dir 'imports.txt'))) 'Batch record persisted'
                    $center = (State).center
                    $center.GetType().GetMethod('Refresh', $flags).Invoke($center, @())
                    $undo = $center.GetType().GetField('_undoImport', $flags).GetValue($center)
                    Confirm-Import ($undo.Visibility -eq 'Visible') 'Undo button appears after import'
                    $count2 = $dock.GetType().GetMethod('ImportEntries', $flags).Invoke($dock, (Wrap $selected))
                    Confirm-Import ($count2 -eq 0) 'Repeat import adds nothing'
                    Step {
                        Close-MessageBox '应用中心'
                        Step {
                            $catalog2 = $dock.GetType().GetProperty('Catalog', $flags).GetValue($dock)
                            Confirm-Import (($catalog2 | Where-Object { $_.Name -eq '开始菜单' }) -eq $null) 'Undo cleans batch entries and empty groups'
                            Confirm-Import (![IO.File]::Exists((Join-Path (State).dir 'imports.txt'))) 'Undo clears batch record'
                            [void]$dock.GetType().GetMethod('ImportEntries', $flags).Invoke($dock, (Wrap (State).selected))
                            $center = (State).center
                            $center.GetType().GetMethod('ToggleBatch', $flags).Invoke($center, @())
                            $bar = $center.GetType().GetField('_batchBar', $flags).GetValue($center)
                            Confirm-Import ($bar.Visibility -eq 'Visible') 'Batch mode shows control bar'
                            $selectPage = $bar.Children | Where-Object { $_ -is [Windows.Controls.Button] -and $_.Content -like '全选当前页*' }
                            Invoke-Click $selectPage
                            $sel = $center.GetType().GetField('_batchSelected', $flags).GetValue($center)
                            T ("s6 selected=" + ($sel -join " | "))
                            $g = $center.GetType().GetField('_grid', $flags).GetValue($center)
                            T ("s6 tags=" + (($g.Children | ForEach-Object { $_.Tag.Name + ":" + $_.Tag.IsGroup }) -join " | "))
                            $removeBtn = $center.GetType().GetField('_batchRemove', $flags).GetValue($center)
                            Confirm-Import ($removeBtn.IsEnabled) 'Select page enables remove'
                            if ($Shot) { $assembly.GetType('TuckDock.AppHost').GetMethod('SaveWindowRender', $sflags).Invoke($null, @($center.Content, ([IO.Path]::ChangeExtension($Shot, 'batch.png')))) }
                            Step {
                                Close-MessageBox '应用中心'
                                Step {
                                    $catalog3 = $dock.GetType().GetProperty('Catalog', $flags).GetValue($dock)
                                    $leaves = $assembly.GetType('TuckDock.Models.DockTree').GetMethod('Leaves', $sflags).Invoke($null, (Wrap $catalog3))
                                    T ("s8 leaves=" + (($leaves | ForEach-Object { $_.Path }) -join " | "))
                                    Confirm-Import (@($leaves | Where-Object { $_.Path -eq 'notepad.exe' }).Count -eq 0) 'Batch remove deletes selected from catalog'
                                    Cleanup-Import
                                }
                            }
                            Invoke-Click $removeBtn
                        }
                    }
                    [void]$dock.GetType().GetMethod('UndoLastImport', $flags).Invoke($dock, @())
                }
            }
            $preview.ShowDialog() | Out-Null
        }
    }
    $watchdog = [Windows.Threading.DispatcherTimer]::new()
    $watchdog.Interval = [TimeSpan]::FromSeconds(30)
    $watchdog.Add_Tick({ $script:results | ForEach-Object { T $_ }; Cleanup-Import; [Environment]::Exit(2) })
    $watchdog.Start()
    [Windows.Threading.Dispatcher]::PushFrame($frame)
    $watchdog.Stop()
    $script:results | ForEach-Object { Write-Host $_ }
    if ($script:errors.Count) { throw ("FAILED: " + $script:errors.Count + " 项未通过") }
    'IMPORT OK'
} finally {
    if ($app) { $app.Shutdown() }
    if ([IO.Directory]::Exists($dir)) { [IO.Directory]::Delete($dir, $true) }
}

param([Parameter(Mandatory=$true)][string]$Exe, [string]$Shot)
# Preview 8 设置窗口生命周期检查：非模态、最小化恢复、页面同步、保存失败通知、重命名归属。
# 隔离数据目录，不创建托盘，不改动 Windows 任务栏与桌面。
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName PresentationFramework
Add-Type -MemberDefinition '[DllImport("user32.dll")] public static extern bool IsWindowEnabled(IntPtr hWnd);' -Name Native -Namespace Probe
$assembly = [Reflection.Assembly]::LoadFrom((Resolve-Path $Exe))
$flags = [Reflection.BindingFlags]'NonPublic,Instance'
$app = [Windows.Application]::new()
$app.ShutdownMode = 'OnExplicitShutdown'
$dir = Join-Path ([IO.Path]::GetTempPath()) ('TuckDock-modal-' + [guid]::NewGuid().ToString('N'))
[void][IO.Directory]::CreateDirectory($dir)
$script:traceFile = Join-Path $env:TEMP 'tuckdock-modal-trace.log'
Set-Content -LiteralPath $script:traceFile -Value 'probe start'
$script:errors = [Collections.ArrayList]::new()
$script:results = [Collections.ArrayList]::new()
$script:stepNo = 0
$script:state = @{ balloon = $null; editor = $null; lock = $null }
function State { $script:state }
function Trace($m) { Add-Content -LiteralPath $script:traceFile -Value $m }
function Confirm-Modal($ok, $message) {
    if ($ok) { [void]$script:results.Add("PASS $message") } else { [void]$script:results.Add("FAIL $message"); [void]$script:errors.Add($message) }
}
function Find-Named($element, [string]$name) {
    if ($element -is [Windows.FrameworkElement] -and $element.Name -eq $name) { return $element }
    if ($element -is [Windows.Controls.Panel]) { foreach ($ch in $element.Children) { $r = Find-Named $ch $name; if ($r) { return $r } } }
    elseif ($element -is [Windows.Controls.Decorator] -and $element.Child) { return Find-Named $element.Child $name }
    return $null
}
function Find-Cancel($element) {
    if ($element -is [Windows.Controls.Button] -and $element.Content -eq '取消') { return $element }
    if ($element -is [Windows.Controls.Panel]) { foreach ($ch in $element.Children) { $r = Find-Cancel $ch; if ($r) { return $r } } }
    return $null
}
function Invoke-Click($button) {
    $button.RaiseEvent([Windows.RoutedEventArgs]::new([Windows.Controls.Primitives.ButtonBase]::ClickEvent))
}
$dock = $null; $frame = $null
function Finish { if ($frame) { $frame.Continue = $false } }
function Cleanup-Modal {
    foreach ($w in @($app.Windows)) { if ($w -isnot [TuckDock.Views.DockWindow]) { try { $w.Close() } catch {} } }
    if ($dock) { try { $dock.Close() } catch {} }
    Finish
}
function Step([ScriptBlock]$body) {
    $script:stepNo++
    $n = $script:stepNo
    $wrapped = { Trace "STEP $n enter"; try { & $body; Trace "STEP $n done" } catch { Trace "STEP $n ERROR $($_.Exception.Message)"; [void]$script:results.Add("FAIL 异常: $($_.Exception.Message)"); [void]$script:errors.Add($_.Exception.Message); Cleanup-Modal } }.GetNewClosure()
    [void]$dock.Dispatcher.BeginInvoke([Action]$wrapped)
}
try {
    $dock = [TuckDock.Views.DockWindow]::new($dir)
    $dock.Settings = [TuckDock.Services.AppSettings]::new($dir)
    $dock.Settings.GetType().GetProperty('KeepHover',$flags).SetValue($dock.Settings, $false)
    $dock.Settings.Save()
    $file = $dock.Settings.FilePath
    $frame = [Windows.Threading.DispatcherFrame]::new()
    $notifier = $dock.GetType().GetProperty('NotifySaveFailure',$flags)
    if ($notifier) { $notifier.SetValue($dock, [Action[string]]{ param($m) (State).balloon = $m }) } else { Confirm-Modal $false 'NotifySaveFailure hook exists' }

    Step {
        Step {
            (State).editor = $app.Windows | Where-Object { $_ -is [TuckDock.Views.SettingsWindow] } | Select-Object -First 1
            $editor = (State).editor
            Confirm-Modal ($null -ne $editor) 'OpenSettings opens the editor'
            $hwnd = [Windows.Interop.WindowInteropHelper]::new($dock).Handle
            Confirm-Modal ([Probe.Native]::IsWindowEnabled($hwnd)) 'Dock stays enabled while settings open (non-modal)'
            Confirm-Modal (!$editor.Topmost) 'Settings is not permanently topmost'
            $editor.WindowState = 'Minimized'
            Confirm-Modal (!$dock.AutoHide.ContactOverride.Invoke()) 'Minimized settings no longer keeps Dock expanded'
            Step {
                $dock.OpenSettings()
                Step {
                    $editor = (State).editor
                    Confirm-Modal ($editor.WindowState -eq 'Normal') 'Reopen restores minimized settings'
                    Confirm-Modal ($editor.IsActive) 'Restored settings becomes active'
                    if ($Shot) {
                        $assembly.GetType('TuckDock.AppHost').GetMethod('SaveWindowRender',[Reflection.BindingFlags]'NonPublic,Static').Invoke($null,@($editor.Content,$Shot))
                    }
                    # 保存失败：设置最小化时模拟托盘来源的保存
                    (State).lock = [IO.File]::Open($file,'Open','Read','Read')
                    $editor.WindowState = 'Minimized'
                    $dock.GetType().GetMethod('SavePreferences',$flags).Invoke($dock, @('通用', $false))
                    Confirm-Modal ((State).balloon -and (State).balloon.Contains('通用')) 'Save failure while minimized routes to tray notification'
                    $editor.WindowState = 'Normal'
                    $editor.Activate()
                    Step {
                        $editor = (State).editor
                        $notice = $editor.GetType().GetField('_notice',$flags).GetValue($editor)
                        Confirm-Modal ($notice.IsVisible) 'Notice is visible after restoring the editor'
                        (State).lock.Dispose(); (State).lock = $null
                        Invoke-Click $notice.Child.Children[0]
                        Confirm-Modal (!$notice.IsVisible) 'Retry saves once access returns'
                        # 页面同步：外部修改偏好后重新激活应刷新当前页
                        $editor.GetType().GetMethod('ShowDesktopPage',$flags).Invoke($editor,@())
                        $dock.Settings.Status = !$dock.Settings.Status
                        (State).other = [Windows.Window]::new()
                        (State).other.Width = 120; (State).other.Height = 80; (State).other.Title = 'probe-other'
                        (State).other.Show()
                        Step {
                            (State).editor.Activate()
                            Step {
                                $editor = (State).editor
                                $page = $editor.GetType().GetField('_page',$flags).GetValue($editor)
                                $check = Find-Named $page 'ShowStatusArea'
                                Confirm-Modal ($null -ne $check -and $check.IsChecked -eq $dock.Settings.Status) 'Desktop page syncs external change on activation'
                                (State).other.Close()
                                # 重命名对话框：归属与取消
                                (State).ownerWin = [Windows.Window]::new()
                                (State).ownerWin.Width = 140; (State).ownerWin.Height = 90; (State).ownerWin.Title = 'probe-owner'
                                (State).ownerWin.Show()
                                Step {
                                    (State).item = [TuckDock.Models.DockItem]::new()
                                    (State).item.Name = '探针分组'
                                    $rename = $dock.GetType().GetMethods($flags) | Where-Object Name -eq 'Rename' | Select-Object -First 1
                                    $call = if ($rename.GetParameters().Count -ge 4) { @((State).item, $false, $null, (State).ownerWin) } else { @((State).item, $false, $null) }
                                    Step {
                                        $dlg = $app.Windows | Where-Object { $_.Title -eq '文件夹名称' } | Select-Object -First 1
                                        Confirm-Modal ($null -ne $dlg -and $dlg.Owner -eq (State).ownerWin) 'Rename dialog owns the calling window'
                                        $cancel = Find-Cancel $dlg.Content
                                        Confirm-Modal ($null -ne $cancel) 'Rename dialog offers cancel (Esc)'
                                        # RaiseEvent 不触发 IsCancel 的输入管理器路径；DialogResult=false 与真实 Esc/点击取消等效。
                                        if ($cancel) { $dlg.DialogResult = $false }
                                        Trace "after cancel: dlg.IsVisible=$($dlg.IsVisible)"
                                        Step {
                                            Confirm-Modal ((State).item.Name -eq '探针分组') 'Cancel leaves the name unchanged'
                                            (State).ownerWin.Close()
                                            # 回归：关于页反复切页/重建与失焦再激活不得因控件逻辑父冲突抛异常
                                            $buildMethod = (State).editor.GetType().GetMethod('Build', $flags)
                                            $aboutRebuildOk = $true
                                            try {
                                                $buildMethod.Invoke((State).editor, @(6))
                                                $buildMethod.Invoke((State).editor, @(0))
                                                $buildMethod.Invoke((State).editor, @(6))
                                                $buildMethod.Invoke((State).editor, @(6))
                                            } catch {
                                                $aboutRebuildOk = $false
                                            }
                                            Confirm-Modal $aboutRebuildOk 'About page survives repeated rebuilds without visual parent crash'
                                            (State).other2 = [Windows.Window]::new()
                                            (State).other2.Width = 120; (State).other2.Height = 80; (State).other2.Title = 'probe-about-reactivate'
                                            (State).other2.Show()
                                            Step {
                                                (State).reactivateOk = $true
                                                try { (State).editor.Activate() } catch { (State).reactivateOk = $false }
                                                Step {
                                                    Confirm-Modal ((State).reactivateOk) 'About page survives deactivate and reactivate'
                                                    (State).other2.Close()
                                                    Cleanup-Modal
                                                }
                                            }
                                        }
                                    }
                                    Trace 'rename invoke before'; $rename.Invoke($dock, $call); Trace 'rename invoke after'
                                }
                            }
                        }
                    }
                }
            }
        }
        $dock.OpenSettings()
    }
    $watchdog = [Windows.Threading.DispatcherTimer]::new()
    $watchdog.Interval = [TimeSpan]::FromSeconds(25)
    $watchdog.Add_Tick({ Trace 'WATCHDOG timeout'; $script:results | ForEach-Object { Trace $_ }; try { Cleanup-Modal } catch { Trace "cleanup error: $($_.Exception.Message)" }; Trace 'watchdog hard exit'; [Environment]::Exit(2) })
    $watchdog.Start()
    [Windows.Threading.Dispatcher]::PushFrame($frame)
    $watchdog.Stop()
    $script:results | ForEach-Object { Write-Host $_ }
    if ($script:errors.Count) { throw ("FAILED: " + $script:errors.Count + " 项未通过") }
    'MODAL OK'
} finally {
    if ((State).lock) { (State).lock.Dispose() }
    if ($app) { $app.Shutdown() }
    foreach ($name in 'settings.txt','settings.txt.bak','dock.txt') {
        $p = Join-Path $dir $name
        if ([IO.File]::Exists($p)) { [IO.File]::Delete($p) }
    }
    if ([IO.Directory]::Exists($dir) -and ![IO.Directory]::GetFileSystemEntries($dir).Length) { [IO.Directory]::Delete($dir) }
}

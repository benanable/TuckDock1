# Runs in preview.ps1's isolated Dock. No installed apps or personal shortcuts.
$root.Clear()
$dock.Settings.GetType().GetProperty('Motion',$flags).SetValue($dock.Settings,$false)
$dock.Settings.Running=$true
$dock.Settings.Status=$false
$dock.Settings.Size=52
$dock.Settings.Gap=8
$width=$dock.Settings.GetType().GetProperty('WidthPercent',$flags)
$width.SetValue($dock.Settings,30)
$apps='regedit.exe','control.exe','calc.exe','cmd.exe','explorer.exe','notepad.exe','shell:MyComputerFolder','shell:Downloads','ms-screenclip:','ms-settings:','shell:RecycleBinFolder','charmap.exe'
$names='Registry','Control','Calculator','Terminal','Explorer','Notepad','This PC','Downloads','Snipping','Settings','Recycle Bin','Characters'
while ($apps.Count -lt [Windows.SystemParameters]::PrimaryScreenWidth * .30 / 52 + 2) {
    $apps = @("Demo$($apps.Count)") + $apps
    $names = @('Demo') + $names
}
foreach($path in $apps){
    $item=[TuckDock.Models.DockItem]::new()
    $item.Name=$names[$root.Count]
    $item.Path=$path
    $root.Add($item)
}
$sample=[Activator]::CreateInstance($assembly.GetType('TuckDock.Services.AppWindow'),$true)
$sample.GetType().GetField('Path',$flags).SetValue($sample,[IO.Path]::Combine([Environment]::SystemDirectory,'charmap.exe'))
$running=$dockType.GetField('_windows',$flags).GetValue($dock)
$running.Clear()
$running.Add($sample)
$before=[IO.File]::ReadAllText((Join-Path $dir 'dock.txt'))
$dock.RenderDock()
$more=@($panel.Children | Where-Object Name -eq 'MoreApps')
Test-Condition ($more.Count -eq 1 -and $dock.Content.Child.ScrollableWidth -lt 1) 'Overflow reserves a visible More tile'
$visible=@($panel.Children | Where-Object { $_.Tag -is [TuckDock.Models.DockItem] -and $_.Name -ne 'MoreApps' })
$up=[Windows.Input.MouseButtonEventArgs]::new([Windows.Input.Mouse]::PrimaryDevice,0,[Windows.Input.MouseButton]::Left)
$up.RoutedEvent=[Windows.Input.Mouse]::MouseUpEvent
$more[0].RaiseEvent($up)
$popup=$dockType.GetField('_folder',$flags).GetValue($dock)
$popup.UpdateLayout()
$grid=$popup.GetType().GetField('_grid',$flags).GetValue($popup)
$shown=@($visible | ForEach-Object { $_.Tag.Path }) + @($grid.Children | ForEach-Object { $_.Children[0].Tag.Path })
Test-Condition (($shown | Sort-Object) -join '|' -eq ($apps | Sort-Object) -join '|' -and ($visible | ForEach-Object { $_.Tag.Path }) -contains 'charmap.exe') 'D4 keeps running pin on main dock without losing or duplicating entries'
if($MoreShot){ $assembly.GetType('TuckDock.AppHost').GetMethod('SaveWindowRender',$static).Invoke($null,@($popup,$MoreShot)) }
$popup.Close()
$second=[Activator]::CreateInstance($assembly.GetType('TuckDock.Services.AppWindow'),$true)
$second.GetType().GetField('Path',$flags).SetValue($second,$Exe)
$running.Add($second)
$dock.RenderDock()
$button=$panel.Children | Where-Object Name -eq 'MoreApps'
Test-Condition ($panel.Children | Where-Object { $_.Tag -eq $Exe }).Count -eq 1 'D4 keeps unpinned running app visible on main dock'
$nextUp=[Windows.Input.MouseButtonEventArgs]::new([Windows.Input.Mouse]::PrimaryDevice,0,[Windows.Input.MouseButton]::Left)
$nextUp.RoutedEvent=[Windows.Input.Mouse]::MouseUpEvent
$button.RaiseEvent($nextUp)
$popup=$dockType.GetField('_folder',$flags).GetValue($dock)
$grid=$popup.GetType().GetField('_grid',$flags).GetValue($popup)
Test-Condition ($grid.Children.Count -ge 1) 'Overflow stack popup lists hidden pins cleanly'
$null=$running.Remove($second)
$dockType.GetMethod('Tick',$flags).Invoke($dock,@())
Test-Condition ($panel.Children.Contains($button)) 'Open More prevents redistribution while an app exits'
$popup.Close()
$dock.Settings.Status=$true
$dock.Settings.ShowDesktopToggle=$true
$dock.Settings.ShowTaskbarToggle=$true
$dock.Settings.Size=68
$dock.Settings.Gap=18
$dock.RenderDock()
Test-Condition ($dock.Content.Child.ScrollableWidth -lt 1 -and $panel.Children[$panel.Children.Count-1].Name -eq 'MoreApps') 'Large icons, four tools and status area still fit'
$dock.Settings.Status=$false
$dock.Settings.ShowDesktopToggle=$false
$dock.Settings.ShowTaskbarToggle=$false
$scroll=$dock.Settings.GetType().GetProperty('AutoOverflow',$flags)
$scroll.SetValue($dock.Settings,$false)
$dock.RenderDock()
Test-Condition ($dock.Content.Child.ScrollableWidth -gt 0) 'Legacy scrolling remains available'
$scroll.SetValue($dock.Settings,$true)
$width.SetValue($dock.Settings,100)
$dock.Settings.Size=36
$dock.Settings.Gap=2
$dock.RenderDock()
Test-Condition (@($panel.Children | Where-Object Name -eq 'MoreApps').Count -eq 0) 'Wide layout restores pins'
Test-Condition ($before -eq [IO.File]::ReadAllText((Join-Path $dir 'dock.txt'))) 'Capacity changes never rewrite layout'

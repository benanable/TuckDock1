param([Parameter(Mandatory=$true)][string]$Exe,[string]$Shot)
$ErrorActionPreference='Stop'
Add-Type -AssemblyName PresentationFramework
$asm=[Reflection.Assembly]::LoadFrom((Resolve-Path $Exe))
$dir=Join-Path ([IO.Path]::GetTempPath()) ('TuckDockCatalog-'+[guid]::NewGuid().ToString('N'))
$flags=[Reflection.BindingFlags]'NonPublic,Instance'
$static=[Reflection.BindingFlags]'NonPublic,Static'
$app=[Windows.Application]::new()
$app.ShutdownMode='OnExplicitShutdown'
function Confirm-Result($ok,$label) {
    if(!$ok){throw "FAILED $label"}
    "PASS $label"
}
function Press-Tile($target) {
    $down=[Windows.Input.MouseButtonEventArgs]::new([Windows.Input.Mouse]::PrimaryDevice,0,[Windows.Input.MouseButton]::Left)
    $down.RoutedEvent=[Windows.Input.Mouse]::MouseDownEvent
    $target.RaiseEvent($down)
    $up=[Windows.Input.MouseButtonEventArgs]::new([Windows.Input.Mouse]::PrimaryDevice,0,[Windows.Input.MouseButton]::Left)
    $up.RoutedEvent=[Windows.Input.Mouse]::MouseUpEvent
    $target.RaiseEvent($up)
}
try {
    $null=[IO.Directory]::CreateDirectory($dir)
    $cfg=[TuckDock.Services.DockConfigService]::new($dir)
    $paths='explorer.exe','notepad.exe','calc.exe','msedge.exe','cmd.exe','control.exe','shell:MyComputerFolder','shell:RecycleBinFolder','shell:Downloads','ms-settings:','ms-screenclip:','charmap.exe','regedit.exe','mstsc.exe','taskmgr.exe','magnify.exe','osk.exe'
    $labels='文件资源管理器','记事本','计算器','Edge','命令提示符','控制面板','此电脑','回收站','下载','设置','屏幕截图','字符映射表','注册表编辑器','远程桌面','任务管理器','放大镜','屏幕键盘'
    $paths[12]=[IO.Path]::Combine($env:WINDIR,'regedit.exe')
    $lines=@('[g] 常用工具',"    系统信息`tmsinfo32.exe","    课程设计`twrite.exe","    系统配置`tmsconfig.exe","    性能监视器`tperfmon.exe")
    for($i=0;$i -lt $paths.Count;$i++){ $lines+=($labels[$i]+"`t"+$paths[$i]) }
    [IO.File]::WriteAllLines($cfg.FilePath,[string[]]$lines)
    $dock=[TuckDock.Views.DockWindow]::new($dir)
    $dock.Settings=[TuckDock.Services.AppSettings]::new($dir)
    $dock.Settings.Status=$dock.Settings.Running=$false
    $dock.Opacity=0
    $dock.Show()
    $type=$dock.GetType()
    $panel=$type.GetField('_panel',$flags).GetValue($dock)
    $button=$panel.Children | Where-Object Name -eq 'AppCenter'
    Confirm-Result ($null -ne $button) 'Nine-dot launcher on the main dock'
    Press-Tile $button
    $center=$type.GetField('_appCenter',$flags).GetValue($dock)
    $center.UpdateLayout()
    $ct=$center.GetType()
    $grid=$ct.GetField('_grid',$flags).GetValue($center)
    $query=$ct.GetField('_query',$flags).GetValue($center)
    Confirm-Result ($center.IsVisible -and $grid.Children.Count -eq 15) 'First page contains fifteen entries'
    $end=[datetime]::UtcNow.AddSeconds(4)
    do {
        [Windows.Threading.Dispatcher]::CurrentDispatcher.Invoke([action]{},[Windows.Threading.DispatcherPriority]::Background)
        $images=@($grid.Children | Where-Object { $_.Child.Children[0].Children[0] -is [Windows.Controls.Image] })
        Start-Sleep -Milliseconds 25
    } while($images.Count -lt 9 -and [datetime]::UtcNow -lt $end)
    Confirm-Result ($images.Count -ge 4) 'Background icon extraction populates the visible page'
    if($Shot){ $asm.GetType('TuckDock.AppHost').GetMethod('SaveWindowRender',$static).Invoke($null,@($center,$Shot)) }
    $ct.GetField('_next',$flags).GetValue($center).RaiseEvent([Windows.RoutedEventArgs]::new([Windows.Controls.Button]::ClickEvent))
    Confirm-Result ($grid.Children.Count -eq 3) 'Next page'
    $query.Text='课程'
    Confirm-Result ($grid.Children.Count -eq 1 -and $grid.Children[0].Tag.Path -eq 'write.exe') 'Search finds nested item'
    $query.Text='no results'
    Confirm-Result ($grid.Children.Count -eq 0) 'No stale results'
    $query.Clear()
    Press-Tile $grid.Children[0]
    Confirm-Result ($grid.Children.Count -eq 4) 'Folder navigation'
    $ct.GetField('_back',$flags).GetValue($center).RaiseEvent([Windows.RoutedEventArgs]::new([Windows.Controls.Button]::ClickEvent))
    $catalog=$type.GetProperty('Catalog',$flags).GetValue($dock)
    $pins=$type.GetField('_items',$flags).GetValue($dock)
    $count=$pins.Count
    $sample=[TuckDock.Models.DockItem]::new()
    $sample.Path=$Exe
    $sample.Name='Pin me'
    $added=$type.GetMethod('AddToCatalog',$flags).Invoke($dock,@($catalog.PSObject.BaseObject,[TuckDock.Models.DockItem[]]@($sample)))
    Confirm-Result ($added.Count -eq 1 -and $pins.Count -eq $count) 'Add to app center without pinning'
    $ctor=[Windows.DragEventArgs].GetConstructors($flags) | Where-Object { $_.GetParameters().Count -eq 5 } | Select-Object -First 1
    function Drop-Sample($target,$source,[double]$x){
        $data=[Windows.DataObject]::new('TuckDock.Catalog','entry')
        $drag=$type.GetField('_catalogDrag',$flags)
        $local=$ct.GetField('_drag',$flags)
        $local.SetValue($center,$source.PSObject.BaseObject)
        $drag.SetValue($dock,$source.PSObject.BaseObject)
        try {
            $drop=$ctor.Invoke(@($data.PSObject.BaseObject,[Windows.DragDropKeyStates]::None,[Windows.DragDropEffects]::Copy,$target.PSObject.BaseObject,[Windows.Point]::new($x,10)))
            $drop.RoutedEvent=[Windows.DragDrop]::DropEvent
            $target.RaiseEvent($drop)
        } finally { $drag.SetValue($dock,$null); $local.SetValue($center,$null) }
    }
    Drop-Sample $dock.Content $sample 1
    Drop-Sample $dock.Content $sample 1
    Confirm-Result ($pins.Count -eq $count+1 -and $pins[$count].Path -eq $sample.Path -and $catalog.Contains($sample)) 'Two drops pin once and preserve catalog item'
    $center.UpdateLayout()
    $first=$grid.Children[0]
    Drop-Sample $first $sample 1
    Confirm-Result ($catalog[0] -eq $sample) 'Drag to leading edge reorders app center'
    $center.UpdateLayout()
    $folder=$grid.Children[1]
    Drop-Sample $folder $sample ($folder.ActualWidth/2)
    Confirm-Result ($catalog[0].Children.Contains($sample)) 'Drop in center adds to folder'
    $null=$cfg.Load()
    $saved=$cfg.GetType().GetProperty('Catalog',$flags).GetValue($cfg)
    Confirm-Result ($saved[0].Children[4].Path -eq $sample.Path) 'Folder order persists after reload'
    $query.Text='Pin me'
    $query.Clear()
    $next=$ct.GetField('_next',$flags).GetValue($center)
    Confirm-Result $next.AllowDrop 'Drag across pages using the page buttons'
    $moveAcross=$grid.Children[1].Tag
    Drop-Sample $next $moveAcross 5
    Confirm-Result ($grid.Children[0].Tag -eq $moveAcross) 'Drop on next page puts item at its start'
    $prev=$ct.GetField('_prev',$flags).GetValue($center)
    Drop-Sample $prev $moveAcross 5
    Confirm-Result ($grid.Children[$grid.Children.Count-1].Tag -eq $moveAcross) 'Drop on previous page restores item to its end'
    $rootApp=$pins[1]
    $catalogLeaf=$catalog | Where-Object Path -eq $rootApp.Path | Select-Object -First 1
    $type.GetMethod('ChangeCatalog',$flags).Invoke($dock,@([Action]{ $null=$catalog.Remove($catalogLeaf) }))
    $type.GetMethod('Edit',$flags).Invoke($dock,@([Action]{ $null=$pins.Remove($rootApp) },$true,$true,$false))
    $type.GetMethod('UndoLastEdit',$flags).Invoke($dock,@())
    Confirm-Result ($pins[1].Path -eq $rootApp.Path -and !($catalog | Where-Object Path -eq $rootApp.Path)) 'Undo unpin respects explicit catalog removal'
    $center.Close()
    Confirm-Result (!$type.GetField('_appCenter',$flags).GetValue($dock)) 'Release app center on close'
    $dock.Close()
    $dock=$null
    $all=$cfg.Load()
    $all.Clear()
    1..40 | ForEach-Object {
        $appItem=[TuckDock.Models.DockItem]::new()
        $appItem.Path="Example$_.lnk"
        $appItem.Name="Example $_"
        $all.Add($appItem)
    }
    $cfg.GetType().GetMethod('IncludeNewPins',$flags).Invoke($cfg,@([Collections.Generic.List[TuckDock.Models.DockItem]]::new(),$all.PSObject.BaseObject))
    $all.Clear()
    $cfg.Save($all)
    $dock=[TuckDock.Views.DockWindow]::new($dir)
    $dock.Settings=[TuckDock.Services.AppSettings]::new($dir)
    $dock.Settings.Status=$dock.Settings.Running=$false
    $dock.Opacity=0
    $dock.Show()
    $panel=$type.GetField('_panel',$flags).GetValue($dock)
    Press-Tile ($panel.Children | Where-Object Name -eq 'AppCenter')
    $center=$type.GetField('_appCenter',$flags).GetValue($dock)
    $ct.GetField('_query',$flags).GetValue($center).Text='Example 1'
    $found=$ct.GetField('_grid',$flags).GetValue($center).Children[0].Tag
    Confirm-Result ($found.Path -eq 'Example1.lnk') 'Find the oldest of forty after reopening an empty dock'
    Drop-Sample $dock.Content $found 1
    $pinned=$cfg.Load()
    Confirm-Result ($pinned.Count -eq 1 -and $pinned[0].Path -eq 'Example1.lnk') 'Re-pin oldest entry after reopening'
} finally {
    if($dock){$dock.Close()}
    $app.Shutdown()
    foreach($leaf in 'dock.txt','dock.txt.bak','dock.txt.tmp'){
        $file=Join-Path $dir $leaf
        if([IO.File]::Exists($file)){[IO.File]::Delete($file)}
    }
    if([IO.Directory]::Exists($dir) -and ![IO.Directory]::GetFileSystemEntries($dir).Length){[IO.Directory]::Delete($dir)}
}

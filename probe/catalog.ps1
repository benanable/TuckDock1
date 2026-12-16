param([Parameter(Mandatory=$true)][string]$Exe,[string]$Shot,[string]$AllShot)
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
function Wait-Ui([int]$ms) {
    $until=[datetime]::UtcNow.AddMilliseconds($ms)
    do { [Windows.Threading.Dispatcher]::CurrentDispatcher.Invoke([action]{},[Windows.Threading.DispatcherPriority]::Background); Start-Sleep -Milliseconds 20 } while ([datetime]::UtcNow -lt $until)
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
    # 先注入确定性示例应用源（不含任何本机隐私软件），覆盖真实异步扫描链路
    $entryType=$asm.GetType('TuckDock.Services.ScanEntry')
    $catType=$asm.GetType('TuckDock.Services.ScanCategory')
    $centerType=$asm.GetType('TuckDock.Views.AppCenterWindow')
    $listType=[Collections.Generic.List`1].MakeGenericType($entryType)
    $sampleSource=[Activator]::CreateInstance($listType)
    function Add-Sample($name,$path,$rel,$cat) {
        $e=[Activator]::CreateInstance($entryType)
        $entryType.GetField('Name',$flags).SetValue($e,$name)
        $entryType.GetField('Path',$flags).SetValue($e,$path)
        $entryType.GetField('Menu',$flags).SetValue($e,'个人')
        $entryType.GetField('RelDir',$flags).SetValue($e,$rel)
        $entryType.GetField('Category',$flags).SetValue($e,[Enum]::Parse($catType,$cat))
        [void]$sampleSource.Add($e)
    }
    $sysDir=$env:SystemRoot+'\System32'
    Add-Sample 'PowerShell' (Join-Path $sysDir 'WindowsPowerShell\v1.0\powershell.exe') 'Windows PowerShell' 'Recommended'
    Add-Sample '命令提示符' (Join-Path $sysDir 'cmd.exe') 'Windows 系统' 'Recommended'
    Add-Sample 'Visual Studio Code' (Join-Path $sysDir 'notepad.exe') 'Visual Studio Code' 'Recommended'
    Add-Sample 'MATLAB 仿真' (Join-Path $sysDir 'calc.exe') 'MATLAB' 'Recommended'
    Add-Sample 'Microsoft Edge' (Join-Path $sysDir 'mstsc.exe') '' 'Recommended'
    Add-Sample 'QQ 通讯' (Join-Path $sysDir 'charmap.exe') '' 'Recommended'
    Add-Sample 'WPS 办公' (Join-Path $sysDir 'write.exe') '' 'Recommended'
    Add-Sample '记事本' (Join-Path $sysDir 'notepad.exe') 'Windows 附件' 'Recommended'
    Add-Sample '任务管理器' (Join-Path $sysDir 'taskmgr.exe') 'Windows 系统' 'Recommended'
    Add-Sample '计算器' (Join-Path $sysDir 'calc.exe') 'Windows 附件' 'Recommended'
    Add-Sample '屏幕截图' (Join-Path $sysDir 'SnippingTool.exe') 'Windows 附件' 'Recommended'
    Add-Sample 'Steam 游戏' (Join-Path $sysDir 'magnify.exe') 'Steam' 'Recommended'
    Add-Sample 'PotPlayer 影音' (Join-Path $sysDir 'osk.exe') '' 'Recommended'
    Add-Sample '卸载示例程序' (Join-Path $sysDir 'msiexec.exe') '' 'Maintenance'

    $loaderDelegate=[Func[object]]{ $sampleSource }
    # 构造强类型 Func<List<ScanEntry>>
    $funcType=[Func`1].MakeGenericType($listType)
    $expr=[Linq.Expressions.Expression]::Lambda($funcType,[Linq.Expressions.Expression]::Constant($sampleSource,$listType))
    $centerType.GetProperty('DefaultSourceLoader',$static).SetValue($null,$expr.Compile())

    Press-Tile $button
    $center=$type.GetField('_appCenter',$flags).GetValue($dock)
    $ct=$center.GetType()
    Wait-Ui 250
    $center.UpdateLayout()

    $grid=$ct.GetField('_grid',$flags).GetValue($center)
    $cards=$ct.GetField('_cards',$flags).GetValue($center)
    $scroll=$ct.GetField('_scroll',$flags).GetValue($center)
    $query=$ct.GetField('_query',$flags).GetValue($center)

    Confirm-Result ($center.IsVisible -and $grid.Children.Count -eq 18) 'My Apps renders all entries in scrollable grid'
    $end=[datetime]::UtcNow.AddSeconds(4)
    do {
        [Windows.Threading.Dispatcher]::CurrentDispatcher.Invoke([action]{},[Windows.Threading.DispatcherPriority]::Background)
        $images=@($grid.Children | Where-Object { $_.Child.Children[0].Children[0] -is [Windows.Controls.Image] })
        Start-Sleep -Milliseconds 25
    } while($images.Count -lt 9 -and [datetime]::UtcNow -lt $end)
    Confirm-Result ($images.Count -ge 4) 'Background icon extraction populates icons'

    # 检查 2x2 文件夹缩略图存在
    $folderArt=$grid.Children[0].Child.Children[0].Children[0]
    Confirm-Result ($folderArt -is [Windows.Controls.Border] -and $folderArt.Child -is [Windows.Controls.Primitives.UniformGrid]) 'Folder renders 2x2 thumbnail preview'

    # 检查滚动能力（滚轮向下滚动）
    $center.UpdateLayout()
    Confirm-Result ($scroll.ScrollableHeight -gt 0) 'My Apps supports vertical scrolling'
    $wheel=[Windows.Input.MouseWheelEventArgs]::new([Windows.Input.Mouse]::PrimaryDevice,0,-120)
    $wheel.RoutedEvent=[Windows.Input.Mouse]::PreviewMouseWheelEvent
    $center.RaiseEvent($wheel)
    $center.UpdateLayout()
    Confirm-Result ($scroll.VerticalOffset -gt 0) 'Mouse wheel scrolls content vertically'
    $scroll.ScrollToTop()
    Wait-Ui 120
    if($Shot){ $asm.GetType('TuckDock.AppHost').GetMethod('SaveWindowRender',$static).Invoke($null,@($center,$Shot)) }

    # 切换到「全部应用」页签：默认显示语义类别卡片
    $ct.GetMethod('SwitchTab',$flags).Invoke($center,@($true))
    $center.UpdateLayout()
    Wait-Ui 500
    Confirm-Result ($scroll.Content -eq $cards -and $cards.Children.Count -ge 4) 'All Apps defaults to semantic category cards'
    if($AllShot){ $asm.GetType('TuckDock.AppHost').GetMethod('SaveWindowRender',$static).Invoke($null,@($center,$AllShot)) }

    # 点击第一张类别卡片进入该类网格
    $firstCard=$cards.Children[0]
    $up=[Windows.Input.MouseButtonEventArgs]::new([Windows.Input.Mouse]::PrimaryDevice,0,[Windows.Input.MouseButton]::Left)
    $up.RoutedEvent=[Windows.Input.Mouse]::MouseUpEvent
    $firstCard.RaiseEvent($up)
    $center.UpdateLayout()
    Confirm-Result ($scroll.Content -eq $grid -and $grid.Children.Count -ge 1) 'Clicking category card opens its app grid'

    # 返回类别卡片后切换到列表模式（辅助项默认隐藏）
    $ct.GetField('_back',$flags).GetValue($center).RaiseEvent([Windows.RoutedEventArgs]::new([Windows.Controls.Button]::ClickEvent))
    Confirm-Result ($scroll.Content -eq $cards) 'Back returns to category cards'
    $ct.GetMethod('SetAllView',$flags).Invoke($center,@($true))
    Confirm-Result ($scroll.Content -eq $grid -and $grid.Children.Count -eq 13) 'List view hides auxiliary entries by default'
    $auxBtn=$ct.GetField('_auxToggle',$flags).GetValue($center)
    Confirm-Result ($auxBtn.Visibility -eq 'Visible') 'Auxiliary toggle shows filtered count'
    $auxBtn.RaiseEvent([Windows.RoutedEventArgs]::new([Windows.Controls.Button]::ClickEvent))
    Confirm-Result ($grid.Children.Count -eq 14) 'Toggling auxiliary reveals maintenance item'
    $auxBtn.RaiseEvent([Windows.RoutedEventArgs]::new([Windows.Controls.Button]::ClickEvent))

    # 全局跨源搜索（既能搜到「我的应用」嵌套项，也能搜到「全部应用」源项）
    $query.Text='课程'
    Confirm-Result ($grid.Children.Count -eq 1 -and $grid.Children[0].Tag.Path -eq 'write.exe') 'Unified search finds nested item in My Apps'
    $query.Text='MATLAB'
    Confirm-Result ($grid.Children.Count -eq 1 -and $grid.Children[0].Tag.Name -like '*MATLAB*') 'Unified search finds item in All Apps source'
    $query.Text='no results'
    Confirm-Result ($grid.Children.Count -eq 0) 'No stale search results'
    $query.Clear()

    # 切回「我的应用」验证文件夹进入、返回、拖放到主栏、排序、合并与持久保存
    $ct.GetMethod('SwitchTab',$flags).Invoke($center,@($false))
    Press-Tile $grid.Children[0]
    Confirm-Result ($grid.Children.Count -eq 4) 'Folder navigation in My Apps'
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
    Confirm-Result ($catalog[0] -eq $sample) 'Drag to leading edge reorders My Apps'
    $center.UpdateLayout()
    $folder=$grid.Children[1]
    Drop-Sample $folder $sample ($folder.ActualWidth/2)
    Confirm-Result ($catalog[0].Children.Contains($sample)) 'Drop in center adds to folder'
    $null=$cfg.Load()
    $saved=$cfg.GetType().GetProperty('Catalog',$flags).GetValue($cfg)
    Confirm-Result ($saved[0].Children[4].Path -eq $sample.Path) 'Folder order persists after reload'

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

    # 验证旧数据大量条目在滚动网格与搜索中的恢复能力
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
    if($centerType){$centerType.GetProperty('DefaultSourceLoader',$static).SetValue($null,$null)}
    if($dock){$dock.Close()}
    $app.Shutdown()
    foreach($leaf in 'dock.txt','dock.txt.bak','dock.txt.tmp'){
        $file=Join-Path $dir $leaf
        if([IO.File]::Exists($file)){[IO.File]::Delete($file)}
    }
    if([IO.Directory]::Exists($dir) -and ![IO.Directory]::GetFileSystemEntries($dir).Length){[IO.Directory]::Delete($dir)}
}

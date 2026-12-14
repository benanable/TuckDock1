# TuckDock 0.2.0 Preview 3

Windows 10/11 主屏的应用启动栏和独立状态区。当前为预发布版，双击图形程序即可启动，无需保留终端。开机自启默认关闭。

[免安装版 ZIP](https://github.com/theGu218/TuckDock/releases/download/v0.2.0-preview.3/TuckDock-0.2.0-preview.3-portable.zip) · [安装程序](https://github.com/theGu218/TuckDock/releases/download/v0.2.0-preview.3/TuckDock-0.2.0-preview.3-setup.exe) · [发布说明与校验值](https://github.com/theGu218/TuckDock/releases/tag/v0.2.0-preview.3)

**从旧版升级**请先退出旧版。首次打开“设置 → 常规”，可选“应用新版推荐布局”或“保留当前布局”。前者启用智能避让，采用 44 大小的图标、跟随系统明暗的玻璃背景和 22 圆角，收起两个显隐按钮。两种选择均保留已有应用、文件夹和系统显隐偏好。

![主栏](docs/dock-window.png)　![状态区](docs/dock-window.status.png)

## 上手

1. 退出旧版后双击试用目录中的 `TuckDock.exe`，使用普通用户权限。开机自启默认关闭。
2. 把桌面快捷方式拖到栏内。蓝线表示插入位置。在另一个图标中心停约 0.4 秒，出现蓝框后松手即可合并。已有组可以直接接收文件。
3. 点击文件夹在图标上方展开，双击标题改名。点 ×、再次点击同一图标、点外部或按 Esc 收起。组内图标可拖回主栏，也可右键选“移出到 Dock”。右键文件夹可改名，取消固定文件夹会展开其内容。
4. 默认保留桌面原件。向桌面拖出提供快捷方式副本。也可右键“发送到桌面”。右键空白处可撤销上一次纯布局操作。
5. 放大镜调用 Windows 搜索。原有桌面 Office 搜索移到右键菜单。小圆点表示检测到运行窗口，点击可激活、最小化或从列表选择。图标过多时横向滚动鼠标滚轮。
6. 点齿轮、托盘菜单或右键主栏空白处进入设置。“桌面与任务栏”可切换桌面图标和主屏系统任务栏，也可单独显示两个快捷按钮。蓝色表示已隐藏。
7. 点网络或声音调用快捷面板，滚轮调音量，右键音量静音。点日期调用通知和日历。点 ∧ 开关 Windows 原生隐藏图标面板。若系统未提供入口，可通过右键菜单手动临时显示任务栏 15 秒。
8. 右键主栏空白处可恢复本次隐藏的桌面和任务栏，或选择“退出 TuckDock”。异常退出时重新启动同一版本，可根据恢复标记重试。

正常退出会恢复由程序隐藏的项目，下次启动再应用记住的选择。点“恢复桌面与任务栏”会清除隐藏偏好。异常退出后检测到残留记录时，首次重启优先恢复，不自动隐藏。

## 悬浮和避让

主栏居中，状态区靠右，底部留出 10 个逻辑像素。新配置默认智能避让，窗口遮住哪一栏就收起哪一栏。鼠标停在对应栏下方的屏幕底边约 150 毫秒即可唤出，移开约 0.8 秒收起。前台无边框全屏时抑制触底唤出。设置的 Dock 页也可选始终显示或定时自动隐藏，状态区可单独定时收起。外观页可自选颜色，将不透明度设为 0 可去掉背景和阴影。

仅在主屏底部预留区与系统任务栏边界一致时临时释放空间，并调整严格贴合旧工作区的最大化窗口。普通窗口、分屏布局和其他工具栏保持原样。某些应用会自行限制窗口尺寸。原生托盘入口依赖 Windows 提供的辅助功能控件，目前适配中英文按钮名称。Windows 10 和部分游戏的全屏识别仍待验证。

![桌面与任务栏设置](docs/dock-window.desktop.png)

## 收纳与回退

“拖入时收纳桌面快捷方式”默认关闭。开启后，仅移动个人桌面根目录里的普通 `.lnk` 和 `.url`，不移动文档、程序本体和公共桌面项目。收纳的入口可通过“发送到桌面”还原并继续固定，亦可取消固定并还原。同名时追加序号。涉及文件移动的操作不参与布局撤销。

配置位于 `%APPDATA%\TuckDock`，无法写入时回退到程序目录的 `data`。收纳目录为其中的 `Shortcuts`，设置中可以直接打开。切回旧版前先还原收纳的快捷方式，备份整个配置目录并正常退出。保留旧版 `dock.txt` 缩进格式，旧版经低完整性启动时可能使用了另一个数据目录，试用版不自动覆盖或合并它。

## 编译和复查

使用 .NET SDK 10、C# 12、WPF 和 .NET Framework 4.8。若工程目录继承 Low 标签，使用自己的普通用户输出目录。建议先关闭运行中的版本。

```powershell
$env:TUCKDOCK_OUTPUT = Join-Path $env:USERPROFILE 'Downloads\TuckDock-0.2.0-preview.3'
.\build.ps1
.\tests\run-tests.ps1
.\verify.ps1
$exe = Join-Path $env:TUCKDOCK_OUTPUT 'TuckDock.exe'
& $exe --integrity | Out-String
powershell.exe -NoProfile -STA -File .\probe\preview.ps1 -Exe $exe
Start-Process -FilePath $exe -ArgumentList '--once' -Wait -WindowStyle Hidden
```

可选的 `probe/visibility.ps1` 使用独立测试目录，会短时操作真实桌面和任务栏。仅在两者均可见且程序已退出时运行，参数与 `probe/preview.ps1` 相同。

另有两项交互检查，参数同上。运行 `probe/shell.ps1` 会短暂隐藏、恢复主屏任务栏并开关原生托盘面板。运行 `probe/avoidance.ps1` 需要无遮挡的测试区域，鼠标请离开屏幕底部。可用 `-Offset` 将测试窗口水平平移到空闲区域，单位为逻辑像素。

生成免安装包时运行 `.\publish.ps1`，它会逐项校验 ZIP 内的内容。生成安装包需要 Inno Setup，本次使用 7。自定义输出目录时，请为编译器传入 `"/DBuildDir=$env:TUCKDOCK_OUTPUT"` 和 `installer.iss`。

未指定输出路径时使用 `bin`。正常运行需要 `Medium`。验证截图仅渲染应用自身，使用隔离配置。详见 [计划](docs/PLAN.md)、[验证记录](docs/VERIFICATION.md) 和 [MIT 许可](LICENSE)。

# 源码导航

项目使用 C# 12、WPF 和 .NET Framework 4.8。构建使用 .NET SDK 10。界面主要由 C# 创建，系统功能通过 Windows 接口调用，通知区域图标使用 WinForms 的 `NotifyIcon`。

## 按问题找入口

| 要查什么 | 从哪里开始 | 继续看哪里 |
| --- | --- | --- |
| 双击启动、单实例、正常退出 | [Program.cs](../src/Program.cs) | [AppHost.cs](../src/AppHost.cs) 创建窗口、托盘并处理启动恢复 |
| 主栏布局与状态区 | [DockWindow.cs](../src/Views/DockWindow.cs) | [DockPanel.cs](../src/Views/DockPanel.cs) 排列入口，[StatusWindow.cs](../src/Views/StatusWindow.cs) 管理状态区 |
| 应用中心 | [AppCenterWindow.cs](../src/Views/AppCenterWindow.cs) | [AppCatalog](../src/Models/AppCatalog.cs) 管理收录、搜索与去重，[DockWindow.Catalog](../src/Views/DockWindow.Catalog.cs) 对接主栏与拖放，[ProgramShortcuts](../src/Services/ProgramShortcuts.cs) 在用户确认后扫描开始菜单 |
| 自动收纳 | [DockLayout.cs](../src/Services/DockLayout.cs) | [ArrangeApps](../src/Views/DockWindow.System.cs) 先按完整固定列表去重，再分配主栏和「更多」。[FolderWindow](../src/Views/FolderWindow.cs) 复用网格，拖放仍指向真实列表 |
| 多窗口预览 | [DockWindow.Preview.cs](../src/Views/DockWindow.Preview.cs) | [ForegroundTracker](../src/Services/ForegroundTracker.cs) 记录近期句柄，[WindowHistory](../src/Services/WindowHistory.cs) 选择目标，[WindowPreview](../src/Views/WindowPreview.cs) 管理卡片与 [DWM 注册](../src/Services/WindowThumbnail.cs) |
| 悬停、收放、避让 | [HoverMotion.cs](../src/Views/HoverMotion.cs) | [DockMotion.cs](../src/Views/DockMotion.cs) 和 [AutoHideController.cs](../src/Views/AutoHideController.cs) |
| 启动与切换窗口 | [DockWindow.System.cs](../src/Views/DockWindow.System.cs) | [ShellActions.cs](../src/Services/ShellActions.cs) 枚举窗口，[LaunchCoordinator.cs](../src/Services/LaunchCoordinator.cs) 选择动作，[ItemLauncher.cs](../src/Services/ItemLauncher.cs) 请求启动 |
| 拖动、分组与恢复 | [DockWindow.Drag.cs](../src/Views/DockWindow.Drag.cs) | [DockTree.cs](../src/Models/DockTree.cs) 处理层级，[ShortcutStore.cs](../src/Services/ShortcutStore.cs) 处理文件移动，[DockWindow.Pins.cs](../src/Views/DockWindow.Pins.cs) 恢复固定项 |
| 文件夹与点外收起 | [FolderWindow.cs](../src/Views/FolderWindow.cs) | [OutsideClickMonitor.cs](../src/Views/OutsideClickMonitor.cs) 监听鼠标，[FolderClick.cs](../src/Services/FolderClick.cs) 判断按下和松开位置 |
| 图标与搜索 | [IconService.cs](../src/Services/IconService.cs) | [IconNormalizer.cs](../src/Services/IconNormalizer.cs) 处理留白。[DesktopSearchService.cs](../src/Services/DesktopSearchService.cs) 只负责桌面 Office 搜索 |
| 桌面与任务栏 | [VisibilityController.cs](../src/Services/VisibilityController.cs) | [TaskbarWorkArea.cs](../src/Services/TaskbarWorkArea.cs) 处理工作区，[NativeTray.cs](../src/Services/NativeTray.cs) 调用原生托盘 |

## 两类配置和恢复标记

- [DockConfigService.cs](../src/Services/DockConfigService.cs) 管理数据目录和 `dock.txt`。固定布局、最近取消固定记录与应用清单一起原子保存，收纳的快捷方式存入 `Shortcuts`。清单使用 `[apps-v1]` 行，`-` 表示主动清空。缺少此行的旧布局从固定项和最近记录初始化。若仅清单解析失败，先从备份读取清单，保留当前主栏。
- [AppSettings.cs](../src/Services/AppSettings.cs) 管理 `settings.txt`。启动时区分普通加载、跳过无效字段、备份和默认值。新配置有首尾标记以检查截断。恢复期间关闭桌面与任务栏自动隐藏。[SettingsWindow.cs](../src/Views/SettingsWindow.cs)、主栏和托盘共用 `DockWindow.SavePreferences`。保存失败保留修改供重试。首次恢复写回不覆盖备份。读取时文件被占用须用户主动重试，替换时将原文件保留为 `.original`。开机启动项由 [AutoStartService.cs](../src/Services/AutoStartService.cs) 单独处理。打开通用设置时核对启动命令，用户选择修正后才写入。
- `icons-hidden.flag` 和 `taskbar-hidden.flag` 用于异常恢复。排查可见性问题时，分别核对磁盘偏好、恢复标记和系统实际状态。

配置位置与回退方法见 [README](../README.md)。测试入口为 [tests](../tests/) 和 [probe](../probe/)，执行条件见[开发规范](../CONTRIBUTING.md)。

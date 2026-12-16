# TuckDock 新窗口交接

> **2026-12-17 · 先读这里**　TuckDock 是 Windows 主屏上的悬浮应用栏和独立状态区。当前公开版为 `0.2.0-preview.8`；`main` 分支已完成 `preview.9` 候选全部核心改进并逐块通过 CI（原生托盘 `∧` 修复、应用中心双页签/滚轮/智能过滤与去重、全屏/最大化下沉与有窗快收/桌面慢收、主栏 D1–D4 左移缩放与 2×2 叠放图标、设置窗口 S1–S3 Win11 卡片化与档位化），待用户实机体验确认后定版。

## 一分钟接手

1. 工作区可能打开在仓库的上一级。进入有 `TuckDock.csproj` 和 `.git` 的 `tuckdock` 目录，先执行 `git status -sb`、`git log -5 --oneline`。交接时分支为 `main`，仓库为 [theGu218/TuckDock](https://github.com/theGu218/TuckDock)。本机未跟踪的 `意见文件.md` 是用户提供的分析材料，保留原样，别随提交带上。
2. 发布与回滚：公开 tag v0.2.0-preview.8；回滚参照 [回滚地图](REVERT-MAP-0.2.0-preview.8.md)；提交按块原子（见 CONTRIBUTING 硬规则）。实测边界见[验证记录](VERIFICATION.md)。
3. 使用简体中文，遵循用户提供的 AGENTS.md 和[开发规范](../CONTRIBUTING.md)。下一阶段先确认右下角状态区单独触底和真全屏保护。不要重复实现已经完成的功能。

下面是 Preview 6 的历史验收项，Preview 7 的四项 P0 见[开发计划](PLAN.md)。

| 编号 | 用户要解决的问题 | 交接时进度 |
| --- | --- | --- |
| P0-01 | 开机启动后按偏好隐藏任务栏 | 已推送，已测保存、重读、隐藏和恢复，待真实重启登录 |
| P0-02 | 静止、边缘微动或窗口列表刷新时图标抖动 | 已推送，已测边缘、气泡、刷新与折返，待实体鼠标长时体验 |
| P0-03 | 相邻图标形成明显、连贯的水滴弧线 | 已推送，默认两级约 61% 和 22%，待用户体验[实际效果](dock-window.hover.png) |
| **P0-04** | **主栏放不下时自动收纳到「更多」** | 已实现，保留滚动模式。待跨缩放与真实拖放体验 |
| **P0-05** | **多窗口应用快速切换与缩略图预览** | 已实现，已测两个同名示例窗口。待实际 QQ 体验 |

**版本边界**　[Preview 8](https://github.com/theGu218/TuckDock/releases/tag/v0.2.0-preview.8) 为当前公开包；上一公开包为 [Preview 7](https://github.com/theGu218/TuckDock/releases/tag/v0.2.0-preview.7)，回退使用升级前的备份。自动更新已取消，升级靠手动下载。

**本机试用版**　`%USERPROFILE%\Downloads\TuckDock-Preview7-checks\TuckDock.exe`。验证使用隔离数据和模拟启动项，不替换用户的开机自启。确认实际进程路径，避免旧进程占用单实例。

## 应用中心

从九宫格或主栏右键菜单进入[应用中心](../src/Views/AppCenterWindow.cs)。清单按入口路径收录，跨组搜索，支持文件夹、分页和拖回主栏。主栏固定时检查嵌套项，保留带参数的快捷方式。清单和主栏独立排序。开始菜单只在确认导入后扫描，放大镜仍打开 Windows 搜索。

## Preview 6 的实现边界

- [主栏容量](../src/Services/DockLayout.cs) 先考虑状态区和宽度上限，再缩小最多 8 个逻辑像素。默认下限 36，极窄时工具也可进入「更多」。固定项、运行项与工具都用原始模型，窗口变化不保存布局。检查[网格](../src/Views/FolderWindow.cs)和[拖放](../src/Views/DockWindow.Drag.cs)时注意完整列表的索引。
- [多窗口切换](../src/Views/DockWindow.System.cs) 单击时重新枚举，依据前台记录选择仍存在的窗口。前台已是该应用时打开面板。悬停约 400 毫秒显示[预览](../src/Views/WindowPreview.cs)，可设为仅标题。滚轮在横向浏览模式下优先滚动主栏。仅示例窗口用于测试，不保存真实窗口图像。
- 仍需手动复核真实登录、长时间鼠标悬停、拖回排序、QQ 通话、保存确认及混合缩放。更多细节见[源码导航](ARCHITECTURE.md)和[验收条件](PLAN.md)。

## 项目构成与已有行为

项目采用 C# 12、WPF、.NET Framework 4.8，使用 .NET SDK 10 构建。界面主要由 C# 创建。[项目文件](../TuckDock.csproj) 使用 `WinExe`，正常启动无需终端。托盘使用 WinForms 的 `NotifyIcon`。更完整的文件映射见[源码导航](ARCHITECTURE.md)，改交互前先看[产品与交互约定](DESIGN.md)。

| 模块 | 从哪里读 | 已有行为和约束 |
| --- | --- | --- |
| 启动与退出 | [Program](../src/Program.cs) → [AppHost](../src/AppHost.cs) → [DockWindow](../src/Views/DockWindow.cs) | 单实例、恢复上次状态、读设置、初始化主栏和[托盘](../src/Views/TrayIcon.cs)。首次渲染后按条件应用显隐偏好 |
| 主栏与状态区 | [StatusWindow](../src/Views/StatusWindow.cs)、[AutoHideController](../src/Views/AutoHideController.cs)、[DockAvoidance](../src/Services/DockAvoidance.cs) | 底部居中主栏和右侧状态区分别避让窗口。支持定时收起、触底唤出、全屏保护。放大镜打开 Windows 搜索，右键的桌面 Office 搜索是独立功能 |
| 悬停与收放 | [HoverMotion](../src/Views/HoverMotion.cs)、[HoverProfile](../src/Services/HoverProfile.cs)、[DockMotion](../src/Views/DockMotion.cs)、[WavePlan](../src/Services/WavePlan.cs) | 单图标、柔和、波浪三种悬停模式。只改变图像，保持底板、命中区和运行点不动。逐项跃起和下沉由独立动画层处理。尊重系统动画开关 |
| 拖放与文件夹 | [DockTree](../src/Models/DockTree.cs)、[FolderWindow](../src/Views/FolderWindow.cs)、[OutsideClickMonitor](../src/Views/OutsideClickMonitor.cs) | 支持排序、分组、改名、解散、点外关闭。外部原目标仍收到点击，保护重命名、右键和拖入操作。取消固定可从最近 30 项找回 |
| 图标与设置 | [IconService](../src/Services/IconService.cs)、[IconNormalizer](../src/Services/IconNormalizer.cs)、[SettingsWindow](../src/Views/SettingsWindow.cs)、[应用管理](../src/Views/SettingsWindow.Apps.cs) | 已修复部分游戏图标缩在左上角。支持重新固定系统入口、选择应用启动策略。仅驻留托盘时可能提示用户从托盘打开 |
| 系统显隐 | [LogonSession](../src/Services/LogonSession.cs)、[VisibilityController](../src/Services/VisibilityController.cs)、[TaskbarWorkArea](../src/Services/TaskbarWorkArea.cs)、[NativeTray](../src/Services/NativeTray.cs) | 区分重新登录与同次登录崩溃，后者或时间未知时有标记则优先恢复。启动最多尝试 16 次，约两秒一次。正常退出恢复本次接管的项目。∧ 打开原生托盘面板，临时显示 15 秒是手动选项 |

### 数据与恢复

- [DockConfigService](../src/Services/DockConfigService.cs) 默认使用 `%APPDATA%\TuckDock`，不可写时回退到程序旁的 `data`。布局、最近取消固定记录和完整应用清单共用 `dock.txt`。[AppSettings](../src/Services/AppSettings.cs) 管理 `settings.txt`，读取失败时先尝试备份，恢复时取消隐藏选择，未保存项可在设置顶部重试。[开机启动项](../src/Services/AutoStartService.cs) 另行管理。
- 区分三件事。拖入默认只固定入口。用户主动开启的[桌面快捷方式收纳](../src/Services/ShortcutStore.cs)可能把符合条件的快捷方式移入 `Shortcuts`。「更多」只改变哪一格显示在哪个面板。
- `icons-hidden.flag`、`taskbar-hidden.flag` 用于恢复，任务栏标记还涉及工作区。排查时分开核对磁盘偏好、恢复标记和实际可见状态，勿直接清空数据目录或删除标记。右键主栏空白处或托盘可选「恢复桌面与任务栏」。该操作也会清除记住的隐藏偏好。

## 后续计划

按[路线图](ROADMAP.md)，P1 复查最大化和真全屏、右下角独立触底、多窗口焦点、应用中心及主栏收纳。图标中下部抖动等待新版复现。

应用中心待体验实体鼠标跨页拖放、实际开始菜单导入和慢速路径。框架迁移、多屏独立 Dock、插件、云同步和主题商店暂缓。

## 验证与交付

**本轮证据**　92 项单测、10 项设置检查和两组真实显隐检查通过。多窗口有完整通过记录，重复检查也有前台切换失败。详见[验证记录](VERIFICATION.md)。

**仍缺证据**　真实重启登录、实体鼠标长时悬停、Explorer 重启、异常退出和 Clash Verge 仅驻留托盘的实际体验。不要把模拟窗口、读取登录时间或短时启动当成上述场景已经通过。

在仓库根目录用 PowerShell 操作。以下供获准开发后使用。先核对 SDK、输出目录和 Dock 是否已退出。若仓库继承低完整性标签，可在当前会话设置 `TUCKDOCK_OUTPUT` 到普通用户可写目录，确认进程为 `Medium`。

```powershell
dotnet --version
.\build.ps1
.\tests\run-tests.ps1
$outputDir = if ($env:TUCKDOCK_OUTPUT) { $env:TUCKDOCK_OUTPUT } else { '.\bin' }
$exe = Join-Path $outputDir 'TuckDock.exe'
& $exe --integrity | Out-String
powershell.exe -NoProfile -STA -File .\probe\settings.ps1 -Exe $exe
powershell.exe -NoProfile -STA -File .\probe\catalog.ps1 -Exe $exe
powershell.exe -NoProfile -STA -File .\probe\preview.ps1 -Exe $exe
powershell.exe -NoProfile -STA -File .\probe\windows.ps1 -Exe $exe
.\verify.ps1
```

- `verify.ps1` 会写入 `docs/dock-window*.png`，先检查已有改动，实际打开截图复核。只用应用自身渲染的示例界面，避免私人内容进入仓库。
- [启动检查](../probe/launch.ps1)用短时辅助程序。[任务栏检查](../probe/shell.ps1)会短暂隐藏真实任务栏并开关托盘。[显隐检查](../probe/visibility.ps1)要求桌面图标和任务栏原本都可见。运行前核实现场，结束后确认恢复。不要沿用前一窗口中“Dock 已退出”的假设。
- 修复问题先复现，补失败测试再改。每小块自审差异、构建、测试、看图，更新[使用说明](../README.md)、[更新日志](../CHANGELOG.md)和验证记录。按开发规范分开提交代码与测试、文档与证据。纯文档可以单独提交。获准推送后逐次核对远端和 [CI](../.github/workflows/ci.yml)，纯文档需手动触发。
- 发布另行确认范围和版本。按开发规范核对项目与安装包版本、免安装包、安装包、SHA-256 清单、标签与回退方式。旧决策可查[历史归档](archive/README.md)。

## 下次更新交接时

用 [ISSUES.md](ISSUES.md) 核对遗漏和优先级，用 [PLAN.md](PLAN.md) 核对交互与验收，用 [ROADMAP.md](ROADMAP.md) 核对排期。三处有分歧时指出分歧，按用户最新决定更新。每次交接都要区分已讨论、已实现、已验证和已发布，并写明还有哪些真实场景没有覆盖。

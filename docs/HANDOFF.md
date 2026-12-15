# TuckDock 新窗口交接

> **2026-12-15 · 先读这里**　TuckDock 是 Windows 主屏上的悬浮应用栏和独立状态区。目标是让用户隐藏原生任务栏后，仍能快速找到应用、切换窗口、使用系统托盘，并能随时恢复桌面。当前最影响体验的两件事是 **图标太多时难找应用** 和 **QQ 有多个窗口时只能看文字菜单**。

## 一分钟接手

1. 工作区可能打开在仓库的上一级。进入有 `TuckDock.csproj` 和 `.git` 的 `tuckdock` 目录，先执行 `git status -sb`、`git log -5 --oneline`。交接时分支为 `main`，仓库为 [theGu218/TuckDock](https://github.com/theGu218/TuckDock)。本机未跟踪的 `意见文件.md` 是用户提供的分析材料，保留原样，别随提交带上。
2. **当前停在梳理任务和交接。** 用户希望先讨论，再分块动手。若新消息只有“接着上次”，先简述剩余两项和建议顺序。若用户已明确选定任务，沿用已确认的交互，列出范围、影响文件与验收条件，不重复询问已拍板的事项。
3. 用简体中文，先给结论，少用术语。遵循用户提供的 `AGENTS.md` 协作约定及[开发规范](../CONTRIBUTING.md)。只改约定范围。推送、发布、改系统配置分别核对授权。上次要求推送的工作已完成，未要求发布这一版。
4. **优先看下表，再读[开发计划](PLAN.md)的“已确认的交互方向”。** 上一轮误把计划中的“本轮 P0 验收”三条当成了全部 P0。[问题清单](ISSUES.md)中原有的自动收纳和多窗口切换一直是 P0，仍未实现。下表编号沿用最近一次讨论。

| 编号 | 用户要解决的问题 | 交接时进度 |
| --- | --- | --- |
| P0-01 | 开机启动后按偏好隐藏任务栏 | 已推送，已测保存、重读、隐藏和恢复，待真实重启登录 |
| P0-02 | 静止、边缘微动或窗口列表刷新时图标抖动 | 已推送，已测边缘、气泡、刷新与折返，待实体鼠标长时体验 |
| P0-03 | 相邻图标形成明显、连贯的水滴弧线 | 已推送，默认两级约 61% 和 22%，待用户体验[实际效果](dock-window.hover.png) |
| **P0-04** | **主栏放不下时自动收纳到「更多」** | **未实现。** 当前只有横向滚动 |
| **P0-05** | **多窗口应用快速切换与缩略图预览** | **未实现。** 当前多个窗口仍弹出标题菜单 |

**版本边界**　最近发布的 [v0.2.0-preview.5](https://github.com/theGu218/TuckDock/releases/tag/v0.2.0-preview.5) 对应 `c3a21c6`。本次交接前，主分支最近的功能修正是 [f82a84d](https://github.com/theGu218/TuckDock/commit/f82a84d)，验证记录在 [381fe83](https://github.com/theGu218/TuckDock/commit/381fe83)。前三项仅在开发代码中，项目版本字段仍为 Preview 5。

**本机试用版**　上一轮构建输出到 `%USERPROFILE%\Downloads\TuckDock-P0-checks\TuckDock.exe`，未替换安装版或开机启动路径。用户反馈“没有变化”时，先核对实际运行路径、构建来源和启动项。不要仅凭版本号、旧的 `bin` 或 `dist` 判断。

## 接下来怎么切分

以下是建议的实现顺序，具体排期等用户确认。两个功能可分别验收。建议先做 P0-04，因为它决定哪些位置显示应用、弹窗锚定在哪里，以及滚轮归谁处理。

### P0-04　应用多了也能快速找到

- **当前入口**　[DockWindow.RenderDock](../src/Views/DockWindow.cs) 依次加入工具、固定项、运行项，再绑定悬停。[Extras 和 RunningTiles](../src/Views/DockWindow.System.cs) 计算状态区避让、标记已固定应用并追加其余运行项。[DockPanel](../src/Views/DockPanel.cs) 按固定尺寸和间距排列，滚轮目前由主栏的 `ScrollViewer` 接收。
- **建议第一小步**　先把容量计算写成不依赖窗口的函数，输入可用宽度、工具数量、图标尺寸和间距、固定项与运行项，返回实际尺寸、主栏项和溢出项。先测刚好放满、多一项和大量入口。扣除边距和状态区，避免重复扣宽。主栏最大宽度、最小图标尺寸的具体默认值尚未定。
- **再接界面**　优先保留用户排列的固定项，必要时小幅缩小，仍放不下时为「更多」留一格。网格里能启动、切换、拖回排序。放得下时隐藏入口，保留旧滚动模式。悬停、拖动或面板操作期间保持位置稳定。
- **易漏点**　收纳仅改变展示。保留完整固定列表用于去重，防止已进入「更多」的固定应用又作为运行项出现。检查 [拖放代码](../src/Views/DockWindow.Drag.cs) 中可见位置与原列表索引的对应关系。不能因屏幕变窄而改写 `dock.txt`、移动桌面快捷方式或丢失入口。
- **验收**　切换状态区、缩放或改变运行窗口数量后，所有应用都能找到，顺序不乱。扩大可用宽度能自动恢复显示。检查文件夹与「更多」之间的拖放、菜单及自动隐藏。

### P0-05　从 QQ 主窗口和语音通话中直接选择

- **当前入口**　[OpenApp](../src/Views/DockWindow.System.cs) 点击时重新读窗口。[AppWindow](../src/Services/ShellActions.cs) 枚举和激活窗口，[LaunchCoordinator](../src/Services/LaunchCoordinator.cs) 决定启动、激活、托盘提示或等待，[ItemLauncher](../src/Services/ItemLauncher.cs) 执行启动。多窗口的旧入口是 `foreach (var win in windows) Option(...)`。
- **先做切换规则**　保留未运行、单窗口、后台驻留、强制新实例和带参数快捷方式的现有行为。多窗口单击优先返回最近使用的窗口，目标已在前台时建议展开选择面板。先用模拟窗口验证最近使用顺序、最小化和已经消失的窗口。不要依赖主栏两秒一次的刷新缓存判定点击目标。
- **再验证预览**　用两个无隐私内容的示例窗口验证 DWM 缩略图。计划悬停约 400 毫秒后出现卡片，移入面板保持展开。点卡片激活，点 × 只请求关闭对应窗口，保留应用自己的保存确认。无法预览时显示图标和标题，支持始终使用列表。收起时释放资源，不保存预览图。
- **验收**　覆盖同名窗口、快速划过、预览中关闭、点外和 Esc 收起。滚轮一次只触发一个动作，避免同时滚动主栏和切换窗口。复查文件夹内启动、右键菜单、托盘应用和防重复启动。真实 QQ 只用于人工体验，验证材料用示例窗口。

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

- [DockConfigService](../src/Services/DockConfigService.cs) 默认使用 `%APPDATA%\TuckDock`，不可写时回退到程序旁的 `data`。布局和最近取消固定记录共用 `dock.txt`。[AppSettings](../src/Services/AppSettings.cs) 管理 `settings.txt`，有备份文件不代表已实现损坏自动恢复。[开机启动项](../src/Services/AutoStartService.cs) 另行管理。
- 区分三件事。拖入默认只固定入口。用户主动开启的[桌面快捷方式收纳](../src/Services/ShortcutStore.cs)可能把符合条件的快捷方式移入 `Shortcuts`。未来「更多」只改变哪一格显示在哪个面板。
- `icons-hidden.flag`、`taskbar-hidden.flag` 用于恢复，任务栏标记还涉及工作区。排查时分开核对磁盘偏好、恢复标记和实际可见状态，勿直接清空数据目录或删除标记。右键主栏空白处或托盘可选「恢复桌面与任务栏」。该操作也会清除记住的隐藏偏好。

## 版本路线与尚未定案的取舍

[路线图](ROADMAP.md) 仍建议先保障设置保存，Preview 6 包含设置可靠性、收纳和多窗口。**最近一次讨论提出另一种排期，尚未获用户确认。** 下表记录该提议，避免新窗口将它误认为发版承诺。

| 阶段建议 | 范围 |
| --- | --- |
| Preview 6 | 先补 P0-04、P0-05，与已推送的前三项一起验收。若新偏好需要可靠保存，先讨论必要的最小改动 |
| Preview 7 | 设置写入失败提示与重试、备份恢复、自启动路径检查、应用中心、后台启动与异常恢复实测 |
| Preview 8 | 针对测量结果优化图标加载、滑块刷新和长期资源占用，改善桌面 Office 搜索与视觉一致性 |
| RC 1 → 0.2.0 | Windows 10/11、混合缩放、全屏、升级卸载及数据保留，验证完整发布包后评审稳定版 |

**应用中心**计划提供九宫格入口、搜索、分页、分组和拖回主栏，保留完整应用清单。它与仅展示溢出项的「更多」、仅保留 30 项的最近记录各有用途。清单如何持久化、如何兼容带参数的旧快捷方式和分组仍需设计。框架迁移、多屏独立 Dock、插件、云同步和主题商店暂缓。

## 验证与交付

**上一轮证据**　最终构建 0 警告、0 错误，70 项单元测试、86 项窗口检查、5 项任务栏检查、3 项启动检查通过。临时配置重读后，真实主屏工作区高度为 1368 → 1440 → 1368，见[验证记录](VERIFICATION.md)。此前 8 个提交均通过 CI，见[功能修正检查](https://github.com/theGu218/TuckDock/actions/runs/49484325623)和[验证记录检查](https://github.com/theGu218/TuckDock/actions/runs/49485027402)。这些是历史结果，改动后需重测。

**仍缺证据**　真实重启登录、实体鼠标长时悬停、Explorer 重启、异常退出和 Clash Verge 仅驻留托盘的实际体验。不要把模拟窗口、读取登录时间或短时启动当成上述场景已经通过。

在仓库根目录用 PowerShell 操作。以下供获准开发后使用。先核对 SDK、输出目录和 Dock 是否已退出。若仓库继承低完整性标签，可在当前会话设置 `TUCKDOCK_OUTPUT` 到普通用户可写目录，确认进程为 `Medium`。

```powershell
dotnet --version
.\build.ps1
.\tests\run-tests.ps1
$outputDir = if ($env:TUCKDOCK_OUTPUT) { $env:TUCKDOCK_OUTPUT } else { '.\bin' }
$exe = Join-Path $outputDir 'TuckDock.exe'
& $exe --integrity | Out-String
powershell.exe -NoProfile -STA -File .\probe\preview.ps1 -Exe $exe
.\verify.ps1
```

- `verify.ps1` 会写入 `docs/dock-window*.png`，先检查已有改动，实际打开截图复核。只用应用自身渲染的示例界面，避免私人内容进入仓库。
- [启动检查](../probe/launch.ps1)用短时辅助程序。[任务栏检查](../probe/shell.ps1)会短暂隐藏真实任务栏并开关托盘。[显隐检查](../probe/visibility.ps1)要求桌面图标和任务栏原本都可见。运行前核实现场，结束后确认恢复。不要沿用前一窗口中“Dock 已退出”的假设。
- 修复问题先复现，补失败测试再改。每小块自审差异、构建、测试、看图，更新[使用说明](../README.md)、[更新日志](../CHANGELOG.md)和验证记录。按开发规范分开提交代码与测试、文档与证据。纯文档可以单独提交。获准推送后逐次核对远端和 [CI](../.github/workflows/ci.yml)，纯文档需手动触发。
- 发布另行确认范围和版本。按开发规范核对项目与安装包版本、免安装包、安装包、SHA-256 清单、标签与回退方式。旧决策可查[历史归档](archive/README.md)。

## 下次更新交接时

用 [ISSUES.md](ISSUES.md) 核对遗漏和优先级，用 [PLAN.md](PLAN.md) 核对交互与验收，用 [ROADMAP.md](ROADMAP.md) 核对排期。三处有分歧时指出分歧，按用户最新决定更新。每次交接都要区分已讨论、已实现、已验证和已发布，并写明还有哪些真实场景没有覆盖。

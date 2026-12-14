# 验证记录

## 2026-12-14 · Preview 5 发布前复查

- Windows 11 普通权限运行。构建 0 警告、0 错误，`PASSED: 62  FAILED: 0`。WPF 检查 67 项。短时启动 `--once` 正常退出，退出码 0。
- 5 个现有游戏入口与 4 个通用图标样本全部居中。独立无窗口程序通过重复点击、关闭运行图标后优先复用、显式启动三项检查。
- 真实主屏工作区高度从 1368 扩展到 1440，已有和新建的最大化测试窗口均铺满。系统托盘面板开启和关闭期间任务栏没有弹出。检查后工作区恢复到 1368，桌面图标和任务栏恢复可见。主栏和状态区四组独立避让检查通过。
- 尚未验证 Windows 10、混合缩放、安装卸载、真实跨进程鼠标拖拽以及仅在托盘中运行的 Clash Verge。按键输入测试用模拟目标和真实 WPF 控件完成，未替用户操作其他软件。

| 功能 | 代码与测试 CI | 文档与截图 CI |
| --- | --- | --- |
| 图标 | [de2e3e7](https://github.com/theGu218/TuckDock/actions/runs/49240728473) | [38015bd](https://github.com/theGu218/TuckDock/actions/runs/49280241252) |
| 启动 | [142b5eb](https://github.com/theGu218/TuckDock/actions/runs/49281982117) | [18cdab7](https://github.com/theGu218/TuckDock/actions/runs/49282086781) |
| 悬停 | [0734358](https://github.com/theGu218/TuckDock/actions/runs/49282744534) | [ff98025](https://github.com/theGu218/TuckDock/actions/runs/49282838211) |
| 文件夹 | [5442e5d](https://github.com/theGu218/TuckDock/actions/runs/49284204734) | [92f3ab6](https://github.com/theGu218/TuckDock/actions/runs/49284467464) |

## Standards

对照 [开发规范](../CONTRIBUTING.md) 评审 Preview 4 到 `5442e5d` 的改动。以下项目已在 [a9eb91e](https://github.com/theGu218/TuckDock/actions/runs/49284866495) 复查。

1. 原文件夹改动只有窗口检查，缺少独立单元测试。已提取按键配对判断，覆盖空目标、内部、主栏、外部、左右键和跨窗口拖入。监听释放另有窗口检查。
2. 公共方法说明不完整。补上了鼠标监听注销说明和启动参数说明。
3. 单图标边界在界面和测试中不同。已统一使用最近图标的距离，补测间隙、边缘和超出范围的情况。
4. 新增的外部点击注释改为中文。

## Spec

对照 [本轮计划](PLAN.md) 评审。未发现明显超范围改动。

1. 在资源管理器按下鼠标时就收起会妨碍拖入。已复现并修正，外部按下、内部松开保留文件夹。失焦时若鼠标仍按下，等待松开后判断。
2. 图标缓存按下一次取图刷新。升级重启自动重取，运行中另行修改快捷方式时，已绘制的主栏图标可能要等下一次刷新才更新。没有增加常驻文件轮询。
3. 智能模式默认识别 Clash Verge，其他后台应用可选优先复用。带参数的快捷方式保留原启动请求，避免错误地合并不同任务。

规范评审共 4 项，重点是补齐点外收起单元测试。需求评审共 3 项，重点是避免拖入前误关弹窗。

## 2026-12-14 · Preview 5 文件夹

- 旧版在点击 Dock 空白处时没有保存标题并收起。修复后 60 项单元测试和 65 项 WPF 检查通过，见 [示例文件夹](dock-window.folder.png)。
- 通过 WPF 路由事件检查点击未被拦截、改名后目标控件保留、菜单和拖拽保护、再次点击原图标开关。验证鼠标监听注册和释放，并模拟外部窗口句柄检查不切换焦点的情况。未逐一实点各类第三方窗口。

## 2026-12-14 · Preview 5 悬停动画

- 60 项单元测试、53 项窗口检查通过。比较不同时间步长的阻尼轨迹，验证折返时速度连续以及回落后停止。分别检查三种模式，指针经过间隙时相邻图标具有相同的放大比例，主栏和点击区域不移动。
- 复现并修正鼠标离开后刷新入口导致动画停留的问题。不同刷新率显示器上的主观手感仍待试用反馈。

## 2026-12-14 · Preview 5 启动协调

- `probe/launch.ps1` 使用独立的短时无窗口程序。连续三次请求只创建一个进程，关闭运行图标显示后仍能识别后台进程，选择显式启动可再创建一个。
- 只读检查现有 Clash Verge 快捷方式，目标路径匹配当前会话的进程。检查时存在一个可见窗口，未强行隐藏窗口或重复启动 Clash Verge。托盘模式提供提示与手动启动入口，无法保证所有第三方应用都能直接恢复隐藏窗口。
- 本机 57 项单元测试、48 项窗口检查通过。

## 2026-12-14 · Preview 5 第一部分，快捷方式图标

- 用同一批已有快捷方式对比 Preview 4 和修复版。三枚异常图标在原 256×256 画布中只占边长的 27%～28%，修复后有效图案居中，占边长的 94%～100%。另外两枚正常图标保持 256×256。这里只读取图标，没有启动目标程序。
- 在 Windows PowerShell 的 STA 会话中执行 `& .\probe\icons.ps1 -Exe $exe -Path $files`，其中 `$files` 是样本路径数组。检查使用近似方形、应当铺满格子的图标。按有效像素包围框长边计算占比，并检查中心偏移和重复读取时的缓存复用。
- `tests/run-tests.ps1` 通过 54 项，覆盖保留正常留白、矩形内容居中、分辨率选择和失败回退。`probe/preview.ps1` 通过 47 项，包含临时快捷方式修改后的缓存刷新。构建无错误和警告。
- 下图由文件夹窗口自身渲染。四个通用示例分别使用 32、48、64 和 32 像素的 ICO 资源。原图只有 32 像素时，居中显示不能增加原始细节。

![文件夹中的四个快捷方式图标](dock-window.icons.png)

## 2026-12-14 · Preview 4 本地试用

- .NET Framework 4.8 图形应用构建无警告和错误，PE 子系统 2，普通用户进程完整性 Medium。应用自身渲染的六张图片含新增的动画、应用管理页。
- 本机 `tests/run-tests.ps1` 通过 50 项，`probe/preview.ps1` 通过 45 项。覆盖原位改名、悬停布局、启动动效、反向播放、默认跃起 10 个逻辑像素、七页设置、系统入口、恢复和手工添加。窗口检查中与动画有关的项目依赖系统开关。
- 复现并修正手动添加系统程序完整路径后仍保留短命令取消固定记录、启动恢复显隐时打断动画及跳跃高度不足的问题。同一批检查重跑通过。
- `probe/avoidance.ps1 -Offset 1707` 首轮未识别右侧测试窗口。拆开主屏桌面判断和按位置检测遮挡后，仅主栏、仅状态区、两者和均无遮挡四种组合通过。产品仍定位主屏。
- 复测期间右侧测试区下方出现其他窗口，导致第二组条件不再成立。使用 `-Offset 1707 -TestTop 5` 在右侧顶部空闲区域复测，四种组合通过。指定纵坐标时仅取消测试窗口的纵向滑动，检查遮挡逻辑。应用自身动画由 `probe/preview.ps1` 单独验证。
- 本轮运行 `probe/shell.ps1` 和 `probe/visibility.ps1`，最大化测试窗口及工作区底部在 1368 与 1440 间按预期切换，托盘面板开关期间系统任务栏保持隐藏。退出后桌面图标及任务栏可见。`--once` 短时启动退出码为 0。
- 未实测 Windows 10、混合缩放、全屏游戏、人工跨进程拖放、实际安装和卸载。自动化测量布局和动画位置，连续快速划过时的手感待试用反馈。部分图标解码出现 PNG 色彩配置警告，界面渲染检查通过。

## 2026-12-14 · Preview 3 本地体验

- 旧版在 2560×1440 主屏、150% 缩放下可复现底部 72 像素留白。隐藏后工作区及旧、新最大化窗口都停在 1368。单独关闭工作区广播后，新窗口到达 1440，旧窗口仍为 1368。
- `probe/shell.ps1` 在修正后确认工作区、新旧最大化测试窗口到达 1440，原生托盘面板打开和关闭时任务栏均隐藏，恢复后工作区及旧窗口回到 1368。另一次实测记录到主屏已有的最大化应用也完成了 1368 → 1440 → 1368 的切换。
- `probe/avoidance.ps1 -Offset 1707` 在同缩放的右侧空闲区域运行，验证了只遮主栏、只遮状态区、同时遮住、全部移开的四种组合。主屏当时已有最大化窗口，不满足无遮挡的测试前提。此检查只平移测试窗口，产品仍定位主屏。
- 44 项单元测试通过。窗口检查覆盖默认紧凑布局、开关按钮、透明背景、文件夹关闭键和重复点击收起。仅渲染程序自身的主栏、状态区及设置页图片。
- 尚未实测 Windows 10、不同缩放组合、全屏游戏、各第三方图标的菜单、人工跨进程拖放、安装和卸载。原生面板的定位和内容由 Windows 控制。

## 2026-12-13 · Preview 2 本地体验

- 构建输出 117248 bytes。旧版 PE 子系统 3 的验证先失败，新版为 2，启动级别 Medium，控制台句柄 0。短时启动创建托盘并正常退出，退出码 0。
- 41 项单元测试、17 项窗口检查通过。复核主栏、状态区、通用页、桌面与任务栏页四张自渲染图。新增设置页滚动范围检查。
- `probe/visibility.ps1` 通过 WPF 按钮事件操作真实桌面与任务栏。初始均可见，隐藏后每 2 秒校正并读取一次，连续 3 次均隐藏。调用退出恢复流程后，重新加载隔离配置并应用，两者再次隐藏。独立恢复任务栏、一键恢复和清除隐藏偏好均通过。
- 本机操作前、隐藏期间、恢复后工作区均为 2560×1440。原工作区已有完整高度，未对系统工作区做强制调整。普通任务栏预留底部时的坐标计算、异常数据和防覆盖通过单测，实际扩展分支未在此机触发。未写自启注册表，未做开机试验。

## 2026-12-13 · 0.2.0 Preview 1 发布复查

- 首批重构提交已通过 [GitHub Actions](https://github.com/theGu218/TuckDock/actions/runs/49101104196)。发布标签和最终 CI 以 [发布页](https://github.com/theGu218/TuckDock/releases/tag/v0.2.0-preview.1) 的链接为准。
- 本地重建后通过 35 项单测和 13 项窗口检查，核对了主栏、状态区和设置页的自渲染图。免安装包内的 exe、config、README 和许可证逐项核对 SHA-256。Inno Setup 7 编译成功，未在用户系统上安装和卸载。
- 预发布文件以发布页 SHA-256 清单为准。下文是首次本地试用的历史记录，文件包含不同提交号及截图时间。

## 2026-12-13 · 0.2.0 Preview 1 本地复查

本机使用 .NET SDK 10.0.405，目标 net48。通过 `TUCKDOCK_OUTPUT` 选择普通用户输出目录。以下路径已省略本机用户名前缀。

```text
BUILD OK: …\TuckDock-0.2-preview\TuckDock.exe (110592 bytes)
PASSED: 35  FAILED: 0
TESTS OK
SHOT SAVED: …\docs\dock-window.png (14931 bytes)
SHOT SAVED: …\docs\dock-window.status.png (12576 bytes)
SHOT SAVED: …\docs\dock-window.settings.png (21007 bytes)
integrity=Medium
tray: created, item count=9
once exit 0
```

- 构建和测试均为 0 警告、0 错误。已查看主栏、状态区和设置自渲染截图。
- `probe/preview.ps1` 通过 13 项。用临时目录创建 .lnk，向 WPF 窗口发送 FileDrop 事件，检查去重、重新加载、合并持久化、展开文件夹、运行窗口、收起唤出和各设置页。未模拟真实鼠标跨进程拖放。
- 现场分别执行 `--icons hide --hold 1` 与 `--taskbar hide --hold 1`，两者均报告 visible、hidden、restored、visible，退出码 0。最终启动验证退出后两者仍可见。
- 试用文件 SHA-256 为 `CCBEEA49BDD62252E2F985689966D073FD9F3CE7094F6A9A596A444EC5FA1EA5`。
- 验证期间系统发生一次意外重启，原因未确认。重启后重新构建并执行了单测、界面探针和正常启动退出验证。
- 真实 Edge 和资源管理器启动、第三方托盘操作、长时间稳定性、Windows 10、多屏及强杀恢复仍待验证。未进行远端 CI 和正式发布。

## 历史验证记录 · 0.1.x

## 环境

- Windows 10 / 11（x64）
- 构建机：.NET SDK 10（`dotnet --version` → 10.0.405）
- 目标框架：net48（使用者机器只需系统自带的 .NET Framework 4.8）

## 构建

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
# BUILD OK: bin\TuckDock.exe (23552 bytes)
```

## 单元测试

```powershell
powershell -ExecutionPolicy Bypass -File .\tests\run-tests.ps1
# PASSED: 14  FAILED: 0
```

覆盖的行为：

| 测试 | 验证点 |
|---|---|
| DockItem_IsFolder_TrueForDirectory | 目录识别为文件夹 |
| DockItem_IsFolder_FalseForFile | 文件不识别为文件夹 |
| DockItem_CommandName_NotMarkedMissing | 系统命令名不做存在性检查 |
| DockItem_CommandName_IsNotPathLike | 命令名不当作路径 |
| DockItem_AbsolutePath_IsPathLike | 绝对路径被识别为路径 |
| DockItem_ContainsPath_DetectsDuplicate | 重复目标可被检出 |
| DockItem_ContainsPath_IgnoresCase | 重复判定忽略大小写 |
| DockItem_ContainsPath_FalseForNew | 新目标不误判为重复 |
| P0-1 DockItem_MissingPath_KeptButFlagged | 路径失联的条目保留并标记 |
| P0-2 DockConfig_EmptyList_StaysEmpty | 空 Dock 持久化后仍为空 |
| DockConfig_NoFile_ReturnsDefaults | 首次运行给出默认项 |
| P0-5 DockConfig_ReSave_CreatesBackup | 二次保存生成 .bak |
| P0-5 DockConfig_CorruptFile_FallsBackToBackup | 内容损坏回退备份 |
| P0-5 DockConfig_Save_LeavesNoTempFile | 原子写不留 .tmp 残留 |

## 运行验证

```powershell
powershell -ExecutionPolicy Bypass -File .\verify.ps1
# SHOT SAVED: docs\dock-window.png
```

截图由程序自身渲染窗口生成（`--screenshot` 模式），不截取屏幕，不会包含桌面内容。

## 单实例验证

同时启动两个进程，第二个应在 1 秒内退出：

```powershell
# 第二个实例实测 56ms 退出，日志记录「检测到已有实例在运行，本次启动退出」
```

## 日志

- 首选位置：`%APPDATA%\TuckDock\logs\tuckdock.log`
- 该位置不可写时回退到：`<程序目录>\data\logs\tuckdock.log`
- 单文件超过 2MB 自动轮转为 `.1`

## 托盘与退出入口（c4）

实现：`src/Views/TrayIcon.cs`

- 托盘图标由程序**内部绘制**（深色圆角面板 + 四个亮点），不依赖外部 `.ico`，发布时无需附带资源。
- 右键菜单 4 项：显示/隐藏 Dock、隐藏/显示桌面图标、分隔线、退出 TuckDock。
- 双击托盘图标 = 显示/隐藏 Dock。
- `ShutdownMode` 改为 `OnExplicitShutdown`：关闭 Dock 窗口不退出程序，托盘可把它叫回来；只有「退出」真正结束进程。
- 退出路径：先 `RestoreOnExit()` 恢复桌面图标 → 关闭 Dock 窗口 → `Application.Shutdown()`。
- 「设置」菜单项留到 c9（设置窗口那时才存在，不放灰项占位）。

验证记录：

```
BUILD OK: bin\TuckDock.exe (34816 bytes)
PASSED: 16  FAILED: 0
SHOT SAVED: docs\dock-window.png (11101 bytes)
启动后 stderr: tray: created, item count=4     ← 托盘创建成功
进程正常常驻；结束后无残留进程
```

受限环境说明：日志目录（`%APPDATA%` 与程序目录）在 Low 完整性沙箱内均不可写，
因此托盘状态改用 stderr 输出验证；真实环境下日志会正常落到 `%APPDATA%\TuckDock\logs`。

托盘菜单截图需要人工确认（托盘位于任务栏通知区，程序无法自渲染）。

## 桌面图标隐藏 / 恢复（c3）

实现：

- `src/Services/DesktopIconService.cs`：定位 `Progman → SHELLDLL_DefView → SysListView32`（找不到时回退遍历 `WorkerW`），用 `SetWindowPos` + `ShowWindow` 控制可见性。**不注入 explorer、不改注册表、不结束 explorer。**
- `src/Services/IconVisibilityController.cs`：期望状态管理 + `icons-hidden.flag` 崩溃恢复标记。
- `src/Views/DockWindow.cs`：Dock 最左侧「👁 / 🙈」开关；每 2 秒校正一次（覆盖 explorer 重启、或用户右键「显示桌面图标」后再次隐藏）。
- 退出即恢复；崩溃/被强杀时下次启动检测残留标记并恢复。
- 命令行（供验证脚本与排查）：`--icons state|hide|show`，`hide` 必须带 `--hold <秒>`。

单元测试：**16/16 通过**（新增 2 项：控制器默认可见、无标记时兜底不动作）。

### 一个必须记录的环境事实

在 AI 会话（受本地沙箱限制）里启动的 TuckDock 会被降为 **Low 完整性**，
而 explorer 是 **Medium**；Windows 的 UIPI 会**静默忽略** Low 进程对 Medium 窗口的
`ShowWindow` / `SetWindowPos`（表现为「调用成功但图标没变」）。

实测证据：

| 进程 | 完整性 | 隐藏是否生效 |
|---|---|---|
| AI 会话里启动的 TuckDock | Low | ❌（style 位不变） |
| AI 会话自身的 pwsh 内联调用 | Medium | ✅（立即生效） |

因此 c3 的真实验收必须**在桌面上双击运行 `verify-icons.ps1`**（Medium 完整性）：

```powershell
# 资源管理器里双击，或在普通 PowerShell 窗口运行
powershell -ExecutionPolicy Bypass -File .\verify-icons.ps1
# 产物：docs\desktop-hidden.png（无图标）、docs\desktop-restored.png（图标恢复）
```

## 毛玻璃验证（c2）

在真机上对比 11 种窗口配置，结论：`AllowsTransparency=true` + `DwmEnableBlurBehindWindow`（模糊区域用 `CreateRoundRectRgn` 裁圆角）可用；
`SetWindowCompositionAttribute`（accent）与 `DWMWA_SYSTEMBACKDROP_TYPE`（Mica/Acrylic）在本机均无实际模糊效果。

- 完整报告：[`docs/GLASS.md`](GLASS.md)
- 证据截图与原始报告：[`docs/glass/`](glass/)
- 复现：`powershell -ExecutionPolicy Bypass -File .\probe\glass\run.ps1`

本次只新增 `probe/glass/` 与文档，未修改 `src/`；三命令复验通过。

## 目录清理复验（2026-12-12）

删除以下与项目无关的残留后，重新编译与测试仍全部通过：

| 已删除 | 内容 |
|---|---|
| `debug.log` | 搜狗输入法日志，与项目无关 |
| 根目录 `Microsoft.Web.WebView2.*.dll` | 早期 WebView2 试验 DLL（该方案已废弃） |
| `.archive/` | 旧 Electron 工程备份，534MB / 3792 个文件，未进 git |
| `bin/`、`obj/`、`tests/bin/`、`tests/obj/` | 编译产物，已由本次构建重新生成 |
| `tests/test-tmp-*/` | 测试残留临时目录 |

复验结果：`BUILD OK`（0 个警告 0 个错误）、`PASSED: 14  FAILED: 0`、`git status` 工作区干净。

保留项：`probe/`（技术选型验证程序，PLAN 要求留作记录）。

## CI

每次 push 自动执行：setup-dotnet 10.0.x → 构建 → 单元测试 → 产物上传。
结果见 https://github.com/theGu218/TuckDock/actions

## 证据

| 项 | 位置 |
|---|---|
| 运行截图 | `docs/dock-window.png` |
| 单元测试 | `tests/TestRunner.cs` |
| CI 配置 | `.github/workflows/ci.yml` |

---

## c11 任务栏隐藏 + Dock 显隐重做（2026-12-13）

### 三命令（沙箱内可验证部分）

```
build.ps1          → BUILD OK: bin\TuckDock.exe (69120 bytes)
tests\run-tests.ps1 → PASSED: 27  FAILED: 0   （新增 6 项验证共用三层保障核心）
verify.ps1         → SHOT SAVED: docs\dock-window.png (12625 bytes，已目视确认)
```

新增单测（用假目标 FakeTarget，不操作真实 explorer，CI 安全）：
任务栏控制器期望默认值、无标记兜底无副作用、隐藏写标记、恢复清标记、
残留标记兜底恢复、外部恢复后校正重隐藏。

### probe/taskbar 取证（沙箱内运行）

```
bitness=x64  integrity=Low
physicalScreen=2560x1440  dpi=144  scaleFactor=1.5
screenDips≈1706.7x960   ← 物理底边定位口径（用 960 DIP，而非 WorkArea.Bottom≈928）
taskbarHwnd=262580  visibleBefore=True
```

`--taskbar` 命令冒烟：state 正常输出 visible；Low 完整性下 hide 优雅报失败
（带完整性诊断、任务栏未被误隐藏）；缺 --hold 有用法保护。

### 待真机验收（AI 沙箱 Low 完整性无法操作 explorer）

以下需在真实桌面双击脚本取证，与 c3 同一限制：
1. 任务栏隐藏前后截图：双击 `verify-taskbar.ps1`（换纯色壁纸→隐藏 6 秒→截图→恢复→还原壁纸）
2. 60 秒无接触收回实测：运行主程序，弹出后鼠标移开静置 1 分钟观察收回
3. 强杀后重启兜底：隐藏任务栏后强杀进程，重启确认任务栏自动恢复
4. probe 真机切换：`probe\taskbar\run.ps1`（隐藏 5 秒自动恢复，report.txt 记 RESULT=OK）

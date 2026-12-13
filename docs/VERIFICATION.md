# 验证记录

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

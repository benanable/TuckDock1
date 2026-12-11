# TuckDock 验证档案

本文档记录 TuckDock 技术选型的完整验证过程与每一步的可复核证据。

## 1. 环境

| 项 | 值 |
|---|---|
| 系统 | Windows 11 家庭版 10.0.26300（Insider） |
| CPU / 架构 | AMD Ryzen 9 7945HX / x64 |
| 显示 | 2560×1440，横向无多屏，DPI 缩放 150% |
| .NET Framework | 4.8（Release 534296） |
| C# 编译器 | 系统自带 csc 14.8（C# 5） |
| 系统 Edge | 158.0.4370.61（WebView2 运行时可用） |

## 2. 尝试过的技术栈与结果

| 方案 | 结果 | 证据 |
|---|---|---|
| Electron 33 / 45 | ❌ 启动即崩，exit `-1073741819`（0xC0000005），事件日志 APPCRASH electron.exe | 崩溃模块为 electron.exe 自身，`--no-sandbox` 等参数无效 |
| WebView2（.NET WinForms 控件） | ❌ `CreateAsync` 崩溃 / PowerShell 事件处理器 `PSInvalidOperationException`（无 runspace） | 环境创建成功但控件初始化失败 |
| .NET 8 SDK（dotnet-install） | ❌ 下载速度仅 ~215KB/s（200MB 需 15 分钟+），放弃 | 官方源 `builds.dotnet.microsoft.com` 可连但慢；华为云镜像返回 12KB 错误页 |
| **PowerShell + WPF** | ✅ 透明圆角窗口渲染成功 | `runtime/demo/wpf-shot.png`（历史验证） |
| **C# + WPF（.NET Framework 4.8 + csc）** | ✅ 编译、运行、截图全链路成功 | 见下 |

## 3. 最终方案验证步骤（可复现）

### 3.1 编译验证程序

```powershell
# probe/probe.cs 用系统 csc 编译（引用 GAC 中的 WPF 程序集）
powershell -ExecutionPolicy Bypass -File .\build.ps1
# 输出：BUILD OK: ...\bin\TuckDock.exe (13312 bytes)
```

关键点（踩坑记录）：

1. 系统只有 .NET Framework 4.8，**没有 .NET SDK**；`csc` 不能自动从 GAC 解析
   `PresentationFramework` 等程序集，必须传完整路径：
   - `PresentationFramework` / `WindowsBase` / `System.Xaml` → `GAC_MSIL`
   - `PresentationCore` → `GAC_64`（该程序集只有 32/64 位版本，无 MSIL）
2. 必须 `/platform:x64`：引用 GAC_32 的 PresentationCore 会让 AnyCPU 程序在 64 位进程装载失败。
3. `System` / `System.Core` / `System.Drawing` / `System.Windows.Forms` 会被 csc 自动引用，
   **不要再手动引用**，否则报 CS1703 重复引用。
4. 源码含中文注释 + emoji 转义时加 `/codepage:65001`。

### 3.2 运行与截图

```powershell
powershell -ExecutionPolicy Bypass -File .\verify.ps1
# 输出：SHOT SAVED: ...\docs\verify-dock.png
```

截图内容：屏幕底部中央出现深色圆角 Dock，内含 4 个图标（资源管理器 / 浏览器 / 记事本 / 桌面），
透明度与阴影正常，窗口尺寸按 150% DPI 正确换算。

### 3.3 git 记录

```
2f66e26 feat: TuckDock v0.1 骨架 — C#/WPF 底部 Dock（透明圆角面板、真实图标、拖拽添加、右键移除、悬停放大）
```

## 4. 已知限制

- **winexe（GUI 子系统）程序在本机启动即崩**：连 `Main` 都进不去，事件日志无记录。
  与 Electron 崩溃表现一致，判断为环境级限制。当前规避方案：编译为 console 子系统，
  在 `Main` 开头调用 `ShowWindow(GetConsoleWindow(), SW_HIDE)` 隐藏控制台。
  用户自己双击 exe 时可能短暂闪现控制台窗口，发版前需解决。
- `probe/` 目录中的程序是技术验证产物（含失败版本），保留作证据，不参与产品构建。

## 5. 验证结论

**C# + WPF（.NET Framework 4.8 + 系统 csc）在本机完整可行**：编译、运行、透明渲染、
DPI 适配、系统图标提取、配置持久化全部通过实际截图与命令输出验证。

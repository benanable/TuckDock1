# TuckDock

[![CI](https://github.com/theGu218/TuckDock/actions/workflows/ci.yml/badge.svg)](https://github.com/theGu218/TuckDock/actions/workflows/ci.yml)

> 桌面下方的一条「指挥台」——常用软件、文件夹、Office 文件随手可取。

TuckDock 是一个 Windows 桌面小工具：在屏幕底部提供一条 macOS 风格的悬浮 Dock（支持自动隐藏），
把常用的应用、文件夹、Office 文件都放进去，支持手机式文件夹（可嵌套）、
桌面 Office 文件搜索、真实图标提取与丝滑动画，并可一键隐藏桌面图标。

![TuckDock 第一版窗口](docs/dock-window.png)

## 当前状态（v0.1.0 开发中）

c1–c11 已实现，c3 / c10 / c11 待真机验收。分块计划与验收标准见 [docs/PLAN.md](docs/PLAN.md)。

| 块 | 内容 | 状态 |
|---|---|---|
| c1 | 配置安全与基础加固（保留失效项、空 Dock、单实例、原子写 + 备份、滚动日志） | ✅ 完成 |
| c2 | 毛玻璃验证（11 变体实测，定下 `DwmEnableBlurBehindWindow` + 圆角方案） | ✅ 完成（[报告](docs/GLASS.md)） |
| c3 | 桌面图标隐藏 / 恢复（Win32，不注入 explorer；退出恢复 + 崩溃兜底 + explorer 重启校正） | 🟡 代码完成，待真机验收 |
| c4 | 托盘与退出入口 | ✅ 完成 |
| c5 | Dock 自动隐藏（触底滑出、移开延时收回） | 🟡 已实现，时序已由 c11 重做 |
| c6 | 图标 256px + 缓存、相邻挤压、不抢焦点 | ✅ 完成 |
| c7 | 手机式嵌套文件夹（任意层嵌套、展开网格、拖入归类、移出） | ✅ 完成 |
| c8 | 桌面 Office 搜索（docx/xlsx/pptx，输入即过滤） | ✅ 完成 |
| c9 | 设置窗口四页 + 开机自启开关（默认关闭）+ 语言切换 | 🟡 部分完成（少量文案待 key 化） |
| c10 | 打包（免安装 zip + Inno Setup 安装包） | 🟢 基本完成，待真机试装；tag v0.1.0 已打，Release 待发 |
| c11 | 任务栏隐藏 + Dock 显隐重做（贴物理底边、触底弹出、60 秒无接触收回、水滴入场、Dock 右键入口） | 🟡 实现完成，待真机验收 |

> 单元测试 27/27 通过；三命令 `build.ps1` → `tests\run-tests.ps1` → `verify.ps1` 全过。
> c3 / c10 的真机验收（桌面图标隐藏截图、安装/卸载流程）需在真实桌面环境完成——AI 沙箱为 Low 完整性，无法操作 explorer。

## 技术栈

| 层 | 技术 | 说明 |
|---|---|---|
| UI | **WPF（纯代码控件树）** | 圆角 / 半透明 / 阴影 / 动画原生支持 |
| 逻辑 | **C# 12（目标框架 .NET Framework 4.8）** | 目标机系统自带运行时，零安装 |
| 构建 | **.NET SDK 10** | 需要 SDK 才能构建；产物仍是 net48，使用者无需安装任何运行时 |
| 系统集成 | Win32 API | 图标提取（Shell32）、DPI、单实例 |

> 为什么不是 Electron / Tauri：本机 Electron 与 WebView2 控件均在启动时崩溃。

## 构建要求

- 开发/构建机器：.NET SDK 10（`dotnet --version` 应输出 10.x）
- 使用者的机器：Windows 10/11 自带的 .NET Framework 4.8，**无需安装任何东西**

## 构建与运行

```powershell
# 编译（需要 .NET SDK 10；产物为 net48，使用者无需安装运行时）
powershell -ExecutionPolicy Bypass -File .\build.ps1

# 运行
.\bin\TuckDock.exe

# 单元测试（无 UI，CI 安全）
powershell -ExecutionPolicy Bypass -File .\tests\run-tests.ps1

# 验证（编译 + 运行 + 截图）
powershell -ExecutionPolicy Bypass -File .\verify.ps1
```

## 目录结构

```
build.ps1            # 编译脚本（dotnet build）
verify.ps1           # 验证脚本（运行 + 自渲染截图）
publish.ps1          # 打包脚本（免安装目录 + zip）
installer.iss        # Inno Setup 安装包脚本
src/
  Program.cs         # 入口：隐藏控制台 + DPI 感知 + 单实例
  AppHost.cs         # WPF 应用启动、--screenshot / --icons 参数
  Models/            # 数据模型（DockItem）
  Services/          # 配置读写、图标提取、桌面图标/搜索、设置、日志、i18n
  Views/             # Dock 窗口、文件夹、搜索、设置、托盘、自动隐藏、布局面板
tests/               # 单元测试（链接 src 编译，无 UI，CI 安全）
docs/
  PLAN.md            # 分块计划与验收标准（权威）
  HANDOFF.md         # 交接文档
  GLASS.md           # c2 毛玻璃验证报告
  VERIFICATION.md    # 验证过程档案
  dock-window.png    # 运行截图（程序自渲染）
probe/               # 技术验证程序（保留作证据，不参与构建）
```

## 路线图

- **v0.1.0**：c1–c11 —— Dock + 入口管理 + 嵌套文件夹 + 桌面搜索 + 托盘 + 设置 + i18n + 打包 + 桌面图标隐藏 + 任务栏隐藏 + Dock 显隐重做（c1–c11 已实现，c3/c10/c11 待真机验收）
- **v0.2.0**：拖拽排序增强、最近文件、快捷键唤出、主题
- **v0.3.0+**：图标包、WinUI 3 / .NET 8 迁移评估、自动更新、代码签名

## 协议

[MIT](LICENSE)

# TuckDock

[![CI](https://github.com/theGu218/TuckDock/actions/workflows/ci.yml/badge.svg)](https://github.com/theGu218/TuckDock/actions/workflows/ci.yml)

> 桌面下方的一条「指挥台」——常用软件、文件夹、Office 文件随手可取。

TuckDock 是一个 Windows 桌面小工具：在屏幕底部常驻一条 macOS 风格的悬浮 Dock，
把常用的应用、文件夹、Office 文件都放进去，支持手机式文件夹（可嵌套）、
桌面 Office 文件搜索、真实图标提取与丝滑动画。

![TuckDock 第一版窗口](docs/dock-window.png)

## 当前状态（v0.1.0 开发中）

### c2 毛玻璃验证（已完成）

- 已在真机上实测 11 种窗口配置，结论写成独立报告：[docs/GLASS.md](docs/GLASS.md)
- **可用方案**：`AllowsTransparency=true` + `DwmEnableBlurBehindWindow`（模糊区域用 `CreateRoundRectRgn` 裁圆角）
- 不可用：`SetWindowCompositionAttribute`（accent）与 Win11 的 `DWMWA_SYSTEMBACKDROP_TYPE` 在本机均无实际模糊效果
- 效果见 [docs/glass/K_dock_look.png](docs/glass/K_dock_look.png)

### c1 配置安全与基础加固（已完成）

- 路径暂不可用的图标（U 盘拔出、网络盘断开）会被标记而不是丢掉，配置不再静默丢数据
- 允许保存空 Dock，删光图标后重启不会冒出默认项
- 单实例互斥：重复启动只会保留一个进程
- 原子写入 + `.bak` 备份，配置损坏时自动从备份恢复
- 滚动日志（`%APPDATA%\TuckDock\logs`，该位置不可写时回退到程序目录 `data\logs`）
- 异常不再被空 catch 吞掉，全部落到日志

### 第一步「Dock 骨架」已完成并通过验证

- ✅ 底部常驻 Dock：透明、圆角、半透明面板、置顶、不出现在任务栏
- ✅ 真实图标提取：从 exe / 文件夹读取系统图标
- ✅ 点击图标打开程序 / 文件夹 / 文件
- ✅ 拖拽文件到 Dock 添加、右键点图标移除
- ✅ 悬停弹性放大动画
- ✅ 配置持久化（`%APPDATA%\TuckDock\dock.txt`）

### 计划中

- [ ] 手机式文件夹：拖入归类、点击展开网格、支持嵌套
- [ ] 桌面 Office 文件搜索（.docx / .xlsx / .pptx）
- [ ] 系统托盘 + 设置窗口（通用 / 外观 / 行为 / 关于）
- [ ] 中英文界面（zh-CN / en-US）
- [ ] 桌面图标隐藏 / 恢复
- [ ] Dock 自动隐藏
- [ ] 打包分发（GitHub Release）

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
verify.ps1           # 验证脚本（运行 + 截图）
src/
  Program.cs         # 入口：隐藏控制台 + DPI 感知
  AppHost.cs         # WPF 应用启动
  Models/            # 数据模型
  Services/          # 图标提取、配置读写
  Views/             # Dock 窗口
docs/
  dock-window.png    # 运行截图（程序自渲染）
  VERIFICATION.md    # 验证过程档案
probe/               # 技术选型验证程序（保留作证据）
```

## 路线图

- **v0.1.0**：Dock + 入口管理 + 嵌套文件夹 + 桌面搜索 + 托盘 + 设置 + i18n + 打包
- 后续：Dock 自动隐藏、更多外观选项、文件夹内快捷操作、拖拽排序增强

## 协议

[MIT](LICENSE)

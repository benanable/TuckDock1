# 更新日志

本项目的所有重要变更都会记录在这个文件里。

格式参考 [Keep a Changelog](https://keepachangelog.com/zh-CN/1.1.0/)，
版本号遵循 [语义化版本](https://semver.org/lang/zh-CN/)。

## [未发布]

### 新增

- 桌面图标隐藏 / 恢复（c3）：Dock 最左侧「眼睛」开关，Win32 控制桌面图标容器，不注入 explorer；
  退出自动恢复，崩溃/强杀有残留标记兜底，explorer 重启后自动重新隐藏
- 托盘与退出入口（c4）：程序内绘制的托盘图标 + 右键菜单（显示/隐藏 Dock、隐藏/显示桌面图标、退出）；
  退出时先恢复桌面图标再结束进程；Dock 窗口关闭后程序仍可由托盘恢复

### 修复

- 从 CMD / PowerShell 启动时不再隐藏用户自己的终端窗口
- 单实例互斥体改为普通用户可用，创建失败也不影响启动
- Dock 增删图标后重新居中贴底，不再偏移
- 配置保存失败时清理临时文件，不残留 `.tmp`
- 同一个目标重复拖入时不再重复添加（忽略大小写）
- 右键移除图标前弹出确认，避免误删
- 图标提取失败时按文件夹/文件给出正确的占位图标

### 变更

- 构建方式从手写 `csc` 命令迁移到 .NET SDK 工程（产物仍为 net48，使用者无需安装运行时）
- 新增 c2 毛玻璃验证程序 `probe/glass/`（11 种窗口配置对比）与结论文档 `docs/GLASS.md`：
  定下 `AllowsTransparency=true` + `DwmEnableBlurBehindWindow`（圆角模糊区域）为唯一可用方案，
  旧 accent API 与 Win11 `DWMWA_SYSTEMBACKDROP_TYPE` 实测无模糊效果
- 清理历史残留：旧 Electron 工程备份 `.archive/`（534MB）、根目录 WebView2 试验 DLL、输入法调试日志、编译产物与测试临时目录
- 文档同步至实际状态：README 的构建方式与目录结构，PLAN 的技术约束与已决事项，HANDOFF 的当前提交与目录清单

### 计划中

- 手机式文件夹：拖入归类、点击展开网格、支持嵌套
- 桌面 Office 文件搜索（.docx / .xlsx / .pptx）
- 系统托盘与设置窗口
- 中英文界面（zh-CN / en-US）
- 桌面图标隐藏 / 恢复
- Dock 自动隐藏
- 打包分发（GitHub Release）

## [0.1.0] - 2026-12-12

第一个可运行的骨架版本。

### 新增

- 屏幕底部常驻 Dock：透明无边框、圆角、半透明面板、置顶、不显示在任务栏
- 真实图标提取：从 exe / 文件夹 / 文件读取系统图标（Shell32）
- 点击图标打开程序、文件夹或文件
- 拖拽文件到 Dock 添加图标；右键点击图标移除
- 悬停弹性放大动画
- 配置持久化到 `%APPDATA%\TuckDock\dock.txt`
- 单元测试（5 项，无 UI 依赖，可在 CI 中运行）
- 编译脚本 `build.ps1`（使用系统自带 csc，无需 .NET SDK）
- 验证脚本 `verify.ps1`（程序自渲染窗口截图，不截取屏幕）
- GitHub Actions CI：编译 + 单元测试 + 产物上传

### 修复

- 截图方式由全屏截取改为程序自渲染，避免桌面内容泄露

[未发布]: https://github.com/theGu218/TuckDock/compare/v0.1.0...HEAD
[0.1.0]: https://github.com/theGu218/TuckDock/releases/tag/v0.1.0

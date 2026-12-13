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
- Dock 自动隐藏（c5）：触底滑出、移开 700ms 收起，收起时 4px 提示条 + 鼠标穿透
- 图标质量与相邻挤压（c6）：256px 图标 + 缓存；自定义 `DockPanel` 实现悬停放大与相邻挤压；点击不抢焦点
- 手机式嵌套文件夹（c7）：拖入归类、展开网格、任意层嵌套、移出到 Dock；配置格式向后兼容
- 桌面 Office 搜索（c8）：只搜桌面及子目录的 docx/xlsx/pptx，输入即过滤，双击打开
- 设置窗口（c9）：通用/外观/行为/关于四页；**开机自启开关（默认关闭，用户自行开启）**；语言切换（设置窗口与托盘菜单）
- 打包（c10）：`publish.ps1` 生成免安装目录与 zip；`dist\TuckDock-0.1.0-setup.exe` 安装包（2.1MB，Inno Setup 7 编译，可选桌面图标/开机自启任务，卸载清注册表）
- 任务栏隐藏 + Dock 显隐重做（c11）：Win32 切换系统任务栏可见性（不注入 explorer），与桌面图标共用三层保障；Dock 贴屏幕物理底边、平时隐藏、触底弹出、连续 1 分钟无接触收回、图标逐个水滴入场；右键 Dock 空白处菜单（任务栏/桌面图标/设置/退出，不依赖托盘）；新增 `--taskbar` 命令与 `verify-taskbar.ps1` 真机取证脚本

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

- 任务栏隐藏 + Dock 显隐重做（c11）：方案待讨论定稿后开工
- 正式发版：创建 GitHub Release、统一 CHANGELOG 版本段落与 tag `v0.1.0` 口径（c11 完成后）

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

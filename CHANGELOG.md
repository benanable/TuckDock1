# 更新日志

本项目的所有重要变更都会记录在这个文件里。

格式参考 [Keep a Changelog](https://keepachangelog.com/zh-CN/1.1.0/)，
版本号遵循 [语义化版本](https://semver.org/lang/zh-CN/)。

## [未发布]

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

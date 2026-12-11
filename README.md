# TuckDock

> 桌面下方的一条「指挥台」——常用软件、文件夹、Office 文件随手可取。

TuckDock 是一个 Windows 桌面小工具：在屏幕底部常驻一条 macOS 风格的悬浮 Dock，
把常用的应用、文件夹、Office 文件都放进去；支持手机式文件夹（可嵌套）、
桌面 Office 文件搜索、真实图标提取、丝滑动画。

- 平台：Windows 10 / 11
- 技术栈：**C# + WPF（.NET 8）**（前端 XAML，后端 C#）
- 协议：MIT
- 分发：GitHub Release（v1 未签名）

## 功能（v0.1.0 目标）

- [ ] Dock 常驻屏幕底部：透明、圆角、毛玻璃、置顶、不抢焦点
- [ ] 多类型入口：应用（.lnk/.exe）、文件夹、Office 文件，可添加/移除/拖拽排序
- [ ] 手机式文件夹：拖入归类，点击展开网格，支持嵌套
- [ ] 桌面 Office 文件搜索（.docx/.xlsx/.pptx）
- [ ] 图标悬停弹性放大、相邻挤压、布局平滑过渡
- [ ] 系统托盘 + 独立设置窗口（通用/外观/行为/关于）
- [ ] 中英文界面（zh-CN / en-US）
- [ ] 桌面图标隐藏 / 恢复

## 开发

```powershell
# 构建
dotnet build

# 测试
dotnet test

# 运行
dotnet run --project src/TuckDock.App
```

## 目录结构

```
TuckDock.sln
src/
  TuckDock.App/        # WPF 主程序（XAML UI + C# 逻辑）
tests/
  TuckDock.Tests/      # xUnit 单元测试
```

## 路线图

- v0.1.0：Dock + 入口管理 + 嵌套文件夹 + 桌面搜索 + 托盘 + 设置 + i18n + 打包
- 后续：Dock 自动隐藏、更多外观选项、文件夹内快捷操作、拖拽排序增强

# TuckDock 交接文档

> 写给下一个接手这个项目的 AI。读完这一份就能继续干活。
> 更新时间：2026-12-12 ｜ 仓库：https://github.com/theGu218/TuckDock

---

## 一、项目一句话

Windows 10/11 桌面底部常驻一条 macOS 风格的 Dock，把常用应用、文件夹、Office 文件放进去。
核心卖点：**一键隐藏桌面图标**（桌面只剩壁纸）+ 手机式文件夹（可嵌套）+ 桌面 Office 文件搜索。

**用户画像**：非专业程序员，要求严格验收（每步必须有证据），喜欢简洁中文汇报，讨厌啰嗦和擅自行动。

---

## 二、路径与仓库

| 项 | 值 |
|---|---|
| 本地目录 | `D:\deepseek_harness\desktop\tuckdock` |
| GitHub | https://github.com/theGu218/TuckDock |
| 分支 | `main`（直接推 main，个人项目） |
| 协议 | MIT，v1 未签名分发 |
| git 身份 | 已配置 theGu218 / a1615163115@163.com |

---

## 三、技术栈（已定死，别再推翻）

| 层 | 技术 |
|---|---|
| UI | WPF，**纯代码构建控件树**（不用 XAML 文件） |
| 语言 | C# 12，目标框架 **net48**（使用者机器零依赖） |
| 构建 | **.NET SDK 10** + `dotnet build`（已装在 `C:\Program Files\dotnet`，版本 10.0.405） |
| 依赖包 | 只有 `Microsoft.NETFramework.ReferenceAssemblies`（补 4.8 参考程序集，不需要 Developer Pack） |
| 系统集成 | Win32 P/Invoke（图标提取 Shell32、控制台、DPI） |

### 这台机器的关键事实（踩过的坑，别再踩）

1. **GUI 子系统程序无法启动**：`OutputType=WinExe` 的 exe 在这台机器双击/启动即崩，连 `Main` 都进不去。**必须用 `OutputType=Exe`（控制台子系统）**，再在 `Program.cs` 里隐藏控制台窗口。
2. **Electron / WebView2 全部崩溃**，不要尝试。
3. **`%APPDATA%` 对这个 exe 不可写**（pwsh 可以写，exe 不行）：配置和日志都做了回退，会写到程序目录的 `data\`。
4. 屏幕 2560×1440，DPI 缩放 **150%**（物理像素 = 逻辑 × 1.5）。

---

## 四、当前进度

### ✅ 已完成

| 块 | 内容 |
|---|---|
| **c1** | 配置安全与基础加固（P0 全部修复）+ 迁移到 .NET SDK 构建 |
| **c2** | 毛玻璃验证（probe）：11 变体实测，定下 `DwmEnableBlurBehindWindow` + 圆角区域方案；报告 `docs/GLASS.md`，证据 `docs/glass/` |
| **c3** | 桌面图标隐藏/恢复：`DesktopIconService` + `IconVisibilityController` + Dock「眼睛」开关；退出恢复、崩溃兜底、explorer 重启自动校正；单测 16/16。真实截图验收需在桌面双击 `verify-icons.ps1`（AI 沙箱子进程为 Low 完整性，无法操作 explorer） |
| **c4** | 托盘与退出入口：`TrayIcon`（程序内绘制图标）+ 右键菜单（显示/隐藏 Dock、隐藏/显示桌面图标、退出）；`ShutdownMode` 改为 OnExplicitShutdown；退出先恢复图标再 `Shutdown` |
| **c5** | Dock 自动隐藏：全局光标轮询，触底滑出、离开 700ms 收起，4px 提示条 + 鼠标穿透 |
| **c6** | 图标 256px + 缓存；`DockPanel` 相邻挤压；`WS_EX_NOACTIVATE` 不抢焦点 |
| **c7** | 手机式嵌套文件夹：任意层嵌套、展开网格、拖入归类、移出到 Dock；配置格式向后兼容 |
| **c8** | 桌面 Office 搜索：docx/xlsx/pptx，输入即过滤，双击打开 |
| **c9** | 设置窗口四页 + 开机自启开关（默认关闭）+ 自动隐藏开关 + 语言切换（部分 key 化） |
| **c10** | 打包：`publish.ps1`（免安装 + zip，已验证）；`installer.iss` 已用 Inno Setup 7 编译出 `dist\TuckDock-0.1.0-setup.exe`（2.1MB）；安装/卸载流程需真实环境验证 |
| 额外 | 一次完整代码审查，修复 8 个问题（控制台误伤、互斥体权限、居中、临时文件、去重、删除确认等） |

**测试状态**：**14/14 通过**｜CI 绿｜最新提交用 `git log -1` 查看（本文档不写死 hash，避免每次提交后过期）

### ⏭️ 待做（按顺序）

| 块 | 内容 | 要点 |
|---|---|---|
| **c5** | Dock 自动隐藏 | 触底滑出、移开延时收回；收起时不拦截鼠标点击 |
| **c6** | 布局动画与图标质量 | 相邻挤压（自定义 Panel）、图标 256px、图标缓存、增删后居中、`WS_EX_NOACTIVATE` 不抢焦点 |
| **c7** | 手机式嵌套文件夹 | 拖入归类、缩略预览、点击展开网格、**至少两层嵌套**、可拖出 |
| **c8** | 桌面 Office 搜索 | 只搜桌面（含子目录）的 .docx/.xlsx/.pptx，点击打开 |
| **c9** | 设置窗口 + i18n | 四页（通用/外观/行为/关于）；zh-CN/en-US 切换即时生效 |
| **c10** | 打包分发 | Inno Setup 安装包、tag v0.1.0、Release、README/CHANGELOG/版本口径一致 |

**c7 和 c8 是用户明确要求进 v0.1.0 的，不要推迟。**

---

## 五、工作流（用户强制要求）

### 每完成一个块

1. 写代码 + 同步写测试
2. **三命令全过**（缺一不算完成）：
   ```powershell
   powershell -ExecutionPolicy Bypass -File .\build.ps1        # BUILD OK
   powershell -ExecutionPolicy Bypass -File .\tests\run-tests.ps1  # PASSED: N  FAILED: 0
   powershell -ExecutionPolicy Bypass -File .\verify.ps1       # SHOT SAVED
   ```
3. **打开截图亲眼确认**功能正确（命令成功 ≠ 功能正确）
4. 2 个 commit，分开 push：
   - commit 1：代码 + 测试 → push → **等 CI 绿**
   - commit 2：文档 + 截图 → push（纯文档不触发 CI）
5. 汇报「完成报告」：做了什么 / 验收对照 / 证据（build 输出、test 输出、截图、commit hash、CI 链接）

### 红线

1. 编译失败或测试 FAILED → 不许提交
2. 截图里功能不对 → 先修
3. CI 红灯 → 不许说完成
4. **不许只凭「应该没问题」下结论**，必须有输出或截图
5. **截图禁止包含桌面/浏览器**（见下）

### 截图规定

`verify.ps1` 调用 `TuckDock.exe --screenshot <路径>`，程序用 `RenderTargetBitmap` 渲染**自己的窗口**成 PNG。
**绝不能改成截屏**——之前截全屏把用户桌面泄露了，用户强烈不满。

---

## 六、代码结构

```
tuckdock/
├── TuckDock.csproj              # SDK 工程（net48 + WPF + C# 12）
├── build.ps1                    # dotnet build → bin\TuckDock.exe
├── verify.ps1                   # 运行 --screenshot 模式生成截图
├── src/
│   ├── Program.cs               # 入口：隐藏控制台、单实例互斥、日志初始化
│   ├── AppHost.cs               # WPF 应用启动、--screenshot / --once 参数
│   ├── app.manifest             # DPI 感知（PerMonitorV2）
│   ├── Models/DockItem.cs       # 条目模型 + ContainsPath/CountMissing 扩展
│   ├── Services/
│   │   ├── DockConfigService.cs # 配置读写（原子写 + .bak + 路径回退）
│   │   ├── IconService.cs       # SHGetFileInfo 提取图标（当前 32px，c6 要提升）
│   │   └── LogService.cs        # 滚动日志（2MB 轮转，双路径回退）
│   └── Views/DockWindow.cs      # Dock 窗口（透明圆角、拖拽、右键菜单、动画）
├── tests/
│   ├── TuckDock.Tests.csproj    # 链接 src 源码编译，独立测试 exe
│   ├── TestRunner.cs            # 14 个测试
│   └── run-tests.ps1
├── docs/
│   ├── PLAN.md                  # 完整计划（10 个块 + 问题清单）
│   ├── VERIFICATION.md          # 验证记录
│   ├── GLASS.md                 # c2 毛玻璃验证报告（结论 + 集成参数）
│   ├── glass/                   # c2 各变体截图与原始 report.txt
│   └── dock-window.png          # 程序自渲染截图
└── probe/                       # 技术验证程序（保留作记录，不参与构建）
    ├── probe.cs                 # 早期 Dock 原型验证
    └── glass/                   # c2 毛玻璃验证工程（独立 csproj，run.ps1 一键复现）
```

> **2026-12-12 清理记录**：旧 Electron 工程备份 `.archive/`（534MB / 3792 文件，从未进 git）、
> 根目录的 WebView2 试验 DLL 与搜狗输入法 `debug.log`、编译产物与测试临时目录均已删除。
> 删除后重新编译 `BUILD OK`、单测 `PASSED: 14  FAILED: 0`、`git status` 干净（见 `docs/VERIFICATION.md`）。

### 配置与数据位置

- 配置：`%APPDATA%\TuckDock\dock.txt`，不可写时 → `<程序目录>\data\dock.txt`
- 日志：`%APPDATA%\TuckDock\logs\tuckdock.log`，不可写时 → `<程序目录>\data\logs\tuckdock.log`
- 配置格式：每行 `名称 TAB 路径`

---

## 七、已知遗留问题（留给 c6 或后续）

| 问题 | 位置 | 说明 |
|---|---|---|
| 图标只有 32px | `IconService.cs` | 高 DPI 模糊，应改 `SHGetImageList` 取 256px |
| 网络路径图标提取阻塞 UI | `IconService.cs` | 同步调用 `SHGetFileInfo`，拖入 UNC 路径会卡 |
| 每次增删全量重建控件 | `DockWindow.Render()` | 无缓存，项多会卡，动画被打断 |
| 无相邻挤压 | `DockWindow` | 用 `StackPanel`，需自定义 `Panel.MeasureOverride` |
| 点击 Dock 抢焦点 | `DockWindow` | 需加 `WS_EX_NOACTIVATE \| WS_EX_TOOLWINDOW` |
| CHANGELOG 有 `[0.1.0]` 但仓库无 tag | `CHANGELOG.md` | c10 发版时统一 |

---

## 八、用户交互偏好（很重要）

1. **用简体中文**，简明，先说结论。
2. **不要自作主张**：重大决定（装软件、删文件、改全局环境、换技术栈）先问。
3. **不要反复催批准**：方案讲清楚后安静等。
4. **不确定就说不确定**，不编造。
5. 汇报用「完成报告」格式，附真实证据。
6. 用户说「做完就休息」时，做完当前事项就停，别自己加戏。

---

## 九、plan.md 插件状态（坏掉了，别浪费时间）

`dsh-plan-md` 插件在这台机器上处于 **blocked** 状态，`planmd_revise` / `planmd_propose` / `planmd_approve` 全部返回 `W4_NO_USER_EVIDENCE` 错误，改文件也会被判「工具外契约修改」。

**结论**：不要试图修复它。以 `docs/PLAN.md`（进 git 的这份）为准执行计划，用户口头批准即视为批准。

---

## 十、下次开工的第一句话

新窗口里，用户大概会说「继续」或「做 c3」。

此时应该：
1. 先跑一次 `build.ps1` + `run-tests.ps1` 确认环境还正常
2. 读 `docs/PLAN.md` 里 c3 的验收标准
3. 按第五节的流程开工

**c3 提示**：桌面图标隐藏 / 恢复（核心卖点）。用 Win32 方式切换，**不注入 explorer**；
退出 / 崩溃必须自动恢复，explorer 重启后仍要正确。开工前先想清楚「进程被强杀时怎么兜底恢复」
（例如启动时写入待恢复标记 + 托盘退出前恢复；只靠 `ProcessExit` 不够）。

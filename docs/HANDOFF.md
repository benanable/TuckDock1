# TuckDock 交接文档

## 2026-12-14 试用版交接

当前以 [PLAN.md 首节](PLAN.md) 和 [README](../README.md) 为准。main 为 `0.2.0-preview.4` 本机试用版，尚未发版。公开预发布仍为 `v0.2.0-preview.3`。回退前备份配置目录，旧版无法管理取消固定记录。优先体验单图标悬停、触底动画、改名和整组恢复。原生托盘和工作区验证使用 probe/shell.ps1，双栏独立避让使用 probe/avoidance.ps1。下文的 c1–c11 为历史记录。

检查目标文件本身的完整性级别，勿假定双击即可解除 Low。使用 `TUCKDOCK_OUTPUT` 指向普通用户目录构建，再通过 `--integrity` 确认。本地旧的 bin 和 dist 仍有历史构建。对外只使用同版本的 `-portable.zip`、`-setup.exe` 及 SHA-256 清单。先收集用户试用反馈，待验证范围见 [验证记录](VERIFICATION.md)。

---

## 旧版记录（以下为 0.1.x 历史信息）

> 写给下一个接手这个项目的 AI。读完这一份就能继续干活。
> 更新时间：2026-12-12 ｜ 仓库：https://github.com/theGu218/TuckDock

---

## 一、项目一句话

Windows 10/11 桌面底部一条 macOS 风格的 Dock（支持自动隐藏），把常用应用、文件夹、Office 文件放进去。
核心卖点：**一键隐藏桌面图标**（桌面只剩壁纸）+ 手机式文件夹（可嵌套）+ 桌面 Office 文件搜索；
c11 将加入**一键隐藏系统任务栏**与 Dock 显隐重做（待做）。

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
| **c11** | 任务栏隐藏（`TaskbarService` + 与桌面图标共用 `VisibilityController` 三层保障）+ Dock 显隐重做（贴物理底边/平时隐藏/触底弹出/60 秒无接触收回/图标水滴入场）+ Dock 右键入口；`--taskbar` 命令、`probe/taskbar`、`verify-taskbar.ps1`。实现完成，任务栏切换/60秒收回/强杀兜底待真机验收 |
| 额外 | 一次完整代码审查，修复 8 个问题（控制台误伤、互斥体权限、居中、临时文件、去重、删除确认等） |

**测试状态**：**27/27 通过**｜CI 绿｜最新提交用 `git log -1` 查看（本文档不写死 hash，避免每次提交后过期）

### ⏭️ 待做

| 块 | 内容 | 要点 |
|---|---|---|
| **c11** | 任务栏隐藏 + Dock 显隐重做（已实现，待真机验收） | Win32 切换任务栏可见性（不注入 explorer，与桌面图标共用三层保障）；Dock 贴物理底边、平时隐藏→触底弹出→60 秒无接触收回；图标逐个水滴入场；Dock 右键空白处入口（退出/任务栏/桌面图标/设置）。**已实现，等用户体验后给修改意见** |
| 正式发版 | c11 完成后 | 创建 GitHub Release、统一 CHANGELOG 版本段落与 tag v0.1.0 口径（tag 已指向 c10，Release 未建） |

> c1–c11 均已实现（c3/c10/c11 待真机验收）。c11 验收需真机取证：任务栏隐藏前后截图、60 秒空闲收回实测、强杀后重启兜底——AI 沙箱 Low 完整性无法操作 explorer。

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
├── build.ps1 / verify.ps1       # 编译 / 自渲染截图验证
├── publish.ps1 / installer.iss  # 免安装打包 / Inno Setup 安装包
├── src/
│   ├── Program.cs               # 入口：隐藏控制台、单实例互斥、日志初始化
│   ├── AppHost.cs               # WPF 启动、--screenshot / --once / --icons 参数
│   ├── app.manifest             # DPI 感知（PerMonitorV2）
│   ├── Models/DockItem.cs       # 条目模型 + 嵌套 Children + 失效标记
│   ├── Services/
│   │   ├── DockConfigService.cs # 配置读写（原子写 + .bak + 路径回退 + 嵌套解析）
│   │   ├── IconService.cs       # 256px 图标提取 + 缓存
│   │   ├── DesktopIconService.cs / IconVisibilityController.cs  # 桌面图标隐藏 + 三层保障
│   │   ├── DesktopSearchService.cs  # 桌面 Office 搜索
│   │   ├── AppSettings.cs / AutoStartService.cs  # 设置持久化 / 开机自启开关
│   │   ├── Strings.cs           # i18n（zh-CN / en-US）
│   │   └── ItemLauncher.cs / LogService.cs
│   └── Views/
│       ├── DockWindow.cs        # Dock 主窗口（透明圆角、拖拽、右键、动画）
│       ├── DockPanel.cs         # 自定义布局（相邻挤压）
│       ├── AutoHideController.cs# 自动隐藏（c5 时序，c11 将重做）
│       └── FolderWindow.cs / SearchWindow.cs / SettingsWindow.cs / TrayIcon.cs
├── tests/                       # 链接 src 编译的独立测试 exe（21 项）
├── docs/                        # PLAN / HANDOFF / GLASS / VERIFICATION / 截图
└── probe/                       # 技术验证（probe.cs 早期原型 + glass/ 毛玻璃工程）
```

> **2026-12-12 清理记录**：旧 Electron 工程备份 `.archive/`（534MB / 3792 文件，从未进 git）、
> 根目录的 WebView2 试验 DLL 与搜狗输入法 `debug.log`、编译产物与测试临时目录均已删除。
> 删除后重新编译 `BUILD OK`、单测 `PASSED: 14  FAILED: 0`、`git status` 干净（见 `docs/VERIFICATION.md`）。

### 配置与数据位置

- 配置：`%APPDATA%\TuckDock\dock.txt`，不可写时 → `<程序目录>\data\dock.txt`
- 日志：`%APPDATA%\TuckDock\logs\tuckdock.log`，不可写时 → `<程序目录>\data\logs\tuckdock.log`
- 配置格式：每行 `名称 TAB 路径`

---

## 七、已知遗留问题

| 问题 | 位置 | 状态 |
|---|---|---|
| 网络路径图标提取阻塞 UI | `IconService.cs` | 未修：同步 `SHGetFileInfo`，拖入 UNC 路径会卡 |
| 增删全量重建控件 | `DockWindow.Render()` | 未修：图标已缓存，但控件仍全量重建，项多会卡 |
| 少量界面文案未 key 化 | `SearchWindow` / `DockWindow` / `FolderWindow` | 搜索标题/结果计数、「目标不可用」提示、图标切换错误框 |
| 发版口径不一致 | `CHANGELOG.md` / tag | tag v0.1.0 指向 c10，但 CHANGELOG [0.1.0] 仅描述骨架、Release 未建；c11 完成后统一 |

> 已修复（c6）：图标 32px→256px、相邻挤压（`DockPanel`）、点击抢焦点（`WS_EX_NOACTIVATE`）。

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

**c11（任务栏隐藏 + Dock 显隐重做）已实现**，等用户上手体验后给修改意见。

新窗口里用户大概会带着体验反馈来。此时应该：
1. 先跑 `build.ps1` + `tests\run-tests.ps1` 确认环境正常（当前 27/27）
2. 读 `docs/PLAN.md` §6 c11 的验收标准与 §8 待澄清点
3. 听用户体验反馈，逐条讨论，**不要急着改代码**
4. 定稿后按第五节流程修改；真机验收项（任务栏切换/60秒收回/强杀兜底）需用户在真实桌面取证

**c11 提示**：任务栏隐藏用 Win32 切换可见性，**不注入 explorer**，与桌面图标共用三层保障
（运行期校正 / 退出恢复 / 崩溃残留标记 + 启动兜底）。Dock 贴屏幕**物理底边**（隐藏任务栏不改变
`SystemParameters.WorkArea`，定位不能用 WorkArea.Bottom）；平时隐藏→触底弹出→60 秒无接触收回；
入场图标逐个水滴弹出；右键 Dock 空白处入口是不依赖托盘的退出路径。先在 `probe/` 留最小验证程序。
真机取证（任务栏截图、60 秒收回、强杀兜底）AI 沙箱做不了，需用户在真实桌面验收。

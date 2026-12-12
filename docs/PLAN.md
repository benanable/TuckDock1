# TuckDock 项目计划

> 依据 2026-12-12 的《TuckDock 项目指导书 v2》与实际代码取精华重写。
> 仓库：https://github.com/theGu218/TuckDock ｜ 协议：MIT ｜ 本地：`D:\deepseek_harness\desktop\tuckdock`

## 1. 项目定位

Windows 10/11 底部常驻 Dock —— 常用应用、文件夹、Office 文件收进一条 macOS 风格的悬浮栏；
一键隐藏原生桌面图标，桌面只剩壁纸。

核心卖点（按优先级）：

1. 桌面图标一键隐藏 / 恢复
2. 底部 Dock + 自动隐藏（v0.1.0 先常驻，自动隐藏随后加入）
3. 多类型入口（`.lnk` / `.exe`、文件夹、Office 文件）+ 真实图标
4. macOS 同款交互：悬停放大、相邻挤压、平滑过渡

## 2. 非目标（v0.1.0 范围外）

- 不做 macOS / Linux 版本
- 不替换系统桌面 shell，不注入 / 挂钩 `explorer.exe` 进程
- 不做插件生态与云同步
- 不上架微软商店；v1 不购买代码签名
- 不做全盘文件搜索（用户已有 Everything）
- 不做多显示器 / 副屏 Dock（仅主屏）

## 3. 技术约束（已确认）

| 项 | 决策 |
|---|---|
| UI | WPF（.NET Framework 4.8），纯代码构建控件树 |
| 语言 | C# 12（`LangVersion=12`，可用现代语法） |
| 编译 | .NET SDK 10 + `dotnet build`（`TuckDock.csproj`，产物仍为 net48） |
| 分发 | 安装包（Inno Setup）+ 裸 exe |
| 截图 | `verify.ps1` 走 `--screenshot` 自渲染窗口，**禁止全屏截图** |
| 流程 | 沿用 `CONTRIBUTING.md`：三命令全过 + 截图 + CI 绿灯才算完成 |

## 4. 功能需求（用户已确认）

- **手机式文件夹**：把图标拖进文件夹归类，显示缩略预览；点击展开网格；**支持多层嵌套**；条目可拖出
- **桌面 Office 搜索**：只检索桌面范围（含子目录）的 `.docx` / `.xlsx` / `.pptx`，点击直接打开
- **Dock 位置**：v0.1.0 常驻屏幕底部；自动隐藏随后加入
- **多语言**：zh-CN / en-US，文案全部 key 化
- **开机自启**：作为**设置里的一个开关**提供给用户，由用户自行决定开/关（默认关闭）。
  **程序不得在未获用户点击的情况下写入注册表自启项**；安装完成后的首次启动也不得默认开启。
  该功能随 c9（设置窗口）实现，c10 打包时一并分发。

## 5. 已知问题清单

### P0 数据安全 / 可用性

1. **配置会静默丢数据**：`Load()` 过滤不存在的路径，`Save()` 把过滤后的结果写回；U 盘未挂载时开机一次条目永久消失
2. **无法拥有空 Dock**：`items.Count > 0 ? items : Defaults()`，删光后重新冒出默认项
3. **没有退出入口**：无托盘、无标题栏，只能 Alt+F4 或杀进程
4. **无单实例保护**：双开后两个 Dock 互相覆盖同一配置文件
5. **Save 非原子写**：写入中途崩溃会损坏配置，且无备份

### P1 交互与视觉

6. 添加 / 删除项后窗口不重新居中（仅在 `Loaded` 定位一次）
7. 悬停放大不产生「相邻挤压」：`RenderTransform` 不参与布局，需自定义 `Panel.MeasureOverride`
8. 置顶窗口抢焦点：点击图标会激活 Dock，正在输入的应用失去键盘焦点；需 `WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW`
9. 右键直接删除，无确认、无撤销；拖入重复文件不去重
10. 图标只有 32px（`SHGFI_LARGEICON`），高 DPI 必糊；应取 256px
11. `Render()` 全量重建控件并重新提取图标，无缓存，项多时卡顿且打断动画
12. Dock 常驻会遮挡最大化窗口底部；无「全屏应用时自动隐藏」

### P2 工程与分发

13. 控制台子系统 exe，双击会闪黑框；`SetProcessDPIAware` 与 manifest 的 PerMonitorV2 重复
14. 异常被空 catch 吞掉，无日志，线上问题无从排查
15. 多显示器支持缺失：只用主屏 `SystemParameters.WorkArea`
16. `verify.ps1` 硬编码绝对路径，换机器即失效
17. ✅ 已解决：`probe/*.exe` 曾被杀入库，现由 `.gitignore` 忽略，仓库只留 `probe.cs` 与 `app.manifest`
18. 测试仅覆盖纯逻辑点，UI / 动画 / 拖放 / 图标提取零覆盖
19. `build.ps1` 递归搜索 GAC 找程序集，慢且脆；建议优先 Reference Assemblies

### 文档一致性问题

- README 技术栈表写「WPF（XAML）」，实际是纯代码控件树
- CHANGELOG 已写 `[0.1.0] - 2026-12-12` 并链到 `releases/tag/v0.1.0`，但仓库无 tag
- README / CHANGELOG 的 v0.1.0 路线与范围口径需统一

## 6. 分块计划与验收标准

**通用验收规则**：每块必须给出 `build.ps1` / `tests\run-tests.ps1` / `verify.ps1` 三条命令的原始输出
+ 截图人工确认 + commit hash + CI 绿灯链接，缺一不算完成。纯文档改动不跑 CI。

| 块 | 内容 | 验收标准 |
|---|---|---|
| **c1** 配置安全与基础加固 | P0-1/2/4/5：保留失效项并标记、空 Dock 可持久化、单实例互斥、原子写 + `.bak`；新增滚动日志 | ✅ **已完成**：9 项单测全过；双开第二个进程 56ms 退出；日志正常生成 |
| **c2** 毛玻璃与视觉验证（probe，风险前置） | 验证 Acrylic / BlurBehind 与 `AllowsTransparency` 的兼容性、硬件加速是否生效 | ✅ **已完成**：11 变体实测，唯一可行方案是 `AllowsTransparency=true` + `DwmEnableBlurBehindWindow`（圆角区域），旧 accent API 与 Win11 SystemBackdrop 均无效；报告见 `docs/GLASS.md`，证据见 `docs/glass/` |
| **c3** 桌面图标隐藏 / 恢复（核心卖点） | 用 Win32 方式切换桌面图标可见性，不注入 explorer 进程 | 🟡 **实现完成，待真实环境验收**：Win32 控制 `SysListView32` + Dock 开关 + 退出恢复 + 崩溃兜底 + explorer 重启自动校正；单测 16/16；真实截图需在桌面双击 `verify-icons.ps1`（AI 沙箱内进程为 Low 完整性，无法操作 explorer，详见 `docs/VERIFICATION.md`） |
| **c4** 托盘与退出入口 | 托盘图标 + 菜单（显示/隐藏 Dock、设置、退出） | ✅ **已完成**：托盘图标（程序内绘制，无需外部 .ico）+ 菜单（显示/隐藏 Dock、隐藏/显示桌面图标、退出）；退出时先恢复桌面图标再结束进程；「设置」入口留到 c9（该版本的设置窗口尚不存在，不放灰项占位） |
| **c5** Dock 自动隐藏 | 平时收起，鼠标到达底边阈值滑出，移开延时收回 | ✅ **已完成**：`AutoHideController` 轮询全局光标，触底滑出、离开 700ms 收起；收起时只露 4px 并设 `WS_EX_TRANSPARENT` 点击穿透；托盘可开关 |
| **c6** 布局、动画与图标质量 | P1-6/7/8/10/11：自定义布局面板实现相邻挤压、图标缓存、窗口重新居中、`WS_EX_NOACTIVATE` | ✅ **已完成**：`DockPanel` 在 Measure/Arrange 里按缩放尺寸排版实现真实挤压；`IconService` 取 256px 并缓存；窗口加 `WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW` |
| **c7** 手机式嵌套文件夹 | 拖入归类 + 缩略预览 + 展开网格 + 多层嵌套 + 拖出 | ✅ **已完成**：`DockItem.Children` 支持任意层嵌套；配置用缩进 + `[g]` 前缀（旧格式兼容）；`FolderWindow` 展开网格、右键移出；文件拖到组图标即归类；2 个嵌套单测 |
| **c8** 桌面 Office 文件搜索 | 搜索入口实时过滤桌面范围 `.docx/.xlsx/.pptx`（含子目录） | ✅ **已完成**：`DesktopSearchService` 只搜桌面（含子目录）、限 200 条、异常不抛；`SearchWindow` 输入即过滤、回车/双击打开、空状态提示；3 个单测 |
| **c9** 设置窗口与 i18n | 通用/外观/行为/关于四页；zh-CN / en-US 全 key 化 | 🟡 **部分完成**：四页可用；**「开机自启」开关（默认关闭，用户勾选才写注册表，取消即删除）**；自动隐藏开关持久化；打开日志文件夹；语言切换覆盖设置窗口与托盘菜单（其余界面文案待后续 key 化） |
| **c10** 打包分发与发布 | Inno Setup 安装包 + 卸载清理 + 统一口径 | 🟡 **部分完成**：`publish.ps1` 生成免安装目录 + zip（已验证）；`installer.iss` 已写好（含可选自启任务、卸载清注册表），**但本机未安装 Inno Setup，安装包尚未编译**；tag/Release 未打 |

## 7. 质量与流程

- 三条命令必须全过：`build.ps1` → `tests\run-tests.ps1` → `verify.ps1`
- 截图必须人工打开确认，命令成功不等于功能正确
- 截图禁止包含桌面、浏览器等隐私内容（保持自渲染方式）
- bug 修复：先写失败测试 → 修复 → 全量回归
- CI 红灯不汇报完成、不发布
- 配置格式变更必须写迁移与回滚；涉及 Win32 API 需在 `probe/` 留最小验证程序
- 纯文档改动（README / CHANGELOG / docs）不触发 CI

## 8. 风险与待澄清

- **毛玻璃兼容性未验证**（c2）—— 这是「高级感」能否兑现的关键
- ~~**是否安装 .NET SDK 解除 C# 5 限制**~~ ✅ 已决：已安装 .NET SDK 10（`dotnet --version` → 10.0.405）并迁移到 SDK 工程，随 c1 一并完成
- 桌面图标隐藏的具体实现，以及 explorer 崩溃 / 重启场景下的恢复策略
- 多显示器与高 DPI 策略（v0.1.0 只做主屏）

## 9. 路线图

- **v0.1.0**：c1–c10 —— 包含桌面图标隐藏、自动隐藏 Dock、嵌套文件夹、桌面搜索、设置、i18n、安装包
- **v0.2.0**：拖拽排序增强、最近文件、快捷键唤出、主题
- **v0.3.0+**：图标包、WinUI 3 / .NET 8 迁移评估、自动更新、代码签名

## 10. 变更记录

- 2026-12-12 v6（本版）：明确「开机自启」是**设置里的用户可选开关**（默认关闭，程序不得替用户写入注册表），
  随 c9 实现、c10 随安装包分发；全部功能完成前不做任何系统级自启配置
- 2026-12-12 v5（本版）：c2 完成——新增 `probe/glass/` 验证程序与 `docs/GLASS.md` 报告；
  实测结论：`DwmEnableBlurBehindWindow` 可行，`SetWindowCompositionAttribute` 与 `DWMWA_SYSTEMBACKDROP_TYPE` 在本机无效
- 2026-12-12 v4：文档同步至实际状态——技术约束表由「C# 5 + csc」更正为「C# 12 + .NET SDK 10」；
  P2-17（probe 二进制入库）与「是否安装 .NET SDK」均标记为已解决；补充目录清理后三命令复验结论
- 2026-12-12 v3：吸收《项目指导书 v2》的已知问题清单（P0/P1/P2）、分块结构与质量补充；
  **推翻**其「嵌套文件夹与桌面搜索推迟到 v0.2」的决定（用户已明确要求这两项进 v0.1.0）；
  毛玻璃验证前置为 c2；新增配置安全为 c1 优先项
- 2026-12-12 v2：依据实际代码重写，废止 Electron / npm 相关验收
- 更早：Electron 阶段计划（已作废）

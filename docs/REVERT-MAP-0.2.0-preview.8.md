# 回滚地图 · 0.2.0-preview.8

> 背景：preview.8 的代码被合并为一笔提交（99a37f1，34 文件），单独回滚某个功能块需要手工摘 hunk。本文给出每块的文件/成员清单、块间依赖、回滚顺序与验证法，降低回滚成本。
> 基线：回滚参照 tag `v0.2.0-preview.7`（3bdf313）。**已发布历史不重写**；本文只指导在工作区做定向还原后以新提交发布修复版。

## 块清单与依赖

| 块 | 内容 | 依赖 |
| --- | --- | --- |
| B1 设置生命周期 | 非模态单实例/最小化恢复/保存失败气泡/弹窗归属 | 无（但 B2 依赖其 Rename 签名） |
| B2 导入+图标 | 导入预览/分组/批次撤销/批量管理；图标解析/Steam 兜底/泛型拒绝 | B1（Rename 的 owner 参数） |
| B3 自动更新 | 检查/通道/验签清单/更新器/回退/设置更新区/发布链路 | 共享 SettingsWindow、AppHost、TrayIcon；打包脚本互相耦合 |
| B4 体验收口 | 搜索容错后台化/英文/上限提示；托盘去同步等待；滑块合帧 | 无 |

**回滚顺序：B4 → B3 → B2 → B1**（逆依赖）。只回滚一块时，若其被依赖块仍在，需保留被依赖的签名/成员（见下）。

## B1 设置生命周期

- 整文件还原：无（均为共享文件成员）。
- 共享文件成员：
  - `src/Views/DockWindow.cs`：`OpenSettings()`、`FindEditor()` 用法、`SavePreferences()` 通知分支、`ContactOverride` 的 Minimized 排除、`Rename(...)` 的 owner 参数与取消按钮、`NotifySaveFailure` 属性。
  - `src/Views/SettingsWindow.cs`：构造里 Topmost 移除、`_index`、`Activated` 刷新、ColorDialog 的 PickerOwner。
  - `src/Views/TrayIcon.cs`：`NotifySaveFailure`、`OnSaveFailureClicked`。
  - `src/AppHost.cs`：`window.NotifySaveFailure = tray.NotifySaveFailure` 一行。
  - `src/Views/AppCenterWindow.cs`：两处 `Rename(..., this/owner: this)` 调用（回滚 B1 时若保留 B2，需把调用改回三参并删除 owner 形参以外的 B2 无关改动）。
- 测试/探针：`probe/settings-modal.ps1`（整文件删除或保留作回归）。
- 回滚后验证：`probe/settings.ps1`、`probe/preview.ps1`、单测全量；实机复核设置打开/最小化/重开。
- 数据兼容：无新增持久化键；回滚无数据迁移。

## B2 导入+图标

- 整文件还原/删除：`src/Services/ShortcutResolver.cs`、`src/Services/ImportBatch.cs`、`src/Views/ImportPreviewWindow.cs`（新增文件，回滚=删除）；`src/Services/ProgramShortcuts.cs`、`src/Services/IconService.cs`、`src/Services/IconNormalizer.cs`、`src/Services/ShortcutStore.cs`、`src/Models/AppCatalog.cs`、`src/Views/DockWindow.Catalog.cs` 还原到基线。
- 共享文件成员：`src/Views/AppCenterWindow.cs` 的导入流程（ImportPrograms）、批量管理（_batchMode/_batchBar/MatchBatchFilter/ToggleBatch/RemoveSelected/UpdateUndoButton/UndoImport）、Tile 的 batchCheck 分支。
- 测试/探针：tests 中 p8 图标/导入用例、`probe/import.ps1`、`probe/catalog.ps1` 的 `.Count` 适配（回滚 B2 需把 AddToCatalog 返回值改回 int 并还原该断言）。
- 回滚后验证：`probe/catalog.ps1`、`probe/preview.ps1`、单测全量；实机看图标与导入入口。
- 数据兼容：`imports.txt` 与清单内「开始菜单」分组为**数据**，回滚代码不会删除它们；旧代码忽略 imports.txt，分组仍可见（可手动解散）。

## B3 自动更新

- 整文件删除：`src/Services/VersionCompare.cs`、`UpdateFiles.cs`、`UpdateManifest.cs`、`UpdateChecker.cs`、`UpdateCoordinator.cs`、`updater/` 目录、`tools/make-update-key.ps1`、`tools/sign-manifest.ps1`、`probe/update.ps1`。
- 共享文件成员：`AppSettings.cs` 的 UpdateMode/UpdateChannel/LastUpdateCheckUtc/UpdateFailedVersion 键与读写；`AppHost.cs` 的 ready 参数/失败版本读取/启动自动检查计时器；`TrayIcon.cs` 的 NotifyUpdate；`SettingsWindow.cs` 关于页更新区与 _updateStatus/_updateNow；`DockWindow.cs` 的 Update 属性。
- 打包耦合（必须一起回滚）：`TuckDock.csproj`（System.Web.Extensions/System.Net.Http 引用、updater 排除）、`updater/TuckDock.Updater.csproj`、`build.ps1` 更新器构建行、`publish.ps1`（更新器入包/SHA256/签清单调用）、`installer.iss`（更新器文件/UsePreviousTasks）、`.github/workflows/ci.yml`（updater 路径与产物）。
- 测试：tests 中 p9 用例。
- 回滚后验证：build.ps1、publish.ps1、单测全量、`probe/settings.ps1`；CI 绿。
- 数据兼容：settings.txt 新增键被旧代码忽略；Updates 目录残留可手动删。

## B4 体验收口

- 整文件还原：`src/Services/DesktopSearchService.cs`、`src/Views/SearchWindow.cs`、`src/Services/NativeTray.cs`。
- 共享文件成员：`SettingsWindow.cs` 的 QueueRender 与滑块 ValueChanged 一行。
- 测试：tests 中 p10 用例。
- 回滚后验证：单测全量、`probe/preview.ps1`；实机搜索与滑块手感。
- 数据兼容：无。

## 定向回滚操作法

1. `git show v0.2.0-preview.7:<path>` 取基线内容；整文件块直接覆盖，共享文件只还原清单所列成员。
2. 删除该块新增文件与测试/探针 hunk。
3. 跑该块"回滚后验证"＋单测全量＋build/publish。
4. 以**新提交**发布修复版（如 0.2.0-preview.9），不 rewrite 已公开 tag。

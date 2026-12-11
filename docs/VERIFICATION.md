# 验证记录

## 环境

- Windows 10 / 11（x64）
- 构建机：.NET SDK 10（`dotnet --version` → 10.0.405）
- 目标框架：net48（使用者机器只需系统自带的 .NET Framework 4.8）

## 构建

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
# BUILD OK: bin\TuckDock.exe (23552 bytes)
```

## 单元测试

```powershell
powershell -ExecutionPolicy Bypass -File .\tests\run-tests.ps1
# PASSED: 14  FAILED: 0
```

覆盖的行为：

| 测试 | 验证点 |
|---|---|
| DockItem_IsFolder_TrueForDirectory | 目录识别为文件夹 |
| DockItem_IsFolder_FalseForFile | 文件不识别为文件夹 |
| DockItem_CommandName_NotMarkedMissing | 系统命令名不做存在性检查 |
| DockItem_CommandName_IsNotPathLike | 命令名不当作路径 |
| DockItem_AbsolutePath_IsPathLike | 绝对路径被识别为路径 |
| DockItem_ContainsPath_DetectsDuplicate | 重复目标可被检出 |
| DockItem_ContainsPath_IgnoresCase | 重复判定忽略大小写 |
| DockItem_ContainsPath_FalseForNew | 新目标不误判为重复 |
| P0-1 DockItem_MissingPath_KeptButFlagged | 路径失联的条目保留并标记 |
| P0-2 DockConfig_EmptyList_StaysEmpty | 空 Dock 持久化后仍为空 |
| DockConfig_NoFile_ReturnsDefaults | 首次运行给出默认项 |
| P0-5 DockConfig_ReSave_CreatesBackup | 二次保存生成 .bak |
| P0-5 DockConfig_CorruptFile_FallsBackToBackup | 内容损坏回退备份 |
| P0-5 DockConfig_Save_LeavesNoTempFile | 原子写不留 .tmp 残留 |

## 运行验证

```powershell
powershell -ExecutionPolicy Bypass -File .\verify.ps1
# SHOT SAVED: docs\dock-window.png
```

截图由程序自身渲染窗口生成（`--screenshot` 模式），不截取屏幕，不会包含桌面内容。

## 单实例验证

同时启动两个进程，第二个应在 1 秒内退出：

```powershell
# 第二个实例实测 56ms 退出，日志记录「检测到已有实例在运行，本次启动退出」
```

## 日志

- 首选位置：`%APPDATA%\TuckDock\logs\tuckdock.log`
- 该位置不可写时回退到：`<程序目录>\data\logs\tuckdock.log`
- 单文件超过 2MB 自动轮转为 `.1`

## CI

每次 push 自动执行：setup-dotnet 10.0.x → 构建 → 单元测试 → 产物上传。
结果见 https://github.com/theGu218/TuckDock/actions

## 证据

| 项 | 位置 |
|---|---|
| 运行截图 | `docs/dock-window.png` |
| 单元测试 | `tests/TestRunner.cs` |
| CI 配置 | `.github/workflows/ci.yml` |
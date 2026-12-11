# 开发规范

本文档规定本项目每次更新需要完成的步骤，以及提交、验证、发布的约定。

## 一、每次更新的标准流程

每完成一个功能或修复，按以下 10 项依次执行，缺一不可。

### 1. 开工前

| 动作 | 要求 |
|---|---|
| 明确目标 | 一句话说清这次改什么 |
| 明确验收标准 | 写成可检查的条件，能对照验证 |
| 影响分析 | 列出会修改的文件（代码 / 测试 / 文档 / 配置） |
| 拆分步骤 | 大功能拆成小步骤，一次只做一个 |

验收标准不明确、影响范围不清楚时，不动手。

### 2. 开发

| 动作 | 门槛 |
|---|---|
| 编写功能代码 | 能编译通过 |
| 同步编写单元测试 | 功能与测试同时完成，不事后补 |
| 更新文档 | README 功能清单、CHANGELOG、代码注释 |

### 3. 本地验证（三项全过才算完成）

```powershell
# 1) 编译
powershell -ExecutionPolicy Bypass -File .\build.ps1
# 期望输出：BUILD OK: bin\TuckDock.exe

# 2) 单元测试
powershell -ExecutionPolicy Bypass -File .\tests\run-tests.ps1
# 期望输出：PASSED: N  FAILED: 0

# 3) 运行截图
powershell -ExecutionPolicy Bypass -File .\verify.ps1
# 期望输出：SHOT SAVED: docs\dock-window.png
```

截图必须自己打开确认功能是否正确，不能只看命令成功。

### 4. 提交与推送

每步固定 **2 个 commit**，**分开 push**，让每个 commit 都单独经过 CI 验证。

**commit 1：代码 + 测试**
```
feat: 功能名称（简短说明）
```

**commit 2：文档 + 证据**
```
docs: 功能名称的验证截图与说明
```

例外：纯文档、纯配置的改动可以只提交 1 个 commit。

### 5. CI 验证

每次 push 后必须等 GitHub Actions 跑完并确认 **success**，才算这一步完成。

- CI 地址：https://github.com/theGu218/TuckDock/actions
- CI 内容：编译 → 单元测试 → 产物上传

CI 红灯时立即修复，不能以「本地是好的」为由跳过。

## 二、每次更新必须的交付物

- [ ] `BUILD OK` 的原始输出
- [ ] 单元测试 `PASSED: N  FAILED: 0` 的原始输出
- [ ] 功能截图（放在 `docs/`）
- [ ] 2 个 commit hash
- [ ] CI success 链接
- [ ] 一段说明：做了什么 / 如何对照验收标准 / 怎么验证

## 三、红线（触犯即停止）

1. 编译失败或测试有 `FAILED` 时，不允许提交。
2. 截图中功能不正确（窗口没出现、图标没显示、布局错乱）时，先修复再提交。
3. CI 为红灯时，不允许汇报「完成」。
4. 不允许仅凭「应该没问题」下结论，必须有截图或命令输出作为证据。
5. 不允许在截图中包含用户桌面、浏览器或其他隐私内容。

## 四、提交信息规范

| 前缀 | 用途 |
|---|---|
| `feat:` | 新增功能 |
| `fix:` | 修复缺陷 |
| `docs:` | 文档、截图 |
| `test:` | 测试相关 |
| `refactor:` | 重构（不改变行为） |
| `chore:` | 构建、配置、依赖 |
| `ci:` | CI 配置 |

## 五、版本与发布

版本号采用语义化版本 `主版本.次版本.修订号`：

| 情形 | 示例 |
|---|---|
| 修复缺陷 | `0.1.0` → `0.1.1` |
| 新增功能（兼容） | `0.1.x` → `0.2.0` |
| 不兼容变更 | `0.x` → `1.0.0` |

发布一个版本时额外执行：

1. 更新 `CHANGELOG.md`（把「未发布」改为版本号与日期）
2. 打 tag：`git tag v0.1.0 && git push origin v0.1.0`
3. 用 CHANGELOG 内容写 GitHub Release 说明
4. 上传打包产物
5. 确认回滚方式（退回上一个 tag）

## 六、代码约定

- 语言：C# 12，目标框架 `net48`（产物在使用者机器上零依赖）
- 构建：.NET SDK 10 + `dotnet build`，不再手写 csc 命令
- 可用现代语法（`?.`、`$""`、`nameof`、集合表达式、`switch` 表达式等）
- 注意 WPF 与 WinForms 存在同名类型（`MouseEventArgs`、`DragEventArgs`、`DataFormats`），
  主程序不启用 `UseWindowsForms`，需要时用 using 别名隔离
- 源文件使用 UTF-8 编码
- 中文注释与界面文案直接用中文，不额外做转义处理
- 公共方法写明用途与参数含义
- 不提交 `bin/`、`obj/`、`data/`、测试临时目录与任何 exe 产物

## 七、目录说明

```
build.ps1            编译脚本
verify.ps1           验证脚本（自渲染截图）
src/                 源码
  Program.cs         入口
  AppHost.cs         应用启动与截图逻辑
  Models/            数据模型
  Services/          图标提取、配置读写
  Views/             界面
tests/               单元测试
docs/                截图与验证记录
probe/               技术选型验证程序（保留作记录）
```

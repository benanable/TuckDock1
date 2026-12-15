# TuckDock 交接入口

**截至 2026-12-15**　最近发布的是 [0.2.0 Preview 5](https://github.com/theGu218/TuckDock/releases/tag/v0.2.0-preview.5)，对应提交 `c3a21c6`。主分支已改进重新登录时的显隐、悬停稳定性与两级联动，尚未发版。仍需实际重新登录和长时间鼠标悬停体验。应用收纳、多窗口预览和应用中心已讨论，尚未实现。

## 下次从哪里开始

1. 先核对用户最新要求、工作区改动和[开发计划](PLAN.md)。当前建议从设置保存失败的复现入手，先讨论失败提示和备份恢复方式。
2. 读 [AppSettings.cs](../src/Services/AppSettings.cs) 的读写逻辑，同时检查设置页、主栏显隐和托盘的调用方。用临时目录构造失败场景，不动真实配置。
3. 每次只推进一个小块。按[开发规范](../CONTRIBUTING.md)复查，再把实测结果和未覆盖范围写进[验证记录](VERIFICATION.md)。发布安排单独确认。

## 文档索引

| 想知道什么 | 去哪里看 |
| --- | --- |
| 已发布功能、下载和回退 | [使用说明](../README.md) · [更新日志](../CHANGELOG.md) |
| 接下来做什么、怎样算做好 | [开发计划](PLAN.md) · [版本路线图](ROADMAP.md) |
| 哪些行为需要保留、对应源码在哪里 | [交互约定](DESIGN.md) · [源码导航](ARCHITECTURE.md) |
| 有哪些问题、哪些已经测过 | [问题清单](ISSUES.md) · [验证记录](VERIFICATION.md) |
| 以前为什么这样设计 | [历史归档](archive/README.md) |

## 本机注意事项

若工作目录继承了低完整性标签，使用 `TUCKDOCK_OUTPUT` 指向普通用户可写目录，并通过 `--integrity` 确认运行进程为 `Medium`。核对实际产物版本，避免误用旧的 `bin` 或 `dist` 文件。

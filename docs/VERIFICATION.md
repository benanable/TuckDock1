# 验证记录

## 环境

- Windows 10 / 11（x64）
- .NET Framework 4.8（系统自带，无需安装）
- 编译器：系统自带 `csc`

## 构建

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
# BUILD OK: bin\TuckDock.exe
```

## 单元测试

```powershell
powershell -ExecutionPolicy Bypass -File .\tests\run-tests.ps1
# PASSED: 5  FAILED: 0
```

## 运行验证

```powershell
powershell -ExecutionPolicy Bypass -File .\verify.ps1
# 程序以 --screenshot 模式把自己的窗口渲染成 docs/dock-window.png
# （只渲染窗口本身，不截取屏幕，无隐私内容）
```

## CI

每次 push 自动执行：编译 → 单元测试 → 产物上传（`TuckDock-exe` artifact）。
结果见 https://github.com/theGu218/TuckDock/actions

## 证据

| 项 | 位置 |
|---|---|
| 运行截图 | `docs/dock-window.png` |
| 单元测试 | `tests/TestRunner.cs` |
| CI 配置 | `.github/workflows/ci.yml` |

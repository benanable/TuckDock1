# 毛玻璃验证报告（c2）

> 目的：确认 DWM 模糊能不能和 WPF 的 `AllowsTransparency` 共存，为 Dock 的「高级感」定下唯一实现方案。
> 结论：**可行**，用 `DwmEnableBlurBehindWindow` + 圆角模糊区域。`SetWindowCompositionAttribute` 与 Win11 的 `SystemBackdrop` 在本机均不可用。
> 验证程序：`probe/glass/`（独立工程，不参与 TuckDock 构建）｜证据：`docs/glass/`

---

## 1. 环境

| 项 | 值 |
|---|---|
| 系统 | Windows 11 26H2，Build **26300.10251**（注册表仍显示 "Windows 10 Home China"，按 build 判定为 Win11 内核） |
| 运行库 | .NET Framework 4.8（`net48`，与主程序一致） |
| 屏幕 | 主屏逻辑 1707×960，物理 2560×1440，DPI 150% |
| 进程架构 | x64（32/64 位一致） |

---

## 2. 方法

毛玻璃是 **DWM 在窗口后面合成**的效果，WPF 的 `RenderTargetBitmap` 抓不到，必须做真正的屏幕截取。
为了不把用户桌面拍进截图，程序按下面的方式取证：

1. 先铺一块**自绘背景画布**（1400×820，红→绿→蓝对角渐变 + 12 条白色竖条 + 6 条深色横条 + 大字 `GLASS PROBE BACKGROUND`），置顶显示；
2. 每个变体窗口（700×300，或 Dock 尺寸 900×130）叠在画布**正中央**；
3. 等待 DWM 合成稳定（1 秒）后，只截取**变体窗口矩形**——该矩形完全落在画布内部，画面里只有自绘内容，不含桌面/浏览器/任务栏。

遮罩要点：背景是**锐利的高对比条纹**，所以「有没有模糊」肉眼一望即知——条纹边缘锐利 = 没有模糊，边缘柔化 = 模糊生效。程序同时记录每个变体的 API 返回值、窗口 `WS_EX_LAYERED` 状态和窗口中心区域平均色。

复现：

```powershell
powershell -ExecutionPolicy Bypass -File .\probe\glass\run.ps1
# 产物：probe\glass\out\report.txt 与 out\shots\*.png
```

---

## 3. 结果矩阵

| 变体 | 窗口设置 | 调用的 API | 返回 | 截图观感 | 结论 |
|---|---|---|---|---|---|
| **A** | `AllowsTransparency=true` | `SetWindowCompositionAttribute` ACCENT_ACRYLIC(4) | 1（成功） | 均匀不透明深灰，**看不到背景** | ❌ 无效，且窗口被填成不透明 |
| **B** | `AllowsTransparency=true` | `SetWindowCompositionAttribute` BLURBEHIND(3) | 1（成功） | 同 A | ❌ 无效 |
| **C** | 非 layered | `SetWindowCompositionAttribute` ACCENT_ACRYLIC(4) | 1（成功） | 均匀深灰 | ❌ 无效 |
| **D** | 非 layered | `DWMWA_SYSTEMBACKDROP_TYPE=3`（Acrylic） | S_OK | 均匀深灰 | ❌ 无效 |
| **E** | 非 layered | `DWMWA_SYSTEMBACKDROP_TYPE=2`（Mica） | S_OK | 均匀深灰 | ❌ 无效 |
| **F（对照）** | `AllowsTransparency=true` | 无（当前 Dock 实现） | — | **透出背景，但条纹清晰、不模糊** | ⚠️ 只能算半透明 |
| **G** | 标准标题栏 | `DWMWA_SYSTEMBACKDROP_TYPE=2`（Mica） | S_OK | 深色内容区，无模糊 | ❌ 无效 |
| **H** | 标准标题栏 | `DWMWA_SYSTEMBACKDROP_TYPE=3`（Acrylic） | S_OK | 深色内容区，无模糊 | ❌ 无效 |
| **I** | `AllowsTransparency=true` | `DwmEnableBlurBehindWindow`（整窗区域） | S_OK | **背景条纹明显模糊、背景文字虚化** | ✅ **有效** |
| **J** | 同 I + 圆角区域 | `DwmEnableBlurBehindWindow` + `CreateRoundRectRgn` | S_OK | 模糊限定在圆角内 | ✅ **有效** |
| **K（成品）** | 同 J，Dock 尺寸 900×130 | 同上 | S_OK | 圆角 Dock 条内部模糊、圆角外不发糊 | ✅ **推荐方案** |

截图对照（`docs/glass/`）：

- [F 对照：半透明，不模糊](glass/F_layered_solid_control.png) — 条纹锐利
- [I 有效：DWM blur，整窗](glass/I_layered_dwm_blurbehind.png) — 条纹柔化
- [J 有效：圆角区域模糊](glass/J_layered_blur_round.png)
- [K 成品：Dock 外观](glass/K_dock_look.png)
- [A 无效：accent acrylic 变成不透明深灰](glass/A_layered_accent4_acrylic.png)

---

## 4. 结论与推荐参数

### 4.1 唯一可用方案

**WPF 层叠窗口（`AllowsTransparency=true`）+ `DwmEnableBlurBehindWindow`**。

```csharp
// 1) 窗口：AllowsTransparency = true, WindowStyle = None, Background = Transparent
//    （与当前 DockWindow 的设置完全一致，不需要改成非 layered）

// 2) 句柄创建后（SourceInitialized / Loaded 之后）设置模糊区域
[DllImport("dwmapi.dll")]
static extern int DwmEnableBlurBehindWindow(IntPtr hwnd, ref DWM_BLURBEHIND pBlurBehind);

[StructLayout(LayoutKind.Sequential)]
struct DWM_BLURBEHIND
{
    public int dwFlags;                 // DWM_BB_ENABLE(0x1) | DWM_BB_BLURREGION(0x2)
    public int fEnable;                 // 1 = 开启
    public IntPtr hRgnBlur;             // CreateRoundRectRgn(0,0,w+1,h+1,2r,2r)；IntPtr.Zero = 整窗
    public int fTransitionOnMaximized;  // 0 或 1
}

// 3) 圆角区域：4 个参数是椭圆宽高，等于「圆角半径 × 2」
//    Dock 圆角 26 → CreateRoundRectRgn(0, 0, w + 1, h + 1, 52, 52)
```

实测参数（对应截图 K，与当前 Dock 一致）：

| 项 | 值 |
|---|---|
| 窗口 | `AllowsTransparency=true`、`WindowStyle=None`、`Background=Transparent` |
| 面板背景 | 深色半透明 `#960E121A`（alpha 150 / 255） |
| 圆角 | 26（面板与模糊区域一致） |
| 边框 | `#3CFFFFFF` 1px |
| 阴影 | `DropShadowEffect`，BlurRadius 40、Opacity 0.6 |

### 4.2 明确不可用的路线（不要再试）

1. **`SetWindowCompositionAttribute`（accent）**：调用返回成功，但画面是不透明深灰、完全没有模糊。Win11 后续版本已移除旧 accent 模糊的实际效果，返回值不可信。
2. **`DWMWA_SYSTEMBACKDROP_TYPE`（Mica / Acrylic）**：无边框窗口与标准标题栏窗口都无可见效果；且 Mica 采样的是**桌面壁纸**，本来就不反映 Dock 背后的窗口内容，语义上也不适合悬浮 Dock。
3. 不要把 Dock 改成非 layered 窗口去迁就 SystemBackdrop——收益为零，还会丢掉真正的圆角与窗口外阴影。

---

## 5. 集成到主程序时的注意点（留给 c3 / c6）

1. **调用时机**：必须在窗口句柄创建之后（`SourceInitialized` / `Loaded`）；窗口尺寸变化（条目增删导致 `SizeToContent` 变化）后**必须重新调用**，因为模糊区域是按当时的窗口尺寸算的。
2. **失效退路**：系统「设置 → 个性化 → 颜色 → 透明效果」关闭、或 DWM 合成被禁用时，模糊会退化为不透明底。集成时用 `DwmIsCompositionEnabled` 判断，不可用时自动退回当前的「半透明纯色 + 阴影」。
3. **性能**：层叠窗口 + DWM 模糊在拖动/缩放时可能有额外合成开销，c6 做相邻挤压动画时需要实测（本报告只验证可行性，未做性能压测）。
4. **多显示器 / DPI**：模糊区域用物理像素尺寸（`GetWindowRect` 口径）；换屏时按 DPI 换算，必要时在 `DpiChanged` 后重新应用。
5. 阴影与模糊区域要**同一圆角半径**，否则四角会出现一条模糊的直角边（J 与 K 的差别就是这个）。

---

## 6. 证据

| 文件 | 内容 |
|---|---|
| `docs/glass/report.txt` | 11 个变体的 API 返回值、窗口状态、中心平均色、截图名 |
| `docs/glass/*.png` | 11 张变体截图（均只含自绘画布，不含桌面） |
| `probe/glass/Program.cs` | 验证程序源码（含全部 P/Invoke 与流程） |
| `probe/glass/run.ps1` | 一键编译 + 运行 + 输出路径 |

复验记录：主程序三命令同时通过（`BUILD OK` / `PASSED: 14 FAILED: 0` / `SHOT SAVED`），本次改动只涉及 `probe/` 与文档，未触碰 `src/`。

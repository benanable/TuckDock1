using System;
using System.Runtime.InteropServices;

namespace TuckDock.Services;

/// <summary>
/// 系统任务栏显示 / 隐藏（c11）。
///
/// 原理：主屏任务栏是 explorer 进程里的 <c>Shell_TrayWnd</c> 顶层窗口，
/// 对它调用 <c>ShowWindow</c> / <c>SetWindowPos</c> 即可隐藏/恢复。
/// 不注入 explorer、不改注册表、不结束 explorer，可逆；explorer 重启或
/// 系统自行恢复任务栏后，由 <see cref="VisibilityController"/> 定时校正回期望状态。
///
/// v0.1.0 只处理主屏任务栏（Shell_TrayWnd），副屏（Shell_SecondaryTrayWnd）不动。
/// 与桌面图标一样受进程完整性级别限制：Low 完整性沙箱内无法操作 explorer 窗口。
/// </summary>
public static class TaskbarService
{
    private const int SW_HIDE = 0;
    private const int SW_SHOW = 5;

    /// <summary>查找主屏任务栏（Shell_TrayWnd）窗口句柄。</summary>
    public static bool TryFindTaskbar(out IntPtr hWnd)
    {
        hWnd = FindWindow("Shell_TrayWnd", null);
        return hWnd != IntPtr.Zero;
    }

    /// <summary>设置任务栏可见性。true 显示、false 隐藏。</summary>
    public static bool TrySetVisible(bool visible, out string error)
    {
        error = string.Empty;

        if (!TryFindTaskbar(out IntPtr tray))
        {
            error = "找不到任务栏窗口（Shell_TrayWnd），explorer 可能未运行";
            return false;
        }

        int styleBefore = GetWindowLong(tray, GWL_STYLE);
        bool visibleBefore = IsWindowVisible(tray);

        // 两种 API 都试：SetWindowPos 直接改 WS_VISIBLE 样式位，ShowWindow 兜底。
        SetWindowPos(
            tray,
            IntPtr.Zero,
            0, 0, 0, 0,
            (visible ? SWP_SHOWWINDOW : SWP_HIDEWINDOW)
                | SWP_NOMOVE | SWP_NOSIZE | SWP_NOZORDER | SWP_NOACTIVATE);

        ShowWindow(tray, visible ? SW_SHOW : SW_HIDE);

        int styleAfter = GetWindowLong(tray, GWL_STYLE);
        bool visibleAfter = IsWindowVisible(tray);

        LogService.Info(
            $"任务栏 hwnd={tray} 目标={(visible ? "显示" : "隐藏")} "
            + $"styleBefore=0x{styleBefore:X8}(WS_VISIBLE={(styleBefore & WS_VISIBLE) != 0}) "
            + $"styleAfter=0x{styleAfter:X8}(WS_VISIBLE={(styleAfter & WS_VISIBLE) != 0}) "
            + $"IsWindowVisible: {visibleBefore} -> {visibleAfter}");

        if (visibleAfter == visible)
        {
            return true;
        }

        error = visible
            ? $"显示任务栏失败：调用后仍不可见（hwnd={tray}）"
            : $"隐藏任务栏失败：调用后仍可见（hwnd={tray}，完整性级别={DesktopIconService.GetProcessIntegrityLevel()}）";
        return false;
    }

    /// <summary>读取任务栏当前是否可见。</summary>
    public static bool TryGetVisible(out bool visible)
    {
        visible = false;
        if (!TryFindTaskbar(out IntPtr tray))
        {
            return false;
        }

        visible = IsWindowVisible(tray);
        return true;
    }

    private const int GWL_STYLE = -16;
    private const int WS_VISIBLE = 0x10000000;

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr FindWindow(string? lpClassName, string? lpWindowName);

    [DllImport("user32.dll")]
    private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

    [DllImport("user32.dll")]
    private static extern bool IsWindowVisible(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern int GetWindowLong(IntPtr hWnd, int nIndex);

    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(
        IntPtr hWnd, IntPtr hWndInsertAfter, int x, int y, int cx, int cy, uint uFlags);

    private const uint SWP_NOSIZE = 0x0001;
    private const uint SWP_NOMOVE = 0x0002;
    private const uint SWP_NOZORDER = 0x0004;
    private const uint SWP_NOACTIVATE = 0x0010;
    private const uint SWP_SHOWWINDOW = 0x0040;
    private const uint SWP_HIDEWINDOW = 0x0080;
}

using System;
using System.Runtime.InteropServices;

namespace TuckDock.Services;

// 只接收前台切换通知，不轮询窗口内容。回调在创建钩子的 UI 线程运行。
internal sealed class ForegroundTracker : IDisposable
{
    private delegate void Changed(IntPtr hook, uint kind, IntPtr window, int obj, int child, uint thread, uint time);
    [DllImport("user32.dll")] private static extern IntPtr SetWinEventHook(uint first, uint last, IntPtr module,
        Changed callback, uint process, uint thread, uint flags);
    [DllImport("user32.dll")] private static extern bool UnhookWinEvent(IntPtr hook);
    private readonly Changed _callback;
    private readonly IntPtr _hook;
    internal readonly WindowHistory History = new();

    internal ForegroundTracker()
    {
        const uint foreground = 3, skipOwnProcess = 2;
        _callback = (_, _, window, _, _, _, _) => History.Visit(window);
        _hook = SetWinEventHook(foreground, foreground, IntPtr.Zero, _callback, 0, 0, skipOwnProcess);
        History.Visit(AppWindow.Foreground);
    }

    /// <summary>退出时停止接收前台切换通知。</summary>
    public void Dispose()
    {
        if (_hook != IntPtr.Zero) UnhookWinEvent(_hook);
        GC.KeepAlive(_callback);
    }
}

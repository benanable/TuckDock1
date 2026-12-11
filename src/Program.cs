using System;
using System.Runtime.InteropServices;
using System.Threading;
using TuckDock.Services;

namespace TuckDock;

internal static class Program
{
    /// <summary>单实例互斥体名称（Global\ 前缀保证跨会话唯一）。</summary>
    private const string MutexName = @"Global\TuckDock.SingleInstance";

    [DllImport("kernel32.dll")]
    private static extern IntPtr GetConsoleWindow();

    [DllImport("user32.dll")]
    private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

    [STAThread]
    private static int Main(string[] args)
    {
        // 本产物使用控制台子系统（GUI 子系统在本机无法启动），
        // 启动后立刻隐藏控制台窗口。
        IntPtr console = GetConsoleWindow();
        if (console != IntPtr.Zero)
        {
            ShowWindow(console, 0 /* SW_HIDE */);
        }

        LogService.Initialize();
        LogService.Info("===== TuckDock 启动 =====");

        // 单实例：双开会互相覆盖同一份配置，必须阻止。
        using var mutex = new Mutex(initiallyOwned: true, MutexName, out bool createdNew);
        if (!createdNew)
        {
            LogService.Warn("检测到已有实例在运行，本次启动退出");
            return 0;
        }

        try
        {
            return AppHost.Run(args);
        }
        catch (Exception ex)
        {
            LogService.Error("未处理异常，程序退出", ex);
            return 1;
        }
        finally
        {
            LogService.Info("===== TuckDock 退出 =====");
            try
            {
                mutex.ReleaseMutex();
            }
            catch
            {
                // 忽略释放失败。
            }
        }
    }
}
using System;
using System.Runtime.InteropServices;
using System.Threading;
using TuckDock.Services;

namespace TuckDock;

internal static class Program
{
    /// <summary>
    /// 单实例互斥体名称。使用 <c>Local\</c> 前缀：该命名空间任何登录用户都可创建，
    /// 而 <c>Global\</c> 需要额外权限，普通用户下会抛异常。
    /// </summary>
    private const string MutexName = @"Local\TuckDock.SingleInstance";

    [DllImport("kernel32.dll")]
    private static extern IntPtr GetConsoleWindow();

    [DllImport("kernel32.dll")]
    private static extern uint GetConsoleProcessList(uint[] processList, uint processCount);

    [DllImport("user32.dll")]
    private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

    [STAThread]
    private static int Main(string[] args)
    {
        HideOwnConsole();

        string integrity = DesktopIconService.GetProcessIntegrityLevel();
        if (args.Length > 0 && (args[0] == "--integrity" ||
            (args.Length > 1 && (args[0] == "--screenshot" || args[0] == "--icons" || args[0] == "--taskbar"))))
        {
            if (Array.Exists(args, a => a == "--integrity"))
            {
                Console.WriteLine("integrity=" + integrity);
                return 0;
            }
            return AppHost.Run(args);
        }
        if (integrity != "Medium")
        {
            System.Windows.MessageBox.Show($"当前运行级别为 {integrity}。请从普通用户目录启动试用版，不要以管理员身份运行。", "TuckDock");
            return 1;
        }
        LogService.Initialize();
        LogService.Info("启动级别 " + integrity);
        LogService.Info("===== TuckDock 启动 =====");

        Mutex? mutex = null;
        bool createdNew = false;
        bool ownsMutex = false;

        try
        {
            mutex = new Mutex(initiallyOwned: false, MutexName, out createdNew);
            ownsMutex = createdNew && mutex.WaitOne(0);
        }
        catch (Exception ex)
        {
            LogService.Warn("无法确认单实例状态 " + ex.Message);
            System.Windows.MessageBox.Show("请先退出旧版 TuckDock 再启动。", "TuckDock");
            return 1;
        }

        if (mutex is not null && !ownsMutex)
        {
            LogService.Warn("检测到已有实例在运行，本次启动退出");
            mutex.Dispose();
            System.Windows.MessageBox.Show("TuckDock 已在运行。请右键旧版 Dock 空白处，选择退出后再打开新版。", "TuckDock");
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

            // 万一窗口没走正常关闭路径（异常、强退流程），这里再兜一次：
            // 只有存在「图标已隐藏」标记时才会动手，正常退出时无副作用。
            try
            {
                string dataDir = new DockConfigService().DataDirectory;
                IconVisibilityController.RecoverStaleState(dataDir);
                TaskbarVisibilityController.RecoverStaleState(dataDir);
            }
            catch (Exception ex)
            {
                LogService.Warn("退出兜底恢复桌面图标/任务栏失败：" + ex.Message);
            }

            if (mutex is not null)
            {
                try
                {
                    if (ownsMutex)
                    {
                        mutex.ReleaseMutex();
                    }
                }
                catch
                {
                    // 忽略释放失败。
                }
                mutex.Dispose();
            }
        }
    }

    /// <summary>
    /// 隐藏控制台窗口，但仅当控制台只属于本进程时。
    ///
    /// 本程序使用控制台子系统（GUI 子系统在部分 Windows 版本上无法启动），
    /// 双击运行时系统会为它分配独立控制台，隐藏它是安全的；
    /// 但从 CMD / PowerShell 调用时会继承对方的控制台，
    /// 此时隐藏窗口会连带隐藏用户自己的终端，必须保持原样。
    /// </summary>
    private static void HideOwnConsole()
    {
        IntPtr console = GetConsoleWindow();
        if (console == IntPtr.Zero)
        {
            return;
        }

        var processes = new uint[8];
        uint count = GetConsoleProcessList(processes, (uint)processes.Length);
        if (count != 1)
        {
            // 控制台被多个进程共享，说明是外部终端提供的，不要动。
            return;
        }

        ShowWindow(console, 0 /* SW_HIDE */);
    }
}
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

    [STAThread]
    private static int Main(string[] args)
    {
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
        string? shellIntegrity = string.Equals(integrity, "High", StringComparison.OrdinalIgnoreCase)
            || string.Equals(integrity, "System", StringComparison.OrdinalIgnoreCase)
            ? DesktopIconService.GetShellIntegrityLevel()
            : null;
        var integrityAction = DesktopIconService.EvaluateStartupIntegrity(integrity, shellIntegrity);
        if (integrityAction == StartupIntegrityAction.BlockLow)
        {
            System.Windows.MessageBox.Show(
                "当前运行级别为 Low（受限目录或沙箱环境），无法控制桌面与任务栏。\n请将 TuckDock 移至普通用户目录或通过安装包安装后重新启动。",
                "TuckDock");
            return 1;
        }
        bool notifyElevation = integrityAction == StartupIntegrityAction.AllowWithElevationNotice;
        LogService.Initialize();
        LogService.Info($"启动级别 {integrity}（桌面外壳 {shellIntegrity ?? "同级/未检测"}），控制台句柄 {GetConsoleWindow()}");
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
            return AppHost.Run(args, notifyElevation);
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
}
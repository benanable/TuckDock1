using System.Diagnostics;
using System.IO;
using TuckDock.Models;

namespace TuckDock.Services;

/// <summary>打开 Dock 条目的统一入口（Dock 与文件夹网格共用）。</summary>
public static class ItemLauncher
{
    /// <summary>通过系统关联打开指定条目。</summary>
    /// <param name="item">要打开的应用、文件或目录。</param>
    public static void Open(DockItem item) => TryOpen(item, null);

    internal static bool TryOpen(DockItem item, System.Action? failed)
    {
        try
        {
            item.RefreshAvailability();
            if (item.IsMissing || string.IsNullOrWhiteSpace(item.Path))
                throw new FileNotFoundException("目标暂时不可用，请检查文件或快捷方式。");
            var request = new ProcessStartInfo(item.Path) { UseShellExecute = true };
            if (item.Path is "shell:RecycleBinFolder" or "shell:MyComputerFolder" or "shell:Downloads")
                request = new ProcessStartInfo(ShortcutExport.Resolve("explorer.exe"), item.Path) { UseShellExecute = true };
            if (item.IsFolder) request.Verb = "open";
            var process = Process.Start(request);
            if (process != null) WatchStartup(process, item.Name, failed);
            LogService.Info($"已请求打开 {item.Name}");
            return true;
        }
        catch (System.Exception ex)
        {
            failed?.Invoke();
            LogService.Error($"打开失败 {item.Name}", ex);
            System.Windows.MessageBox.Show($"无法打开 {item.Name}\n{ex.Message}", "TuckDock");
            return false;
        }
    }

    // 中间启动器可能正常退出，只在非零退出时提前解除等待。
    private static async void WatchStartup(Process process, string name, System.Action? failed)
    {
        try
        {
            using (process)
            {
                bool exited = await System.Threading.Tasks.Task.Run(() => process.WaitForExit(2500));
                if (!exited || process.ExitCode == 0) return;
                failed?.Invoke();
                if (process.ExitCode != unchecked((int)0xC0000142)) return;
                LogService.Warn($"{name} 启动失败 0xc0000142");
            }
        }
        catch (System.Exception ex) { LogService.Warn("无法确认启动结果 " + ex.Message); }
    }
}

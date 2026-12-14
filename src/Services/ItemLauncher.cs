using System.Diagnostics;
using System.IO;
using TuckDock.Models;

namespace TuckDock.Services;

/// <summary>打开 Dock 条目的统一入口（Dock 与文件夹网格共用）。</summary>
public static class ItemLauncher
{
    public static void Open(DockItem item)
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
            if (process != null) WatchStartup(process, item.Name);
            LogService.Info($"已请求打开 {item.Name}");
        }
        catch (System.Exception ex)
        {
            LogService.Error($"打开失败 {item.Name}", ex);
            System.Windows.MessageBox.Show($"无法打开 {item.Name}\n{ex.Message}", "TuckDock");
        }
    }

    // Shell 接受请求后，目标仍可能在初始化阶段退出。仅监测明确的 DLL 初始化错误。
    private static async void WatchStartup(Process process, string name)
    {
        try
        {
            using (process)
            {
                bool exited = await System.Threading.Tasks.Task.Run(() => process.WaitForExit(2500));
                if (!exited || process.ExitCode != unchecked((int)0xC0000142)) return;
                LogService.Warn($"{name} 启动失败 0xc0000142");
            }
        }
        catch (System.Exception ex) { LogService.Warn("无法确认启动结果 " + ex.Message); }
    }
}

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
            if (item.IsFolder) request.Verb = "open";
            using var process = Process.Start(request);
            LogService.Info($"已请求打开 {item.Name}");
        }
        catch (System.Exception ex)
        {
            LogService.Error($"打开失败 {item.Name}", ex);
            System.Windows.MessageBox.Show($"无法打开 {item.Name}\n{ex.Message}", "TuckDock");
        }
    }
}

using System.Diagnostics;
using System.IO;
using TuckDock.Models;

namespace TuckDock.Services;

/// <summary>打开 Dock 条目的统一入口（Dock 与文件夹网格共用）。</summary>
public static class ItemLauncher
{
    public static void Open(DockItem item)
    {
        if (item.IsMissing || string.IsNullOrWhiteSpace(item.Path))
        {
            LogService.Warn($"条目不可用，已跳过打开：{item.Name}");
            return;
        }

        try
        {
            // 真实目录用资源管理器打开；文件、命令名交给 Shell 解析。
            if (Directory.Exists(item.Path))
            {
                Process.Start(new ProcessStartInfo("explorer.exe", "\"" + item.Path + "\""));
                return;
            }

            Process.Start(new ProcessStartInfo(item.Path) { UseShellExecute = true });
        }
        catch (System.Exception ex)
        {
            LogService.Error($"打开失败：{item.Name} -> {item.Path}", ex);
        }
    }
}

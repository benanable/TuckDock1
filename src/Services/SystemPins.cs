using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using TuckDock.Models;
using static TuckDock.Services.Strings;

namespace TuckDock.Services;

internal static class SystemPins
{
    internal static List<DockItem> List()
    {
        var items = new List<DockItem>();
        void Add(string name, string path)
        {
            if (!string.IsNullOrWhiteSpace(path)) items.Add(new DockItem { Name = name, Path = path });
        }
        Add(L("资源管理器", "File Explorer"), "explorer.exe");
        var browser = Browser();
        if (browser != null) Add(L("默认浏览器", "Default browser"), browser);
        if (!string.Equals(browser, ShortcutExport.Resolve("msedge.exe"), StringComparison.OrdinalIgnoreCase))
            Add("Microsoft Edge", "msedge.exe");
        Add(L("记事本", "Notepad"), "notepad.exe");
        Add(L("计算器", "Calculator"), "calc.exe");
        Add(L("任务管理器", "Task Manager"), "taskmgr.exe");
        Add(L("控制面板", "Control Panel"), "control.exe");
        Add(L("截图工具", "Snipping Tool"), "ms-screenclip:");
        Add(L("Windows 设置", "Windows Settings"), "ms-settings:");
        Add(L("桌面", "Desktop"), Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory));
        var downloads = new Guid("374DE290-123F-4565-9164-39C4925E467B");
        int result = SHGetKnownFolderPath(ref downloads, 0, IntPtr.Zero, out var pointer);
        try { Add(L("下载", "Downloads"), result == 0 ? Marshal.PtrToStringUni(pointer)! : "shell:Downloads"); }
        finally { Marshal.FreeCoTaskMem(pointer); }
        Add(L("文档", "Documents"), Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments));
        Add(L("图片", "Pictures"), Environment.GetFolderPath(Environment.SpecialFolder.MyPictures));
        Add(L("音乐", "Music"), Environment.GetFolderPath(Environment.SpecialFolder.MyMusic));
        Add(L("视频", "Videos"), Environment.GetFolderPath(Environment.SpecialFolder.MyVideos));
        Add(L("此电脑", "This PC"), "shell:MyComputerFolder");
        Add(L("回收站", "Recycle Bin"), "shell:RecycleBinFolder");
        return items;
    }

    private static string? Browser()
    {
        var path = new StringBuilder(1024);
        int size = path.Capacity;
        return AssocQueryString(0x1000, 2, "https", "open", path, ref size) == 0 && File.Exists(path.ToString())
            ? path.ToString() : null;
    }

    [DllImport("shlwapi.dll", CharSet = CharSet.Unicode)]
    private static extern int AssocQueryString(int flags, int query, string association, string verb, StringBuilder path, ref int length);
    [DllImport("shell32.dll")]
    private static extern int SHGetKnownFolderPath(ref Guid id, int flags, IntPtr token, out IntPtr path);
}

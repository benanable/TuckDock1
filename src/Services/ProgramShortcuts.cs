using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TuckDock.Models;

namespace TuckDock.Services;

// 用户选择导入后才扫描。只保留入口路径，不展开 .lnk 参数，不跟随目录链接。
internal static class ProgramShortcuts
{
    internal static List<DockItem> Scan(IEnumerable<string> roots)
    {
        var pending = new Stack<string>(roots.Where(Directory.Exists));
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var apps = new List<DockItem>();
        while (pending.Count > 0)
        {
            string path = pending.Pop();
            if (!seen.Add(path)) continue;
            try
            {
                foreach (var entry in new DirectoryInfo(path).EnumerateFileSystemInfos())
                {
                    if ((entry.Attributes & FileAttributes.Directory) != 0)
                    {
                        if ((entry.Attributes & FileAttributes.ReparsePoint) == 0) pending.Push(entry.FullName);
                    }
                    else if (ShortcutStore.IsShortcut(entry.Name) || entry.Extension.Equals(".exe", StringComparison.OrdinalIgnoreCase))
                        apps.Add(new DockItem { Name = Path.GetFileNameWithoutExtension(entry.Name), Path = entry.FullName });
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException)
            { LogService.Warn("跳过无法读取的开始菜单目录：" + ex.Message); }
        }
        return apps.OrderBy(i => i.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
    }
}

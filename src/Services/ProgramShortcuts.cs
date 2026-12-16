using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TuckDock.Models;

namespace TuckDock.Services;

/// <summary>导入扫描的分类结果。</summary>
internal enum ScanCategory
{
    Recommended,
    Maintenance,
    Document,
    Missing,
    Existing,
    /// <summary>与另一入口指向同一目标 exe 的重复入口（默认不勾选、默认隐藏）。</summary>
    Duplicate,
}

/// <summary>带来源元数据的扫描条目。</summary>
internal sealed class ScanEntry
{
    internal string Name = "";
    internal string Path = "";
    /// <summary>来源菜单（个人 / 公共）。</summary>
    internal string Menu = "";
    /// <summary>相对来源菜单根目录的目录层级。</summary>
    internal string RelDir = "";
    internal ScanCategory Category;
    internal DockItem ToItem() => new() { Name = Name, Path = Path };
}

// 用户选择导入后才扫描。只保留入口路径，不展开 .lnk 参数，不跟随目录链接。
internal static class ProgramShortcuts
{
    internal static List<ScanEntry> Scan(IEnumerable<string> roots)
    {
        var entries = new List<ScanEntry>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var root in roots.Where(Directory.Exists))
        {
            string menu = root.IndexOf("Common", StringComparison.OrdinalIgnoreCase) >= 0 ||
                root.StartsWith(Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms), StringComparison.OrdinalIgnoreCase)
                ? "公共" : "个人";
            var pending = new Stack<string>();
            pending.Push(root);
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
                        {
                            string rel = path.Length > root.Length ? path.Substring(root.Length).TrimStart('\\', '/') : "";
                            entries.Add(new ScanEntry
                            {
                                Name = Path.GetFileNameWithoutExtension(entry.Name),
                                Path = entry.FullName,
                                Menu = menu,
                                RelDir = rel == "." ? "" : rel,
                            });
                        }
                    }
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException)
                { LogService.Warn("跳过无法读取的开始菜单目录：" + ex.Message); }
            }
        }
        return entries.OrderBy(i => i.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
    }

    /// <summary>纯函数分类：已存在 > 维护/卸载 > 文档/网页 > 目标失效 > 推荐。</summary>
    internal static ScanCategory Classify(string name, string path, bool targetMissing, bool known)
    {
        if (known) return ScanCategory.Existing;
        string lower = name.ToLowerInvariant();
        string target = path.ToLowerInvariant();
        string[] maintenance = { "uninstall", "unins", "repair", "modify", "msiexec", "setup.exe",
            "install drivers", "install or uninstall", "licence manager", "license manager" };
        if (maintenance.Any(k => lower.Contains(k) || target.Contains(k))) return ScanCategory.Maintenance;
        string[] documents = { "documentation", "help", "readme", "guide", "manual", "website" };
        string[] docExt = { ".pdf", ".chm", ".html", ".htm", ".txt" };
        if (documents.Any(k => lower.Contains(k)) || docExt.Any(e => target.EndsWith(e)) ||
            target.StartsWith("http://") || target.StartsWith("https://")) return ScanCategory.Document;
        if (targetMissing) return ScanCategory.Missing;
        return ScanCategory.Recommended;
    }

    /// <summary>结合快捷方式解析与已知路径集合给扫描条目分类；同目标 exe 的后续入口标记为重复。</summary>
    internal static void ClassifyAll(IEnumerable<ScanEntry> entries, IEnumerable<string> knownPaths)
    {
        var known = new HashSet<string>(knownPaths, StringComparer.OrdinalIgnoreCase);
        var seenTarget = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var entry in entries)
        {
            bool missing = false;
            string? target = null;
            if (entry.Path.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase))
            {
                var plan = ShortcutResolver.For(entry.Path);
                missing = plan.TargetMissing && !plan.HasExplicit;
                target = plan.TargetExe;
            }
            else if (entry.Path.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
            {
                target = entry.Path;
            }
            entry.Category = Classify(entry.Name, entry.Path, missing, known.Contains(entry.Path));
            if (entry.Category == ScanCategory.Recommended && target != null && !seenTarget.Add(target))
                entry.Category = ScanCategory.Duplicate;
        }
    }
}
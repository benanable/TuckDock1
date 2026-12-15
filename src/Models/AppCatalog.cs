using System;
using System.Collections.Generic;
using System.Linq;

namespace TuckDock.Models;

// 清单和主栏的排序、分组相互独立。按入口路径去重，保留指向同一程序的不同参数快捷方式。
internal static class AppCatalog
{
    internal static bool IsApp(string path) =>
        path.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ||
        path.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase) ||
        path.EndsWith(".url", StringComparison.OrdinalIgnoreCase) ||
        path.StartsWith("shell:", StringComparison.OrdinalIgnoreCase) ||
        path is "ms-settings:" or "ms-screenclip:";

    internal static List<DockItem>? Parent(List<DockItem> list, DockItem item)
    {
        if (list.Contains(item)) return list;
        foreach (var group in list)
            if (group.Children is { } children && Parent(children, item) is { } parent) return parent;
        return null;
    }

    internal static List<DockItem> Search(List<DockItem> catalog, string query)
    {
        string term = query.Trim();
        return DockTree.Leaves(catalog).Where(i =>
            i.Name.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0).ToList();
    }

    internal static DockItem? ForPin(DockItem item, List<DockItem> pins, Func<string, string> resolve)
    {
        var known = new HashSet<string>(DockTree.Leaves(pins).Select(i => resolve(i.Path)), StringComparer.OrdinalIgnoreCase);
        var copy = DockTree.Snapshot(new[] { item });
        bool Duplicate(DockItem entry)
        {
            if (entry.Children == null) return !known.Add(resolve(entry.Path));
            entry.Children.RemoveAll(Duplicate);
            return entry.Children.Count == 0;
        }
        return Duplicate(copy[0]) ? null : copy[0];
    }

    internal static void Relocate(List<DockItem> catalog, string from, string to)
    {
        foreach (var item in DockTree.Leaves(catalog))
            if (string.Equals(item.Path, from, StringComparison.OrdinalIgnoreCase)) item.Path = to;
    }

    internal static void Include(List<DockItem> catalog, IEnumerable<DockItem> incoming, List<DockItem>? before = null)
    {
        var known = new HashSet<string>(DockTree.Leaves(catalog).Select(i => i.Path), StringComparer.OrdinalIgnoreCase);
        if (before != null) known.UnionWith(DockTree.Leaves(before).Select(i => i.Path));
        void Append(List<DockItem> target, IEnumerable<DockItem> source)
        {
            foreach (var item in source)
            {
                if (item.Children is { } children)
                {
                    // 首次复制保留原始结构。以后往同一组中添加时不要反复新建同名组。
                    var existing = before == null ? null :
                        target.FirstOrDefault(i => i.IsGroup && i.Name == item.Name)?.Children;
                    var copy = existing ?? new List<DockItem>();
                    Append(copy, children);
                    if (existing == null && copy.Count > 0) target.Add(new DockItem { Name = item.Name, Children = copy });
                }
                else if (IsApp(item.Path) && known.Add(item.Path))
                    target.Add(new DockItem { Name = item.Name, Path = item.Path, IsMissing = item.IsMissing });
            }
        }
        Append(catalog, incoming);
    }
}

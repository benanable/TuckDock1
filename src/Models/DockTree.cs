using System;
using System.Collections.Generic;
using System.Linq;

namespace TuckDock.Models;

/// <summary>在同一棵树内重排，先检查目标，禁止把文件夹塞进自己的后代。</summary>
internal static class DockTree
{
    internal static bool Move(List<DockItem> source, DockItem item, List<DockItem> destination,
        int index, DockItem? merge, string groupName)
    {
        int old = source.IndexOf(item);
        if (old < 0 || merge == item || (merge != null && !destination.Contains(merge))) return false;
        if (merge?.Children is { } group)
        {
            destination = group;
            index = group.Count;
            merge = null;
        }
        if (Contains(item, destination)) return false;
        if (source == destination && old < index) index--;
        source.RemoveAt(old);
        if (merge != null)
            destination[destination.IndexOf(merge)] = new DockItem { Name = groupName, Children = new() { merge, item } };
        else
            destination.Insert(Math.Max(0, Math.Min(destination.Count, index)), item);
        return true;
    }

    private static bool Contains(DockItem item, List<DockItem> destination) =>
        item.Children == destination || item.Children?.Any(child => Contains(child, destination)) == true;

    internal static List<DockItem> Snapshot(IEnumerable<DockItem> items) =>
        items.Select(i => new DockItem { Name = i.Name, Path = i.Path, Icon = i.Icon, IsMissing = i.IsMissing,
            Children = i.Children == null ? null : Snapshot(i.Children) }).ToList();
}

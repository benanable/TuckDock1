using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using TuckDock.Services;

namespace TuckDock.Models;

/// <summary>在同一棵树内重排，先检查目标，禁止把文件夹塞进自己的后代。</summary>
internal static class DockTree
{
    internal const int HistoryLimit = 30;

    internal static IEnumerable<DockItem> Leaves(IEnumerable<DockItem> items)
    {
        foreach (var item in items)
        {
            if (item.Children == null) yield return item;
            else foreach (var child in Leaves(item.Children)) yield return child;
        }
    }

    internal static void Dissolve(List<DockItem> list, DockItem group)
    {
        int index = list.IndexOf(group);
        if (index < 0 || group.Children == null) return;
        list.RemoveAt(index);
        list.InsertRange(index, group.Children);
    }

    internal static void Unpin(List<DockItem> list, DockItem item, List<DockItem> recent,
        ShortcutStore store, List<(string From, string To)> moves)
    {
        if (!list.Remove(item)) return;
        foreach (var leaf in Leaves(new[] { item }))
        {
            string old = leaf.Path;
            if (!store.Stored(old) || !File.Exists(old)) continue;
            leaf.Path = store.Restore(old);
            moves.Add((old, leaf.Path));
        }
        if (!item.IsGroup) Forget(recent, item.Path);
        recent.Insert(0, item);
        if (recent.Count > HistoryLimit) recent.RemoveRange(HistoryLimit, recent.Count - HistoryLimit);
    }

    internal static void Forget(List<DockItem> recent, string path) =>
        recent.RemoveAll(i => !i.IsGroup && string.Equals(i.Path, path, StringComparison.OrdinalIgnoreCase));

    // 冲突由界面预先提示，确认后才把已固定的入口移回恢复的组。
    internal static void Repin(List<DockItem> pins, List<DockItem> recent, DockItem record, DockItem restored)
    {
        var paths = new HashSet<string>(Leaves(new[] {restored}).Select(i => i.Path), StringComparer.OrdinalIgnoreCase);
        void RemoveConflicts(List<DockItem> list)
        {
            list.RemoveAll(i => !i.IsGroup && paths.Contains(i.Path));
            foreach (var child in list)
                if (child.Children != null) RemoveConflicts(child.Children);
        }
        RemoveConflicts(pins);
        foreach (string path in paths) Forget(recent, path);
        recent.Remove(record);
        pins.Add(restored);
    }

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

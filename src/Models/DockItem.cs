using System;
using System.Collections.Generic;
using System.IO;

namespace TuckDock.Models;

/// <summary>
/// Dock 上的一个入口：应用 / 文件夹 / 文件。
/// </summary>
public class DockItem
{
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// 目标的绝对路径；也允许是系统命令名（如 explorer.exe），此时不做存在性检查。
    /// </summary>
    public string Path { get; set; } = string.Empty;

    /// <summary>图标占位字符，仅在无法从文件提取图标时使用。</summary>
    public string? Icon { get; set; }

    /// <summary>
    /// 手机式文件夹组的子条目；为 null 表示这是普通入口。
    /// 非 null 时 Path 为空，Name 是组名，支持任意层嵌套。
    /// </summary>
    public List<DockItem>? Children { get; set; }

    /// <summary>是否为文件夹组（不是真实目录，而是 Dock 内的归类容器）。</summary>
    public bool IsGroup => Children is not null;

    /// <summary>
    /// 目标当前不可用（U 盘未挂载、网络盘断开、文件被移走）。
    /// 这类条目必须保留在配置里，只做标记，绝不能静默删除。
    /// </summary>
    public bool IsMissing { get; set; }

    /// <summary>是否为真实文件夹（不可用的条目不参与判断）。</summary>
    public bool IsFolder => !IsGroup && !IsMissing && IsPathLike && Directory.Exists(Path);

    /// <summary>路径形态（根路径）才做存在性检查；纯命令名跳过。</summary>
    public bool IsPathLike =>
        !string.IsNullOrWhiteSpace(Path) && System.IO.Path.IsPathRooted(Path);

    /// <summary>重新计算 <see cref="IsMissing"/>（组会递归处理子条目）。</summary>
    public void RefreshAvailability()
    {
        if (IsGroup)
        {
            foreach (DockItem child in Children!)
            {
                child.RefreshAvailability();
            }
            return;
        }

        if (string.IsNullOrWhiteSpace(Path))
        {
            IsMissing = true;
            return;
        }

        // 系统命令名（explorer.exe、notepad.exe 等）交由系统解析，不标记缺失。
        if (!IsPathLike)
        {
            IsMissing = false;
            return;
        }

        IsMissing = !File.Exists(Path) && !Directory.Exists(Path);
    }
}

/// <summary>Dock 条目集合的辅助操作。</summary>
public static class DockItemExtensions
{
    /// <summary>集合里是否已有同一个目标（忽略大小写，避免重复添加）。递归检查组内条目。</summary>
    public static bool ContainsPath(this IEnumerable<DockItem> items, string path)
    {
        foreach (DockItem item in items)
        {
            if (item.IsGroup)
            {
                if (item.Children!.ContainsPath(path))
                {
                    return true;
                }
                continue;
            }

            if (string.Equals(item.Path, path, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }
        return false;
    }

    /// <summary>统计暂不可用的条目数量（用于日志），会递归数到组内。</summary>
    public static int CountMissing(this IEnumerable<DockItem> items)
    {
        int count = 0;
        foreach (DockItem item in items)
        {
            if (item.IsGroup)
            {
                count += item.Children!.CountMissing();
            }
            else if (item.IsMissing)
            {
                count++;
            }
        }
        return count;
    }
}
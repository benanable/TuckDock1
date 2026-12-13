using System;
using System.Collections.Generic;
using System.IO;

namespace TuckDock.Services;

/// <summary>
/// 桌面 Office 文件搜索（c8）。
/// 只检索桌面范围（含子目录）的 .docx / .xlsx / .pptx，
/// 不做全盘搜索（用户已有 Everything）。
/// </summary>
public static class DesktopSearchService
{
    private static readonly HashSet<string> OfficeExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".docx",
        ".xlsx",
        ".pptx",
    };

    /// <summary>桌面目录（可能不存在，例如重定向到 OneDrive 后仍能取到）。</summary>
    public static string DesktopDirectory =>
        Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);

    /// <summary>扩展名是否属于要检索的 Office 文件。</summary>
    public static bool IsOfficeFile(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return false;
        }

        string extension = Path.GetExtension(path);
        return OfficeExtensions.Contains(extension);
    }

    /// <summary>文件名是否匹配关键字（空关键字 = 全部匹配，忽略大小写）。</summary>
    public static bool Matches(string path, string? keyword)
    {
        if (string.IsNullOrWhiteSpace(keyword))
        {
            return true;
        }

        string name = Path.GetFileName(path);
        return name.IndexOf(keyword!.Trim(), StringComparison.OrdinalIgnoreCase) >= 0;
    }

    /// <summary>
    /// 在桌面范围递归查找 Office 文件。
    /// 目录不存在或无权访问时返回空列表（绝不抛异常打断界面）。
    /// </summary>
    public static IReadOnlyList<string> FindOfficeFiles(string? keyword = null, int limit = 200)
    {
        var results = new List<string>();
        string root = DesktopDirectory;

        if (string.IsNullOrEmpty(root) || !Directory.Exists(root))
        {
            LogService.Warn("桌面目录不可用，搜索返回空结果：" + root);
            return results;
        }

        try
        {
            foreach (string file in Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories))
            {
                if (!IsOfficeFile(file) || !Matches(file, keyword))
                {
                    continue;
                }

                results.Add(file);

                if (results.Count >= limit)
                {
                    break;
                }
            }
        }
        catch (Exception ex)
        {
            LogService.Warn("搜索桌面文件时中断：" + ex.Message);
        }

        results.Sort(StringComparer.OrdinalIgnoreCase);
        return results;
    }
}

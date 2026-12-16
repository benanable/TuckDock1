using System;
using System.IO;
using System.Runtime.InteropServices;
using TuckDock.Models;

namespace TuckDock.Services;

internal static class ShortcutExport
{
    internal static string Resolve(string path)
    {
        if (Path.IsPathRooted(path) || path.Contains(":")) return path;
        if (path.Equals("explorer.exe", StringComparison.OrdinalIgnoreCase))
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), path);
        if (path.Equals("msedge.exe", StringComparison.OrdinalIgnoreCase))
        {
            foreach (var root in new[]{Environment.SpecialFolder.ProgramFilesX86, Environment.SpecialFolder.ProgramFiles, Environment.SpecialFolder.LocalApplicationData})
            {
                string edge = Path.Combine(Environment.GetFolderPath(root), @"Microsoft\Edge\Application\msedge.exe");
                if (File.Exists(edge)) return edge;
            }
        }
        string system = Path.Combine(Environment.SystemDirectory, path);
        return File.Exists(system) ? system : path;
    }

    internal static string Target(string path) => ReadTarget(path, forIcon: false);

    /// <summary>
    /// 判断快捷方式参数是否仅为无害来源标记（如 Chrome 安装器附带的 --source-shortcut-location=desktop）。
    /// 带实质功能参数（如 --app=...、--profile-directory=...、/k ...）返回 false，保留快捷方式独立性。
    /// </summary>
    internal static bool IsBenignArguments(string? arguments)
    {
        if (string.IsNullOrWhiteSpace(arguments)) return true;
        foreach (string token in arguments!.Trim().Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries))
        {
            string lower = token.Trim('"').ToLowerInvariant();
            bool benign = lower.StartsWith("--source-shortcut-location=", StringComparison.Ordinal) ||
                          lower.StartsWith("--launch-from=", StringComparison.Ordinal) ||
                          lower is "--from-desktop" or "--from-start-menu" or "--from-shortcut" or "--from-taskbar";
            if (!benign) return false;
        }
        return true;
    }

    // 仅当快捷方式未指定图标时，才尝试从其本地 EXE 获取更清晰的图像。
    internal static string? IconTarget(string path)
    {
        if (!path.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase) || path.Length < 3 || path[1] != ':')
            return null;
        string target = ReadTarget(path, forIcon: true);
        return target.Length > 2 && target[1] == ':' && target.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)
            ? target : null;
    }

    private static string ReadTarget(string path, bool forIcon)
    {
        object? shell = null, link = null;
        try
        {
            shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell", true)!);
            link = ((dynamic)shell).CreateShortcut(path);
            string? target = ((dynamic)link).TargetPath;
            if (!string.IsNullOrWhiteSpace(target)) target = Environment.ExpandEnvironmentVariables(target!);
            if (forIcon)
            {
                string? location = ((dynamic)link).IconLocation;
                return string.IsNullOrWhiteSpace(location) || location == ",0" || location == ", 0"
                    ? target ?? path : path;
            }
            string? arguments = ((dynamic)link).Arguments;
            return string.IsNullOrWhiteSpace(target) || !IsBenignArguments(arguments) ? path : target!;
        }
        catch (Exception ex) { LogService.Warn(ex.Message); return path; }
        finally
        {
            if (link != null) Marshal.ReleaseComObject(link);
            if (shell != null) Marshal.ReleaseComObject(shell);
        }
    }

    internal static string Write(DockItem item, string directory)
    {
        if (ShortcutStore.IsShortcut(item.Path)) return ShortcutStore.Transfer(item.Path, directory, false);
        string name = item.Name;
        foreach (char c in Path.GetInvalidFileNameChars()) name = name.Replace(c, '_');
        string dest = ShortcutStore.Available(directory, name + ".lnk");
        object? shell = null, link = null;
        try
        {
            shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell", true)!);
            link = ((dynamic)shell).CreateShortcut(dest);
            ((dynamic)link).TargetPath = Resolve(item.Path);
            ((dynamic)link).Save();
            if (!File.Exists(dest)) throw new IOException("快捷方式未创建。");
            return dest;
        }
        finally
        {
            if (link != null) Marshal.ReleaseComObject(link);
            if (shell != null) Marshal.ReleaseComObject(shell);
        }
    }
}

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

    internal static string Target(string path)
    {
        object? shell = null, link = null;
        try
        {
            shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell", true)!);
            link = ((dynamic)shell).CreateShortcut(path);
            string? target = ((dynamic)link).TargetPath;
            string? arguments = ((dynamic)link).Arguments;
            return string.IsNullOrWhiteSpace(target) || !string.IsNullOrWhiteSpace(arguments) ? path : target!;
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

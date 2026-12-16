using System;
using System.Linq;

namespace TuckDock.Services;

/// <summary>便携版更新只替换程序自身文件；用户数据与其余文件一律保留（纯函数，可单测）。</summary>
internal static class UpdateFiles
{
    private static readonly string[] ProgramFiles =
        { "TuckDock.exe", "TuckDock.exe.config", "TuckDock.Updater.exe", "README.md", "LICENSE" };

    internal static bool IsProgramFile(string name) =>
        ProgramFiles.Contains(name, StringComparer.OrdinalIgnoreCase);

    internal static bool IsProtected(string name) =>
        name.Equals("settings.txt", StringComparison.OrdinalIgnoreCase) ||
        name.Equals("dock.txt", StringComparison.OrdinalIgnoreCase) ||
        name.Equals("imports.txt", StringComparison.OrdinalIgnoreCase) ||
        name.Equals("Shortcuts", StringComparison.OrdinalIgnoreCase) ||
        name.Equals("data", StringComparison.OrdinalIgnoreCase) ||
        name.EndsWith(".bak", StringComparison.OrdinalIgnoreCase) ||
        name.EndsWith(".original", StringComparison.OrdinalIgnoreCase) ||
        name.EndsWith(".flag", StringComparison.OrdinalIgnoreCase);
}

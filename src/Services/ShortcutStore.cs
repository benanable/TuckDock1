using System;
using System.IO;

namespace TuckDock.Services;

/// <summary>仅收纳用户桌面第一层的本地快捷方式。所有写入均拒绝覆盖。</summary>
internal sealed class ShortcutStore
{
    internal string DirectoryPath { get; }
    private readonly string _desktop;

    public ShortcutStore(string dataDirectory, string desktop)
    {
        DirectoryPath = Path.Combine(dataDirectory, "Shortcuts");
        _desktop = desktop;
    }

    internal static bool IsShortcut(string path) =>
        path.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase) ||
        path.EndsWith(".url", StringComparison.OrdinalIgnoreCase);

    private static bool DirectChild(string path, string directory) =>
        !string.IsNullOrWhiteSpace(directory) && Path.IsPathRooted(path)
        && string.Equals(Path.GetDirectoryName(Path.GetFullPath(path)), directory, StringComparison.OrdinalIgnoreCase);

    internal bool Stored(string path) => IsShortcut(path) && DirectChild(path, DirectoryPath);

    internal string Collect(string path)
    {
        if (!IsShortcut(path) || !DirectChild(path, _desktop) || !File.Exists(path)
            || (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0) return path;
        Directory.CreateDirectory(DirectoryPath);
        string dest = Transfer(path, DirectoryPath, true);
        // 移动后相对 IconFile 会失效：改写为指向原桌面目录的绝对路径。
        ShortcutResolver.FixRelativeIcon(dest, _desktop);
        return dest;
    }

    internal string Restore(string path)
    {
        if (!Stored(path) || !Directory.Exists(_desktop)) throw new IOException("无法还原该快捷方式。");
        return Transfer(path, _desktop, true);
    }

    internal static string Transfer(string path, string directory, bool move)
    {
        string dest = Available(directory, Path.GetFileName(path));
        if (move) File.Move(path, dest);
        else File.Copy(path, dest, false);
        return dest;
    }

    internal static string Available(string directory, string name)
    {
        string dest = Path.Combine(directory, name);
        for (int n = 2; File.Exists(dest) || Directory.Exists(dest); n++)
            dest = Path.Combine(directory, Path.GetFileNameWithoutExtension(name) + " (" + n + ")" + Path.GetExtension(name));
        return dest;
    }
}

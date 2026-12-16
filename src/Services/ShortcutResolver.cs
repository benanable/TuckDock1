using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace TuckDock.Services;

/// <summary>一个快捷方式的图标来源与目标信息。</summary>
internal sealed class IconPlan
{
    /// <summary>显式图标文件（.lnk 的 IconLocation / .url 的 IconFile），已展开并绝对化；可能不存在。</summary>
    internal string? ExplicitFile;
    internal int ExplicitIndex;
    /// <summary>.lnk 指向的本地 exe（用于回退取图）。</summary>
    internal string? TargetExe;
    /// <summary>.lnk 的启动参数（用于区分同一宿主程序的不同入口）。</summary>
    internal string? Arguments;
    /// <summary>.url 的 URL。</summary>
    internal string? Url;
    /// <summary>.lnk 目标存在性检查失败（目标被卸载/移走）。</summary>
    internal bool TargetMissing;
    internal bool HasExplicit => ExplicitFile != null && File.Exists(ExplicitFile);
}

/// <summary>
/// 解析 .lnk / .url 的图标位置、目标与 URL。纯解析部分可单测；
/// .lnk 通过 WScript.Shell 读取，结果按快捷方式修改时间缓存。
/// </summary>
internal static class ShortcutResolver
{
    private static readonly Dictionary<string, (DateTime Stamp, IconPlan Plan)> Cache =
        new(StringComparer.OrdinalIgnoreCase);
    private static readonly object Gate = new();

    internal static IconPlan For(string path)
    {
        var stamp = default(DateTime);
        try { if (File.Exists(path)) stamp = File.GetLastWriteTimeUtc(path); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException) { }
        lock (Gate)
        {
            if (Cache.TryGetValue(path, out var cached) && cached.Stamp == stamp) return cached.Plan;
        }
        var plan = Parse(path);
        lock (Gate) Cache[path] = (stamp, plan);
        return plan;
    }

    internal static void Invalidate(string path)
    {
        lock (Gate) Cache.Remove(path);
    }

    private static IconPlan Parse(string path)
    {
        var plan = new IconPlan();
        try
        {
            if (path.EndsWith(".url", StringComparison.OrdinalIgnoreCase))
            {
                var url = ReadUrl(path);
                plan.Url = url.Url;
                plan.ExplicitIndex = url.IconIndex;
                if (!string.IsNullOrWhiteSpace(url.IconFile))
                    plan.ExplicitFile = ResolveIconPath(url.IconFile, Path.GetDirectoryName(Path.GetFullPath(path)));
            }
            else if (path.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase))
            {
                object? shell = null, link = null;
                try
                {
                    shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell", true)!);
                    link = ((dynamic)shell).CreateShortcut(path);
                    string? target = ((dynamic)link).TargetPath;
                    string? args = ((dynamic)link).Arguments;
                    string? location = ((dynamic)link).IconLocation;
                    plan.Arguments = string.IsNullOrWhiteSpace(args) ? null : args!.Trim();
                    var (file, index) = SplitIconLocation(location, Path.GetDirectoryName(Path.GetFullPath(path)));
                    plan.ExplicitFile = file;
                    plan.ExplicitIndex = index;
                    if (!string.IsNullOrWhiteSpace(target))
                    {
                        string expanded = Environment.ExpandEnvironmentVariables(target);
                        if (expanded.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) plan.TargetExe = expanded;
                        plan.TargetMissing = Path.IsPathRooted(expanded) && !File.Exists(expanded) && !Directory.Exists(expanded);
                    }
                }
                finally
                {
                    if (link != null) Marshal.ReleaseComObject(link);
                    if (shell != null) Marshal.ReleaseComObject(shell);
                }
            }
        }
        catch (Exception ex) { LogService.Warn("解析快捷方式图标来源失败：" + ex.Message); }
        return plan;
    }

    /// <summary>拆分「路径,索引」：从最后一个逗号切分且后缀为整数（含负资源 ID）；去引号、展开环境变量、相对路径按 baseDir 解析。</summary>
    internal static (string? File, int Index) SplitIconLocation(string? location, string? baseDir)
    {
        if (string.IsNullOrWhiteSpace(location)) return (null, 0);
        string text = Environment.ExpandEnvironmentVariables(location.Trim()).Trim();
        if (text.Length >= 2 && (text[0] == '"' || text[0] == '\'') && text[text.Length - 1] == text[0])
            text = text.Substring(1, text.Length - 2).Trim();
        int index = 0;
        int comma = text.LastIndexOf(',');
        if (comma >= 0 && int.TryParse(text.Substring(comma + 1).Trim(), out int parsed))
        {
            index = parsed;
            text = text.Substring(0, comma).Trim();
        }
        if (text.Length == 0) return (null, index);
        return (ResolveIconPath(text, baseDir), index);
    }

    internal static string ResolveIconPath(string file, string? baseDir)
    {
        string expanded = Environment.ExpandEnvironmentVariables(file.Trim().Trim('"'));
        if (!Path.IsPathRooted(expanded) && !string.IsNullOrWhiteSpace(baseDir))
            expanded = Path.Combine(baseDir, expanded);
        return Path.GetFullPath(expanded);
    }


    /// <summary>按 BOM / 严格 UTF-8 / 系统 ANSI 顺序识别编码读取 .url，兼容中文路径。</summary>
    internal static (string? IconFile, int IconIndex, string? Url) ReadUrl(string path)
    {
        byte[] bytes = File.ReadAllBytes(path);
        Encoding encoding;
        string text;
        if (bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF)
        { encoding = new UTF8Encoding(false); text = encoding.GetString(bytes, 3, bytes.Length - 3); }
        else if (bytes.Length >= 2 && bytes[0] == 0xFF && bytes[1] == 0xFE)
        { encoding = Encoding.Unicode; text = encoding.GetString(bytes, 2, bytes.Length - 2); }
        else if (bytes.Length >= 2 && bytes[0] == 0xFE && bytes[1] == 0xFF)
        { encoding = Encoding.BigEndianUnicode; text = encoding.GetString(bytes, 2, bytes.Length - 2); }
        else
        {
            try { text = new UTF8Encoding(false, true).GetString(bytes); encoding = new UTF8Encoding(false); }
            catch (DecoderFallbackException) { encoding = Encoding.Default; text = encoding.GetString(bytes); }
        }
        string? iconFile = null, url = null;
        int iconIndex = 0;
        foreach (var raw in text.Split('\n'))
        {
            string line = raw.Trim();
            int eq = line.IndexOf('=');
            if (eq <= 0) continue;
            string key = line.Substring(0, eq).Trim();
            string value = line.Substring(eq + 1).Trim();
            if (key.Equals("IconFile", StringComparison.OrdinalIgnoreCase)) iconFile = value;
            else if (key.Equals("IconIndex", StringComparison.OrdinalIgnoreCase)) int.TryParse(value, out iconIndex);
            else if (key.Equals("URL", StringComparison.OrdinalIgnoreCase)) url = value;
        }
        return (iconFile, iconIndex, url);
    }

    /// <summary>读取 .url 原文与编码，供收纳时改写相对 IconFile 后按原编码写回。</summary>
    internal static (string Text, Encoding Encoding) ReadUrlRaw(string path)
    {
        byte[] bytes = File.ReadAllBytes(path);
        if (bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF)
            return (new UTF8Encoding(false).GetString(bytes, 3, bytes.Length - 3), new UTF8Encoding(true));
        if (bytes.Length >= 2 && bytes[0] == 0xFF && bytes[1] == 0xFE)
            return (Encoding.Unicode.GetString(bytes, 2, bytes.Length - 2), Encoding.Unicode);
        try { return (new UTF8Encoding(false, true).GetString(bytes), new UTF8Encoding(false)); }
        catch (DecoderFallbackException) { return (Encoding.Default.GetString(bytes), Encoding.Default); }
    }

    internal static string? SteamPath() =>
        Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath", null) as string;

    /// <summary>Steam 游戏图标兜底候选（纯函数，steamPath 可注入便于单测）。</summary>
    internal static IEnumerable<string> SteamCandidates(string? url, string? steamPath, string? explicitBaseName)
    {
        if (url == null || steamPath == null) yield break;
        const string prefix = "steam://rungameid/";
        if (!url.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) yield break;
        string id = url.Substring(prefix.Length).Trim();
        if (id.Length == 0 || !int.TryParse(id, out _)) yield break;
        if (!string.IsNullOrWhiteSpace(explicitBaseName))
            yield return Path.Combine(steamPath, "steam", "games", explicitBaseName);
        yield return Path.Combine(steamPath, "appcache", "librarycache", id + "_icon.jpg");
        yield return Path.Combine(steamPath, "steam.exe");
    }

    /// <summary>收纳移动 .url 后，把相对 IconFile 改写为指向原目录的绝对路径（仅处理被移动的副本）。</summary>
    internal static void FixRelativeIcon(string movedPath, string originalDir)
    {
        try
        {
            if (!movedPath.EndsWith(".url", StringComparison.OrdinalIgnoreCase)) return;
            var (text, encoding) = ReadUrlRaw(movedPath);
            var info = ReadUrl(movedPath);
            if (string.IsNullOrWhiteSpace(info.IconFile) || Path.IsPathRooted(Environment.ExpandEnvironmentVariables(info.IconFile)))
                return;
            string absolute = ResolveIconPath(info.IconFile, originalDir);
            var lines = text.Split('\n');
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i];
                int eq = line.IndexOf('=');
                if (eq > 0 && line.Substring(0, eq).Trim().Equals("IconFile", StringComparison.OrdinalIgnoreCase))
                    lines[i] = line.Substring(0, eq + 1) + absolute;
            }
            File.WriteAllText(movedPath, string.Join("\n", lines), encoding);
        }
        catch (Exception ex) { LogService.Warn("改写收纳快捷方式图标路径失败：" + ex.Message); }
    }
}
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TuckDock.Models;
using static TuckDock.Services.Strings;

namespace TuckDock.Services;

/// <summary>开始菜单扫描条目的分类结果。</summary>
internal enum ScanCategory
{
    Recommended,
    Maintenance,
    Document,
    Missing,
    Existing,
    /// <summary>与另一入口指向同一目标 exe 的重复辅助入口（默认隐藏）。</summary>
    Duplicate,
}

/// <summary>带来源与解析元数据的开始菜单扫描条目。</summary>
internal sealed class ScanEntry
{
    internal string Name = "";
    internal string Path = "";
    /// <summary>来源菜单（个人 / 公共）。</summary>
    internal string Menu = "";
    /// <summary>相对来源菜单根目录的目录层级。</summary>
    internal string RelDir = "";
    /// <summary>解析出的目标程序路径（供去重与分类辅助判断）。</summary>
    internal string? TargetExe;
    /// <summary>解析出的启动参数。</summary>
    internal string? Arguments;
    internal ScanCategory Category;
    internal bool IsAuxiliary => Category != ScanCategory.Recommended && Category != ScanCategory.Existing;
    internal DockItem ToItem() => new() { Name = Name, Path = Path };
}

/// <summary>应用中心「全部应用」页的一个类别分组卡片。</summary>
internal sealed class AppCategoryGroup
{
    internal string Key = "";
    internal string Title = "";
    internal int Order;
    internal List<ScanEntry> Entries = new();
}

// 扫描系统开始菜单作为只读应用源。只保留入口路径，不跟随目录链接，不自动修改用户 dock.txt。
internal static class ProgramShortcuts
{
    private static readonly string[] MaintenanceWords =
    {
        "uninstall", "unins", "uninstaller", "repair", "modify", "msiexec", "setup.exe",
        "install drivers", "install or uninstall", "install additional", "licence manager", "license manager",
        "activate ", "deactivate ", "updater", "check for updates", "installer",
        "卸载", "修复安装", "安装向导", "驱动程序安装", "安装附加", "更新程序", "激活", "取消激活",
    };

    private static readonly string[] DocumentWords =
    {
        "documentation", "readme", "manual", "manuals", "module docs", "guide", "website",
        "release notes", "release note", "changelog", "faq", "faqs", "frequently asked",
        "license agreement", "eula", "getting started", "quickstart", "tutorial",
        "使用说明", "帮助文档", "用户手册", "官方网站", "发行说明", "常见问题", "快速入门",
    };

    private static readonly string[] DocumentExts = { ".pdf", ".chm", ".html", ".htm", ".txt", ".rtf", ".doc", ".docx" };

    // 以下宿主程序常通过不同 .lnk 参数启动完全不同的工具，同 exe 带不同参数时不合并去重。
    private static readonly HashSet<string> HostExecutables = new(StringComparer.OrdinalIgnoreCase)
    {
        "cmd.exe", "powershell.exe", "pwsh.exe", "wscript.exe", "cscript.exe",
        "mshta.exe", "rundll32.exe", "mmc.exe", "explorer.exe", "javaw.exe",
        "java.exe", "python.exe", "pythonw.exe", "wt.exe",
    };

    // 公共/系统/多产品集合目录：包含彼此独立的多个应用，不做“单套件只留一主入口”合并。
    private static readonly string[] MultiAppDirKeywords =
    {
        "windows", "accessories", "administrative", "system tools", "accessibility",
        "系统", "附件", "管理工具", "辅助功能", "startup", "启动",
        "microsoft office", "wps office", "libreoffice", "adobe", "jetbrains",
        "steam", "epic games", "games", "游戏", "microsoft visual studio",
    };

    private static readonly string[] SecondaryNameHints =
    {
        "safe mode", "debug", "command prompt", "command line", "console", "headless",
        "minimal", "reset", "troubleshoot", "config", "x86", "32-bit", "cmd", "cli",
        "powershell", "prompt", "命令行", "安全模式", "调试", "配置",
    };

    internal static bool IsHostExecutable(string exePath) =>
        HostExecutables.Contains(Path.GetFileName(exePath));

    private static readonly (string Key, string Zh, string En, int Order, string[] Keywords)[] CategoryRules =
    {
        ("dev", "开发与工程", "Development", 10, new[]
        {
            "visual studio", "vs code", "vscode", "code", "git", "github", "python", "anaconda", "conda", "miniconda",
            "node", "jetbrains", "pycharm", "intellij", "clion", "webstorm", "rider", "goland", "datagrip", "toolbox",
            "android studio", "docker", "postman", "apifox", "insomnia", "matlab", "simulink", "keil", "uvision",
            "stm32", "cubemx", "cubeide", "arduino", "altium", "kicad", "proteus", "multisim", "solidworks", "autocad",
            "vivado", "quartus", "labview", "cmake", "mingw", "msys", "wsl", "ubuntu", "debian", "kali",
            "terminal", "powershell", "cursor", "windsurf", "antigravity", "claude", "codex", "sublime", "notepad++",
            "navicat", "dbeaver", "mysql", "postgres", "redis", "xshell", "xftp", "mobaxterm", "putty", "winscp",
            "vmware", "virtualbox", "fiddler", "wireshark", "charles", "jdk", "dotnet", "rust", "cargo", "qt",
            "dev-c++", "codeblocks", "eclipse", "hbuilder", "微信开发者", "串口", "示波器", "仿真",
        }),
        ("office", "办公与学习", "Productivity", 20, new[]
        {
            "office", "wps", "word", "excel", "powerpoint", "onenote", "access", "publisher", "visio", "project",
            "libreoffice", "notion", "obsidian", "typora", "logseq", "xmind", "mindmaster", "acrobat", "foxit",
            "sumatrapdf", "cajviewer", "知网", "zotero", "endnote", "mendeley", "latex", "texstudio", "miktex",
            "印象笔记", "evernote", "有道", "翻译", "deepl", "anki", "calibre", "腾讯文档", "石墨", "金山文档",
            "draw.io", "diagrams", "mathpix", "geogebra", "wolfram", "mathematica", "origin", "spss", "stata",
            "pdf", "markdown", "笔记", "思维导图", "词典",
        }),
        ("comm", "网络与通讯", "Internet & Chat", 30, new[]
        {
            "chrome", "edge", "firefox", "brave", "opera", "vivaldi", "arc", "cent browser", "360浏览器", "夸克",
            "qq", "wechat", "微信", "tim", "钉钉", "dingtalk", "飞书", "feishu", "lark", "企业微信", "wecom",
            "telegram", "discord", "slack", "zoom", "teams", "腾讯会议", "voov", "skype", "whatsapp",
            "outlook", "thunderbird", "foxmail", "网易邮箱", "mail", "clash", "v2ray", "mihomo", "flclash",
            "shadowsocks", "sing-box", "wireguard", "tailscale", "zerotier", "openvpn", "watt toolkit", "steam++",
            "迅雷", "thunder", "idm", "internet download", "motrix", "qbittorrent", "aria2", "百度网盘", "阿里云盘",
            "onedrive", "dropbox", "google drive", "夸克网盘", "115", "todesk", "向日葵", "sunlogin", "anydesk", "parsec",
            "rustdesk", "teamviewer", "浏览器", "网盘",
        }),
        ("media", "影音与创作", "Media & Creative", 40, new[]
        {
            "potplayer", "vlc", "mpv", "kmplayer", "mpc-hc", "kodi", "plex", "jellyfin",
            "网易云", "cloudmusic", "qq音乐", "qqmusic", "酷狗", "kugou", "酷我", "spotify", "apple music", "itunes",
            "foobar", "lx music", "洛雪", "listen1", "bilibili", "哔哩哔哩", "爱奇艺", "腾讯视频", "优酷", "芒果",
            "obs", "剪映", "jianying", "capcut", "davinci", "premiere", "photoshop", "illustrator", "after effects",
            "lightroom", "audition", "indesign", "adobe", "figma", "blender", "cinema 4d", "maya", "3ds max",
            "gimp", "krita", "inkscape", "audacity", "fl studio", "ableton", "snipaste", "pixpin", "sharex",
            "faststone", "honeyview", "bandiview", "irfanview", "bandicam", "格式工厂", "handbrake", "ffmpeg",
            "音乐", "视频", "播放", "录屏", "剪辑", "截图", "画图", "相册", "相机",
        }),
        ("game", "游戏与平台", "Games", 50, new[]
        {
            "steam", "epic games", "wegame", "battle.net", "战网", "ea app", "origin", "ubisoft", "gog galaxy",
            "xbox", "playnite", "minecraft", "pcl", "hmcl", "genshin", "原神", "star rail", "星穹铁道", "崩坏",
            "zenless", "绝区零", "league of legends", "英雄联盟", "riot", "valorant", "counter-strike", "dota",
            "apex", "overwatch", "pubg", "naraka", "永劫无间", "黑神话", "wukong", "taptap", "mumu", "雷电模拟器",
            "bluestacks", "uu加速器", "雷神加速器", "奇游", "game", "games", "游戏",
        }),
        ("system", "系统与工具", "System & Tools", 60, new[]
        {
            "windows", "system", "accessories", "administrative", "powertoys", "everything", "listary", "wox", "utools",
            "7-zip", "winrar", "bandizip", "nanazip", "peazip", "geek", "hibitch", "wiztree", "spacesniffer", "treesize",
            "cpu-z", "gpu-z", "hwinfo", "aida64", "crystaldisk", "afterburner", "trafficmonitor", "process explorer",
            "火绒", "huorong", "360安全", "电脑管家", "联想", "lenovo", "legion", "asus", "armoury", "rog", "hp ", "dell",
            "nvidia", "geforce", "amd", "radeon", "intel", "realtek", "dolby", "logitech", "g hub", "razer", "corsair",
            "控制面板", "命令提示符", "任务管理器", "记事本", "计算器", "远程桌面", "资源管理器", "注册表", "事件查看器",
            "系统信息", "性能监视器", "磁盘清理", "字符映射表", "放大镜", "屏幕键盘", "附件", "管理工具", "系统工具",
            "壁纸", "wallpaper", "translucenttb", "tuckdock", "f.lux", "twinkle", "input", "输入法", "搜狗", "rime", "小狼毫",
        }),
    };

    /// <summary>扫描指定开始菜单目录列表，返回按名称排序的条目清单。</summary>
    internal static List<ScanEntry> Scan(IEnumerable<string> roots)
    {
        var entries = new List<ScanEntry>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var root in roots.Where(Directory.Exists))
        {
            string common = Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms);
            string menu = root.IndexOf("Common", StringComparison.OrdinalIgnoreCase) >= 0 ||
                (common.Length > 0 && root.StartsWith(common, StringComparison.OrdinalIgnoreCase))
                ? "公共" : "个人";
            var pending = new Stack<string>();
            pending.Push(root);
            while (pending.Count > 0)
            {
                string path = pending.Pop();
                if (!seen.Add(path)) continue;
                try
                {
                    foreach (var entry in new DirectoryInfo(path).EnumerateFileSystemInfos())
                    {
                        if ((entry.Attributes & FileAttributes.Directory) != 0)
                        {
                            if ((entry.Attributes & FileAttributes.ReparsePoint) == 0) pending.Push(entry.FullName);
                        }
                        else if (ShortcutStore.IsShortcut(entry.Name) || entry.Extension.Equals(".exe", StringComparison.OrdinalIgnoreCase))
                        {
                            string rel = path.Length > root.Length ? path.Substring(root.Length).TrimStart('\\', '/') : "";
                            entries.Add(new ScanEntry
                            {
                                Name = Path.GetFileNameWithoutExtension(entry.Name),
                                Path = entry.FullName,
                                Menu = menu,
                                RelDir = rel == "." ? "" : rel,
                            });
                        }
                    }
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException)
                { LogService.Warn("跳过无法读取的开始菜单目录：" + ex.Message); }
            }
        }
        return entries.OrderBy(i => i.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
    }

    /// <summary>纯函数分类：维护/卸载 &gt; 文档/网页 &gt; 目标失效 &gt; 已存在 &gt; 推荐（杂物永不因曾收录而放行）。</summary>
    internal static ScanCategory Classify(string name, string path, bool targetMissing, bool known, string? targetExe = null, string? url = null)
    {
        string lower = name.ToLowerInvariant();
        string target = (targetExe ?? path).ToLowerInvariant();
        string pathLower = path.ToLowerInvariant();

        if (MaintenanceWords.Any(k => lower.Contains(k) || target.Contains(k) || pathLower.Contains(k)))
            return ScanCategory.Maintenance;

        // 区分游戏协议 .url（如 steam://）与普通网页 .url（http/https）
        string urlLower = (url ?? "").Trim().ToLowerInvariant();
        bool isWebUrl = urlLower.StartsWith("http://") || urlLower.StartsWith("https://") ||
            pathLower.StartsWith("http://") || pathLower.StartsWith("https://");
        bool isHelpWord = lower == "help" || lower.EndsWith(" help") || lower.StartsWith("help ") ||
            DocumentWords.Any(k => lower.Contains(k));
        if (isHelpWord || isWebUrl || DocumentExts.Any(e => target.EndsWith(e) || pathLower.EndsWith(e)))
            return ScanCategory.Document;

        if (targetMissing) return ScanCategory.Missing;
        if (known) return ScanCategory.Existing;
        return ScanCategory.Recommended;
    }

    /// <summary>结合快捷方式解析与已知路径集合分类；同目标 exe 择优保留主入口，其余标为重复。</summary>
    internal static void ClassifyAll(IEnumerable<ScanEntry> entries, IEnumerable<string> knownPaths)
    {
        var list = entries as List<ScanEntry> ?? entries.ToList();
        var known = new HashSet<string>(knownPaths, StringComparer.OrdinalIgnoreCase);

        foreach (var entry in list)
        {
            bool missing = false;
            string? target = null;
            string? args = null;
            string? url = null;

            if (entry.Path.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase))
            {
                var plan = ShortcutResolver.For(entry.Path);
                missing = plan.TargetMissing && !plan.HasExplicit;
                target = plan.TargetExe;
                args = plan.Arguments;
            }
            else if (entry.Path.EndsWith(".url", StringComparison.OrdinalIgnoreCase))
            {
                var plan = ShortcutResolver.For(entry.Path);
                url = plan.Url;
            }
            else if (entry.Path.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
            {
                target = entry.Path;
            }

            entry.TargetExe = target;
            entry.Arguments = args;
            entry.Category = Classify(entry.Name, entry.Path, missing, known.Contains(entry.Path), target, url);
        }

        // 同目标 exe 去重：先按“更像主入口”的优先级排序，保留最优那一个，其余标记为 Duplicate。
        var groups = new Dictionary<string, List<ScanEntry>>(StringComparer.OrdinalIgnoreCase);
        foreach (var entry in list)
        {
            if (entry.Category != ScanCategory.Recommended && entry.Category != ScanCategory.Existing) continue;
            string? key = DedupeKey(entry);
            if (string.IsNullOrEmpty(key)) continue;
            if (!groups.TryGetValue(key!, out var bucket))
                groups[key!] = bucket = new List<ScanEntry>();
            bucket.Add(entry);
        }

        foreach (var bucket in groups.Values)
        {
            if (bucket.Count <= 1) continue;
            var primary = bucket.OrderBy(PrimaryScore).First();
            foreach (var other in bucket)
            {
                if (other == primary) continue;
                other.Category = ScanCategory.Duplicate;
            }
        }

        // 同套件子目录只保留一个主入口（如 Git Bash / Git CMD / Git GUI → 只留 Git Bash），避免刷屏。
        CollapseSingleSuiteDirs(list);
    }

    private static void CollapseSingleSuiteDirs(List<ScanEntry> list)
    {
        var byDir = list
            .Where(e => (e.Category == ScanCategory.Recommended || e.Category == ScanCategory.Existing) && TopDir(e).Length > 0)
            .GroupBy(TopDir, StringComparer.OrdinalIgnoreCase);

        foreach (var dirGroup in byDir)
        {
            string dir = dirGroup.Key;
            var members = dirGroup.ToList();
            if (members.Count <= 1) continue;
            string dirLower = dir.ToLowerInvariant();
            if (MultiAppDirKeywords.Any(k => dirLower.Contains(k))) continue;

            // 提取目录主干词（如 "Python 3.12" -> "python"、"Git" -> "git"），确认目录内成员确实是同一套件的子入口。
            string token = dirLower.Split(new[] { ' ', '-', '_', '.', '(', ')' }, StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? "";
            if (token.Length < 2) continue;
            int matchCount = members.Count(m => m.Name.IndexOf(token, StringComparison.OrdinalIgnoreCase) >= 0);
            if (matchCount * 2 < members.Count) continue;

            var primary = members.OrderBy(e => SuitePrimaryScore(e, dirLower)).First();
            foreach (var other in members)
            {
                if (other == primary) continue;
                other.Category = ScanCategory.Duplicate;
            }
        }
    }

    private static int SuitePrimaryScore(ScanEntry entry, string dirLower)
    {
        int score = PrimaryScore(entry);
        string lower = entry.Name.ToLowerInvariant();
        if (lower == dirLower) score -= 40;
        if (lower.Contains("bash")) score -= 25;
        if (lower.Contains("gui")) score += 10;
        if (lower.Contains("idle")) score -= 10;
        return score;
    }

    /// <summary>
    /// 按语义大类聚合应用（对齐 Windows 11 开始菜单类别卡片）：
    /// 命中内置用途大类归入对应大类；未命中者若来自含 ≥3 个应用的独立开始菜单顶层目录，则保留该目录作为卡片，否则归入「其他应用」。
    /// </summary>
    internal static List<AppCategoryGroup> BuildGroups(IEnumerable<ScanEntry> entries)
    {
        var list = entries.ToList();
        var buckets = new Dictionary<string, AppCategoryGroup>(StringComparer.OrdinalIgnoreCase);
        var uncategorized = new List<ScanEntry>();

        foreach (var entry in list)
        {
            var matched = MatchCategory(entry);
            if (matched is { } rule)
            {
                if (!buckets.TryGetValue(rule.Key, out var group))
                {
                    group = new AppCategoryGroup { Key = rule.Key, Title = L(rule.Zh, rule.En), Order = rule.Order };
                    buckets[rule.Key] = group;
                }
                group.Entries.Add(entry);
            }
            else
            {
                uncategorized.Add(entry);
            }
        }

        // 未命中内置大类的条目：同一独立顶层目录 ≥ 3 项则独立成卡，其余并入「其他应用」，避免碎卡满屏。
        var other = new AppCategoryGroup { Key = "other", Title = L("其他应用", "Other Apps"), Order = 90 };
        foreach (var dirGroup in uncategorized.GroupBy(TopDir, StringComparer.OrdinalIgnoreCase))
        {
            if (dirGroup.Key.Length > 0 && dirGroup.Count() >= 3)
            {
                var key = "dir:" + dirGroup.Key;
                buckets[key] = new AppCategoryGroup
                {
                    Key = key,
                    Title = dirGroup.Key,
                    Order = 75,
                    Entries = dirGroup.OrderBy(e => e.Name, StringComparer.CurrentCultureIgnoreCase).ToList(),
                };
            }
            else
            {
                other.Entries.AddRange(dirGroup);
            }
        }
        if (other.Entries.Count > 0) buckets[other.Key] = other;

        foreach (var g in buckets.Values)
            g.Entries = g.Entries.OrderBy(e => e.Name, StringComparer.CurrentCultureIgnoreCase).ToList();

        return buckets.Values
            .OrderBy(g => g.Order)
            .ThenByDescending(g => g.Entries.Count)
            .ThenBy(g => g.Title, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }

    private static (string Key, string Zh, string En, int Order, string[] Keywords)? MatchCategory(ScanEntry entry)
    {
        string haystack = (entry.Name + " " + entry.RelDir + " " + (entry.TargetExe ?? "") + " " + entry.Path).ToLowerInvariant();
        if (entry.Path.EndsWith(".url", StringComparison.OrdinalIgnoreCase))
        {
            var plan = ShortcutResolver.For(entry.Path);
            string url = (plan.Url ?? "").ToLowerInvariant();
            if (url.StartsWith("steam://") || url.StartsWith("com.epicgames.launcher://") || url.StartsWith("uplay://"))
                return CategoryRules.First(r => r.Key == "game");
        }
        foreach (var rule in CategoryRules)
        {
            foreach (var kw in rule.Keywords)
            {
                if (MatchesKeyword(haystack, kw)) return rule;
            }
        }
        return null;
    }

    private static bool MatchesKeyword(string text, string keyword)
    {
        int idx = text.IndexOf(keyword, StringComparison.Ordinal);
        if (idx < 0) return false;
        // 对极短纯英文词（如 "qq", "git", "obs", "pdf", "code", "word"）要求词边界，防止误匹配（如 "code" 匹配 "codec"）。
        if (keyword.Length <= 4 && keyword.All(c => c is >= 'a' and <= 'z'))
        {
            while (idx >= 0)
            {
                bool leftOk = idx == 0 || !char.IsLetterOrDigit(text[idx - 1]);
                int end = idx + keyword.Length;
                bool rightOk = end >= text.Length || !char.IsLetterOrDigit(text[end]);
                if (leftOk && rightOk) return true;
                idx = text.IndexOf(keyword, idx + 1, StringComparison.Ordinal);
            }
            return false;
        }
        return true;
    }

    private static string TopDir(ScanEntry entry)
    {
        if (string.IsNullOrWhiteSpace(entry.RelDir)) return "";
        int sep = entry.RelDir.IndexOfAny(new[] { '\\', '/' });
        return sep < 0 ? entry.RelDir : entry.RelDir.Substring(0, sep);
    }

    private static string? DedupeKey(ScanEntry entry)
    {
        if (string.IsNullOrWhiteSpace(entry.TargetExe)) return null;
        string target = entry.TargetExe!.Trim();
        string fileName = Path.GetFileName(target);
        if (HostExecutables.Contains(fileName) && !string.IsNullOrWhiteSpace(entry.Arguments))
            return target + "|" + entry.Arguments!.Trim();
        return target;
    }

    private static int PrimaryScore(ScanEntry entry)
    {
        int score = 0;
        if (entry.Category == ScanCategory.Existing) score -= 100;
        string lower = entry.Name.ToLowerInvariant();
        if (SecondaryNameHints.Any(h => lower.Contains(h))) score += 50;
        if (lower.Contains('(') || lower.Contains('（')) score += 15;
        if (!string.IsNullOrWhiteSpace(entry.Arguments)) score += 10;
        score += Math.Min(30, entry.Name.Length);
        return score;
    }
}

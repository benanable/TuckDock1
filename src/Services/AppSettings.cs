using System;
using System.IO;
using System.Text;

namespace TuckDock.Services;

/// <summary>
/// 应用设置（c9）。存于配置目录的 settings.txt，格式 <c>key=value</c>。
/// 目前包含：开机自启、语言、自动隐藏。
/// </summary>
public class AppSettings
{
    private const string FileName = "settings.txt";

    private readonly string _path;

    public AppSettings(string dataDirectory)
    {
        _path = Path.Combine(dataDirectory, FileName);
    }

    /// <summary>开机自启（默认关闭，由用户在设置里主动开启）。</summary>
    public bool AutoStart { get; set; }

    /// <summary>界面语言：zh-CN / en-US。</summary>
    public string Language { get; set; } = "zh-CN";

    /// <summary>Dock 自动隐藏（默认开启）。</summary>
    public bool AutoHide { get; set; } = true;
    internal bool SmartHide { get; set; } = true;

    public bool ShowDesktopToggle { get; set; }
    public bool ShowTaskbarToggle { get; set; }
    internal bool OfferLayout { get; private set; }

    internal void ChooseLayout(bool recommended)
    {
        OfferLayout = false;
        if (!recommended) return;
        ShowDesktopToggle = ShowTaskbarToggle = false;
        SmartHide = AutoHide = true;
        StatusAutoHide = false;
        StatusMode = 0;
        Size = 44;
        ResetAppearance();
    }
    public bool RememberVisibility { get; set; } = true;
    public bool HideDesktop { get; set; }
    public bool HideTaskbar { get; set; }
    public bool Collect { get; set; }
    public bool Status { get; set; } = true;
    public bool Running { get; set; } = true;
    internal bool AutoOverflow { get; set; } = true;
    internal bool ListOnly { get; set; }
    internal int WidthPercent { get; set; } = 100;
    internal int MinimumSize { get; set; } = 36;
    private readonly System.Collections.Generic.Dictionary<string, LaunchMode> _launchModes =
        new(StringComparer.OrdinalIgnoreCase);
    internal LaunchMode ModeFor(string key) => _launchModes.TryGetValue(key, out var mode) ? mode : LaunchMode.Smart;

    internal void SetLaunchMode(string key, LaunchMode mode)
    {
        if (mode == LaunchMode.Smart) _launchModes.Remove(key);
        else _launchModes[key] = mode;
    }
    public bool Glass { get; set; } = true;
    public bool Search { get; set; } = true;
    public bool Start { get; set; } = true;
    public bool StatusAutoHide { get; set; }
    public string Tint { get; set; } = "#E3EFFF";
    internal bool FollowTheme { get; set; } = true;
    public int Alpha { get; set; } = 62;
    public int Size { get; set; } = 44;
    public int Gap { get; set; } = 8;
    public int Delay { get; set; } = 60;
    public int Radius { get; set; } = 22;

    internal void ResetAppearance()
    {
        FollowTheme = Glass = true;
        Tint = "#E3EFFF";
        Alpha = 62;
        Radius = 22;
    }
    public int Zoom { get; set; } = 125;

    internal bool Motion { get; set; } = true;
    internal int HoverStyle { get; set; } = 1;
    internal int Influence { get; set; } = 35;
    internal bool Hover { get; set; } = true;
    internal bool FolderHover { get; set; } = true;
    internal int Lift { get; set; } = 6;
    internal int HoverMs { get; set; } = 160;

    internal int IdleMs { get; set; } = 1500;
    internal int EdgeMs { get; set; } = 150;
    internal int EdgePixels { get; set; } = 2;
    internal bool KeepDesktop { get; set; } = true;
    internal bool DodgeMaximized { get; set; } = true;
    internal bool DodgeWindows { get; set; } = true;
    internal bool BlockFullScreen { get; set; } = true;
    internal bool KeepHover { get; set; } = true;
    internal bool KeepFolder { get; set; } = true;
    internal bool KeepDrag { get; set; } = true;
    internal int StatusMode { get; set; } = 0;

    internal int Direction { get; set; } = 2;
    internal int RevealEffect { get; set; } = 0;
    internal int HideEffect { get; set; } = 0;
    internal int Speed { get; set; } = 100;
    internal int Bounce { get; set; } = 10;
    internal int Stagger { get; set; } = 35;

    internal void ResetMotion()
    {
        Motion = Hover = FolderHover = true;
        Direction = 2;
        Speed = 100;
        RevealEffect = HideEffect = 0;
        Bounce = 10;
        Stagger = 35;
        Zoom = 125;
        Lift = 6;
        HoverMs = 160;
        HoverStyle = 1;
        Influence = 35;
    }

    public string FilePath => _path;

    public void Load()
    {
        if (!File.Exists(_path))
        {
            return;
        }

        try
        {
            _launchModes.Clear();
            OfferLayout = true;
            FollowTheme = false;
            SmartHide = false; // 旧配置继续使用定时收起，直到用户选择新布局。
            bool hasTime = false, hasStatusMode = false;
            foreach (string line in File.ReadAllLines(_path, Encoding.UTF8))
            {
                int split = line.IndexOf('=');
                if (split <= 0)
                {
                    continue;
                }

                string key = line.Substring(0, split).Trim();
                string value = line.Substring(split + 1).Trim();

                switch (key)
                {
                    case "LayoutReviewed": OfferLayout = value != "1"; break;
                    case "SmartHide": SmartHide = value == "1"; break;
                    case "FollowTheme": FollowTheme = value == "1"; break;
                    case "Motion": Motion = value == "1"; break;
                    case "HoverStyle" when int.TryParse(value, out int style): HoverStyle = Math.Max(0, Math.Min(2, style)); break;
                    case "Influence" when int.TryParse(value, out int power): Influence = Math.Max(0, Math.Min(100, power)); break;
                    case "Hover": Hover = value == "1"; break;
                    case "FolderHover": FolderHover = value == "1"; break;
                    case "Lift" when int.TryParse(value, out int nLift): Lift = Math.Max(0, Math.Min(16, nLift)); break;
                    case "HoverMs" when int.TryParse(value, out int nHoverMs): HoverMs = Math.Max(60, Math.Min(400, nHoverMs)); break;
                    case "IdleMs" when int.TryParse(value, out int nIdleMs): hasTime = true; IdleMs = Math.Max(200, Math.Min(180000, nIdleMs)); break;
                    case "EdgeMs" when int.TryParse(value, out int nEdgeMs): EdgeMs = Math.Max(0, Math.Min(1000, nEdgeMs)); break;
                    case "EdgePixels" when int.TryParse(value, out int nEdgePixels): EdgePixels = Math.Max(1, Math.Min(15, nEdgePixels)); break;
                    case "KeepDesktop": KeepDesktop = value == "1"; break;
                    case "DodgeMaximized": DodgeMaximized = value == "1"; break;
                    case "DodgeWindows": DodgeWindows = value == "1"; break;
                    case "BlockFullScreen": BlockFullScreen = value == "1"; break;
                    case "KeepHover": KeepHover = value == "1"; break;
                    case "KeepFolder": KeepFolder = value == "1"; break;
                    case "KeepDrag": KeepDrag = value == "1"; break;
                    case "StatusMode" when int.TryParse(value, out int nStatusMode): hasStatusMode = true; StatusMode = Math.Max(0, Math.Min(2, nStatusMode)); break;
                    case "Direction" when int.TryParse(value, out int nDirection): Direction = Math.Max(0, Math.Min(2, nDirection)); break;
                    case "RevealEffect" when int.TryParse(value, out int nRevealEffect): RevealEffect = Math.Max(0, Math.Min(3, nRevealEffect)); break;
                    case "HideEffect" when int.TryParse(value, out int nHideEffect): HideEffect = Math.Max(0, Math.Min(3, nHideEffect)); break;
                    case "Speed" when int.TryParse(value, out int nSpeed): Speed = Math.Max(50, Math.Min(200, nSpeed)); break;
                    case "Bounce" when int.TryParse(value, out int nBounce): Bounce = Math.Max(0, Math.Min(16, nBounce)); break;
                    case "Stagger" when int.TryParse(value, out int nStagger): Stagger = Math.Max(0, Math.Min(90, nStagger)); break;
                    case "Tint":
                        if (System.Text.RegularExpressions.Regex.IsMatch(value, "^#[0-9a-fA-F]{6}$")) Tint = value;
                        break;
                    case "ShowDesktopToggle": ShowDesktopToggle = value == "1"; break;
                    case "ShowTaskbarToggle": ShowTaskbarToggle = value == "1"; break;
                    case "RememberVisibility": RememberVisibility = value == "1"; break;
                    case "HideDesktop": HideDesktop = value == "1"; break;
                    case "HideTaskbar": HideTaskbar = value == "1"; break;
                    case "Collect": Collect = value == "1"; break;
                    case "Status": Status = value == "1"; break;
                    case "LaunchMode":
                        int bar = value.IndexOf('|');
                        if (bar > 0 && bar + 1 < value.Length && Enum.TryParse(value.Substring(0, bar), out LaunchMode mode)
                            && Enum.IsDefined(typeof(LaunchMode), mode))
                            SetLaunchMode(value.Substring(bar + 1), mode);
                        break;
                    case "Running": Running = value == "1"; break;
                    case "AutoOverflow": AutoOverflow = value != "0"; break;
                    case "ListOnly": ListOnly = value == "1"; break;
                    case "WidthPercent" when int.TryParse(value, out int width): WidthPercent = Math.Max(30, Math.Min(100, width)); break;
                    case "MinimumSize" when int.TryParse(value, out int minimum): MinimumSize = Math.Max(36, Math.Min(68, minimum)); break;
                    case "Glass": Glass = value == "1"; break;
                    case "Search": Search = value == "1"; break;
                    case "Start": Start = value == "1"; break;
                    case "StatusAutoHide": StatusAutoHide = value == "1"; break;
                    case "Alpha" when int.TryParse(value, out int vAlpha): Alpha = Math.Min(100, Math.Max(0, vAlpha)); break;
                    case "Size" when int.TryParse(value, out int vSize): Size = Math.Min(68, Math.Max(36, vSize)); break;
                    case "Gap" when int.TryParse(value, out int vGap): Gap = Math.Min(18, Math.Max(2, vGap)); break;
                    case "Delay" when int.TryParse(value, out int vDelay): Delay = Math.Min(180, Math.Max(2, vDelay)); break;
                    case "Radius" when int.TryParse(value, out int vRadius): Radius = Math.Min(36, Math.Max(0, vRadius)); break;
                    case "Zoom" when int.TryParse(value, out int vZoom): Zoom = Math.Min(150, Math.Max(100, vZoom)); break;
                    case "AutoStart":
                        AutoStart = value == "1" || value.Equals("true", StringComparison.OrdinalIgnoreCase);
                        break;
                    case "Language":
                        Language = value.Length > 0 ? value : "zh-CN";
                        break;
                    case "AutoHide":
                        AutoHide = value == "1" || value.Equals("true", StringComparison.OrdinalIgnoreCase);
                        break;
                }
            }
            if (!hasTime) IdleMs = SmartHide ? 1500 : Delay * 1000;
            if (!hasStatusMode) StatusMode = StatusAutoHide ? 1 : AutoHide && !SmartHide ? 2 : 0;
        }
        catch (Exception ex)
        {
            LogService.Warn("读取设置失败，使用默认值：" + ex.Message);
        }
    }

    internal void SetRememberVisibility(bool remember, bool desktopHidden, bool taskbarHidden)
    {
        RememberVisibility = remember;
        HideDesktop = remember && desktopHidden;
        HideTaskbar = remember && taskbarHidden;
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_path) ?? ".");
            string temp = _path + ".tmp";

            var sb = new StringBuilder();
            sb.AppendLine("AutoStart=" + (AutoStart ? "1" : "0"));
            sb.AppendLine("Language=" + Language);
            sb.AppendLine("LayoutReviewed=" + (OfferLayout ? "0" : "1"));
            sb.AppendLine("AutoHide=" + (AutoHide ? "1" : "0"));
            sb.AppendLine("SmartHide=" + (SmartHide ? "1" : "0"));

            sb.AppendLine("ShowDesktopToggle=" + (ShowDesktopToggle ? "1" : "0"));
            sb.AppendLine("ShowTaskbarToggle=" + (ShowTaskbarToggle ? "1" : "0"));
            sb.AppendLine("RememberVisibility=" + (RememberVisibility ? "1" : "0"));
            sb.AppendLine("HideDesktop=" + (HideDesktop ? "1" : "0"));
            sb.AppendLine("HideTaskbar=" + (HideTaskbar ? "1" : "0"));
            sb.AppendLine("Collect=" + (Collect ? "1" : "0"));
            sb.AppendLine("Status=" + (Status ? "1" : "0"));
            sb.AppendLine("Running=" + (Running ? "1" : "0"));
            sb.AppendLine("AutoOverflow=" + (AutoOverflow ? "1" : "0"));
            sb.AppendLine("ListOnly=" + (ListOnly ? "1" : "0"));
            sb.AppendLine("WidthPercent=" + WidthPercent);
            sb.AppendLine("MinimumSize=" + MinimumSize);
            foreach (var entry in _launchModes)
                sb.AppendLine($"LaunchMode={entry.Value}|{entry.Key}");
            sb.AppendLine("Glass=" + (Glass ? "1" : "0"));
            sb.AppendLine("Search=" + (Search ? "1" : "0"));
            sb.AppendLine("Start=" + (Start ? "1" : "0"));
            sb.AppendLine("StatusAutoHide=" + (StatusMode == 1 ? "1" : "0"));
            sb.AppendLine("Alpha=" + Alpha);
            sb.AppendLine("Size=" + Size);
            sb.AppendLine("Gap=" + Gap);
            sb.AppendLine("Delay=" + Delay);
            sb.AppendLine("Radius=" + Radius);
            sb.AppendLine("Zoom=" + Zoom);
            sb.AppendLine("FollowTheme=" + (FollowTheme ? "1" : "0"));
            sb.AppendLine("Motion=" + (Motion ? "1" : "0"));
            sb.AppendLine("HoverStyle=" + HoverStyle);
            sb.AppendLine("Influence=" + Influence);
            sb.AppendLine("Hover=" + (Hover ? "1" : "0"));
            sb.AppendLine("FolderHover=" + (FolderHover ? "1" : "0"));
            sb.AppendLine("Lift=" + Lift);
            sb.AppendLine("HoverMs=" + HoverMs);
            sb.AppendLine("IdleMs=" + IdleMs);
            sb.AppendLine("EdgeMs=" + EdgeMs);
            sb.AppendLine("EdgePixels=" + EdgePixels);
            sb.AppendLine("KeepDesktop=" + (KeepDesktop ? "1" : "0"));
            sb.AppendLine("DodgeMaximized=" + (DodgeMaximized ? "1" : "0"));
            sb.AppendLine("DodgeWindows=" + (DodgeWindows ? "1" : "0"));
            sb.AppendLine("BlockFullScreen=" + (BlockFullScreen ? "1" : "0"));
            sb.AppendLine("KeepHover=" + (KeepHover ? "1" : "0"));
            sb.AppendLine("KeepFolder=" + (KeepFolder ? "1" : "0"));
            sb.AppendLine("KeepDrag=" + (KeepDrag ? "1" : "0"));
            sb.AppendLine("StatusMode=" + StatusMode);
            sb.AppendLine("Direction=" + Direction);
            sb.AppendLine("RevealEffect=" + RevealEffect);
            sb.AppendLine("HideEffect=" + HideEffect);
            sb.AppendLine("Speed=" + Speed);
            sb.AppendLine("Bounce=" + Bounce);
            sb.AppendLine("Stagger=" + Stagger);
            sb.AppendLine("Tint=" + Tint);
            File.WriteAllText(temp, sb.ToString(), Encoding.UTF8);
            if (File.Exists(_path)) File.Replace(temp, _path, _path + ".bak");
            else File.Move(temp, _path);
        }
        catch (Exception ex)
        {
            LogService.Error("保存设置失败", ex);
        }
    }
}

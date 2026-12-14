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
        Size = 44;
        ResetAppearance();
    }
    public bool RememberVisibility { get; set; } = true;
    public bool HideDesktop { get; set; }
    public bool HideTaskbar { get; set; }
    public bool Collect { get; set; }
    public bool Status { get; set; } = true;
    public bool Running { get; set; } = true;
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
    internal bool Hover { get; set; } = true;
    internal bool FolderHover { get; set; } = true;
    internal int Lift { get; set; } = 6;
    internal int HoverMs { get; set; } = 160;

    public string FilePath => _path;

    public void Load()
    {
        if (!File.Exists(_path))
        {
            return;
        }

        try
        {
            OfferLayout = true;
            FollowTheme = false;
            SmartHide = false; // 旧配置继续使用定时收起，直到用户选择新布局。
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
                    case "Hover": Hover = value == "1"; break;
                    case "FolderHover": FolderHover = value == "1"; break;
                    case "Lift" when int.TryParse(value, out int nLift): Lift = Math.Max(0, Math.Min(16, nLift)); break;
                    case "HoverMs" when int.TryParse(value, out int nHoverMs): HoverMs = Math.Max(60, Math.Min(400, nHoverMs)); break;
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
                    case "Running": Running = value == "1"; break;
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
            sb.AppendLine("Glass=" + (Glass ? "1" : "0"));
            sb.AppendLine("Search=" + (Search ? "1" : "0"));
            sb.AppendLine("Start=" + (Start ? "1" : "0"));
            sb.AppendLine("StatusAutoHide=" + (StatusAutoHide ? "1" : "0"));
            sb.AppendLine("Alpha=" + Alpha);
            sb.AppendLine("Size=" + Size);
            sb.AppendLine("Gap=" + Gap);
            sb.AppendLine("Delay=" + Delay);
            sb.AppendLine("Radius=" + Radius);
            sb.AppendLine("Zoom=" + Zoom);
            sb.AppendLine("FollowTheme=" + (FollowTheme ? "1" : "0"));
            sb.AppendLine("Motion=" + (Motion ? "1" : "0"));
            sb.AppendLine("Hover=" + (Hover ? "1" : "0"));
            sb.AppendLine("FolderHover=" + (FolderHover ? "1" : "0"));
            sb.AppendLine("Lift=" + Lift);
            sb.AppendLine("HoverMs=" + HoverMs);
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

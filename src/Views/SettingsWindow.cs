using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using TuckDock.Models;
using TuckDock.Services;
using static TuckDock.Services.Strings;

namespace TuckDock.Views;

public sealed partial class SettingsWindow : Window
{
    private readonly AppSettings _prefs;
    private readonly DockWindow _dock;
    private readonly Action _changed;
    private readonly StackPanel _page = new();
    private readonly StackPanel _nav = new();
    private readonly ScrollViewer _body;
    private readonly Border _notice = new() { Background = Brushes.OldLace, Padding = new Thickness(14, 10, 14, 10) };
    private string _section = "";
    private TextBlock _updateStatus = new() { TextWrapping = TextWrapping.Wrap, Foreground = SettingsTheme.Muted, Margin = new Thickness(0, 6, 0, 6) };
    private Button _updateNow = null!;
    private string? _pendingTag;
    private DispatcherTimer? _renderCoalesce;
    private int _index;
    private readonly SolidColorBrush _ink = SettingsTheme.Ink;
    private readonly SolidColorBrush _blue = SettingsTheme.Accent;

    public SettingsWindow(AppSettings settings, DockWindow dock, Action onChanged)
    {
        _prefs = settings;
        _dock = dock;
        _changed = onChanged;
        Width = 720;
        Height = Math.Min(650, SystemParameters.WorkArea.Height - 24);
        MinWidth = 580;
        MinHeight = 400;
        FontFamily = new FontFamily("Microsoft YaHei UI, Segoe UI");
        FontSize = 14;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Background = SettingsTheme.PageBg;
        Foreground = _ink;
        var layout = new Grid { Background = SettingsTheme.PageBg };
        layout.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(178) });
        layout.ColumnDefinitions.Add(new ColumnDefinition());
        var sidebar = new Border
        {
            Background = SettingsTheme.SidebarBg,
            BorderBrush = SettingsTheme.CardBorder,
            BorderThickness = new Thickness(0, 0, 1, 0),
            Padding = new Thickness(12, 22, 12, 14),
            Child = _nav,
        };
        layout.Children.Add(sidebar);
        _body = new ScrollViewer
        {
            Content = _page,
            Padding = new Thickness(26, 20, 24, 18),
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            FocusVisualStyle = null,
            Focusable = false,
        };
        _body.Resources.Add(typeof(ScrollBar), SettingsTheme.SlimScrollBarStyle);
        Grid.SetColumn(_body, 1);
        layout.Children.Add(_body);
        layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        layout.RowDefinitions.Add(new RowDefinition());
        Grid.SetRow(sidebar, 1);
        Grid.SetRow(_body, 1);
        Grid.SetColumnSpan(_notice, 2);
        layout.Children.Add(_notice);
        Content = layout;
        Build(0);
        KeyDown += (_, e) => { if (e.Key == Key.Escape) Close(); };
        // 非模态后外部操作（托盘恢复任务栏、取消固定等）可能改变状态：重新激活时刷新当前页并保留滚动位置。
        Activated += (_, _) =>
        {
            if (!IsLoaded) return;
            // 先让未提交的输入框落盘（LostKeyboardFocus 提交），避免重建丢输入。
            System.Windows.Input.Keyboard.ClearFocus();
            double position = _body.VerticalOffset;
            Build(_index);
            Dispatcher.BeginInvoke(new Action(() => _body.ScrollToVerticalOffset(position)), DispatcherPriority.Loaded);
        };
    }

    internal void ShowAnimationPage() => Build(3);
    internal void ShowAppsPage() => Build(4);
    internal void ShowDesktopPage() => Build(5);

    private void Build(int index)
    {
        _index = index;
        Title = T("settings.title");
        string[] names = { T("settings.general"), T("settings.appearance"), "Dock", L("动画", "Animation"), L("应用管理", "Apps"), L("桌面与任务栏", "Desktop & tray"), L("关于与诊断", "About") };
        string[] glyphs = { "\uE713", "\uE790", "\uE74C", "\uE945", "\uE71D", "\uE7F4", "\uE946" };
        _nav.Children.Clear();
        _nav.Children.Add(new TextBlock { Text = "TuckDock", Foreground = _blue, FontWeight = FontWeights.Bold,
            FontSize = 20, Margin = new Thickness(10, 0, 0, 20) });
        for (int i = 0; i < names.Length; i++)
        {
            int id = i;
            bool active = i == index;
            var icon = DockWindow.Glyph(glyphs[i], 15);
            icon.Effect = null;
            icon.Foreground = active ? _blue : SettingsTheme.Muted;
            icon.Margin = new Thickness(0, 0, 10, 0);
            var bar = new Border
            {
                Width = 3,
                Height = 16,
                CornerRadius = new CornerRadius(1.5),
                Background = active ? _blue : Brushes.Transparent,
                Margin = new Thickness(0, 0, 8, 0),
                VerticalAlignment = VerticalAlignment.Center,
            };
            var row = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            row.Children.Add(bar);
            row.Children.Add(icon);
            row.Children.Add(new TextBlock
            {
                Text = names[i],
                FontSize = 13.5,
                Foreground = active ? _blue : _ink,
                FontWeight = active ? FontWeights.SemiBold : FontWeights.Medium,
                VerticalAlignment = VerticalAlignment.Center,
            });
            _nav.Children.Add(DockWindow.ButtonTile(new Border
            {
                Background = active ? SettingsTheme.NavActiveBg : Brushes.Transparent,
                CornerRadius = new CornerRadius(9),
                Padding = new Thickness(6, 9, 8, 9),
                Margin = new Thickness(0, 1, 0, 1),
                Child = row,
            }, names[i], () => Build(id)));
        }
        _section = names[index];
        RefreshNotice();
        _body.ScrollToTop();
        _page.Children.Clear();
        _page.Children.Add(new TextBlock { Text = names[index], FontWeight = FontWeights.SemiBold, FontSize = 22,
            Foreground = _ink, Margin = new Thickness(0, 0, 0, 14) });
        switch (index)
        {
            case 0:
                if (_prefs.OfferLayout)
                {
                    Hint(L("推荐布局启用智能避让、44 号图标和默认玻璃外观，收起两个显隐按钮。保留应用与文件夹。", "Use smart dodge, 44px icons and default glass. Hide visibility buttons and keep your apps."));
                    ActionRow(L("应用新版推荐布局", "Use recommended layout"), () => { _prefs.ChooseLayout(true); Save(); Build(0); });
                    ActionRow(L("保留当前布局", "Keep current layout"), () => { _prefs.ChooseLayout(false); Save(); Build(0); });
                }
                if (_dock.IsPreview)
                    StartupControls(_prefs.AutoStart ? StartupState.Current : StartupState.Off, _ => true);
                else StartupControls(AutoStartService.Inspect(), AutoStartService.SetEnabled);
                Check(L("拖入时收纳桌面快捷方式", "Collect desktop shortcuts on drop"), _prefs.Collect, v => _prefs.Collect = v);
                Hint(L("默认只固定。开启后会移走个人桌面上的 .lnk、.url，取消固定时还原。文档和程序本体始终保留。", "Off by default. Only personal desktop .lnk and .url files move into storage. Unpin to restore them."));
                ActionRow(L("打开收纳目录", "Open shortcut storage"), _dock.OpenStorage);
                ActionRow(L("切换到 English", "切换到简体中文"), () => {
                    _prefs.Language = Strings.Language == "en-US" ? "zh-CN" : "en-US";
                    Strings.Language = _prefs.Language;
                    Save();
                    Build(0);
                });
                break;
            case 1:
                Check(L("跟随 Windows 明暗主题", "Follow Windows theme"), _prefs.FollowTheme, v => { _prefs.FollowTheme = v; Build(1); });
                Check(L("使用系统玻璃效果", "Use system glass"), _prefs.Glass, v => _prefs.Glass = v);
                Range(L("背景不透明度 %", "Opacity %"), 0, 100, _prefs.Alpha, v => _prefs.Alpha = v);
                Range(L("圆角", "Corners"), 0, 36, _prefs.Radius, v => _prefs.Radius = v);
                var colors = new WrapPanel { Margin = new Thickness(0, 6, 0, 4) };
                foreach (var hex in new[] { "#E3EFFF", "#213047", "#A5E9DD", "#C4B4FA", "#FFBBAF" })
                {
                    var swatch = new Button { Width = 42, Height = 34, Background = (Brush)new BrushConverter().ConvertFromString(hex),
                        Style = SettingsTheme.PillButtonStyle, Padding = new Thickness(0),
                        Margin = new Thickness(0, 6, 10, 0), ToolTip = hex, Content = !_prefs.FollowTheme && hex == _prefs.Tint ? "✓" : "" };
                    swatch.Click += (_, _) => { _prefs.FollowTheme = false; _prefs.Tint = hex; Save(); Build(1); };
                    colors.Children.Add(swatch);
                }
                _page.Children.Add(colors);
                ActionRow(L("自定义颜色", "Custom color"), () => {
                    using var picker = new System.Windows.Forms.ColorDialog { FullOpen = true,
                        Color = System.Drawing.ColorTranslator.FromHtml(_prefs.Tint) };
                    if (picker.ShowDialog(new PickerOwner(this)) == System.Windows.Forms.DialogResult.OK)
                    {
                        _prefs.FollowTheme = false;
                        _prefs.Tint = $"#{picker.Color.R:X2}{picker.Color.G:X2}{picker.Color.B:X2}";
                        Save(); Build(1);
                    }
                });
                ActionRow(L("恢复默认外观", "Reset appearance"), () => {
                    _prefs.ResetAppearance(); Save(); Build(1);
                });
                break;
            case 2:
                var mode = new ComboBox { ItemsSource = new[] { L("始终显示", "Always show"), L("自动隐藏", "Auto-hide"),
                    L("智能避让（推荐）", "Smart dodge (recommended)") },
                    SelectedIndex = !_prefs.AutoHide ? 0 : _prefs.SmartHide ? 2 : 1, Padding = new Thickness(8, 5, 8, 5), Width = 220 };
                mode.SelectionChanged += (_, _) => {
                    _prefs.AutoHide = mode.SelectedIndex != 0;
                    _prefs.SmartHide = mode.SelectedIndex == 2;
                    _dock.AutoHide.Suspended = false;
                    Save();
                    Build(2);
                };
                Field(L("隐藏方式", "Hide mode"), mode);
                if (mode.SelectedIndex != 0 || _prefs.StatusMode == 1)
                {
                    Number(L("有窗口时收起（秒）", "Hide with windows (s)"), .2, 180, _prefs.IdleMs / 1000.0, v => _prefs.IdleMs = (int)Math.Round(v * 1000));
                    Number(L("无窗口桌面慢收（秒）", "Hide on desktop (s)"), 1, 180, _prefs.DesktopIdleMs / 1000.0, v => _prefs.DesktopIdleMs = (int)Math.Round(v * 1000));
                    Number(L("触底等待（毫秒）", "Reveal delay (ms)"), 0, 1000, _prefs.EdgeMs, v => _prefs.EdgeMs = (int)v);
                    Number(L("触底范围（像素）", "Edge size (px)"), 1, 15, _prefs.EdgePixels, v => _prefs.EdgePixels = (int)v);
                    if (mode.SelectedIndex == 2)
                    {
                        Check(L("桌面无窗口时保持显示", "Stay visible on desktop"), _prefs.KeepDesktop, v => _prefs.KeepDesktop = v);
                        Check(L("避让最大化窗口", "Dodge maximized windows"), _prefs.DodgeMaximized, v => _prefs.DodgeMaximized = v);
                        Check(L("避让普通窗口和分屏", "Dodge overlapping windows"), _prefs.DodgeWindows, v => _prefs.DodgeWindows = v);
                    }
                    Check(L("全屏时禁止触底唤出", "Suppress reveal in full screen"), _prefs.BlockFullScreen, v => _prefs.BlockFullScreen = v);
                    Check(L("鼠标停留时保持显示", "Stay visible on hover"), _prefs.KeepHover, v => _prefs.KeepHover = v);
                    Check(L("打开文件夹时保持显示", "Stay visible with a folder open"), _prefs.KeepFolder, v => _prefs.KeepFolder = v);
                    Check(L("拖动图标时保持显示", "Stay visible while dragging"), _prefs.KeepDrag, v => _prefs.KeepDrag = v);
                }
                Range(L("图标大小", "Icon size"), 36, 68, _prefs.Size, v => _prefs.Size = v);
                Range(L("间距", "Spacing"), 2, 18, _prefs.Gap, v => _prefs.Gap = v);
                Check(L("放不下时自动收纳到「叠放图标」", "Move overflow into stack"), _prefs.AutoOverflow, v => _prefs.AutoOverflow = v);
                Range(L("主栏最大宽度 %", "Max width %"), 30, 100, _prefs.WidthPercent, v => _prefs.WidthPercent = v);
                Range(L("收纳最小尺寸", "Min icon size"), 36, 68, _prefs.MinimumSize, v => _prefs.MinimumSize = v);
                Hint(L("关闭自动收纳后，使用滚轮横向浏览。", "Turn off auto-stack to scroll horizontally."));
                Check(L("显示正在运行的应用", "Running apps"), _prefs.Running, v => _prefs.Running = v);
                Check(L("多窗口只显示标题列表，隐藏缩略图", "Show window titles only, without thumbnails"), _prefs.ListOnly, v => _prefs.ListOnly = v);
                Check(L("显示 Windows 搜索", "Windows Search"), _prefs.Search, v => _prefs.Search = v);
                Check(L("显示开始菜单入口", "Start button"), _prefs.Start, v => _prefs.Start = v);
                break;
            case 3:
                AnimationPage();
                break;
            case 4:
                ApplicationPage();
                break;
            case 5:
                Check(L("隐藏 Windows 任务栏", "Hide Windows taskbar"), _dock.TaskbarHidden, v => {
                    if (v != _dock.TaskbarHidden) _dock.ToggleTaskbar();
                    Build(5);
                }, save: false);
                Check(L("隐藏桌面图标", "Hide desktop icons"), !_dock.Icons.DesiredVisible, v => {
                    if (v == _dock.Icons.DesiredVisible) _dock.ToggleIcons();
                    Build(5);
                }, save: false);
                Check(L("记住显隐选择，下次启动时应用", "Remember visibility on launch"), _prefs.RememberVisibility,
                    v => _prefs.SetRememberVisibility(v, !_dock.Icons.DesiredVisible, _dock.TaskbarHidden));
                Hint(L("蓝色按钮表示已隐藏。退出时会恢复本次隐藏的项目。", "Blue means hidden. Exiting restores items hidden by TuckDock."));
                Check(L("在 Dock 显示「桌面」按钮", "Show desktop button"), _prefs.ShowDesktopToggle, v => _prefs.ShowDesktopToggle = v);
                Check(L("在 Dock 显示「任务栏」按钮", "Show taskbar button"), _prefs.ShowTaskbarToggle, v => _prefs.ShowTaskbarToggle = v);
                Check(L("显示右下角状态区", "Show status area"), _prefs.Status, v => _prefs.Status = v);
                Choice(L("状态区", "Status"), new[] { L("跟随主栏规则", "Follow Dock"), L("定时收起", "Auto-hide"), L("始终显示", "Always show") },
                    _prefs.StatusMode, v => _prefs.StatusMode = v);
                ActionRow(L("恢复桌面与任务栏", "Restore desktop and taskbar"), () => { _dock.Restore(); Build(5); });
                ActionRow(L("Windows 任务栏自动隐藏设置", "Windows taskbar settings"), () => ItemLauncher.Open(new DockItem { Name = "Windows", Path = "ms-settings:taskbar" }));
                Hint(L("点 ∧ 打开原生托盘。右键主栏空白处可恢复或退出。", "Use ∧ for the native tray. Right-click the dock background to restore or quit."));
                break;
            default:
                Hint("TuckDock  " + typeof(SettingsWindow).Assembly.GetCustomAttributes(typeof(System.Reflection.AssemblyInformationalVersionAttribute), false)
                    .OfType<System.Reflection.AssemblyInformationalVersionAttribute>().First().InformationalVersion.Split('+')[0] + "    ·    MIT\nWindows  " + Environment.OSVersion.Version +
                    "\n" + L("运行级别", "Integrity") + "  " + DesktopIconService.GetProcessIntegrityLevel());
                Hint(L("软件更新（手动）", "Software update (manual)"));
                Choice(L("更新通道", "Channel"), new[] { L("正式版", "Stable"), L("预览版及正式版", "Preview + stable") },
                    _prefs.UpdateChannel, v => { _prefs.UpdateChannel = v; Save(); });
                _updateStatus.Text = _prefs.LastUpdateCheckUtc == 0
                    ? L("尚未检查更新。", "Never checked.")
                    : L("上次检查 ", "Last check ") + new DateTime(_prefs.LastUpdateCheckUtc, DateTimeKind.Utc).ToLocalTime().ToString("g");
                _page.Children.Add(_updateStatus);
                ActionRow(L("检查更新", "Check now"), async () => {
                    _updateStatus.Text = L("检查中…", "Checking…");
                    _updateNow.IsEnabled = false;
                    var releases = await UpdateChecker.FetchAsync();
                    _prefs.LastUpdateCheckUtc = DateTime.UtcNow.Ticks;
                    Save();
                    if (releases == null) { _updateStatus.Text = L("检查失败，稍后重试。", "Check failed; retry later."); return; }
                    var latest = UpdateChecker.SelectLatest(releases, _prefs.UpdateChannel, UpdateChecker.CurrentVersion);
                    _pendingTag = latest?.Tag;
                    _updateStatus.Text = latest == null
                        ? L("已是当前通道最新版本。", "Up to date on this channel.")
                        : L($"发现新版本 {latest.Tag}，点「下载最新版」手动下载安装。", $"New version {latest.Tag}; download and install manually.");
                    _updateNow.IsEnabled = latest != null;
                });
                _updateNow = SettingsTheme.StyledButton(L("下载最新版", "Download latest"), () => {
                    if (_pendingTag == null) return;
                    ItemLauncher.Open(new DockItem { Name = "Release", Path = "https://github.com/theGu218/TuckDock/releases/tag/" + _pendingTag });
                });
                _updateNow.IsEnabled = false;
                _updateNow.HorizontalAlignment = HorizontalAlignment.Left;
                _updateNow.Margin = new Thickness(0, 8, 0, 0);
                _page.Children.Add(_updateNow);
                ActionRow(L("查看更新日志", "Changelog"), () =>
                    ItemLauncher.Open(new DockItem { Name = "Changelog", Path = "https://github.com/theGu218/TuckDock/blob/main/CHANGELOG.md" }));
                Hint(L("用户反馈", "Feedback"));
                ActionRow(L("反馈问题 / 建议（GitHub Issues）", "Report issue / idea (GitHub Issues)"), () =>
                    ItemLauncher.Open(new DockItem { Name = "Issues", Path = "https://github.com/theGu218/TuckDock/issues/new/choose" }));
                ActionRow(L("复制诊断信息", "Copy diagnostics"), () => {
                    string info = "TuckDock " + UpdateChecker.CurrentVersion + " | Windows " + Environment.OSVersion.Version +
                        " | " + DesktopIconService.GetProcessIntegrityLevel() + " | log: " + (LogService.FilePath ?? "n/a");
                    try
                    {
                        System.Windows.Clipboard.SetText(info);
                        _updateStatus.Text = L("诊断信息已复制，粘贴到 issue 即可。", "Diagnostics copied; paste into the issue.");
                    }
                    catch (Exception ex) { LogService.Warn("复制诊断信息失败：" + ex.Message); }
                });
                ActionRow(T("settings.openlogs"), () => {
                    if (LogService.FilePath != null) ItemLauncher.Open(new DockItem { Name = "Logs", Path = Path.GetDirectoryName(LogService.FilePath)! });
                });
                Hint("github.com/theGu218/TuckDock");
                break;
        }
    }

    private void AnimationPage()
    {
        Check(L("启用动画", "Enable animations"), _prefs.Motion, v => _prefs.Motion = v);
        Choice(L("展开效果", "Reveal"), new[] { L("鱼跃龙门", "Leap"), L("整体上浮", "Slide up"), L("淡入", "Fade in"), L("无动画", "None") },
            _prefs.RevealEffect, v => _prefs.RevealEffect = v);
        Choice(L("收起效果", "Hide"), new[] { L("珠落水面", "Sink"), L("整体下沉", "Slide down"), L("淡出", "Fade out"), L("无动画", "None") },
            _prefs.HideEffect, v => _prefs.HideEffect = v);
        Choice(L("展开方向", "Wave origin"), new[] { L("从左到右", "From left"), L("从中心向两侧", "From center"), L("跟随鼠标", "From pointer") },
            _prefs.Direction, v => _prefs.Direction = v);
        Hint(L("收起时顺序反转。跟随鼠标时，从触底处向两侧展开。", "Hiding reverses the wave. Pointer mode starts from the bottom edge you touch."));
        Range(L("速度 %", "Speed %"), 50, 200, _prefs.Speed, v => _prefs.Speed = v);
        Range(L("跳跃高度", "Jump height"), 0, 16, _prefs.Bounce, v => _prefs.Bounce = v);
        Range(L("间隔（毫秒）", "Stagger (ms)"), 0, 90, _prefs.Stagger, v => _prefs.Stagger = v);
        ActionRow(L("预览收起和展开", "Preview hide and reveal"), _dock.PreviewMotion);
        Check(L("悬停时放大图标", "Magnify on hover"), _prefs.Hover, v => _prefs.Hover = v);
        Choice(L("悬停风格", "Hover style"), new[] { L("单图标放大", "Single"), L("柔和联动", "Gentle"), L("波浪联动", "Wave") },
            _prefs.HoverStyle, v => _prefs.HoverStyle = v);
        Range(L("联动强度 %", "Influence %"), 0, 100, _prefs.Influence, v => _prefs.Influence = v);
        Range(L("悬停放大 %", "Zoom %"), 100, 150, _prefs.Zoom, v => _prefs.Zoom = v);
        Range(L("上浮距离", "Lift"), 0, 16, _prefs.Lift, v => _prefs.Lift = v);
        Range(L("时长（毫秒）", "Duration (ms)"), 60, 400, _prefs.HoverMs, v => _prefs.HoverMs = v);
        Check(L("文件夹内轻微放大", "Subtle magnification in folders"), _prefs.FolderHover, v => _prefs.FolderHover = v);
        ActionRow(L("恢复默认动画", "Reset animation"), () => { _prefs.ResetMotion(); Save(); Build(3); });
    }

    private void StartupControls(StartupState state, Func<bool, bool> apply)
    {
        if (state == StartupState.Unavailable)
        {
            Hint(L("无法读取开机自启项。请检查权限后重新打开设置。", "Cannot read the startup entry. Check permissions and reopen Settings."));
            return;
        }
        void Change(bool enabled)
        {
            if (apply(enabled))
            {
                _prefs.AutoStart = enabled;
                _dock.SavePreferences(L("自启动偏好副本（系统启动项已更新）", "Startup preference copy (Windows entry updated)"));
            }
            else DockWindow.Warn(L("未能确认自启动更改，请检查权限和启动项。", "Could not verify startup changes. Check permissions and the startup entry."));
            Build(0);
        }
        Check(T("settings.autostart"), state != StartupState.Off, Change, save: false);
        if (state == StartupState.Different)
        {
            Hint(L("开机自启指向其他路径或带有额外参数。修正会替换原启动命令，使用当前程序。",
                "The startup command has a different path or arguments. Updating it replaces the entire command with this app."));
            ActionRow(L("改用当前程序自启动", "Use this copy at startup"), () => Change(true));
        }
    }

    internal static string RecoveryNotice(AppSettings prefs)
    {
        string reason = prefs.Recovery switch {
            AppSettings.RecoveryKind.Backup => L("已从 settings.txt.bak 载入备份。", "Loaded settings from settings.txt.bak. "),
            AppSettings.RecoveryKind.Defaults => L("设置和备份均不可用，已使用默认值。", "No usable settings or backup. Using defaults. "),
            AppSettings.RecoveryKind.Partial => L("已保留可读取的设置，跳过无效字段。", "Kept valid settings and skipped invalid entries. "),
            _ => ""
        };
        if (reason.Length == 0) return "";
        return reason + L("已取消自动隐藏桌面和任务栏。", "Automatic desktop and taskbar hiding is off. ") +
            (prefs.ReadBlocked ? L("请检查文件权限或占用。", "Check file access.") : "");
    }

    internal void RefreshNotice()
    {
        _notice.Visibility = Visibility.Collapsed;
        string message = RecoveryNotice(_prefs);
        if (_prefs.SaveError == null && message.Length == 0) return;
        var row = new System.Windows.Controls.DockPanel();
        var retry = SettingsTheme.StyledButton(_prefs.SaveError == null ? L("保存当前设置", "Save settings") : L("重试保存", "Retry save"),
            () => _dock.SavePreferences(retry: true));
        retry.Padding = new Thickness(12, 5, 12, 5);
        retry.VerticalAlignment = VerticalAlignment.Center;
        retry.Margin = new Thickness(12, 0, 0, 0);
        System.Windows.Controls.DockPanel.SetDock(retry, Dock.Right);
        row.Children.Add(retry);
        if (_prefs.SaveError != null)
        {
            string sections = _dock.UnsavedSections.Length > 0 ? _dock.UnsavedSections : L("恢复的设置", "Recovered settings");
            message = L($"尚未保存「{sections}」。", $"Unsaved changes ({sections}). ") +
                L("请检查文件占用和写入权限后重试。", "Check file access and retry.");
        }
        if (_prefs.ReadBlocked) message += L("保存会使用当前设置，原文件另存为 .original。",
            " Saving uses the current settings and preserves the original as .original.");
        row.Children.Add(new TextBlock { Foreground = Brushes.SaddleBrown, TextWrapping = TextWrapping.Wrap,
            Text = message, ToolTip = _prefs.SaveError, VerticalAlignment = VerticalAlignment.Center });
        _notice.Child = row;
        _notice.Visibility = Visibility.Visible;
    }

    private void Save() { _dock.SavePreferences(_section); _changed(); }

    // 滑块拖动每 tick 全量重建会卡界面：合帧到 60ms 一次。
    private void QueueRender()
    {
        if (_renderCoalesce == null)
        {
            _renderCoalesce = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(60) };
            _renderCoalesce.Tick += (_, _) => { _renderCoalesce.Stop(); _dock.RenderDock(); };
        }
        _renderCoalesce.Stop();
        _renderCoalesce.Start();
    }

    private void Check(string label, bool value, Action<bool> change, bool save = true)
    {
        var control = new CheckBox
        {
            Content = label,
            IsChecked = value,
            Style = SettingsTheme.ToggleSwitchStyle,
            Margin = new Thickness(0, 7, 0, 7),
            Foreground = _ink,
        };
        control.Click += (_, _) => { change(control.IsChecked == true); if (save) Save(); };
        _page.Children.Add(control);
    }

    private void ActionRow(string label, Action action)
    {
        var button = SettingsTheme.StyledButton(label, action);
        button.HorizontalAlignment = HorizontalAlignment.Left;
        button.Margin = new Thickness(0, 8, 0, 0);
        _page.Children.Add(button);
    }

    private void Hint(string text) => _page.Children.Add(new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap,
        FontSize = 12.5, LineHeight = 20, Foreground = SettingsTheme.Muted, Margin = new Thickness(0, 4, 0, 10) });

    private void Choice(string label, string[] options, int selected, Action<int> change)
    {
        var list = new ComboBox { ItemsSource = options, SelectedIndex = selected, Width = 196, Padding = new Thickness(8, 5, 8, 5) };
        list.SelectionChanged += (_, _) => { if (list.SelectedIndex >= 0) { change(list.SelectedIndex); Save(); } };
        Field(label, list);
    }

    private void Field(string label, Control control)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 6, 0, 6) };
        row.Children.Add(new TextBlock { Text = label, Width = 176, VerticalAlignment = VerticalAlignment.Center, Foreground = _ink });
        System.Windows.Automation.AutomationProperties.SetName(control, label);
        row.Children.Add(control);
        _page.Children.Add(row);
    }

    private void Number(string label, double min, double max, double value, Action<double> change)
    {
        var box = new TextBox { Width = 104, Style = SettingsTheme.InputStyle, Text = value.ToString("0.###"), ToolTip = $"{min} – {max}" };
        void Commit()
        {
            if (double.TryParse(box.Text, out var n) && !double.IsNaN(n))
            {
                n = Math.Min(max, Math.Max(min, n));
                n = min < 1 ? Math.Round(n, 3) : Math.Round(n);
                if (n != value) { value = n; change(n); Save(); }
            }
            box.Text = value.ToString("0.###");
        }
        box.LostKeyboardFocus += (_, _) => Commit();
        box.KeyDown += (_, e) => { if (e.Key == Key.Enter) { Commit(); e.Handled = true; } };
        Field(label, box);
    }

    private void Range(string label, int min, int max, int current, Action<int> change)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 8, 0, 8) };
        var value = new TextBlock { Text = current.ToString(), Foreground = _blue, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 0, 0, 0) };
        var slider = new Slider { Minimum = min, Maximum = max, Value = current, Width = 210, Style = SettingsTheme.SliderStyle, IsSnapToTickEnabled = true };
        slider.ValueChanged += (_, _) => { value.Text = slider.Value.ToString("0"); change((int)slider.Value); QueueRender(); };
        slider.PreviewMouseLeftButtonUp += (_, _) => Save();
        slider.KeyUp += (_, _) => Save();
        row.Children.Add(new TextBlock { Text = label, Width = 140, VerticalAlignment = VerticalAlignment.Center, Foreground = _ink });
        row.Children.Add(slider);
        row.Children.Add(value);
        _page.Children.Add(row);
    }
}

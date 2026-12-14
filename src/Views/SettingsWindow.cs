using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using TuckDock.Models;
using TuckDock.Services;
using static TuckDock.Services.Strings;

namespace TuckDock.Views;

public sealed class SettingsWindow : Window
{
    private readonly AppSettings _prefs;
    private readonly DockWindow _dock;
    private readonly Action _changed;
    private readonly StackPanel _page = new();
    private readonly StackPanel _nav = new();
    private readonly SolidColorBrush _ink = new(Color.FromRgb(34, 49, 74));
    private readonly SolidColorBrush _blue = new(Color.FromRgb(32, 91, 181));

    public SettingsWindow(AppSettings settings, DockWindow dock, Action onChanged)
    {
        _prefs = settings;
        _dock = dock;
        _changed = onChanged;
        Width = 660;
        Height = Math.Min(600, SystemParameters.WorkArea.Height - 24);
        MinWidth = 540;
        MinHeight = 360;
        Topmost = true;
        FontFamily = new FontFamily("Segoe UI, Microsoft YaHei UI");
        FontSize = 14;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Background = Brushes.White;
        Foreground = _ink;
        var layout = new Grid { Background = Brushes.White };
        layout.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(166) });
        layout.ColumnDefinitions.Add(new ColumnDefinition());
        layout.Children.Add(new Border { Background = new SolidColorBrush(Color.FromRgb(241, 245, 251)),
            Padding = new Thickness(14, 24, 14, 14), Child = _nav });
        var body = new ScrollViewer { Content = _page, Padding = new Thickness(28, 24, 28, 18),
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        Grid.SetColumn(body, 1);
        layout.Children.Add(body);
        Content = layout;
        Build(0);
        KeyDown += (_, e) => { if (e.Key == Key.Escape) Close(); };
    }

    internal void ShowDesktopPage() => Build(3);

    private void Build(int index)
    {
        Title = T("settings.title");
        string[] names = { T("settings.general"), T("settings.appearance"), "Dock", L("桌面与任务栏", "Desktop & tray"), L("关于与诊断", "About") };
        _nav.Children.Clear();
        _nav.Children.Add(new TextBlock { Text = "TuckDock", Foreground = _blue, FontWeight = FontWeights.Bold,
            FontSize = 21, Margin = new Thickness(10, 0, 0, 24) });
        for (int i = 0; i < names.Length; i++)
        {
            int id = i;
            _nav.Children.Add(DockWindow.ButtonTile(new Border {
                Background = i == index ? new SolidColorBrush(Color.FromRgb(215, 230, 252)) : Brushes.Transparent,
                CornerRadius = new CornerRadius(9), Padding = new Thickness(12, 10, 4, 10),
                Child = new TextBlock { Text = names[i], Foreground = i == index ? _blue : _ink, FontWeight = FontWeights.Medium }
            }, names[i], () => Build(id)));
        }
        _page.Children.Clear();
        _page.Children.Add(new TextBlock { Text = names[index], FontWeight = FontWeights.SemiBold, FontSize = 23,
            Margin = new Thickness(0, 0, 0, 14) });
        switch (index)
        {
            case 0:
                if (_prefs.OfferLayout)
                {
                    Hint(L("推荐布局启用智能避让、44 号图标和默认玻璃外观，收起两个显隐按钮。保留应用与文件夹。", "Use smart dodge, 44px icons and default glass. Hide visibility buttons and keep your apps."));
                    ActionRow(L("应用新版推荐布局", "Use recommended layout"), () => { _prefs.ChooseLayout(true); Save(); Build(0); });
                    ActionRow(L("保留当前布局", "Keep current layout"), () => { _prefs.ChooseLayout(false); Save(); Build(0); });
                }
                Check(T("settings.autostart"), AutoStartService.IsEnabled(), value => {
                    if (AutoStartService.SetEnabled(value)) _prefs.AutoStart = value;
                    else { DockWindow.Warn(L("修改开机自启失败", "Startup change failed")); Build(0); }
                });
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
                var colors = new WrapPanel();
                foreach (var hex in new[] { "#E3EFFF", "#213047", "#A5E9DD", "#C4B4FA", "#FFBBAF" })
                {
                    var swatch = new Button { Width = 42, Height = 34, Background = (Brush)new BrushConverter().ConvertFromString(hex),
                        Margin = new Thickness(0, 10, 10, 0), ToolTip = hex, Content = !_prefs.FollowTheme && hex == _prefs.Tint ? "✓" : "" };
                    swatch.Click += (_, _) => { _prefs.FollowTheme = false; _prefs.Tint = hex; Save(); Build(1); };
                    colors.Children.Add(swatch);
                }
                _page.Children.Add(colors);
                ActionRow(L("自定义颜色", "Custom color"), () => {
                    using var picker = new System.Windows.Forms.ColorDialog { FullOpen = true,
                        Color = System.Drawing.ColorTranslator.FromHtml(_prefs.Tint) };
                    if (picker.ShowDialog() == System.Windows.Forms.DialogResult.OK)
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
                    SelectedIndex = !_prefs.AutoHide ? 0 : _prefs.SmartHide ? 2 : 1, Padding = new Thickness(8) };
                mode.SelectionChanged += (_, _) => {
                    _prefs.AutoHide = mode.SelectedIndex != 0;
                    _prefs.SmartHide = mode.SelectedIndex == 2;
                    _dock.AutoHide.Suspended = false;
                    Save();
                    Build(2);
                };
                _page.Children.Add(mode);
                if (mode.SelectedIndex == 1) Range(L("收起等待秒数", "Idle seconds"), 2, 180, _prefs.Delay, v => _prefs.Delay = v);
                if (mode.SelectedIndex == 2) Hint(L("窗口遮挡时收起。鼠标停在屏幕底部中央唤出主栏，右下角唤出状态区。", "When covered, hover at the bottom center for apps or bottom right for status."));
                Range(L("图标大小", "Icon size"), 36, 68, _prefs.Size, v => _prefs.Size = v);
                Range(L("间距", "Spacing"), 2, 18, _prefs.Gap, v => _prefs.Gap = v);
                Range(L("悬停放大 %", "Zoom %"), 100, 150, _prefs.Zoom, v => _prefs.Zoom = v);
                Check(L("显示正在运行的应用", "Running apps"), _prefs.Running, v => _prefs.Running = v);
                Check(L("显示 Windows 搜索", "Windows Search"), _prefs.Search, v => _prefs.Search = v);
                Check(L("显示开始菜单入口", "Start button"), _prefs.Start, v => _prefs.Start = v);
                break;
            case 3:
                Check(L("隐藏 Windows 任务栏", "Hide Windows taskbar"), _dock.TaskbarHidden, v => {
                    if (v != _dock.TaskbarHidden) _dock.ToggleTaskbar();
                    Build(3);
                });
                Check(L("隐藏桌面图标", "Hide desktop icons"), !_dock.Icons.DesiredVisible, v => {
                    if (v == _dock.Icons.DesiredVisible) _dock.ToggleIcons();
                    Build(3);
                });
                Check(L("记住显隐选择，下次启动时应用", "Remember visibility on launch"), _prefs.RememberVisibility,
                    v => _prefs.SetRememberVisibility(v, !_dock.Icons.DesiredVisible, _dock.TaskbarHidden));
                Hint(L("蓝色按钮表示已隐藏。退出时会恢复本次隐藏的项目。", "Blue means hidden. Exiting restores items hidden by TuckDock."));
                Check(L("在 Dock 显示「桌面」按钮", "Show desktop button"), _prefs.ShowDesktopToggle, v => _prefs.ShowDesktopToggle = v);
                Check(L("在 Dock 显示「任务栏」按钮", "Show taskbar button"), _prefs.ShowTaskbarToggle, v => _prefs.ShowTaskbarToggle = v);
                Check(L("显示右下角状态区", "Show status area"), _prefs.Status, v => _prefs.Status = v);
                Check(L("状态区单独使用定时收起", "Use idle timer for status area"), _prefs.StatusAutoHide, v => _prefs.StatusAutoHide = v);
                ActionRow(L("恢复桌面与任务栏", "Restore desktop and taskbar"), () => { _dock.Restore(); Build(3); });
                ActionRow(L("Windows 任务栏自动隐藏设置", "Windows taskbar settings"), () => ItemLauncher.Open(new DockItem { Name = "Windows", Path = "ms-settings:taskbar" }));
                Hint(L("点 ∧ 打开原生托盘。右键主栏空白处可恢复或退出。", "Use ∧ for the native tray. Right-click the dock background to restore or quit."));
                break;
            default:
                Hint("TuckDock  " + typeof(SettingsWindow).Assembly.GetCustomAttributes(typeof(System.Reflection.AssemblyInformationalVersionAttribute), false)
                    .OfType<System.Reflection.AssemblyInformationalVersionAttribute>().First().InformationalVersion.Split('+')[0] + "    ·    MIT\nWindows  " + Environment.OSVersion.Version +
                    "\n" + L("运行级别", "Integrity") + "  " + DesktopIconService.GetProcessIntegrityLevel());
                ActionRow(T("settings.openlogs"), () => {
                    if (LogService.FilePath != null) ItemLauncher.Open(new DockItem { Name = "Logs", Path = Path.GetDirectoryName(LogService.FilePath)! });
                });
                Hint("github.com/theGu218/TuckDock");
                break;
        }
    }

    private void Save() { _prefs.Save(); _changed(); }

    private void Check(string label, bool value, Action<bool> change)
    {
        var control = new CheckBox { Content = label, IsChecked = value, Margin = new Thickness(0, 9, 0, 9),
            VerticalContentAlignment = VerticalAlignment.Center, Foreground = _ink };
        control.Click += (_, _) => { change(control.IsChecked == true); Save(); };
        _page.Children.Add(control);
    }

    private void ActionRow(string label, Action action)
    {
        var button = new Button { Content = label, HorizontalAlignment = HorizontalAlignment.Left, Foreground = _blue,
            Background = Brushes.AliceBlue, BorderThickness = new Thickness(0), Padding = new Thickness(14, 7, 14, 7),
            Margin = new Thickness(0, 8, 0, 0), Cursor = Cursors.Hand };
        button.Click += (_, _) => action();
        _page.Children.Add(button);
    }

    private void Hint(string text) => _page.Children.Add(new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap,
        FontSize = 13, LineHeight = 22, Foreground = Brushes.SlateGray, Margin = new Thickness(0, 5, 0, 12) });

    private void Range(string label, int min, int max, int current, Action<int> change)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 9, 0, 9) };
        var value = new TextBlock { Text = current.ToString(), Foreground = _blue, Margin = new Thickness(10, 0, 0, 0) };
        var slider = new Slider { Minimum = min, Maximum = max, Value = current, Width = 205, IsSnapToTickEnabled = true };
        slider.ValueChanged += (_, _) => { value.Text = slider.Value.ToString("0"); change((int)slider.Value); _dock.RenderDock(); };
        slider.PreviewMouseLeftButtonUp += (_, _) => Save();
        slider.KeyUp += (_, _) => Save();
        row.Children.Add(new TextBlock { Text = label, Width = 130 });
        row.Children.Add(slider);
        row.Children.Add(value);
        _page.Children.Add(row);
    }
}

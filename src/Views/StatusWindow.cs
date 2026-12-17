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

using System.Net.NetworkInformation;
using Forms = System.Windows.Forms;

internal sealed class StatusWindow : Window
{
    private readonly Border _frame = new();
    private readonly DockWindow _dock;
    private readonly AutoHideController _hide;
    private readonly TextBlock _network = DockWindow.Glyph("\uE701", 17);
    private readonly TextBlock _sound = DockWindow.Glyph("\uE767", 19);
    private readonly TextBlock _clock = Label();
    private readonly TextBlock _battery = Label();
    private readonly TextBlock _settingsGlyph = DockWindow.Glyph("\uE713", 17);
    private readonly System.Windows.Shapes.Ellipse _settingsBadge = new()
    {
        Width = 7,
        Height = 7,
        Fill = new SolidColorBrush(Color.FromRgb(239, 68, 68)),
        Stroke = Brushes.White,
        StrokeThickness = 1,
        HorizontalAlignment = HorizontalAlignment.Right,
        VerticalAlignment = VerticalAlignment.Top,
        Margin = new Thickness(0, 7, -2, 0),
        Visibility = Visibility.Collapsed,
        IsHitTestVisible = false,
    };
    private readonly Border _settingsButton;
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(2) };

    private static TextBlock Label() => new() { Foreground = Brushes.White, FontSize = 12,
        FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center, TextAlignment = TextAlignment.Center,
        Effect = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 4, ShadowDepth = 1, Opacity = .75 } };

    internal StatusWindow(DockWindow dock)
    {
        _dock = dock;
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        ShowActivated = ShowInTaskbar = false;
        Topmost = AllowsTransparency = true;
        Background = Brushes.Transparent;
        SizeToContent = SizeToContent.WidthAndHeight;
        SourceInitialized += (_, _) => DockWindow.PreventActivation(this);
        _hide = new AutoHideController(this) { RightAligned = true, ContactOverride = () => _dock.Editing || NativeTray.IsOpen };
        var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(6, 3, 6, 3), Height = 44 };
        Border Add(TextBlock icon, string tip, Action action)
        {
            Border button = DockWindow.ButtonTile(icon, tip, action);
            button.Padding = new Thickness(7, 0, 7, 0);
            row.Children.Add(button);
            return button;
        }
        Add(DockWindow.Glyph("\uE70E", 14), L("显示隐藏的图标", "Show hidden icons"), dock.RevealTray);
        Add(_network, L("网络与快速设置", "Network and quick settings"), () => ShellActions.Keys(0x5b, 0x41));
        var audio = Add(_sound, L("滚轮调音量 · 右键静音", "Scroll for volume · right-click to mute"), () => ShellActions.Keys(0x5b, 0x41));
        audio.MouseWheel += (_, e) => { ShellActions.Keys((ushort)(e.Delta > 0 ? 0xaf : 0xae)); UpdateStatus(); };
        audio.MouseRightButtonUp += (_, e) => { e.Handled = true; ShellActions.Keys(0xad); };
        var power = Add(_battery, L("电池", "Battery"), () => ShellActions.Keys(0x5b, 0x41));
        power.Visibility = (Forms.SystemInformation.PowerStatus.BatteryChargeStatus & Forms.BatteryChargeStatus.NoSystemBattery) != 0 ?
            Visibility.Collapsed : Visibility.Visible;
        Add(_clock, L("日历与通知", "Calendar and notifications"), () => ShellActions.Keys(0x5b, 0x4e));
        var settingsHost = new Grid { VerticalAlignment = VerticalAlignment.Stretch };
        settingsHost.Children.Add(_settingsGlyph);
        settingsHost.Children.Add(_settingsBadge);
        _settingsButton = DockWindow.ButtonTile(settingsHost, T("tray.settings"), () => dock.OpenSettings());
        _settingsButton.Padding = new Thickness(7, 0, 7, 0);
        row.Children.Add(_settingsButton);
        _frame.Child = row;
        _frame.MouseRightButtonUp += (_, _) => dock.OpenSettings();
        Content = _frame;
        SizeChanged += (_, _) => { _hide.PositionAtBottom(); ShellActions.Glass(this, dock.Settings); };
        _timer.Tick += (_, _) => { if (IsVisible) UpdateStatus(); };
        Closed += (_, _) => { _timer.Stop(); _hide.Dispose(); };
    }

    internal void Apply(bool preview)
    {
        IsHitTestVisible = !preview;
        _dock.StyleFrame(_frame);
        foreach (Border button in ((StackPanel)_frame.Child).Children)
        {
            TextBlock? text = button.Child as TextBlock ?? (button == _settingsButton ? _settingsGlyph : null);
            if (text == null) continue;
            text.Foreground = _dock.IconInk;
            text.Effect = _dock.IconInk == Brushes.White ? new System.Windows.Media.Effects.DropShadowEffect
                { BlurRadius = 4, ShadowDepth = 1, Opacity = .65 } : null;
        }
        var settings = _dock.Settings;
        _hide.Preferences = settings;
        _hide.Smart = settings.StatusMode == 0 && settings.SmartHide;
        _hide.Enabled = !preview && (settings.StatusMode == 1 || settings.StatusMode == 0 && settings.AutoHide);
        _hide.IdleHideMs = settings.IdleMs;
        _hide.AboveTaskbar = _dock.Taskbar.DesiredVisible;
        if (!IsLoaded || !_hide.Enabled) _hide.Expand(false);
        UpdateStatus();
        _hide.PositionAtBottom();
        ShellActions.Glass(this, _dock.Settings);
        if (!preview) _timer.Start();
    }

    private void UpdateStatus()
    {
        var now = DateTime.Now;
        _clock.Text = now.ToString("HH:mm") + "\n" + now.ToString("MM/dd");
        var p = Forms.SystemInformation.PowerStatus;
        _battery.Text = (p.PowerLineStatus == Forms.PowerLineStatus.Online ? "⚡" : "") + p.BatteryLifePercent.ToString("P0");
        try
        {
            var links = NetworkInterface.GetAllNetworkInterfaces().Where(n => n.OperationalStatus == OperationalStatus.Up &&
                n.NetworkInterfaceType != NetworkInterfaceType.Loopback && n.NetworkInterfaceType != NetworkInterfaceType.Tunnel).ToList();
            bool wifi = links.Any(n => n.NetworkInterfaceType == NetworkInterfaceType.Wireless80211);
            _network.Text = wifi ? "\uE701" : links.Count > 0 ? "\uE839" : "\uE774";
            _network.ToolTip = wifi ? "Wi-Fi" : links.Count > 0 ? L("网络已连接", "Connected") : L("未连接", "Offline");
        }
        catch (NetworkInformationException) { _network.Text = "\uE774"; }
        int? level = AudioLevel.Read();
        _sound.Text = level switch { -1 => "\uE74F", <= 30 => "\uE993", <= 65 => "\uE994", _ => "\uE995" };
        _sound.ToolTip = level == -1 ? L("已静音", "Muted") : level.HasValue ? level + "%" : L("音量不可用", "Volume unavailable");
    }

    /// <summary>同步状态区齿轮按钮右上角的新版本小红点与提示。</summary>
    internal void SetUpdateBadge(string? versionTag)
    {
        bool hasUpdate = !string.IsNullOrWhiteSpace(versionTag);
        _settingsBadge.Visibility = hasUpdate ? Visibility.Visible : Visibility.Collapsed;
        _settingsButton.ToolTip = hasUpdate
            ? L($"设置（发现新版本 {versionTag}）", $"Settings (Update {versionTag})")
            : T("tray.settings");
    }
}

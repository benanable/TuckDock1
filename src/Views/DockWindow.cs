using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Threading;
using TuckDock.Models;
using TuckDock.Services;

// WinForms and WPF both define these names; the Dock is a WPF window.
using DragEventArgs = System.Windows.DragEventArgs;
using MouseEventArgs = System.Windows.Input.MouseEventArgs;

namespace TuckDock.Views;

/// <summary>屏幕底部常驻的 Dock 面板。</summary>
public class DockWindow : Window
{
    /// <summary>「隐藏/显示桌面图标」按钮的 Tag 标记。</summary>
    private const string IconToggleTag = "__icon-toggle__";

    private readonly StackPanel _panel;
    private readonly DockConfigService _config;
    private readonly List<DockItem> _items;
    private readonly IconVisibilityController _icons;
    private readonly DispatcherTimer _iconSyncTimer;
    private readonly AutoHideController _autoHide;

    public DockWindow()
    {
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        Topmost = true;
        ShowInTaskbar = false;
        SizeToContent = SizeToContent.WidthAndHeight;
        ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.Manual;
        AllowDrop = true;

        _config = new DockConfigService();
        _items = _config.Load();
        _icons = new IconVisibilityController(_config.DataDirectory);

        // 每 2 秒校正一次：explorer 重启后图标会重新出现，这里重新隐藏。
        _iconSyncTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
        _iconSyncTimer.Tick += (_, _) => _icons.SyncToDesired();
        _iconSyncTimer.Start();

        // 自动隐藏：鼠标触底滑出、离开后收回，收起时鼠标穿透。
        _autoHide = new AutoHideController(this);

        var border = new Border
        {
            CornerRadius = new CornerRadius(26),
            Background = new SolidColorBrush(Color.FromArgb(235, 14, 18, 26)),
            BorderBrush = new SolidColorBrush(Color.FromArgb(40, 255, 255, 255)),
            BorderThickness = new Thickness(1),
            Effect = new DropShadowEffect
            {
                BlurRadius = 40,
                ShadowDepth = 0,
                Opacity = 0.6,
                Color = Colors.Black,
            },
        };

        _panel = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Margin = new Thickness(16, 12, 16, 12),
        };
        border.Child = _panel;
        Content = border;

        Loaded += OnLoaded;
        Drop += OnDrop;
        DragEnter += OnDragEnter;
        Closed += (_, _) =>
        {
            // Dock 退出后不能再替用户维持隐藏状态，必须恢复。
            _autoHide.Dispose();
            _iconSyncTimer.Stop();
            _icons.RestoreOnExit();
            LogService.Info("Dock 窗口已关闭");
        };
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        Render();
        LogService.Info($"Dock 已显示，共 {_items.Count} 个条目");
    }

    /// <summary>把窗口放到工作区底部居中；内容变化后必须重新调用。</summary>
    private void PositionAtBottom()
    {
        UpdateLayout();
        Rect workArea = SystemParameters.WorkArea;
        Left = workArea.Left + (workArea.Width - ActualWidth) / 2;
        Top = workArea.Bottom - ActualHeight - 12;
    }

    private void Render()
    {
        _panel.Children.Clear();
        _panel.Children.Add(CreateIconToggle());
        foreach (DockItem item in _items)
        {
            _panel.Children.Add(CreateTile(item));
        }

        // 条目增删会改变窗口尺寸（SizeToContent），必须重新居中并贴底。
        UpdateLayout();
        PositionAtBottom();
    }

    /// <summary>桌面图标控制器（Dock 开关与托盘菜单共用同一个实例）。</summary>
    public IconVisibilityController Icons => _icons;

    /// <summary>自动隐藏控制器（托盘菜单可开关）。</summary>
    public AutoHideController AutoHide => _autoHide;

    /// <summary>托盘改了图标状态后，刷新 Dock 上的开关按钮。</summary>
    public void RefreshIconToggle() => Render();

    /// <summary>「隐藏 / 显示桌面图标」开关（Dock 最左侧固定按钮）。</summary>
    private FrameworkElement CreateIconToggle()
    {
        bool hidden = !_icons.DesiredVisible;

        var tile = new Border
        {
            Width = 58,
            Height = 58,
            CornerRadius = new CornerRadius(14),
            Background = new SolidColorBrush(Color.FromArgb((byte)(hidden ? 60 : 26), 255, 255, 255)),
            Margin = new Thickness(5, 0, 5, 0),
            Cursor = Cursors.Hand,
            ToolTip = hidden ? "显示桌面图标" : "隐藏桌面图标",
            Tag = IconToggleTag,
        };

        tile.Child = new TextBlock
        {
            Text = hidden ? "🙈" : "👁",
            FontSize = 26,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        };

        tile.MouseLeftButtonUp += OnIconToggleClick;
        return tile;
    }

    private void OnIconToggleClick(object sender, MouseButtonEventArgs e)
    {
        e.Handled = true;

        bool target = !_icons.DesiredVisible;
        if (_icons.SetVisible(target, out string error))
        {
            Render();
            return;
        }

        LogService.Warn("切换桌面图标失败：" + error);
        MessageBox.Show(
            this,
            "切换桌面图标失败：" + Environment.NewLine + error,
            "TuckDock",
            MessageBoxButton.OK,
            MessageBoxImage.Warning);
    }

    private FrameworkElement CreateTile(DockItem item)
    {
        var tile = new Border
        {
            Width = 58,
            Height = 58,
            CornerRadius = new CornerRadius(14),
            Background = new SolidColorBrush(Color.FromArgb(26, 255, 255, 255)),
            Margin = new Thickness(5, 0, 5, 0),
            Cursor = Cursors.Hand,
            ToolTip = item.IsMissing ? $"{item.Name}（目标不可用）" : item.Name,
            Tag = item,
            // 目标不可用时整格淡出，明确区分「不可点」。
            Opacity = item.IsMissing ? 0.35 : 1.0,
        };

        ImageSource? icon = item.IsMissing ? null : IconService.GetIcon(item.Path);
        if (icon is not null)
        {
            tile.Child = new Image
            {
                Source = icon,
                Width = 32,
                Height = 32,
                Stretch = Stretch.Uniform,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
            };
        }
        else
        {
            tile.Child = new TextBlock
            {
                // 提取不到真实图标时：文件夹用文件夹占位，其余用文件占位。
                Text = item.Icon ?? (item.IsFolder ? "📁" : "📄"),
                FontSize = 26,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
            };
        }

        tile.MouseLeftButtonUp += OnTileClick;
        tile.MouseRightButtonUp += OnTileRightClick;
        tile.MouseEnter += OnTileEnter;
        tile.MouseLeave += OnTileLeave;
        return tile;
    }

    private void OnTileClick(object sender, MouseButtonEventArgs e)
    {
        var tile = (FrameworkElement)sender;
        var item = (DockItem)tile.Tag;
        e.Handled = true;

        if (item.IsMissing)
        {
            LogService.Warn($"条目目标不可用，已跳过打开：{item.Name} -> {item.Path}");
            return;
        }

        OpenItem(item);
    }

    private void OnTileRightClick(object sender, MouseButtonEventArgs e)
    {
        var tile = (FrameworkElement)sender;
        var item = (DockItem)tile.Tag;
        e.Handled = true;

        MessageBoxResult choice = MessageBox.Show(
            this,
            $"确定从 Dock 移除「{item.Name}」吗？",
            "TuckDock",
            MessageBoxButton.OKCancel,
            MessageBoxImage.Question,
            MessageBoxResult.Cancel);

        if (choice != MessageBoxResult.OK)
        {
            return;
        }

        _items.Remove(item);
        Persist();
        Render();
        LogService.Info($"已移除条目：{item.Name}");
    }

    private void OnTileEnter(object sender, MouseEventArgs e)
        => AnimateScale((FrameworkElement)sender, 1.18);

    private void OnTileLeave(object sender, MouseEventArgs e)
        => AnimateScale((FrameworkElement)sender, 1.0);

    private static void AnimateScale(FrameworkElement element, double target)
    {
        if (element.RenderTransform is not ScaleTransform transform)
        {
            transform = new ScaleTransform(1, 1);
            element.RenderTransform = transform;
            element.RenderTransformOrigin = new Point(0.5, 1.0);
        }

        var animation = new DoubleAnimation(target, TimeSpan.FromMilliseconds(160))
        {
            EasingFunction = new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.35 },
        };

        transform.BeginAnimation(ScaleTransform.ScaleXProperty, animation);
        transform.BeginAnimation(ScaleTransform.ScaleYProperty, animation);
    }

    private void OpenItem(DockItem item)
    {
        try
        {
            if (item.IsFolder)
            {
                Process.Start("explorer.exe", "\"" + item.Path + "\"");
            }
            else
            {
                Process.Start(item.Path);
            }
            LogService.Info($"已打开：{item.Name}");
        }
        catch (Exception ex)
        {
            LogService.Error($"打开失败：{item.Name} -> {item.Path}", ex);
        }
    }

    private void OnDragEnter(object sender, DragEventArgs e)
    {
        e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop)
            ? DragDropEffects.Copy
            : DragDropEffects.None;
        e.Handled = true;
    }

    private void OnDrop(object sender, DragEventArgs e)
    {
        if (e.Data.GetData(DataFormats.FileDrop) is not string[] files)
        {
            return;
        }

        foreach (string path in files)
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                continue;
            }

            // 同一个目标重复拖入时不再添加第二个图标。
            if (_items.ContainsPath(path))
            {
                LogService.Warn($"条目已存在，跳过：{path}");
                continue;
            }

            string name = Path.GetFileNameWithoutExtension(path);
            if (string.IsNullOrEmpty(name))
            {
                name = Path.GetFileName(path);
            }

            var item = new DockItem
            {
                Name = name,
                Path = path,
                Icon = Directory.Exists(path) ? "📁" : "📄",
            };
            item.RefreshAvailability();
            _items.Add(item);
            LogService.Info($"已添加条目：{name} -> {path}");
        }

        Persist();
        Render();
    }

    /// <summary>保存配置；失败只记录日志，不影响界面。</summary>
    private void Persist()
    {
        try
        {
            _config.Save(_items);
        }
        catch (Exception ex)
        {
            LogService.Error("保存配置失败", ex);
        }
    }
}
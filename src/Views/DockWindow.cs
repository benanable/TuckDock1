using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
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

    private readonly DockPanel _panel;
    private readonly DockConfigService _config;
    private readonly List<DockItem> _items;
    private readonly IconVisibilityController _icons;
    private readonly TaskbarVisibilityController _taskbar;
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
        _taskbar = new TaskbarVisibilityController(_config.DataDirectory);

        // 每 2 秒校正一次：explorer 重启后图标/任务栏会重新出现，这里重新隐藏。
        _iconSyncTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
        _iconSyncTimer.Tick += (_, _) =>
        {
            _icons.SyncToDesired();
            _taskbar.SyncToDesired();
        };
        _iconSyncTimer.Start();

        // 自动隐藏（c11）：平时隐藏、触底弹出、60 秒无接触收回；弹出时播放图标水滴入场。
        _autoHide = new AutoHideController(this);
        _autoHide.Expanded += PlayEntrance;
        _autoHide.ContactOverride = HasOpenChildWindow;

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

        // 自定义布局：悬停放大时相邻图标被推开（挤压），而不是只把图形画大。
        _panel = new DockPanel
        {
            Background = Brushes.Transparent,
            Margin = new Thickness(16, 12, 16, 12),
        };
        _panel.MouseMove += (_, e) => _panel.SetPointer(e.GetPosition(_panel).X);
        _panel.MouseLeave += (_, _) => _panel.ClearPointer();

        border.Child = _panel;
        border.MouseRightButtonUp += OnBackgroundRightClick;
        Content = border;

        // 点击 Dock 不抢焦点：不加这两个样式，点图标会让前台窗口失去键盘焦点。
        SourceInitialized += OnSourceInitialized;

        Loaded += OnLoaded;
        Drop += OnDrop;
        DragEnter += OnDragEnter;
        Closed += (_, _) =>
        {
            // Dock 退出后不能再替用户维持隐藏状态，必须恢复。
            _autoHide.Dispose();
            _iconSyncTimer.Stop();
            _icons.RestoreOnExit();
            _taskbar.RestoreOnExit();
            LogService.Info("Dock 窗口已关闭");
        };
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        Render();
        PlayEntrance();
        LogService.Info($"Dock 已显示，共 {_items.Count} 个条目");
    }

    private void OnSourceInitialized(object? sender, EventArgs e)
    {
        IntPtr hwnd = new WindowInteropHelper(this).Handle;
        if (hwnd == IntPtr.Zero)
        {
            return;
        }

        int exStyle = GetWindowLong(hwnd, GWL_EXSTYLE);
        SetWindowLong(hwnd, GWL_EXSTYLE, exStyle | WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW);
    }

    private const int GWL_EXSTYLE = -20;
    private const int WS_EX_TOOLWINDOW = 0x00000080;
    private const int WS_EX_NOACTIVATE = 0x08000000;

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern int GetWindowLong(IntPtr hWnd, int nIndex);

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);

    /// <summary>把窗口放到屏幕物理底边居中（c11）；内容变化后必须重新调用。</summary>
    private void PositionAtBottom() => _autoHide.PositionAtBottom();

    private void Render()
    {
        _panel.Children.Clear();
        _panel.Children.Add(CreateIconToggle());
        _panel.Children.Add(CreateSearchButton());
        foreach (DockItem item in _items)
        {
            _panel.Children.Add(CreateTile(item));
        }

        // 条目增删会改变窗口尺寸（SizeToContent），必须重新居中并贴底。
        UpdateLayout();
        PositionAtBottom();
    }

    /// <summary>「搜索桌面 Office 文件」按钮（Dock 第二个固定按钮）。</summary>
    private FrameworkElement CreateSearchButton()
    {
        var tile = new Border
        {
            CornerRadius = new CornerRadius(14),
            Background = new SolidColorBrush(Color.FromArgb(26, 255, 255, 255)),
            Cursor = Cursors.Hand,
            ToolTip = Strings.T("dock.search"),
            Child = new Viewbox
            {
                Stretch = Stretch.Uniform,
                Child = new Grid
                {
                    Width = 58,
                    Height = 58,
                    Children =
                    {
                        new TextBlock
                        {
                            Text = "🔍",
                            FontSize = 26,
                            HorizontalAlignment = HorizontalAlignment.Center,
                            VerticalAlignment = VerticalAlignment.Center,
                        },
                    },
                },
            },
        };

        tile.MouseLeftButtonUp += (_, e) =>
        {
            e.Handled = true;
            new SearchWindow().Show();
        };

        return tile;
    }

    /// <summary>桌面图标控制器（Dock 开关与托盘菜单共用同一个实例）。</summary>
    public IconVisibilityController Icons => _icons;

    /// <summary>自动隐藏控制器（托盘菜单可开关）。</summary>
    public AutoHideController AutoHide => _autoHide;

    /// <summary>任务栏控制器（Dock 右键菜单与托盘菜单共用同一个实例）。</summary>
    public TaskbarVisibilityController Taskbar => _taskbar;

    /// <summary>应用设置（由 AppHost 加载后注入，供设置窗口读写）。</summary>
    public AppSettings? Settings { get; set; }

    /// <summary>设置变更后的回调（托盘重建菜单等）。</summary>
    public Action? SettingsChanged { get; set; }

    /// <summary>托盘改了图标状态后，刷新 Dock 上的开关按钮。</summary>
    public void RefreshIconToggle() => Render();

    /// <summary>语言切换后刷新整个 Dock 文案。</summary>
    public void RenderDock() => Render();

    /// <summary>「隐藏 / 显示桌面图标」开关（Dock 最左侧固定按钮）。</summary>
    private FrameworkElement CreateIconToggle()
    {
        bool hidden = !_icons.DesiredVisible;

        var tile = new Border
        {
            CornerRadius = new CornerRadius(14),
            Background = new SolidColorBrush(Color.FromArgb((byte)(hidden ? 60 : 26), 255, 255, 255)),
            Cursor = Cursors.Hand,
            ToolTip = hidden ? Strings.T("dock.icons.show") : Strings.T("dock.icons.hide"),
            Tag = IconToggleTag,
            Child = new Viewbox
            {
                Stretch = Stretch.Uniform,
                Child = new Grid
                {
                    Width = 58,
                    Height = 58,
                    Children =
                    {
                        new TextBlock
                        {
                            Text = hidden ? "🙈" : "👁",
                            FontSize = 26,
                            HorizontalAlignment = HorizontalAlignment.Center,
                            VerticalAlignment = VerticalAlignment.Center,
                        },
                    },
                },
            },
        };

        tile.MouseLeftButtonUp += OnIconToggleClick;
        return tile;
    }

    private void OnIconToggleClick(object sender, MouseButtonEventArgs e)
    {
        e.Handled = true;
        ToggleIcons();
    }

    private FrameworkElement CreateTile(DockItem item)
    {
        // 内容按 58×58 设计，用 Viewbox 撑满 Panel 分配的尺寸，
        // 这样悬停放大时图标与文字会一起等比放大。
        var content = new Grid { Width = 58, Height = 58 };

        if (item.IsGroup)
        {
            // 文件夹组：缩略图用第一个子项的图标，没有就用文件夹占位。
            ImageSource? thumbnail = item.Children!.Count > 0 ? IconService.GetIcon(item.Children[0].Path) : null;
            if (thumbnail is not null)
            {
                content.Children.Add(new Image
                {
                    Source = thumbnail,
                    Stretch = Stretch.Uniform,
                    Margin = new Thickness(9),
                });
            }
            else
            {
                content.Children.Add(new TextBlock
                {
                    Text = item.Icon ?? "📁",
                    FontSize = 26,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                });
            }
        }
        else
        {
            ImageSource? icon = item.IsMissing ? null : IconService.GetIcon(item.Path);
            if (icon is not null)
            {
                content.Children.Add(new Image
                {
                    Source = icon,
                    Stretch = Stretch.Uniform,
                    Margin = new Thickness(9),
                });
            }
            else
            {
                content.Children.Add(new TextBlock
                {
                    // 提取不到真实图标时：文件夹用文件夹占位，其余用文件占位。
                    Text = item.Icon ?? (item.IsFolder ? "📁" : "📄"),
                    FontSize = 26,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                });
            }
        }

        var tile = new Border
        {
            CornerRadius = new CornerRadius(14),
            Background = new SolidColorBrush(Color.FromArgb(26, 255, 255, 255)),
            Cursor = Cursors.Hand,
            ToolTip = item.IsMissing ? $"{item.Name}（目标不可用）" : item.Name,
            Tag = item,
            // 目标不可用时整格淡出，明确区分「不可点」。
            Opacity = item.IsMissing ? 0.35 : 1.0,
            Child = new Viewbox { Child = content, Stretch = Stretch.Uniform },
        };

        if (item.IsGroup)
        {
            tile.ToolTip = item.Children!.Count > 0
                ? string.Format(Strings.T("dock.group.tip"), item.Name, item.Children.Count)
                : string.Format(Strings.T("dock.group.empty"), item.Name);
            tile.AllowDrop = true;
            tile.DragOver += (_, e) =>
            {
                e.Effects = DragDropEffects.Copy;
                e.Handled = true;
            };
            tile.Drop += OnGroupDrop;
        }

        tile.MouseLeftButtonUp += OnTileClick;
        tile.MouseRightButtonUp += OnTileRightClick;
        return tile;
    }

    /// <summary>把文件拖到文件夹组图标上 → 归类进该组。</summary>
    private void OnGroupDrop(object sender, DragEventArgs e)
    {
        if (sender is not FrameworkElement tile || tile.Tag is not DockItem group || !group.IsGroup)
        {
            return;
        }

        if (!e.Data.GetDataPresent(DataFormats.FileDrop))
        {
            return;
        }

        string[] paths = (string[])e.Data.GetData(DataFormats.FileDrop);
        int added = 0;

        foreach (string path in paths)
        {
            if (string.IsNullOrWhiteSpace(path) || group.Children!.ContainsPath(path))
            {
                continue;
            }

            string name = Path.GetFileNameWithoutExtension(path);
            if (string.IsNullOrEmpty(name))
            {
                name = Path.GetFileName(path);
            }

            var child = new DockItem { Name = name, Path = path };
            child.RefreshAvailability();
            group.Children!.Add(child);
            added++;
        }

        if (added > 0)
        {
            LogService.Info($"已把 {added} 个条目加入文件夹组「{group.Name}」");
            Persist();
            Render();
        }

        e.Handled = true;
    }

    private void OnTileClick(object sender, MouseButtonEventArgs e)
    {
        var tile = (FrameworkElement)sender;
        var item = (DockItem)tile.Tag;
        e.Handled = true;

        // 文件夹组：展开网格（手机式文件夹）。
        if (item.IsGroup)
        {
            new FolderWindow(item.Name, item.Children!, () =>
            {
                Persist();
                Render();
            }).Show();
            return;
        }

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
            string.Format(Strings.T("dock.remove.confirm"), item.Name),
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
        TransformGroup group = EnsureTransform(element);
        var transform = (ScaleTransform)group.Children[0];

        var animation = new DoubleAnimation(target, TimeSpan.FromMilliseconds(160))
        {
            EasingFunction = new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.35 },
        };

        transform.BeginAnimation(ScaleTransform.ScaleXProperty, animation);
        transform.BeginAnimation(ScaleTransform.ScaleYProperty, animation);
    }

    /// <summary>
    /// 每个磁贴用 TransformGroup：[0]=缩放（悬停放大），[1]=位移（水滴入场）。
    /// 两者分开，入场动画与悬停放大互不覆盖。
    /// </summary>
    private static TransformGroup EnsureTransform(FrameworkElement element)
    {
        if (element.RenderTransform is TransformGroup existing
            && existing.Children.Count == 2
            && existing.Children[0] is ScaleTransform
            && existing.Children[1] is TranslateTransform)
        {
            return existing;
        }

        var group = new TransformGroup();
        group.Children.Add(new ScaleTransform(1, 1));
        group.Children.Add(new TranslateTransform(0, 0));
        element.RenderTransform = group;
        element.RenderTransformOrigin = new Point(0.5, 1.0);
        return group;
    }

    /// <summary>图标逐个「水滴」入场：自下而上弹入 + 淡入 + 轻微回弹，外框不动。</summary>
    private void PlayEntrance()
    {
        int index = 0;
        foreach (UIElement child in _panel.Children)
        {
            if (child is not FrameworkElement element)
            {
                continue;
            }

            TransformGroup group = EnsureTransform(element);
            var translate = (TranslateTransform)group.Children[1];
            double targetOpacity = element.Tag is DockItem item && item.IsMissing ? 0.35 : 1.0;
            TimeSpan delay = TimeSpan.FromMilliseconds(index * 45);

            element.Opacity = 0;
            translate.Y = 46;

            var drop = new DoubleAnimation(0, TimeSpan.FromMilliseconds(420))
            {
                BeginTime = delay,
                EasingFunction = new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.7 },
            };
            var fade = new DoubleAnimation(targetOpacity, TimeSpan.FromMilliseconds(220))
            {
                BeginTime = delay,
            };

            translate.BeginAnimation(TranslateTransform.YProperty, drop);
            element.BeginAnimation(UIElement.OpacityProperty, fade);
            index++;
        }
    }

    /// <summary>子窗口（文件夹/搜索/设置）打开期间视为「接触」，Dock 不计时收回。</summary>
    private static bool HasOpenChildWindow()
    {
        if (Application.Current is null)
        {
            return false;
        }

        foreach (Window window in Application.Current.Windows)
        {
            if (window.IsVisible && window is FolderWindow or SearchWindow or SettingsWindow)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>右键 Dock 空白处弹出的菜单（c11：任务栏隐藏后不依赖托盘的入口）。</summary>
    private void OnBackgroundRightClick(object sender, MouseButtonEventArgs e)
    {
        e.Handled = true;

        var menu = new ContextMenu();

        var taskbarItem = new MenuItem
        {
            Header = _taskbar.DesiredVisible ? Strings.T("dock.taskbar.hide") : Strings.T("dock.taskbar.show"),
        };
        taskbarItem.Click += (_, _) => ToggleTaskbar();
        menu.Items.Add(taskbarItem);

        var iconsItem = new MenuItem
        {
            Header = _icons.DesiredVisible ? Strings.T("dock.icons.hide") : Strings.T("dock.icons.show"),
        };
        iconsItem.Click += (_, _) => ToggleIcons();
        menu.Items.Add(iconsItem);

        var settingsItem = new MenuItem { Header = Strings.T("tray.settings") };
        settingsItem.Click += (_, _) => OpenSettings();
        menu.Items.Add(settingsItem);

        menu.Items.Add(new Separator());

        var exitItem = new MenuItem { Header = Strings.T("tray.exit") };
        exitItem.Click += (_, _) => ExitApplication();
        menu.Items.Add(exitItem);

        menu.PlacementTarget = this;
        menu.Placement = System.Windows.Controls.Primitives.PlacementMode.MousePoint;
        menu.IsOpen = true;
    }

    /// <summary>切换任务栏可见性（Dock 右键菜单 / 托盘共用）。</summary>
    public void ToggleTaskbar()
    {
        bool target = !_taskbar.DesiredVisible;
        if (_taskbar.SetVisible(target, out string error))
        {
            return;
        }

        LogService.Warn("切换任务栏失败：" + error);
        MessageBox.Show(
            this,
            "切换任务栏失败：" + Environment.NewLine + error,
            "TuckDock",
            MessageBoxButton.OK,
            MessageBoxImage.Warning);
    }

    /// <summary>切换桌面图标可见性（Dock 眼睛按钮 / 右键菜单 / 托盘共用）。</summary>
    public void ToggleIcons()
    {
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

    /// <summary>打开设置窗口。</summary>
    public void OpenSettings()
    {
        if (Settings is null)
        {
            return;
        }

        new SettingsWindow(Settings, this, SettingsChanged ?? (() => { })).ShowDialog();
    }

    /// <summary>退出：先恢复桌面图标与任务栏，再关闭窗口并结束进程。</summary>
    public void ExitApplication()
    {
        LogService.Info("Dock 入口：用户选择退出");
        _icons.RestoreOnExit();
        _taskbar.RestoreOnExit();
        Close();
        Application.Current.Shutdown();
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
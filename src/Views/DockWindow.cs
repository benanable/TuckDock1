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

using System.Windows.Media.Animation;
using System.Windows.Controls.Primitives;
using System.Runtime.InteropServices;

public partial class DockWindow : Window
{
    private readonly DockPanel _panel = new() { Background = Brushes.Transparent, Margin = new Thickness(13, 8, 13, 8) };
    private readonly Border _frame = new();
    private readonly DockConfigService _config;
    private readonly List<DockItem> _items;
    private readonly ShortcutStore _store;
    private FolderWindow? _folder;
    private readonly bool _preview;
    private bool _menu;
    private readonly DispatcherTimer _sync = new() { Interval = TimeSpan.FromSeconds(2) };
    public IconVisibilityController Icons { get; }
    public TaskbarVisibilityController Taskbar { get; }
    public AutoHideController AutoHide { get; }
    public AppSettings Settings { get; set; } = null!;
    public Action? SettingsChanged { get; set; }

    public DockWindow(string? previewDirectory = null)
    {
        _preview = previewDirectory != null;
        IsHitTestVisible = !_preview;
        _config = new DockConfigService(previewDirectory);
        _store = new ShortcutStore(_config.DataDirectory, Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory));
        _items = _config.Load();
        Icons = new IconVisibilityController(_config.DataDirectory);
        Taskbar = new TaskbarVisibilityController(_config.DataDirectory);
        WindowStyle = WindowStyle.None;
        AllowDrop = true;
        AllowsTransparency = Topmost = true;
        Background = Brushes.Transparent;
        ShowInTaskbar = ShowActivated = false;
        SizeToContent = SizeToContent.WidthAndHeight;
        ResizeMode = ResizeMode.NoResize;
        UseLayoutRounding = true;
        AutoHide = new AutoHideController(this);
        AutoHide.ContactOverride = () => _dragged != null || _menu ||
            Application.Current.Windows.Cast<Window>().Any(w => w.IsVisible && w is FolderWindow or SettingsWindow or SearchWindow);
        AutoHide.Expanded += Entrance;
        _frame.Child = new ScrollViewer { Content = _panel, HorizontalScrollBarVisibility = ScrollBarVisibility.Hidden,
            VerticalScrollBarVisibility = ScrollBarVisibility.Disabled, PanningMode = PanningMode.HorizontalOnly };
        var scroll = (ScrollViewer)_frame.Child;
        scroll.PreviewMouseWheel += (_, e) => {
            scroll.ScrollToHorizontalOffset(scroll.HorizontalOffset - Math.Sign(e.Delta) * Settings.Size);
            e.Handled = true;
        };
        Content = _frame;
        AcceptDrops(_frame, _items);
        _panel.MouseMove += (_, e) => { if (_dragged == null && e.LeftButton == MouseButtonState.Released) _panel.SetPointer(e.GetPosition(_panel).X); };
        _panel.MouseLeave += (_, _) => _panel.ClearPointer();
        _frame.MouseRightButtonUp += (_, e) => { e.Handled = true; MainMenu(); };
        SourceInitialized += (_, _) => PreventActivation(this);
        SizeChanged += (_, _) => { AutoHide.PositionAtBottom(); ShellActions.Glass(this, Settings); };
        Loaded += (_, _) => {
            RenderDock();
            if (!_preview) { Tick(); Entrance(); _sync.Start(); }
        };
        _sync.Tick += (_, _) => {
            bool iconsBefore = Icons.DesiredVisible, taskbarBefore = Taskbar.DesiredVisible;
            Icons.SyncToDesired();
            Taskbar.SyncToDesired();
            if (iconsBefore != Icons.DesiredVisible || taskbarBefore != Taskbar.DesiredVisible) RenderDock();
            Tick();
        };
        Closed += (_, _) => {
            _sync.Stop();
            AutoHide.Dispose();
            StopExtras();
            if (!_preview) { Icons.RestoreOnExit(); Taskbar.RestoreOnExit(); }
        };
    }

    internal static void PreventActivation(Window window)
    {
        var handle = new WindowInteropHelper(window).Handle;
        SetWindowLong(handle, -20, GetWindowLong(handle, -20) | 0x08000080);
    }

    [DllImport("user32.dll")] private static extern int GetWindowLong(IntPtr hwnd, int n);
    [DllImport("user32.dll")] private static extern int SetWindowLong(IntPtr hwnd, int n, int style);

    internal static Border ButtonTile(UIElement artwork, string tip, Action? click = null)
    {
        var tile = new Border { Child = artwork, ToolTip = tip, Cursor = Cursors.Hand, Background = Brushes.Transparent,
            CornerRadius = new CornerRadius(12), SnapsToDevicePixels = true };
        if (click != null) tile.MouseLeftButtonUp += (_, e) => { e.Handled = true; click(); };
        return tile;
    }

    internal static TextBlock Glyph(string text, double size = 22) => new() {
        Text = text, FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"),
        FontSize = size, Foreground = Brushes.White, VerticalAlignment = VerticalAlignment.Center,
        HorizontalAlignment = HorizontalAlignment.Center,
        Effect = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 5, ShadowDepth = 1, Opacity = .65 }
    };

    internal static UIElement Artwork(DockItem item, bool mini = false)
    {
        if (item.Children != null && !mini)
        {
            var grid = new UniformGrid { Rows = 2, Columns = 2, Margin = new Thickness(4) };
            foreach (var child in item.Children.Take(4)) grid.Children.Add(Artwork(child, true));
            return new Border { Background = new SolidColorBrush(Color.FromArgb(95, 244, 248, 255)),
                CornerRadius = new CornerRadius(12), Child = grid, Margin = new Thickness(2) };
        }
        var icon = item.IsGroup || item.IsMissing ? null : IconService.GetIcon(ShortcutExport.Resolve(item.Path));
        if (icon == null) return Glyph(item.IsGroup ? "\uE8B7" : "\uE8A5", mini ? 13 : 28);
        return new Image { Source = icon, Margin = new Thickness(mini ? 1 : 3), Stretch = Stretch.Uniform };
    }

    private void Entrance()
    {
        int i = 0;
        foreach (UIElement tile in _panel.Children)
        {
            var transform = new TranslateTransform();
            tile.RenderTransform = transform;
            transform.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(38, 0, TimeSpan.FromMilliseconds(340)) {
                BeginTime = TimeSpan.FromMilliseconds(Math.Min(i++, 12) * 36),
                EasingFunction = new BackEase { Amplitude = .4, EasingMode = EasingMode.EaseOut }
            });
        }
    }

    internal void StyleFrame(Border frame)
    {
        var color = (Color)ColorConverter.ConvertFromString(Settings.Tint);
        color.A = (byte)Math.Max(1, Settings.Alpha * 255 / 100);
        frame.Background = new SolidColorBrush(color);
        frame.CornerRadius = new CornerRadius(Settings.Radius);
        frame.BorderThickness = new Thickness(1);
        frame.BorderBrush = new SolidColorBrush(Color.FromArgb((byte)(Settings.Alpha == 0 ? 0 : 95), 255, 255, 255));
    }

    public void RenderDock()
    {
        AutoHide.IdleHideMs = Settings.Delay * 1000;
        AutoHide.Enabled = !_preview && Settings.AutoHide;
        AutoHide.AboveTaskbar = Taskbar.DesiredVisible;
        _panel.BaseSize = Settings.Size;
        _panel.Spacing = Settings.Gap;
        _panel.MaxScale = Settings.Zoom / 100.0;
        StyleFrame(_frame);
        _panel.Children.Clear();
        if (!Settings.Running) { _windows.Clear(); _signature = ""; }
        Extras();
        _panel.Children.Add(ButtonTile(Glyph(Icons.DesiredVisible ? "\uE7B3" : "\uED1A"),
            T(Icons.DesiredVisible ? "dock.icons.hide" : "dock.icons.show"), ToggleIcons));
        foreach (DockItem item in _items) _panel.Children.Add(Tile(item, _items));
        RunningTiles();
        UpdateLayout();
        AutoHide.PositionAtBottom();
    }

    internal static void Option(ContextMenu menu, string label, Action action)
    {
        var entry = new MenuItem { Header = label };
        entry.Click += (_, _) => action();
        menu.Items.Add(entry);
    }

    internal void ShowMenu(ContextMenu menu, FrameworkElement target)
    {
        _menu = true;
        menu.Placement = PlacementMode.MousePoint;
        menu.PlacementTarget = target;
        menu.Closed += (_, _) => _menu = false;
        menu.IsOpen = true;
    }

    private void MainMenu()
    {
        var menu = new ContextMenu();
        Option(menu, T("tray.settings"), OpenSettings);
        Option(menu, L("新建文件夹", "New folder"), () => {
            var group = new DockItem { Name = T("group.default"), Children = new() };
            Rename(group, true);
        });
        if (_undo != null) Option(menu, L("撤销上次整理", "Undo last edit"), () => {
            _folder?.Close();
            Edit(() => { _items.Clear(); _items.AddRange(_undo!); }, false);
        });
        Option(menu, T("dock.search"), () => new SearchWindow().Show());
        menu.Items.Add(new Separator());
        Option(menu, T(Taskbar.DesiredVisible ? "dock.taskbar.hide" : "dock.taskbar.show"), ToggleTaskbar);
        Option(menu, T(Icons.DesiredVisible ? "dock.icons.hide" : "dock.icons.show"), ToggleIcons);
        Option(menu, L("恢复桌面与任务栏", "Restore desktop and taskbar"), Restore);
        Option(menu, T("tray.exit"), ExitApplication);
        ShowMenu(menu, _frame);
    }

    private void Rename(DockItem item, bool create = false)
    {
        var input = new TextBox { Text = item.Name, Margin = new Thickness(14), Padding = new Thickness(6), MaxLength = 48 };
        var ok = new Button { Content = L("确定", "OK"), IsDefault = true, Width = 84, Height = 30, Margin = new Thickness(0, 0, 0, 14) };
        var dialog = new Window { Title = L("文件夹名称", "Folder name"), Width = 320, SizeToContent = SizeToContent.Height,
            WindowStartupLocation = WindowStartupLocation.CenterScreen, Topmost = true, ShowInTaskbar = false,
            ResizeMode = ResizeMode.NoResize, Content = new StackPanel { Children = { input, ok } } };
        ok.Click += (_, _) => { if (input.Text.Trim().Length > 0) dialog.DialogResult = true; };
        dialog.Loaded += (_, _) => { input.Focus(); input.SelectAll(); };
        if (dialog.ShowDialog() == true) Edit(() => { item.Name = input.Text.Trim(); if (create) _items.Add(item); });
    }

    private void ShowFolder(DockItem item)
    {
        _folder?.Close();
        _folder = new FolderWindow(this, item);
        _folder.Closed += (_, _) => _folder = null;
        _folder.Show();
    }

    internal static void Warn(string error)
    {
        LogService.Warn(error);
        MessageBox.Show(error, "TuckDock", MessageBoxButton.OK, MessageBoxImage.Warning);
    }

    public void ToggleIcons()
    {
        if (!Icons.SetVisible(!Icons.DesiredVisible, out string error)) Warn(error);
        RenderDock();
    }

    public void ToggleTaskbar()
    {
        _until = null;
        if (!Taskbar.SetVisible(!Taskbar.DesiredVisible, out string error)) Warn(error);
        RenderDock();
    }

    public void Restore()
    {
        _until = null;
        Icons.RestoreOnExit();
        Taskbar.RestoreOnExit();
        AutoHide.Suspended = false;
        AutoHide.Expand(false);
        RenderDock();
    }

    internal void OpenStorage()
    {
        try
        {
            Directory.CreateDirectory(_store.DirectoryPath);
            ItemLauncher.Open(new DockItem { Name = "Shortcuts", Path = _store.DirectoryPath });
        }
        catch (Exception ex) { Warn(ex.Message); }
    }

    public void OpenSettings()
    {
        if (Application.Current.Windows.OfType<SettingsWindow>().FirstOrDefault() is { } open) { open.Activate(); return; }
        AutoHide.Suspended = false;
        AutoHide.Expand(false);
        new SettingsWindow(Settings, this, SettingsChanged ?? RenderDock).ShowDialog();
    }

    public void ExitApplication()
    {
        Close();
        Application.Current.Shutdown();
    }
}

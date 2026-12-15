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

using System.Windows.Shapes;
using FilePath = System.IO.Path;

public partial class DockWindow
{
    private StatusWindow? _status;
    private DateTime? _until;
    private List<AppWindow> _windows = new();
    private string _signature = "";
    private readonly Dictionary<string, (DateTime Stamp, string Path)> _links = new(StringComparer.OrdinalIgnoreCase);

    private void Extras()
    {
        var logo = new System.Windows.Controls.Primitives.UniformGrid { Rows = 2, Columns = 2, Width = 26, Height = 26 };
        for (int i = 0; i < 4; i++)
            logo.Children.Add(new Border { Background = new SolidColorBrush(Color.FromRgb(0, 126, 229)), Margin = new Thickness(.85) });
        if (Settings.Start) _panel.Children.Add(ButtonTile(logo, L("开始", "Start"), () => ShellActions.Keys(0x5b)));
        if (Settings.Search)
        {
            var search = Glyph("\uE721");
            search.Foreground = IconInk;
            if (IconInk != Brushes.White) search.Effect = null;
            _panel.Children.Add(ButtonTile(search, L("Windows 搜索", "Windows Search"), () => ShellActions.Keys(0x5b, 0x53)));
        }
        if (Settings.Status)
        {
            _status ??= new StatusWindow(this);
            _status.Apply(_preview);
        }
        else { _status?.Close(); _status = null; }
        MaxWidth = Math.Max(180, SystemParameters.PrimaryScreenWidth - 2 * ((_status?.ActualWidth ?? 0) + 18));
        ShellActions.Glass(this, Settings);
    }

    internal StatusWindow? StatusPanel => _status;

    private readonly NativeTray _nativeTray = new();

    internal void RevealTray()
    {
        if (!_nativeTray.Toggle())
        {
            var menu = new ContextMenu();
            menu.Items.Add(new MenuItem { Header = L("未找到系统隐藏图标面板", "Tray overflow unavailable"), IsEnabled = false });
            Option(menu, L("临时显示系统任务栏（15 秒）", "Show taskbar for 15 seconds"), RevealTaskbar);
            ShowMenu(menu, (FrameworkElement?)_status ?? _frame);
        }
    }

    private void RevealTaskbar()
    {
        if (!Taskbar.DesiredVisible)
        {
            if (!Taskbar.SetVisible(true, out string error)) { Warn(error); return; }
            _until = DateTime.UtcNow.AddSeconds(15);
            RenderDock();
        }
        else if (_until.HasValue) _until = DateTime.UtcNow.AddSeconds(15);
        ShellActions.Keys(0x5b, 0x42);
    }

    private void Tick()
    {
        if (_until.HasValue && DateTime.UtcNow >= _until.Value)
        {
            _until = null;
            if (!Taskbar.SetVisible(false, out string error)) Warn(error);
            RenderDock();
        }
        if (_motion.Active || !Settings.Running || _dragged != null || _menu || _folder != null || Mouse.LeftButton == MouseButtonState.Pressed) return;
        // 同一应用增减窗口不改变图标。在指针离开后再调整主栏宽度，点击时仍实时查询。
        if (_panel.HasPointer) return;
        if (!_preview) _windows = AppWindow.Read();
        var paths = _windows.Select(w => w.Path).Distinct(StringComparer.OrdinalIgnoreCase);
        string signature = string.Join("|", paths.OrderBy(path => path, StringComparer.OrdinalIgnoreCase));
        if (signature == _signature) return;
        _signature = signature;
        RenderDock();
    }

    internal string AppPath(DockItem item)
    {
        if (!item.Path.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase)) return ShortcutExport.Resolve(item.Path);
        var stamp = File.GetLastWriteTimeUtc(item.Path);
        if (!_links.TryGetValue(item.Path, out var cached) || cached.Stamp != stamp)
            _links[item.Path] = (stamp, ShortcutExport.Target(item.Path));
        return _links[item.Path].Path;
    }

    private void RunningTiles()
    {
        if (!Settings.Running || _windows.Count == 0) return;
        var pinned = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var tile in _panel.Children.OfType<Border>().ToList())
        {
            if (tile.Tag is not DockItem item || item.IsGroup) continue;
            string path = AppPath(item);
            pinned.Add(path);
            if (_windows.Any(w => w.Path.Equals(path, StringComparison.OrdinalIgnoreCase))) Mark(tile);
        }
        foreach (var group in _windows.GroupBy(w => w.Path, StringComparer.OrdinalIgnoreCase))
        {
            if (pinned.Contains(group.Key)) continue;
            var item = new DockItem { Name = FilePath.GetFileNameWithoutExtension(group.Key), Path = group.Key };
            var tile = ButtonTile(Artwork(item), item.Name);
            tile.Tag = item.Path;
            Mark(tile);
            tile.MouseLeftButtonUp += (_, e) => { e.Handled = true; OpenApp(item, tile); };
            tile.MouseRightButtonUp += (_, e) => {
                e.Handled = true;
                var menu = new ContextMenu();
                Option(menu, L("固定到 Dock", "Pin to Dock"), () => Import(new[] {item.Path}, _items, _items.Count, null));
                ShowMenu(menu, tile);
            };
            _panel.Children.Add(tile);
        }
    }

    private static void Mark(Border tile)
    {
        UIElement art = tile.Child;
        tile.Child = null;
        tile.Child = new Grid { Name = "RunningIcon", Children = { art, new Ellipse { Width = 5, Height = 5, Fill = Brushes.White,
            Stroke = Brushes.SlateGray, StrokeThickness = .6, VerticalAlignment = VerticalAlignment.Bottom } } };
    }

    private readonly LaunchCoordinator _launch = new();
    private readonly System.Diagnostics.Stopwatch _launchTime = System.Diagnostics.Stopwatch.StartNew();
    private ToolTip? _feedback;

    private void OpenApp(DockItem item, Border tile, bool force = false)
    {
        string path = AppPath(item);
        bool exe = path.EndsWith(".exe", StringComparison.OrdinalIgnoreCase);
        var mode = Settings.ModeFor(path);
        // 点击时重新查询。运行图标的两秒刷新周期和显示开关不影响窗口激活。
        bool check = exe && !force && mode != LaunchMode.Always;
        var windows = check ? AppWindow.Read().Where(w => w.Path.Equals(path, StringComparison.OrdinalIgnoreCase)).ToList()
                            : new List<AppWindow>();
        bool background = check && windows.Count == 0 && AppWindow.IsRunning(path);
        long now = _launchTime.ElapsedMilliseconds;
        var action = _launch.Decide(path, now, windows.Count != 0, background, mode, force);
        if (action == LaunchAction.Wait) return;
        if (_feedback != null) _feedback.IsOpen = false;
        var menu = new ContextMenu();
        if (action == LaunchAction.Activate)
        {
            if (windows.Count == 1) { windows[0].Activate(); return; }
            foreach (var win in windows) Option(menu, win.Title, win.Activate);
        }
        else if (action == LaunchAction.Tray)
        {
            menu.Items.Add(new MenuItem { IsEnabled = false, Header = L(
                $"{item.Name} 正在后台运行，可从托盘打开", $"{item.Name} is running in the system tray") });
            Option(menu, L("仍然启动", "Launch anyway"), () => OpenApp(item, _frame, true));
        }
        else
        {
            if (ItemLauncher.TryOpen(item, () => Dispatcher.InvokeAsync(() => _launch.Failed(path, now))) && exe && IsVisible)
                ShowStarting(item.Name, tile);
            return;
        }
        ShowMenu(menu, tile.IsVisible && Window.GetWindow(tile) == this ? tile : _frame);
    }

    private void ShowStarting(string name, Border tile)
    {
        var tip = _feedback = new ToolTip { Content = L($"正在打开 {name}…", $"Opening {name}…"),
            PlacementTarget = Window.GetWindow(tile) == this ? tile : _frame,
            Placement = System.Windows.Controls.Primitives.PlacementMode.Top, IsHitTestVisible = false };
        tip.IsOpen = true;
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(1200) };
        timer.Tick += (_, _) => {
            timer.Stop();
            tip.IsOpen = false;
            if (_feedback == tip) _feedback = null;
        };
        timer.Start();
    }

    private void StopExtras() { _status?.Close(); _status = null; }
}

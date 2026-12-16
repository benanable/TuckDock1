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

    private IEnumerable<Border> ToolTiles()
    {
        var logo = new System.Windows.Controls.Primitives.UniformGrid { Rows = 2, Columns = 2, Width = 26, Height = 26 };
        for (int i = 0; i < 4; i++)
            logo.Children.Add(new Border { Background = new SolidColorBrush(Color.FromRgb(0, 126, 229)), Margin = new Thickness(.85) });
        if (Settings.Start) yield return ButtonTile(logo, L("开始", "Start"), () => ShellActions.Keys(0x5b));
        if (Settings.Search)
        {
            var search = Glyph("\uE721");
            search.Foreground = IconInk;
            if (IconInk != Brushes.White) search.Effect = null;
            yield return ButtonTile(search, L("Windows 搜索", "Windows Search"), () => ShellActions.Keys(0x5b, 0x53));
        }
        if (Settings.ShowDesktopToggle) yield return VisibilityButton(false);
        if (Settings.ShowTaskbarToggle) yield return VisibilityButton(true);
        var dots = new System.Windows.Controls.Primitives.UniformGrid { Rows = 3, Columns = 3, Width = 26, Height = 26 };
        for (int i = 0; i < 9; i++)
            dots.Children.Add(new Border { Background = IconInk, Margin = new Thickness(1.5), CornerRadius = new CornerRadius(2) });
        var center = ButtonTile(dots, L("应用中心", "App Center"), ToggleCenter);
        center.Name = "AppCenter";
        yield return center;
    }

    private void Extras()
    {
        if (Settings.Status)
        {
            _status ??= new StatusWindow(this);
            _status.Apply(_preview);
        }
        else { _status?.Close(); _status = null; }
        MaxWidth = AvailableWidth();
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
        if (_motion.Active || Editing || _folder != null || _appCenter != null || _previewPanel != null || Mouse.LeftButton == MouseButtonState.Pressed) return;
        // 同一应用增减窗口不改变图标。在指针离开后再调整主栏宽度，点击时仍实时查询。
        if (_panel.HasPointer || _panel.IsMouseOver || _candidate != null) return;
        if (!Settings.Running && AvailableWidth() == MaxWidth) return;
        if (!_preview && Settings.Running) _windows = AppWindow.Read();
        var paths = _windows.Select(w => w.Path).Distinct(StringComparer.OrdinalIgnoreCase);
        string signature = string.Join("|", paths.OrderBy(path => path, StringComparer.OrdinalIgnoreCase));
        if (signature == _signature && AvailableWidth() == MaxWidth) return;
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

    private double RightReservedWidth()
    {
        if (!Settings.Status || _status == null || _status.ActualWidth <= 0) return 12;
        double inset = (_status.Content as FrameworkElement)?.Margin.Right ?? 0;
        return Math.Max(12, _status.ActualWidth - inset * 2 + 10 + 16);
    }

    private double AvailableWidth()
    {
        double screen = SystemParameters.PrimaryScreenWidth;
        double right = RightReservedWidth();
        AutoHide.RightReserved = right;
        // D1：不再左右对称双倍扣状态区宽度；只扣左侧留白与右侧状态区占位，挤到时主栏自动向左让位。
        double safe = screen - 12 - right;
        return Math.Max(180, Math.Floor(Math.Min(safe, screen * Settings.WidthPercent / 100)));
    }

    private readonly DockItem _more = new();
    private readonly List<DockItem> _overflowPins = new(), _overflowRunning = new();
    private readonly HashSet<string> _runningPaths = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, long> _lastUsed = new(StringComparer.OrdinalIgnoreCase);
    private long _useSeq;

    internal void TouchAppUsage(string? path)
    {
        if (string.IsNullOrWhiteSpace(path)) return;
        _lastUsed[path!] = ++_useSeq;
    }

    private string? ForegroundAppPath()
    {
        var fg = AppWindow.Foreground;
        if (fg == IntPtr.Zero) return null;
        var win = _windows.FirstOrDefault(w => w.Handle == fg);
        if (win != null) TouchAppUsage(win.Path);
        return win?.Path;
    }

    private void ArrangeApps()
    {
        _runningPaths.Clear();
        var running = new List<DockItem>();
        if (Settings.Running && _windows.Count > 0)
        {
            // 包括暂时不可见的固定项，避免同一应用又出现在运行区。
            var pinned = new HashSet<string>(_items.Where(i => !i.IsGroup).Select(AppPath), StringComparer.OrdinalIgnoreCase);
            foreach (var win in _windows)
                if (_runningPaths.Add(win.Path) && !pinned.Contains(win.Path))
                    running.Add(new DockItem { Path = win.Path, Name = FilePath.GetFileNameWithoutExtension(win.Path) });
        }
        string? fgPath = ForegroundAppPath();
        var tools = ToolTiles().ToList();
        double width = MaxWidth - 2 * (_frame.Margin.Left + _frame.BorderThickness.Left + _panel.Margin.Left);
        var layout = Settings.AutoOverflow
            ? DockLayout.Fit(width, Settings.Size, Settings.MinimumSize, Settings.Gap, tools.Count, _items.Count, running.Count)
            : new DockLayout(Settings.Size, Settings.Gap, tools.Count, _items.Count, running.Count, false);
        foreach (var tool in tools.Take(layout.Tools)) _panel.Children.Add(tool);
        _panel.AfterTools = layout.Tools;
        _panel.BaseSize = layout.Size;
        _panel.Spacing = layout.Gap;

        _overflowPins.Clear();
        _overflowRunning.Clear();

        if (!layout.More)
        {
            foreach (var item in _items) _panel.Children.Add(PinnedTile(item));
            _panel.BeforeRunning = _panel.Children.Count;
            foreach (var item in running) _panel.Children.Add(RunningTile(item));
            if (_folder?.Group == _more) _folder.Close();
            return;
        }

        // D4：按智能优先级挑出留在主栏的槽位，同时在主栏与叠放图标内严格保留原有顺序。
        int appSlots = layout.Pins + layout.Running;
        var candidates = new List<DockLayout.SlotCandidate>(_items.Count + running.Count);
        for (int i = 0; i < _items.Count; i++)
        {
            var item = _items[i];
            string resolved = item.IsGroup ? "" : AppPath(item);
            bool isRun = !item.IsGroup && _runningPaths.Contains(resolved);
            bool isFg = !item.IsGroup && fgPath != null && string.Equals(resolved, fgPath, StringComparison.OrdinalIgnoreCase);
            long used = !item.IsGroup && _lastUsed.TryGetValue(resolved, out long t) ? t : 0;
            candidates.Add(new DockLayout.SlotCandidate(i, isPin: true, isGroup: item.IsGroup, isRunning: isRun, isForeground: isFg, lastUsed: used));
        }
        for (int j = 0; j < running.Count; j++)
        {
            var item = running[j];
            bool isFg = fgPath != null && string.Equals(item.Path, fgPath, StringComparison.OrdinalIgnoreCase);
            long used = _lastUsed.TryGetValue(item.Path, out long t) ? t : 0;
            candidates.Add(new DockLayout.SlotCandidate(_items.Count + j, isPin: false, isGroup: false, isRunning: true, isForeground: isFg, lastUsed: used));
        }

        var kept = DockLayout.PickVisible(candidates, appSlots);
        for (int i = 0; i < _items.Count; i++)
        {
            if (kept.Contains(i)) _panel.Children.Add(PinnedTile(_items[i]));
            else _overflowPins.Add(_items[i]);
        }
        _panel.BeforeRunning = _panel.Children.Count;
        for (int j = 0; j < running.Count; j++)
        {
            if (kept.Contains(_items.Count + j)) _panel.Children.Add(RunningTile(running[j]));
            else _overflowRunning.Add(running[j]);
        }

        // D3：用与左侧文件夹同款的 2×2 叠放缩略图 + 角标 +N 替代生硬的「| ⋯」。
        var overflowAll = new List<DockItem>();
        overflowAll.AddRange(_overflowPins);
        overflowAll.AddRange(_overflowRunning);
        int hiddenCount = (tools.Count - layout.Tools) + overflowAll.Count;
        bool hiddenHasRunning = _overflowRunning.Count > 0 ||
            _overflowPins.Any(p => !p.IsGroup && _runningPaths.Contains(AppPath(p)));

        _more.Name = L($"叠放应用 (+{hiddenCount})", $"More apps (+{hiddenCount})");
        var stackArt = BuildOverflowArtwork(overflowAll, hiddenCount);
        var button = ButtonTile(stackArt, _more.Name, () => ShowFolder(_more));
        button.Name = "MoreApps";
        button.Tag = _more;
        if (hiddenHasRunning) Mark(button);
        _panel.Children.Add(button);
    }

    private UIElement BuildOverflowArtwork(List<DockItem> hidden, int count)
    {
        var grid = new System.Windows.Controls.Primitives.UniformGrid { Rows = 2, Columns = 2, Margin = new Thickness(4) };
        foreach (var item in hidden.Take(4)) grid.Children.Add(Artwork(item, mini: true));
        var box = new Border
        {
            Background = new SolidColorBrush(Color.FromArgb(95, 244, 248, 255)),
            CornerRadius = new CornerRadius(12),
            Child = grid,
            Margin = new Thickness(2),
        };
        var badgeText = new TextBlock
        {
            Text = "+" + count,
            Foreground = Brushes.White,
            FontSize = 9.5,
            FontWeight = FontWeights.Bold,
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Center,
        };
        var badge = new Border
        {
            Background = new SolidColorBrush(Color.FromArgb(228, 30, 48, 75)),
            BorderBrush = new SolidColorBrush(Color.FromArgb(190, 255, 255, 255)),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(4, 0, 4, 1),
            MinWidth = 18,
            Height = 15,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(0, -1, -1, 0),
            Child = badgeText,
        };
        return new Grid { Children = { box, badge } };
    }

    private Border PinnedTile(DockItem item)
    {
        var tile = Tile(item, _items);
        if (!item.IsGroup && _runningPaths.Count > 0 && _runningPaths.Contains(AppPath(item))) Mark(tile);
        return tile;
    }

    internal IEnumerable<(DockItem Item, Border Tile)> OverflowTiles()
    {
        foreach (var tool in ToolTiles().Skip(_panel.AfterTools))
        {
            tool.PreviewMouseLeftButtonUp += (_, _) => _folder?.Dismiss();
            yield return (new DockItem { Name = (string)tool.ToolTip }, tool);
        }
        foreach (var item in _overflowPins) yield return (item, PinnedTile(item));
        foreach (var item in _overflowRunning) yield return (item, RunningTile(item, true));
    }

    private Border RunningTile(DockItem item, bool overflow = false)
    {
        var tile = ButtonTile(Artwork(item), item.Name);
        tile.Tag = item.Path;
        BindWindows(tile, item);
        Mark(tile);
        void Open() { _folder?.Dismiss(); OpenApp(item, tile); }
        if (overflow) BindDrag(tile, item, _overflowRunning, Open);
        else BindPress(tile, Open);
        tile.MouseRightButtonUp += (_, e) => {
            e.Handled = true;
            var menu = new ContextMenu();
            Option(menu, L("固定到 Dock", "Pin to Dock"), () => Import(new[] {item.Path}, _items, _items.Count, null));
            ShowMenu(menu, tile);
        };
        return tile;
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
        if (!item.IsGroup) TouchAppUsage(AppPath(item));
        OpenAppCore(item, tile, force);
    }

    private void OpenAppCore(DockItem item, Border tile, bool force = false)
    {
        string path = AppPath(item);
        bool exe = path.EndsWith(".exe", StringComparison.OrdinalIgnoreCase);
        var mode = Settings.ModeFor(path);
        // 点击时重新查询。运行图标的两秒刷新周期和显示开关不影响窗口激活。
        bool check = exe && !force && mode != LaunchMode.Always;
        var windows = check ? WindowsFor(path) : new List<AppWindow>();
        if (windows.Count > 1)
        {
            if (_feedback != null) _feedback.IsOpen = false;
            var history = _foreground?.History ?? new WindowHistory();
            var next = history.Choose(windows.Select(w => w.Handle).ToArray(), AppWindow.Foreground);
            if (next == IntPtr.Zero) ShowWindows(tile, windows, false);
            else windows.First(w => w.Handle == next).Activate(false);
            return;
        }
        bool background = check && windows.Count == 0 && AppWindow.IsRunning(path);
        long now = _launchTime.ElapsedMilliseconds;
        var action = _launch.Decide(path, now, windows.Count != 0, background, mode, force);
        if (action == LaunchAction.Wait) return;
        if (_feedback != null) _feedback.IsOpen = false;
        var menu = new ContextMenu();
        if (action == LaunchAction.Activate)
        {
            windows[0].Activate();
            return;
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

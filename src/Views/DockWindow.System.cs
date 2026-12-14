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
        _windows = AppWindow.Read();
        string signature = string.Join("|", _windows.Select(w => w.Handle.ToInt64()).OrderBy(h => h));
        if (signature == _signature) return;
        _signature = signature;
        RenderDock();
    }

    private string AppPath(DockItem item)
    {
        if (!item.Path.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase)) return ShortcutExport.Resolve(item.Path);
        var stamp = File.GetLastWriteTimeUtc(item.Path);
        if (!_links.TryGetValue(item.Path, out var cached) || cached.Stamp != stamp)
            _links[item.Path] = (stamp, ShortcutExport.Target(item.Path));
        return _links[item.Path].Path;
    }

    private void RunningTiles()
    {
        if (!Settings.Running || _preview) return;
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

    private void OpenApp(DockItem item, Border tile)
    {
        string path = AppPath(item);
        var windows = _windows.Where(w => w.Path.Equals(path, StringComparison.OrdinalIgnoreCase)).ToList();
        if (!Settings.Running || windows.Count == 0) { ItemLauncher.Open(item); return; }
        if (windows.Count == 1) { windows[0].Activate(); return; }
        var menu = new ContextMenu();
        foreach (var win in windows) Option(menu, win.Title, win.Activate);
        ShowMenu(menu, tile.IsVisible ? tile : _frame);
    }

    private void StopExtras() { _status?.Close(); _status = null; }
}

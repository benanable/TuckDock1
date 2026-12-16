using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using TuckDock.Models;
using TuckDock.Services;
using static TuckDock.Services.Strings;

namespace TuckDock.Views;

internal sealed class AppCenterWindow : Window
{
    private readonly DockWindow _dock;
    private readonly List<DockItem> _trail = new();
    private List<DockItem> Current => _trail.LastOrDefault()?.Children ?? _dock.Catalog;
    private readonly UniformGrid _grid = new();
    private readonly TextBox _query = new() { BorderThickness = new Thickness(0), Background = Brushes.Transparent,
        VerticalContentAlignment = VerticalAlignment.Center, FontSize = 14, MaxLength = 120 };
    private readonly TextBlock _empty = Label("", 14), _counter = Label("", 13), _section = Label("", 14);
    private readonly Button _next, _prev, _back;
    private readonly int _pageSize;
    private int _page;
    private bool _menu, _dialog, _batchMode;
    private readonly HashSet<string> _batchSelected = new(StringComparer.OrdinalIgnoreCase);
    private readonly StackPanel _batchBar = new() { Orientation = Orientation.Horizontal, Margin = new Thickness(1, 6, 0, 0), Visibility = Visibility.Collapsed };
    private ComboBox _batchFilter = null!;
    private Button _batchRemove = null!;
    private Button _batchToggle = null!;
    private Button _undoImport = null!;
    private DockItem? _drag;
    private OutsideClickMonitor? _monitor;
    private static readonly SemaphoreSlim IconSlots = new(3);
    private int _generation;
    private static readonly Brush Ink = new SolidColorBrush(Color.FromRgb(30, 48, 75));
    private static readonly Brush Blue = new SolidColorBrush(Color.FromRgb(30, 103, 210));
    private static readonly Brush Pale = new SolidColorBrush(Color.FromRgb(226, 237, 253));

    internal AppCenterWindow(DockWindow dock)
    {
        _dock = dock;
        Owner = dock;
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = false;
        Topmost = AllowsTransparency = true;
        Background = Brushes.Transparent;
        FontFamily = new FontFamily("Microsoft YaHei UI, Segoe UI");
        Width = Math.Min(610, SystemParameters.PrimaryScreenWidth - 16);
        double bottom = dock.Top + ((Border)dock.Content).Margin.Top - 10;
        _grid.Columns = Math.Max(1, Math.Min(5, (int)((Width - 40) / 92)));
        _grid.Rows = Math.Max(1, Math.Min(3, (int)((bottom - 208) / 92)));
        _pageSize = _grid.Rows * _grid.Columns;
        Height = Math.Min(bottom, 208 + _grid.Rows * 100);
        Top = Math.Max(0, bottom - Height);
        Left = (SystemParameters.PrimaryScreenWidth - Width) / 2;

        var layout = new System.Windows.Controls.DockPanel();
        Content = new Border { CornerRadius = new CornerRadius(24), Background = new SolidColorBrush(Color.FromRgb(245, 248, 253)),
            BorderBrush = Brushes.White, BorderThickness = new Thickness(1), Padding = new Thickness(21, 16, 21, 12), Child = layout };
        void Row(UIElement child, Dock side = Dock.Top)
        {
            System.Windows.Controls.DockPanel.SetDock(child, side);
            layout.Children.Add(child);
        }

        var head = new System.Windows.Controls.DockPanel { Margin = new Thickness(2, 0, 0, 12) };
        var commands = new StackPanel { Orientation = Orientation.Horizontal };
        var add = Command(L("＋ 添加", "+ Add"), () => Dialog(() => dock.PickCatalogApps(this, Current)));
        var folder = Command(L("新建文件夹", "New folder"), () => {
            _query.Clear();
            Dialog(() => dock.Rename(new DockItem { Name = T("group.default"), Children = new() }, true, Current));
            _page = Math.Max(0, (Current.Count - 1) / _pageSize);
            Refresh();
        });
        var import = Command(L("导入开始菜单", "Import Start"));
        import.Click += async (_, _) => await ImportPrograms(import);
        commands.Children.Add(add);
        commands.Children.Add(folder);
        commands.Children.Add(import);
        _undoImport = Command("", UndoImport);
        _undoImport.Visibility = Visibility.Collapsed;
        commands.Children.Add(_undoImport);
        _batchToggle = Command(L("批量管理", "Batch"), ToggleBatch);
        commands.Children.Add(_batchToggle);
        var close = Command("×", Close);
        close.FontSize = 18;
        close.ToolTip = L("关闭", "Close");
        commands.Children.Add(close);
        System.Windows.Controls.DockPanel.SetDock(commands, Dock.Right);
        head.Children.Add(commands);
        head.Children.Add(Label(L("应用中心", "App Center"), 21, true));
        Row(head);

        var search = new Grid();
        var hint = Label(L("搜索全部应用", "Search all apps"), 14);
        hint.Foreground = Brushes.SlateGray;
        hint.Margin = new Thickness(34, 0, 0, 0);
        hint.IsHitTestVisible = false;
        var lens = DockWindow.Glyph("\uE721", 16);
        lens.Effect = null;
        lens.Foreground = Blue;
        lens.HorizontalAlignment = HorizontalAlignment.Left;
        lens.Margin = new Thickness(10, 0, 0, 0);
        _query.Margin = new Thickness(32, 0, 34, 0);
        _query.Foreground = Ink;
        var clear = Command("×", () => { _query.Clear(); _query.Focus(); });
        clear.HorizontalAlignment = HorizontalAlignment.Right;
        clear.Visibility = Visibility.Collapsed;
        search.Children.Add(lens);
        search.Children.Add(_query);
        search.Children.Add(hint);
        search.Children.Add(clear);
        Row(new Border { Child = search, Height = 40, Background = Brushes.White, CornerRadius = new CornerRadius(11),
            BorderThickness = new Thickness(1), BorderBrush = new SolidColorBrush(Color.FromRgb(206, 219, 239)) });
        _batchFilter = new ComboBox { Width = 120, Padding = new Thickness(5), Margin = new Thickness(0, 0, 8, 0) };
        _batchFilter.ItemsSource = new[] { L("全部", "All"), L("目标失效", "Missing"), L("文档链接", "Documents"), L("维护安装", "Maintenance") };
        _batchFilter.SelectedIndex = 0;
        _batchFilter.SelectionChanged += (_, _) => { _page = 0; Refresh(); };
        _batchBar.Children.Add(_batchFilter);
        var selectPage = Command(L("全选当前页", "Select page"), () => {
            foreach (var child in _grid.Children.OfType<Border>())
                if (child.Tag is DockItem { IsGroup: false } item) _batchSelected.Add(item.Path);
            Refresh();
        });
        _batchBar.Children.Add(selectPage);
        _batchRemove = Command(L("移除所选 (0)", "Remove (0)"), RemoveSelected);
        _batchRemove.IsEnabled = false;
        _batchBar.Children.Add(_batchRemove);
        Row(_batchBar);
        var path = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(1, 8, 0, 5) };
        _back = Command("‹", Back);
        _back.ToolTip = L("返回上一级", "Back");
        path.Children.Add(_back);
        _section.FontWeight = FontWeights.SemiBold;
        _section.MaxWidth = Width - 110;
        path.Children.Add(_section);
        Row(path);

        var footer = new System.Windows.Controls.DockPanel { Margin = new Thickness(0, 9, 0, 0) };
        var pages = new StackPanel { Orientation = Orientation.Horizontal };
        _prev = Command("‹", () => Page(-1));
        _next = Command("›", () => Page(1));
        BindPageDrop(_prev, -1);
        BindPageDrop(_next, 1);
        _prev.ToolTip = L("上一页", "Previous page");
        _next.ToolTip = L("下一页", "Next page");
        _counter.Margin = new Thickness(6, 0, 0, 0);
        pages.Children.Add(_prev);
        pages.Children.Add(_counter);
        pages.Children.Add(_next);
        System.Windows.Controls.DockPanel.SetDock(pages, Dock.Right);
        footer.Children.Add(pages);
        var help = Label(L("拖动排序或固定到主栏  ·  右键管理", "Drag to sort or pin  ·  Right-click to manage"), 12);
        help.Foreground = Brushes.SlateGray;
        footer.Children.Add(help);
        Row(footer, Dock.Bottom);
        _empty.HorizontalAlignment = HorizontalAlignment.Center;
        layout.Children.Add(new Grid { Children = { _grid, _empty } });
        _query.TextChanged += (_, _) => {
            hint.Visibility = _query.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
            clear.Visibility = _query.Text.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
            _page = 0;
            Refresh();
        };
        PreviewMouseWheel += (_, e) => { Page(e.Delta > 0 ? -1 : 1); e.Handled = true; };
        PreviewKeyDown += (_, e) => {
            if (e.Key == Key.Escape) Back();
            else if (e.Key == Key.PageDown) Page(1);
            else if (e.Key == Key.PageUp) Page(-1);
            else if (e.Key == Key.Enter && _query.IsKeyboardFocused && _grid.Children.Count > 0)
                Open((DockItem)((Border)_grid.Children[0]).Tag);
            else return;
            e.Handled = true;
        };
        SourceInitialized += (_, _) => _monitor = new OutsideClickMonitor(new WindowInteropHelper(this).Handle,
            new WindowInteropHelper(dock).Handle, Dismiss);
        Closed += (_, _) => { _generation++; _monitor?.Dispose(); };
        Deactivated += (_, _) => { if (_monitor?.Registered != true) Dismiss(); };
        Loaded += (_, _) => { _query.Focus(); };
        Refresh();
    }

    private static TextBlock Label(string text, double size, bool bold = false) => new() {
        Text = text, FontSize = size, Foreground = Ink, VerticalAlignment = VerticalAlignment.Center,
        FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal, TextTrimming = TextTrimming.CharacterEllipsis
    };

    private static Button Command(string text, Action? click = null)
    {
        var button = new Button { Content = text, Foreground = Blue, Background = Pale, Height = 30,
            Cursor = Cursors.Hand, BorderThickness = new Thickness(0), Margin = new Thickness(6, 0, 0, 0),
            Padding = new Thickness(10, 1, 10, 1), FontSize = 12 };
        if (click != null) button.Click += (_, _) => click();
        return button;
    }

    private void Dismiss()
    {
        if (!_menu && !_dialog && !_dock.Editing && IsVisible) Close();
    }

    private void Dialog(Action action)
    {
        _dialog = true;
        try { action(); }
        finally { _dialog = false; }
    }

    private void Back()
    {
        if (_query.Text.Length > 0) { _query.Clear(); return; }
        if (_trail.Count == 0) { Close(); return; }
        var child = _trail.Last();
        _trail.RemoveAt(_trail.Count - 1);
        _page = Math.Max(0, Current.IndexOf(child) / _pageSize);
        Refresh();
    }

    private void Page(int delta)
    {
        if (delta < 0 ? !_prev.IsEnabled : !_next.IsEnabled) return;
        _page += delta;
        Refresh();
    }

    private void Open(DockItem item)
    {
        if (!item.IsGroup) { _dock.LaunchFromCatalog(item); return; }
        _trail.Add(item);
        _page = 0;
        Refresh();
    }

    internal void Refresh()
    {
        _generation++;
        if (_trail.Count > 0 && !_dock.Catalog.Contains(_trail[0])) _trail.Clear();
        bool searching = !string.IsNullOrWhiteSpace(_query.Text);
        var list = searching ? AppCatalog.Search(_dock.Catalog, _query.Text) : Current;
        if (_batchMode) list = list.Where(i => !i.IsGroup && MatchBatchFilter(i)).ToList();
        UpdateUndoButton();
        UpdateBatchCount();
        int pages = Math.Max(1, (list.Count + _pageSize - 1) / _pageSize);
        _page = Math.Max(0, Math.Min(_page, pages - 1));
        _counter.Text = $"{_page + 1} / {pages}";
        _prev.IsEnabled = _page > 0;
        _next.IsEnabled = _page + 1 < pages;
        _back.Visibility = searching || _trail.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        var title = searching ? L("搜索结果", "Results") : _trail.LastOrDefault()?.Name ?? L("全部应用", "All apps");
        _section.Text = $" {title}   {list.Count}";
        _empty.Text = searching ? L("未找到匹配的应用", "No matching apps") : L("点击上方「添加」放入应用", "Use Add to include an app");
        _empty.Visibility = list.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        _grid.Children.Clear();
        foreach (var item in list.Skip(_page * _pageSize).Take(_pageSize)) _grid.Children.Add(Tile(item, searching));
    }

    // 搜索与翻页直接显示名称。只在后台读取当前页文件，过期结果不能覆盖新页面。
    private async Task LoadIcon(Grid art, Border tile, string path, int generation)
    {
        await IconSlots.WaitAsync();
        try
        {
            if (generation != _generation) return;
            var entry = new DockItem { Path = path };
            var icon = await Task.Run(() => {
                entry.RefreshAvailability();
                return entry.IsMissing ? null : IconService.GetIcon(ShortcutExport.Resolve(path));
            });
            if (Dispatcher.HasShutdownStarted) return;
            await Dispatcher.InvokeAsync(() => {
                if (generation != _generation) return;
                tile.Opacity = entry.IsMissing ? .55 : 1;
                if (icon?.IsFrozen != true) return;
                art.Children.Clear();
                art.Children.Add(new Image { Source = icon, Margin = new Thickness(3), Stretch = Stretch.Uniform });
            });
        }
        catch (Exception ex) { LogService.Warn("应用中心图标读取失败：" + ex.Message); }
        finally { IconSlots.Release(); }
    }

    private bool MatchBatchFilter(DockItem item)
    {
        bool missing = false;
        if (item.Path.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase))
        {
            var plan = ShortcutResolver.For(item.Path);
            missing = plan.TargetMissing && !plan.HasExplicit;
        }
        return _batchFilter.SelectedIndex switch
        {
            1 => missing,
            2 => ProgramShortcuts.Classify(item.Name, item.Path, missing, false) == ScanCategory.Document,
            3 => ProgramShortcuts.Classify(item.Name, item.Path, missing, false) == ScanCategory.Maintenance,
            _ => true,
        };
    }

    private void ToggleBatch()
    {
        _batchMode = !_batchMode;
        _batchSelected.Clear();
        _batchBar.Visibility = _batchMode ? Visibility.Visible : Visibility.Collapsed;
        _batchToggle.Content = _batchMode ? L("退出批量", "Done") : L("批量管理", "Batch");
        _page = 0;
        Refresh();
    }

    private void UpdateBatchCount()
    {
        _batchRemove.Content = L($"移除所选 ({_batchSelected.Count})", $"Remove ({_batchSelected.Count})");
        _batchRemove.IsEnabled = _batchSelected.Count > 0;
    }

    private void UpdateUndoButton()
    {
        var batch = _dock.LastImport;
        _undoImport.Visibility = batch == null ? Visibility.Collapsed : Visibility.Visible;
        if (batch != null) _undoImport.Content = L($"撤销上次导入 ({batch.Paths.Count})", $"Undo import ({batch.Paths.Count})");
    }

    private void UndoImport()
    {
        int count = _dock.UndoLastImport();
        Refresh();
        Dialog(() => MessageBox.Show(this, L($"已撤销上次导入，移除 {count} 项。", $"Undid last import, removed {count} entries."),
            L("应用中心", "App Center"), MessageBoxButton.OK, MessageBoxImage.Information));
    }

    private void RemoveSelected()
    {
        if (_batchSelected.Count == 0) return;
        int count = _dock.RemoveCatalogEntries(_batchSelected.ToList());
        _batchSelected.Clear();
        Refresh();
        Dialog(() => MessageBox.Show(this, L($"已从应用中心移除 {count} 项。主栏固定与磁盘文件保留。",
            $"Removed {count} entries from App Center. Pins and files are kept."),
            L("应用中心", "App Center"), MessageBoxButton.OK, MessageBoxImage.Information));
    }

    private Border Tile(DockItem item, bool searching)
    {
        var art = new Grid { Width = 52, Height = 52 };
        bool system = item.Path is "shell:RecycleBinFolder" or "shell:MyComputerFolder" or "shell:Downloads" or "ms-settings:" or "ms-screenclip:";
        if (item.IsGroup)
        {
            var folder = DockWindow.Glyph("\uE8B7", 38);
            folder.Foreground = Blue;
            folder.Effect = null;
            art.Children.Add(folder);
        }
        else if (system)
        {
            var icon = DockWindow.Artwork(item);
            if (icon is TextBlock glyph) { glyph.Foreground = Blue; glyph.Effect = null; }
            art.Children.Add(icon);
        }
        else
        {
            var placeholder = DockWindow.Glyph("\uE8A5", 26);
            placeholder.Foreground = Brushes.SlateGray;
            placeholder.Effect = null;
            art.Children.Add(placeholder);
        }
        var caption = Label(item.Name, 12);
        caption.TextAlignment = TextAlignment.Center;
        caption.Margin = new Thickness(3, 6, 3, 0);
        var body = new StackPanel { IsHitTestVisible = false, VerticalAlignment = VerticalAlignment.Center,
            Children = { art, caption } };
        UIElement tileChild = body;
        CheckBox? batchCheck = null;
        if (_batchMode && !item.IsGroup)
        {
            batchCheck = new CheckBox { IsChecked = _batchSelected.Contains(item.Path), HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(4, 4, 0, 0) };
            batchCheck.Click += (_, _) => { if (batchCheck.IsChecked == true) _batchSelected.Add(item.Path); else _batchSelected.Remove(item.Path); UpdateBatchCount(); };
            tileChild = new Grid { Children = { body, batchCheck } };
        }
        var tile = new Border { Child = tileChild, Tag = item, Background = Brushes.Transparent, Margin = new Thickness(2),
            ToolTip = item.IsGroup ? item.Name : item.Name + "\n" + item.Path,
            CornerRadius = new CornerRadius(14), Cursor = Cursors.Hand, Opacity = item.IsMissing ? .55 : 1 };
        System.Windows.Automation.AutomationProperties.SetName(tile, item.Name);
        if (!item.IsGroup && !system)
            _ = LoadIcon(art, tile, item.Path, _generation);
        tile.MouseEnter += (_, _) => tile.Background = Pale;
        tile.MouseLeave += (_, _) => tile.Background = Brushes.Transparent;
        Point? start = null;
        tile.MouseLeftButtonDown += (_, e) => { start = e.GetPosition(tile); tile.CaptureMouse(); e.Handled = true; };
        tile.LostMouseCapture += (_, _) => start = null;
        tile.MouseMove += (_, e) => {
            if (_batchMode || start == null || e.LeftButton != MouseButtonState.Pressed || (e.GetPosition(tile) - start.Value).Length < 6) return;
            tile.ReleaseMouseCapture();
            _drag = item;
            try { _dock.DragCatalogItem(tile, item); }
            finally { _drag = null; }
        };
        tile.MouseLeftButtonUp += (_, e) => {
            if (start == null) return;
            tile.ReleaseMouseCapture();
            e.Handled = true;
            if (_batchMode && batchCheck != null)
            {
                batchCheck.IsChecked = !batchCheck.IsChecked;
                if (batchCheck.IsChecked == true) _batchSelected.Add(item.Path); else _batchSelected.Remove(item.Path);
                UpdateBatchCount();
                return;
            }
            Open(item);
        };
        tile.MouseRightButtonUp += (_, e) => { e.Handled = true; MenuFor(item, tile); };
        if (!searching) BindDrop(tile, item);
        return tile;
    }

    private void BindPageDrop(Button button, int step)
    {
        button.AllowDrop = true;
        void Handle(DragEventArgs e, bool drop)
        {
            e.Handled = true;
            e.Effects = DragDropEffects.None;
            if (_drag == null || !_dock.IsCatalogDrag || !string.IsNullOrWhiteSpace(_query.Text) || !button.IsEnabled) return;
            e.Effects = DragDropEffects.Copy;
            if (!drop) return;
            _page += step;
            int index = step > 0 ? _page * _pageSize + 1 : (_page + 1) * _pageSize - 1;
            Move(_drag, Current, index);
        }
        button.DragOver += (_, e) => Handle(e, false);
        button.Drop += (_, e) => Handle(e, true);
    }

    private void BindDrop(Border tile, DockItem target)
    {
        tile.AllowDrop = true;
        void Handle(DragEventArgs e, bool drop)
        {
            e.Handled = true;
            e.Effects = DragDropEffects.None;
            if (_drag == null || _drag == target || !_dock.IsCatalogDrag) return;
            double x = e.GetPosition(tile).X / Math.Max(1, tile.ActualWidth);
            bool merge = x > .28 && x < .72;
            e.Effects = DragDropEffects.Copy;
            if (!drop)
            {
                tile.BorderBrush = Blue;
                tile.BorderThickness = merge ? new Thickness(2) :
                    new Thickness(x < .5 ? 3 : 0, 0, x < .5 ? 0 : 3, 0);
                return;
            }
            tile.BorderThickness = new Thickness(0);
            int index = Current.IndexOf(target) + (x < .5 ? 0 : 1);
            Move(_drag, Current, index, merge ? target : null);
        }
        tile.DragOver += (_, e) => Handle(e, false);
        tile.DragLeave += (_, _) => tile.BorderThickness = new Thickness(0);
        tile.Drop += (_, e) => Handle(e, true);
    }

    private void Move(DockItem item, List<DockItem> dest, int index, DockItem? merge = null)
    {
        var source = AppCatalog.Parent(_dock.Catalog, item);
        if (source == null) return;
        _dock.ChangeCatalog(() => DockTree.Move(source, item, dest, index, merge, T("group.default")));
    }

    private void MenuFor(DockItem item, Border tile)
    {
        var source = AppCatalog.Parent(_dock.Catalog, item);
        if (source == null) return;
        var menu = new ContextMenu();
        void Add(string title, Action action) => DockWindow.Option(menu, title, action);
        Add(L("打开", "Open"), () => Open(item));
        if (item.IsGroup || _dock.FindPin(item.Path) == null)
            Add(L("固定到主栏", "Pin to Dock"), () => _dock.PinFromCatalog(item));
        else menu.Items.Add(new MenuItem { Header = L("已固定", "Already pinned"), IsEnabled = false });
        Add(L("重命名", "Rename"), () => Dialog(() => _dock.Rename(item)));
        if (source.IndexOf(item) > 0)
            Add(L("移到最前", "Move to front"), () => { _page = 0; Move(item, source, 0); });
        if (source != _dock.Catalog)
            Add(L("移到应用中心首页", "Move to top level"), () => Move(item, _dock.Catalog, 0));
        var groups = new MenuItem { Header = L("移入文件夹", "Move to folder") };
        foreach (var group in source.Where(i => i.IsGroup && i != item))
        {
            var option = new MenuItem { Header = group.Name };
            option.Click += (_, _) => Move(item, group.Children!, group.Children!.Count);
            groups.Items.Add(option);
        }
        if (groups.HasItems) menu.Items.Add(groups);
        menu.Items.Add(new Separator());
        if (item.IsGroup)
            Add(L("解散文件夹", "Dissolve folder"), () => _dock.ChangeCatalog(() => DockTree.Dissolve(source, item)));
        else
            Add(L("仅从应用中心移除", "Remove from App Center only"), () => _dock.ChangeCatalog(() => source.Remove(item)));
        _menu = true;
        menu.PlacementTarget = tile;
        menu.Placement = PlacementMode.MousePoint;
        menu.Closed += (_, _) => _menu = false;
        menu.IsOpen = true;
    }

    private async Task ImportPrograms(Button button)
    {
        button.IsEnabled = false;
        try
        {
            var entries = await Task.Run(() =>
            {
                var scanned = ProgramShortcuts.Scan(new[] {
                    Environment.GetFolderPath(Environment.SpecialFolder.Programs),
                    Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms) });
                ProgramShortcuts.ClassifyAll(scanned, DockTree.Leaves(_dock.Catalog).Select(i => i.Path));
                return scanned;
            });
            if (!IsVisible) return;
            List<ScanEntry>? selected = null;
            Dialog(() =>
            {
                var preview = new ImportPreviewWindow(entries) { Owner = this };
                if (preview.ShowDialog() == true) selected = preview.Selected;
            });
            if (selected == null || selected.Count == 0) return;
            int count = _dock.ImportEntries(selected);
            int already = selected.Count - count;
            // 导入后直接进「开始菜单」组，避免用户停在顶层误以为没导入。
            var group = _dock.Catalog.FirstOrDefault(i => i.IsGroup && i.Name == L("开始菜单", "Start Menu"));
            if (group != null) { _trail.Clear(); _trail.Add(group); _page = 0; }
            Refresh();
            Dialog(() => MessageBox.Show(this,
                L($"新增 {count} 个入口" + (already > 0 ? $"；另有 {already} 项已在清单中，不重复导入" : "") + "。可用「撤销上次导入」回退。",
                  $"Added {count} entries" + (already > 0 ? $"; {already} already in catalog, not duplicated" : "") + ". Use Undo import to revert."),
                L("应用中心", "App Center")));
        }
        catch (Exception ex) { if (IsVisible) Dialog(() => DockWindow.Warn(ex.Message)); }
        finally { button.IsEnabled = true; }
    }
}

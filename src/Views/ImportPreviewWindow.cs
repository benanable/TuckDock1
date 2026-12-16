using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using WpfDock = System.Windows.Controls.DockPanel;
using TuckDock.Services;
using static TuckDock.Services.Strings;

namespace TuckDock.Views;

/// <summary>
/// 开始菜单导入预览。默认类别卡片视图（对齐 Windows 开始菜单类别思路）：
/// 每类一张 2x2 图标预览卡 + 名称 + 计数；点卡片进入该类列表勾选；搜索跨类直接进列表。
/// 确认后只导入勾选项。
/// </summary>
internal sealed class ImportPreviewWindow : Window
{
    private static readonly SemaphoreSlim IconSlots = new(3);
    private static readonly Brush Ink = new SolidColorBrush(Color.FromRgb(30, 48, 75));
    private static readonly Brush Blue = new SolidColorBrush(Color.FromRgb(30, 103, 210));
    private static readonly ScanCategory[] CardOrder =
    {
        ScanCategory.Recommended, ScanCategory.Maintenance, ScanCategory.Document,
        ScanCategory.Missing, ScanCategory.Duplicate, ScanCategory.Existing,
    };
    private readonly List<ScanEntry> _all;
    private readonly HashSet<string> _checked;
    private readonly StackPanel _list = new();
    private readonly WrapPanel _cards = new();
    private readonly TextBox _query = new() { Padding = new Thickness(6), Margin = new Thickness(0, 0, 8, 0) };
    private readonly ComboBox _filter = new() { Width = 130, Padding = new Thickness(5) };
    private readonly TextBlock _stats = new() { Foreground = Brushes.SlateGray, FontSize = 12, Margin = new Thickness(0, 6, 0, 6) };
    private readonly Button _import = new() { Padding = new Thickness(14, 6, 14, 6), IsDefault = true };
    private readonly Button _back = new() { Padding = new Thickness(10, 4, 10, 4), Margin = new Thickness(8, 0, 0, 0), Visibility = Visibility.Collapsed };
    private readonly ScrollViewer _scroll = new() { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Margin = new Thickness(14, 0, 14, 0) };
    private bool _cardView = true;
    private int _generation;

    internal List<ScanEntry> Selected { get; private set; } = new();

    internal ImportPreviewWindow(List<ScanEntry> entries)
    {
        _all = entries;
        _checked = new HashSet<string>(entries.Where(e => e.Category == ScanCategory.Recommended).Select(e => e.Path),
            StringComparer.OrdinalIgnoreCase);
        Title = L("导入开始菜单", "Import Start Menu");
        Width = 680;
        Height = 560;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        ShowInTaskbar = false;
        Background = Brushes.White;
        Foreground = Ink;
        FontFamily = new FontFamily("Segoe UI, Microsoft YaHei UI");
        FontSize = 13;
        _filter.ItemsSource = new[] { L("推荐应用", "Recommended"), L("全部项", "All items"), L("维护/卸载", "Maintenance"),
            L("文档/网页", "Documents"), L("目标失效", "Missing target"), L("已存在", "Already added"), L("重复入口", "Duplicates") };
        _filter.SelectedIndex = 0;
        _filter.SelectionChanged += (_, _) => { _cardView = false; Rebuild(); };
        _query.TextChanged += (_, _) => { if (_query.Text.Trim().Length > 0) _cardView = false; Rebuild(); };
        _back.Content = L("‹ 类别", "‹ Categories");
        _back.Click += (_, _) => { _cardView = true; Rebuild(); };
        var top = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(14, 12, 14, 0) };
        top.Children.Add(new TextBlock { Text = L("搜索", "Search"), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 6, 0) });
        _query.Width = 200;
        top.Children.Add(_query);
        top.Children.Add(_filter);
        top.Children.Add(_back);
        var selectAll = new Button { Content = L("全选推荐", "Select recommended"), Padding = new Thickness(10, 4, 10, 4), Margin = new Thickness(8, 0, 0, 0) };
        selectAll.Click += (_, _) => { foreach (var e in _all.Where(e => e.Category == ScanCategory.Recommended)) _checked.Add(e.Path); Rebuild(); };
        var selectNone = new Button { Content = L("清空", "Clear"), Padding = new Thickness(10, 4, 10, 4), Margin = new Thickness(6, 0, 0, 0) };
        selectNone.Click += (_, _) => { _checked.Clear(); Rebuild(); };
        top.Children.Add(selectAll);
        top.Children.Add(selectNone);
        var footer = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(14, 10, 14, 12) };
        _import.Content = L("导入", "Import");
        _import.Click += (_, _) => { Selected = _all.Where(e => _checked.Contains(e.Path)).ToList(); DialogResult = true; };
        var cancel = new Button { Content = L("取消", "Cancel"), IsCancel = true, Padding = new Thickness(14, 6, 14, 6), Margin = new Thickness(8, 0, 0, 0) };
        footer.Children.Add(_import);
        footer.Children.Add(cancel);
        var layout = new WpfDock();
        WpfDock.SetDock(top, Dock.Top);
        WpfDock.SetDock(_stats, Dock.Top);
        WpfDock.SetDock(footer, Dock.Bottom);
        layout.Children.Add(top);
        layout.Children.Add(_stats);
        layout.Children.Add(footer);
        layout.Children.Add(_scroll);
        Content = layout;
        Closed += (_, _) => _generation++;
        Rebuild();
    }

    private IEnumerable<ScanEntry> Visible()
    {
        string term = _query.Text.Trim();
        return _all.Where(e =>
            (term.Length == 0 || e.Name.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0) &&
            (term.Length > 0 || _filter.SelectedIndex switch
            {
                1 => true,
                2 => e.Category == ScanCategory.Maintenance,
                3 => e.Category == ScanCategory.Document,
                4 => e.Category == ScanCategory.Missing,
                5 => e.Category == ScanCategory.Existing,
                6 => e.Category == ScanCategory.Duplicate,
                _ => e.Category == ScanCategory.Recommended,
            }));
    }

    private void Rebuild()
    {
        _generation++;
        int generation = _generation;
        _back.Visibility = _cardView ? Visibility.Collapsed : Visibility.Visible;
        _filter.IsEnabled = !_cardView;
        if (_cardView)
        {
            _scroll.Content = _cards;
            _cards.Children.Clear();
            foreach (var category in CardOrder)
            {
                var members = _all.Where(e => e.Category == category).ToList();
                if (members.Count == 0) continue;
                _cards.Children.Add(Card(category, members, generation));
            }
            UpdateStats(_all.Count);
        }
        else
        {
            _scroll.Content = _list;
            var visible = Visible().Take(400).ToList();
            UpdateStats(visible.Count);
            _list.Children.Clear();
            foreach (var entry in visible)
            {
                var check = new CheckBox { IsChecked = _checked.Contains(entry.Path), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) };
                check.Click += (_, _) => { if (check.IsChecked == true) _checked.Add(entry.Path); else _checked.Remove(entry.Path); UpdateImport(); };
                var art = new Grid { Width = 26, Height = 26, Margin = new Thickness(0, 0, 8, 0) };
                var placeholder = DockWindow.Glyph("\uE8A5", 16);
                placeholder.Foreground = Brushes.SlateGray;
                placeholder.Effect = null;
                art.Children.Add(placeholder);
                var name = new TextBlock { Text = entry.Name, VerticalAlignment = VerticalAlignment.Center, Width = 200, TextTrimming = TextTrimming.CharacterEllipsis };
                var dir = new TextBlock { Text = (entry.Menu + (entry.RelDir.Length > 0 ? "\\" + entry.RelDir : "")), Foreground = Brushes.SlateGray, FontSize = 11, VerticalAlignment = VerticalAlignment.Center, Width = 150, TextTrimming = TextTrimming.CharacterEllipsis };
                var tag = new TextBlock { Text = CategoryName(entry.Category), Foreground = Blue, FontSize = 11, VerticalAlignment = VerticalAlignment.Center };
                var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 3, 0, 3) };
                row.Children.Add(check);
                row.Children.Add(art);
                row.Children.Add(name);
                row.Children.Add(dir);
                row.Children.Add(tag);
                _list.Children.Add(row);
                _ = LoadIcon(art, entry.Path, generation);
            }
        }
        UpdateImport();
    }

    private Button Card(ScanCategory category, List<ScanEntry> members, int generation)
    {
        var grid = new System.Windows.Controls.Primitives.UniformGrid { Rows = 2, Columns = 2, Width = 76, Height = 76 };
        foreach (var entry in members.Take(4))
        {
            var art = new Grid { Width = 34, Height = 34, Margin = new Thickness(2) };
            var placeholder = DockWindow.Glyph("\uE8A5", 18);
            placeholder.Foreground = Brushes.SlateGray;
            placeholder.Effect = null;
            art.Children.Add(placeholder);
            grid.Children.Add(art);
            _ = LoadIcon(art, entry.Path, generation);
        }
        int checkedCount = members.Count(e => _checked.Contains(e.Path));
        var label = new TextBlock { Text = CategoryName(category), FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 6, 0, 0), HorizontalAlignment = HorizontalAlignment.Center };
        var count = new TextBlock { Text = L($"{members.Count} 项 · 勾 {checkedCount}", $"{members.Count} items · {checkedCount} checked"), Foreground = Brushes.SlateGray, FontSize = 11, HorizontalAlignment = HorizontalAlignment.Center };
        var body = new StackPanel { Children = { grid, label, count } };
        var card = new Button { Content = body, Width = 140, Margin = new Thickness(0, 0, 10, 10), Padding = new Thickness(8),
            Background = new SolidColorBrush(Color.FromRgb(246, 249, 253)), BorderBrush = new SolidColorBrush(Color.FromRgb(214, 226, 242)),
            BorderThickness = new Thickness(1), Cursor = System.Windows.Input.Cursors.Hand };
        card.Click += (_, _) => {
            _cardView = false;
            _filter.SelectedIndex = category switch
            {
                ScanCategory.Recommended => 0,
                ScanCategory.Maintenance => 2,
                ScanCategory.Document => 3,
                ScanCategory.Missing => 4,
                ScanCategory.Duplicate => 6,
                _ => 5,
            };
            Rebuild();
        };
        return card;
    }

    private void UpdateStats(int showing)
    {
        _stats.Text = L($"共扫描 {_all.Count} 项，推荐 {_all.Count(e => e.Category == ScanCategory.Recommended)} 项，" +
            $"重复 {_all.Count(e => e.Category == ScanCategory.Duplicate)} 项，已存在 {_all.Count(e => e.Category == ScanCategory.Existing)} 项；当前显示 {showing} 项，勾选 {_checked.Count} 项。",
            $"Scanned {_all.Count}, recommended {_all.Count(e => e.Category == ScanCategory.Recommended)}, duplicates {_all.Count(e => e.Category == ScanCategory.Duplicate)}, already added {_all.Count(e => e.Category == ScanCategory.Existing)}; showing {showing}, checked {_checked.Count}.");
    }

    private void UpdateImport()
    {
        _import.Content = L($"导入 ({_checked.Count})", $"Import ({_checked.Count})");
        _import.IsEnabled = _checked.Count > 0;
    }

    private static string CategoryName(ScanCategory category) => category switch
    {
        ScanCategory.Recommended => L("推荐应用", "Recommended"),
        ScanCategory.Maintenance => L("维护/卸载", "Maintenance"),
        ScanCategory.Document => L("文档/网页", "Documents"),
        ScanCategory.Missing => L("目标失效", "Missing"),
        ScanCategory.Duplicate => L("重复入口", "Duplicates"),
        _ => L("已存在", "Already added"),
    };

    private async Task LoadIcon(Grid art, string path, int generation)
    {
        await IconSlots.WaitAsync();
        try
        {
            var icon = await Task.Run(() => IconService.GetIcon(ShortcutExport.Resolve(path)));
            if (Dispatcher.HasShutdownStarted || generation != _generation) return;
            await Dispatcher.InvokeAsync(() =>
            {
                if (generation != _generation || icon?.IsFrozen != true) return;
                art.Children.Clear();
                art.Children.Add(new Image { Source = icon, Stretch = Stretch.Uniform });
            });
        }
        catch (Exception ex) { LogService.Warn("导入预览图标读取失败：" + ex.Message); }
        finally { IconSlots.Release(); }
    }
}

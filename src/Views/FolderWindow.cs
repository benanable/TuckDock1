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

internal sealed class FolderWindow : Window
{
    private readonly DockWindow _dock;
    private readonly DockItem _group;
    private readonly WrapPanel _grid = new() { Background = Brushes.Transparent, MinHeight = 80 };

    internal FolderWindow(DockWindow dock, DockItem group)
    {
        _dock = dock;
        _group = group;
        Owner = dock;
        Topmost = true;
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = false;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        Width = 374;
        SizeToContent = SizeToContent.Height;
        var title = new TextBlock { Text = group.Name, FontSize = 17, FontWeight = FontWeights.SemiBold,
            Margin = new Thickness(10, 6, 10, 14), TextTrimming = TextTrimming.CharacterEllipsis };
        var panel = new StackPanel();
        panel.Children.Add(title);
        panel.Children.Add(new ScrollViewer { Content = _grid, MaxHeight = 330, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
        Content = new Border { Background = new SolidColorBrush(Color.FromArgb(246, 239, 244, 252)),
            Padding = new Thickness(14), CornerRadius = new CornerRadius(22), Child = panel };
        dock.AcceptDrops(_grid, group.Children!);
        Refresh();
        SizeChanged += (_, _) => {
            Left = (SystemParameters.PrimaryScreenWidth - Width) / 2;
            Top = Math.Max(0, dock.Top - ActualHeight - 10);
        };
        KeyDown += (_, e) => { if (e.Key == Key.Escape) Close(); };
        Deactivated += (_, _) => { if (IsVisible && !_dock.Editing) Close(); };
    }

    internal void Refresh()
    {
        _grid.Children.Clear();
        foreach (var child in _group.Children!)
        {
            var tile = _dock.Tile(child, _group.Children);
            tile.Width = tile.Height = 52;
            var column = new StackPanel { Width = 81, Height = 86 };
            column.Children.Add(tile);
            column.Children.Add(new TextBlock { Text = child.Name, TextAlignment = TextAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(4) });
            _grid.Children.Add(column);
        }
        if (_grid.Children.Count == 0) _grid.Children.Add(new TextBlock { Text = L("拖到这里添加应用", "Drop apps here"), Margin = new Thickness(10) });
    }
}

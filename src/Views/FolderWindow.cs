using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using TuckDock.Models;
using TuckDock.Services;

namespace TuckDock.Views;

/// <summary>
/// 手机式文件夹的展开网格（c7）。
///
/// 点击 Dock 上的组图标后弹出，用网格显示组条目；
/// 点条目打开，右键可「移出到 Dock」（等价于拖出）；
/// 组内还可以再套组（至少支持两层）。
/// 点击窗口外或按 Esc 自动关闭。
/// </summary>
public class FolderWindow : Window
{
    private readonly List<DockItem> _children;
    private readonly Action _onChanged;
    private readonly WrapPanel _panel;

    public FolderWindow(string title, List<DockItem> children, Action onChanged)
    {
        _children = children;
        _onChanged = onChanged;

        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        Topmost = true;
        ShowInTaskbar = false;
        ResizeMode = ResizeMode.NoResize;
        SizeToContent = SizeToContent.WidthAndHeight;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;

        var root = new StackPanel();

        root.Children.Add(new TextBlock
        {
            Text = title,
            FontSize = 16,
            FontWeight = FontWeights.SemiBold,
            Foreground = Brushes.White,
            Margin = new Thickness(4, 0, 4, 12),
        });

        _panel = new WrapPanel { MaxWidth = 380 };
        root.Children.Add(_panel);

        Content = new Border
        {
            CornerRadius = new CornerRadius(22),
            Background = new SolidColorBrush(Color.FromArgb(245, 18, 22, 30)),
            BorderBrush = new SolidColorBrush(Color.FromArgb(70, 255, 255, 255)),
            BorderThickness = new Thickness(1),
            Padding = new Thickness(18),
            Effect = new DropShadowEffect
            {
                BlurRadius = 40,
                ShadowDepth = 0,
                Opacity = 0.6,
                Color = Colors.Black,
            },
            Child = root,
        };

        Render();

        Deactivated += (_, _) => Close();
        KeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape)
            {
                Close();
            }
        };
    }

    private void Render()
    {
        _panel.Children.Clear();

        foreach (DockItem item in _children)
        {
            _panel.Children.Add(CreateTile(item));
        }
    }

    private FrameworkElement CreateTile(DockItem item)
    {
        var content = new Grid { Width = 62, Height = 62 };

        ImageSource? icon = item.IsGroup
            ? (item.Children!.Count > 0 ? IconService.GetIcon(item.Children[0].Path) : null)
            : IconService.GetIcon(item.Path);

        if (icon is not null)
        {
            content.Children.Add(new Image { Source = icon, Margin = new Thickness(9), Stretch = Stretch.Uniform });
        }
        else
        {
            content.Children.Add(new TextBlock
            {
                Text = item.IsGroup ? "📁" : (item.Icon ?? (item.IsFolder ? "📁" : "📄")),
                FontSize = 28,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
            });
        }

        var tile = new Border
        {
            Width = 74,
            Height = 88,
            CornerRadius = new CornerRadius(16),
            Background = new SolidColorBrush(Color.FromArgb(28, 255, 255, 255)),
            Margin = new Thickness(5),
            Cursor = Cursors.Hand,
            ToolTip = item.IsMissing ? $"{item.Name}（目标不可用）" : item.Name,
            Tag = item,
            Opacity = item.IsMissing ? 0.35 : 1.0,
            Child = new StackPanel
            {
                Children =
                {
                    new Viewbox { Child = content, Stretch = Stretch.Uniform, Margin = new Thickness(0, 4, 0, 2) },
                    new TextBlock
                    {
                        Text = item.Name,
                        FontSize = 11,
                        Foreground = new SolidColorBrush(Color.FromArgb(220, 235, 240, 248)),
                        HorizontalAlignment = HorizontalAlignment.Center,
                        TextTrimming = TextTrimming.CharacterEllipsis,
                        MaxWidth = 68,
                    },
                },
            },
        };

        tile.MouseLeftButtonUp += (_, e) =>
        {
            e.Handled = true;

            if (item.IsGroup)
            {
                // 嵌套组：再开一层网格。
                new FolderWindow(item.Name, item.Children!, _onChanged) { Owner = null }.Show();
                return;
            }

            ItemLauncher.Open(item);
            Close();
        };

        tile.MouseRightButtonUp += (_, e) =>
        {
            e.Handled = true;

            MessageBoxResult choice = MessageBox.Show(
                this,
                string.Format(Strings.T("folder.moveout.confirm"), item.Name),
                "TuckDock",
                MessageBoxButton.OKCancel,
                MessageBoxImage.Question,
                MessageBoxResult.Cancel);

            if (choice != MessageBoxResult.OK)
            {
                return;
            }

            _children.Remove(item);
            _onChanged();
            Render();
            LogService.Info($"已把「{item.Name}」移出组");
        };

        return tile;
    }
}

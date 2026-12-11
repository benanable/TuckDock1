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
using TuckDock.Models;
using TuckDock.Services;

namespace TuckDock.Views
{
    public class DockWindow : Window
    {
        private readonly StackPanel _panel;
        private readonly DockConfigService _config;
        private readonly List<DockItem> _items;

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

            Border border = new Border();
            border.CornerRadius = new CornerRadius(26);
            border.Background = new SolidColorBrush(Color.FromArgb(235, 14, 18, 26));
            border.BorderBrush = new SolidColorBrush(Color.FromArgb(40, 255, 255, 255));
            border.BorderThickness = new Thickness(1);
            border.Effect = new DropShadowEffect
            {
                BlurRadius = 40,
                ShadowDepth = 0,
                Opacity = 0.6,
                Color = Colors.Black
            };

            _panel = new StackPanel();
            _panel.Orientation = Orientation.Horizontal;
            _panel.Margin = new Thickness(16, 12, 16, 12);
            border.Child = _panel;
            Content = border;

            Loaded += OnLoaded;
            Drop += OnDrop;
            DragEnter += OnDragEnter;
        }

        private void OnLoaded(object sender, RoutedEventArgs e)
        {
            UpdateLayout();
            Rect wa = SystemParameters.WorkArea;
            Left = wa.Left + (wa.Width - ActualWidth) / 2;
            Top = wa.Bottom - ActualHeight - 12;
            Render();
        }

        private void Render()
        {
            _panel.Children.Clear();
            foreach (DockItem item in _items)
            {
                _panel.Children.Add(CreateTile(item));
            }
        }

        private FrameworkElement CreateTile(DockItem item)
        {
            Border tile = new Border();
            tile.Width = 58;
            tile.Height = 58;
            tile.CornerRadius = new CornerRadius(14);
            tile.Background = new SolidColorBrush(Color.FromArgb(26, 255, 255, 255));
            tile.Margin = new Thickness(5, 0, 5, 0);
            tile.Cursor = Cursors.Hand;
            tile.ToolTip = item.Name;
            tile.Tag = item;

            ImageSource icon = IconService.GetIcon(item.Path);
            if (icon != null)
            {
                Image img = new Image();
                img.Source = icon;
                img.Width = 32;
                img.Height = 32;
                img.Stretch = Stretch.Uniform;
                img.HorizontalAlignment = HorizontalAlignment.Center;
                img.VerticalAlignment = VerticalAlignment.Center;
                tile.Child = img;
            }
            else
            {
                TextBlock tb = new TextBlock();
                tb.Text = string.IsNullOrEmpty(item.Icon) ? "\uD83D\uDCC4" : item.Icon;
                tb.FontSize = 26;
                tb.HorizontalAlignment = HorizontalAlignment.Center;
                tb.VerticalAlignment = VerticalAlignment.Center;
                tile.Child = tb;
            }

            tile.MouseLeftButtonUp += OnTileClick;
            tile.MouseRightButtonUp += OnTileRightClick;
            tile.MouseEnter += OnTileEnter;
            tile.MouseLeave += OnTileLeave;
            return tile;
        }

        private void OnTileClick(object sender, MouseButtonEventArgs e)
        {
            FrameworkElement tile = (FrameworkElement)sender;
            DockItem item = (DockItem)tile.Tag;
            OpenItem(item);
            e.Handled = true;
        }

        private void OnTileRightClick(object sender, MouseButtonEventArgs e)
        {
            FrameworkElement tile = (FrameworkElement)sender;
            DockItem item = (DockItem)tile.Tag;
            _items.Remove(item);
            _config.Save(_items);
            Render();
            e.Handled = true;
        }

        private void OnTileEnter(object sender, MouseEventArgs e)
        {
            AnimateScale((FrameworkElement)sender, 1.18);
        }

        private void OnTileLeave(object sender, MouseEventArgs e)
        {
            AnimateScale((FrameworkElement)sender, 1.0);
        }

        private void AnimateScale(FrameworkElement element, double target)
        {
            ScaleTransform transform = element.RenderTransform as ScaleTransform;
            if (transform == null)
            {
                transform = new ScaleTransform(1, 1);
                element.RenderTransform = transform;
                element.RenderTransformOrigin = new Point(0.5, 1.0);
            }
            DoubleAnimation anim = new DoubleAnimation(target, TimeSpan.FromMilliseconds(160));
            anim.EasingFunction = new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.35 };
            transform.BeginAnimation(ScaleTransform.ScaleXProperty, anim);
            transform.BeginAnimation(ScaleTransform.ScaleYProperty, anim);
        }

        private void OpenItem(DockItem item)
        {
            try
            {
                if (item.IsFolder)
                {
                    Process.Start("explorer.exe", "\"" + item.Path + "\"");
                }
                else if (!string.IsNullOrEmpty(item.Path))
                {
                    Process.Start(item.Path);
                }
            }
            catch
            {
                // 打开失败静默忽略（后续版本加提示）。
            }
        }

        private void OnDragEnter(object sender, DragEventArgs e)
        {
            if (e.Data.GetDataPresent(DataFormats.FileDrop))
            {
                e.Effects = DragDropEffects.Copy;
            }
            else
            {
                e.Effects = DragDropEffects.None;
            }
            e.Handled = true;
        }

        private void OnDrop(object sender, DragEventArgs e)
        {
            string[] files = e.Data.GetData(DataFormats.FileDrop) as string[];
            if (files == null) return;
            foreach (string path in files)
            {
                DockItem item = new DockItem();
                item.Path = path;
                item.Name = Path.GetFileNameWithoutExtension(path);
                if (string.IsNullOrEmpty(item.Name))
                {
                    item.Name = Path.GetFileName(path);
                }
                item.Icon = Directory.Exists(path) ? "\uD83D\uDCC1" : "\uD83D\uDCC4";
                _items.Add(item);
            }
            _config.Save(_items);
            Render();
        }
    }
}

using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using TuckDock.Models;
using TuckDock.Services;
using static TuckDock.Services.Strings;
using Forms = System.Windows.Forms;

namespace TuckDock.Views;

public sealed partial class SettingsWindow
{
    private sealed class PickerOwner(Window window) : Forms.IWin32Window
    {
        public IntPtr Handle => new System.Windows.Interop.WindowInteropHelper(window).Handle;
    }

    internal static string? SelectDirectory(Window owner)
    {
        using var picker = new Forms.FolderBrowserDialog { Description = L("选择文件夹", "Select a folder"), ShowNewFolderButton = false };
        return picker.ShowDialog(new PickerOwner(owner)) == Forms.DialogResult.OK ? picker.SelectedPath : null;
    }

    private void ApplicationPage()
    {
        Button Command(string label, Action action, bool subtle = false)
        {
            var button = new Button {
                Content = label, Cursor = Cursors.Hand, Padding = new Thickness(10, 5, 10, 5),
                Margin = new Thickness(0, 3, 6, 3), BorderThickness = new Thickness(0),
                Background = subtle ? Brushes.WhiteSmoke : Brushes.AliceBlue, Foreground = subtle ? _ink : _blue
            };
            button.Click += (_, _) => {
                var scroll = (ScrollViewer)((Grid)Content).Children[1];
                double position = scroll.VerticalOffset;
                action();
                Build(4);
                scroll.ScrollToVerticalOffset(position);
            };
            return button;
        }

        void Section(string title) => _page.Children.Add(new TextBlock { Text = title, FontWeight = FontWeights.SemiBold,
            FontSize = 16, Margin = new Thickness(0, 16, 0, 6) });

        void Row(DockItem item, bool history)
        {
            bool pinned = !history && _dock.FindPin(item.Path) != null;
            var action = history ? Command(L("恢复", "Restore"), () => _dock.RestorePin(this, item)) :
                Command(pinned ? L("取消固定", "Unpin") : L("＋ 固定", "+ Pin"), () => _dock.TogglePin(item), pinned);
            var row = new Grid { Name = history ? "RecentRow" : "SystemRow" };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(36) });
            row.ColumnDefinitions.Add(new ColumnDefinition());
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            Grid.SetColumn(action, 2);
            row.Children.Add(action);
            var icon = DockWindow.Artwork(item);
            if (icon is TextBlock glyph) { glyph.Foreground = _blue; glyph.Effect = null; }
            row.Children.Add(new Viewbox { Width = 26, Height = 26, Child = icon });
            var label = new TextBlock {
                Text = item.Name + (item.IsGroup ? $"  ({item.Children!.Count})" : ""),
                TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(6, 0, 6, 0), ToolTip = item.IsGroup ? item.Name : item.Path
            };
            System.Windows.Automation.AutomationProperties.SetName(action, $"{action.Content} {item.Name}");
            Grid.SetColumn(label, 1);
            row.Children.Add(label);
            _page.Children.Add(row);
        }

        _page.Children.Add(new WrapPanel { Children = {
            Command(L("添加应用或快捷方式", "Add apps or shortcuts"), () => _dock.AddFiles(this)),
            Command(L("添加文件夹", "Add folder"), () => { if (SelectDirectory(this) is { } path) _dock.AddDirectory(path); }),
            Command(L("新建分组", "New group"), _dock.NewGroup)
        } });
        var apps = _dock.PinnedApps.ToArray();
        if (apps.Length > 0)
        {
            Section(L("应用启动方式", "Launch behavior"));
            var target = new ComboBox { ItemsSource = apps, DisplayMemberPath = "Name", Width = 192, Padding = new Thickness(5) };
            var mode = new ComboBox { Name = "LaunchMode", Width = 192, Padding = new Thickness(5),
                ItemsSource = new[] { L("智能唤起", "Smart"), L("优先复用已有实例", "Reuse existing"), L("始终请求启动", "Always launch") } };
            string key = "";
            target.SelectionChanged += (_, _) => {
                if (target.SelectedItem is not DockItem item) return;
                key = _dock.AppPath(item);
                target.ToolTip = item.Path;
                mode.SelectedIndex = (int)_prefs.ModeFor(key);
                mode.IsEnabled = key.EndsWith(".exe", StringComparison.OrdinalIgnoreCase);
            };
            mode.SelectionChanged += (_, _) => {
                if (mode.SelectedIndex < 0 || (int)_prefs.ModeFor(key) == mode.SelectedIndex) return;
                _prefs.SetLaunchMode(key, (LaunchMode)mode.SelectedIndex);
                _dock.SavePreferences(L("应用启动方式", "Launch behavior"));
            };
            target.SelectedIndex = 0;
            Field(L("已固定应用", "Pinned app"), target);
            Field(L("点击时", "On click"), mode);
            Hint(L("托盘应用建议选“优先复用已有实例”。带参数的快捷方式保留原启动方式。",
                "Choose Reuse for tray apps. Shortcuts with arguments keep their own launch behavior."));
        }
        Section(L("最近取消固定", "Recently unpinned"));
        if (_dock.Recent.Count == 0)
            Hint(L("最近取消固定的 30 项会保存在本机，可整组恢复。", "The last 30 items stay on this device, including groups."));
        else
        {
            foreach (var item in _dock.Recent) Row(item, true);
            var clear = Command(L("清空记录", "Clear history"), () => {
                if (MessageBox.Show(this, L("清空取消固定记录？保留所有实际文件。", "Clear unpin history? All files are kept."),
                    "TuckDock", MessageBoxButton.OKCancel, MessageBoxImage.Question, MessageBoxResult.Cancel) == MessageBoxResult.OK)
                    _dock.ClearRecent();
            }, true);
            clear.HorizontalAlignment = HorizontalAlignment.Left;
            _page.Children.Add(clear);
        }
        Section(L("系统应用和文件夹", "System apps and folders"));
        foreach (var item in SystemPins.List()) Row(item, false);
    }
}

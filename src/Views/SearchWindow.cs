using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Threading;
using System.Threading.Tasks;
using TuckDock.Services;

namespace TuckDock.Views;

/// <summary>
/// 桌面 Office 文件搜索窗口（c8）。
/// 输入即过滤（桌面范围、含子目录的 .docx/.xlsx/.pptx），双击或回车打开。
/// </summary>
public class SearchWindow : Window
{
    private readonly TextBox _input;
    private readonly ListBox _results;
    private readonly TextBlock _status;
    private List<string> _files = new();
    private bool _truncated;
    private CancellationTokenSource _cts = new();

    internal System.Action<Models.DockItem> OpenResult { get; set; } = ItemLauncher.Open;

    public SearchWindow()
    {
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        Topmost = true;
        ShowInTaskbar = false;
        Width = 560;
        ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;

        var root = new StackPanel();

        root.Children.Add(new TextBlock
        {
            Text = Strings.L("搜索桌面 Office 文件", "Search desktop Office files"),
            FontSize = 15,
            FontWeight = FontWeights.SemiBold,
            Foreground = Brushes.White,
            Margin = new Thickness(4, 0, 4, 8),
        });

        _input = new TextBox
        {
            FontSize = 14,
            Padding = new Thickness(10, 8, 10, 8),
            Background = new SolidColorBrush(Color.FromArgb(255, 30, 35, 45)),
            Foreground = Brushes.White,
            BorderBrush = new SolidColorBrush(Color.FromArgb(80, 255, 255, 255)),
            CaretBrush = Brushes.White,
        };
        _input.TextChanged += (_, _) => Refresh();
        root.Children.Add(_input);

        _results = new ListBox
        {
            Height = 320,
            Margin = new Thickness(0, 10, 0, 0),
            Background = Brushes.Transparent,
            Foreground = new SolidColorBrush(Color.FromArgb(235, 235, 240, 248)),
            BorderThickness = new Thickness(0),
            FontSize = 13,
        };
        _results.MouseDoubleClick += (_, _) => OpenSelected();
        root.Children.Add(_results);

        _status = new TextBlock
        {
            Foreground = new SolidColorBrush(Color.FromArgb(180, 200, 210, 225)),
            FontSize = 12,
            Margin = new Thickness(4, 8, 4, 0),
        };
        root.Children.Add(_status);

        Content = new Border
        {
            CornerRadius = new CornerRadius(20),
            Background = new SolidColorBrush(Color.FromArgb(246, 18, 22, 30)),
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

        KeyDown += OnKeyDown;
        Deactivated += (_, _) => Close();

        Loaded += (_, _) =>
        {
            _input.Focus();
            Refresh();
        };

        // 后台预扫，不阻塞界面；关闭时取消。
        Closed += (_, _) => _cts.Cancel();
        _ = LoadFilesAsync();
    }

    private async Task LoadFilesAsync()
    {
        try
        {
            var scan = await Task.Run(() => DesktopSearchService.Scan(DesktopSearchService.DesktopDirectory, 500, 6, _cts.Token));
            if (_cts.IsCancellationRequested) return;
            _files = scan.Files;
            _truncated = scan.Truncated;
            Refresh();
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { LogService.Warn("桌面搜索后台扫描失败：" + ex.Message); }
    }

    private void Refresh()
    {
        _results.Items.Clear();

        string keyword = _input.Text;
        int shown = 0;

        foreach (string file in _files)
        {
            if (!DesktopSearchService.Matches(file, keyword))
            {
                continue;
            }

            _results.Items.Add(System.IO.Path.GetFileName(file) + "   —   " + file);
            shown++;
        }

        _status.Text = shown == 0
            ? Strings.T("search.empty")
            : Strings.L($"共 {shown} 个结果，双击打开", $"{shown} results, double-click to open") +
              (_truncated ? Strings.L("（已达扫描上限，结果可能不全）", "(scan cap reached; results may be partial)") : "");
    }

    private void OpenSelected()
    {
        if (_results.SelectedIndex < 0)
        {
            return;
        }

        int index = _results.SelectedIndex;
        string keyword = _input.Text;
        var matched = new List<string>();
        foreach (string file in _files)
        {
            if (DesktopSearchService.Matches(file, keyword))
            {
                matched.Add(file);
            }
        }

        if (index >= matched.Count)
        {
            return;
        }

        string target = matched[index];
        LogService.Info("搜索窗口打开：" + target);
        OpenResult(new Models.DockItem { Name = System.IO.Path.GetFileName(target), Path = target });
        Close();
    }

    private void OnKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            Close();
        }
        else if (e.Key == Key.Enter)
        {
            e.Handled = true;
            if (!e.IsRepeat) OpenSelected();
        }
    }
}

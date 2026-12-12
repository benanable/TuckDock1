using System;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using TuckDock.Services;

namespace TuckDock.Views;

/// <summary>
/// 设置窗口（c9）：通用 / 外观 / 行为 / 关于 四页。
/// 「开机自启」默认关闭，只有用户在这里勾选才会写注册表。
/// 语言切换立即写入设置并作用于设置窗口与托盘菜单。
/// </summary>
public class SettingsWindow : Window
{
    private readonly AppSettings _settings;
    private readonly DockWindow _dock;
    private readonly Action _onChanged;

    public SettingsWindow(AppSettings settings, DockWindow dock, Action onChanged)
    {
        _settings = settings;
        _dock = dock;
        _onChanged = onChanged;

        Title = Strings.T("settings.title");
        Width = 460;
        Height = 420;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        ResizeMode = ResizeMode.NoResize;
        Background = new SolidColorBrush(Color.FromRgb(24, 27, 34));

        // 注意：本命名空间里有自定义 DockPanel（Dock 图标布局），
        // 这里要的是 WPF 的布局容器，必须写全名。
        var root = new System.Windows.Controls.DockPanel { Margin = new Thickness(14) };

        var tabs = new TabControl
        {
            Background = new SolidColorBrush(Color.FromRgb(30, 34, 43)),
            Foreground = Brushes.White,
            BorderBrush = new SolidColorBrush(Color.FromArgb(70, 255, 255, 255)),
        };

        tabs.Items.Add(BuildGeneralTab());
        tabs.Items.Add(BuildAppearanceTab());
        tabs.Items.Add(BuildBehaviorTab());
        tabs.Items.Add(BuildAboutTab());

        var closeButton = new Button
        {
            Content = Strings.T("settings.close"),
            Width = 90,
            Height = 30,
            Margin = new Thickness(0, 12, 0, 0),
            HorizontalAlignment = HorizontalAlignment.Right,
        };
        closeButton.Click += (_, _) => Close();

        System.Windows.Controls.DockPanel.SetDock(closeButton, Dock.Bottom);
        root.Children.Add(closeButton);
        root.Children.Add(tabs);
        Content = root;
    }

    private TabItem BuildGeneralTab()
    {
        var panel = new StackPanel { Margin = new Thickness(16) };

        var autoStart = new CheckBox
        {
            Content = Strings.T("settings.autostart"),
            Foreground = Brushes.White,
            IsChecked = _settings.AutoStart,
            Margin = new Thickness(0, 0, 0, 6),
        };
        autoStart.Checked += (_, _) => SetAutoStart(true);
        autoStart.Unchecked += (_, _) => SetAutoStart(false);
        panel.Children.Add(autoStart);

        panel.Children.Add(new TextBlock
        {
            Text = Strings.T("settings.autostart.hint"),
            Foreground = new SolidColorBrush(Color.FromArgb(170, 200, 210, 225)),
            FontSize = 12,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 0, 0, 16),
        });

        panel.Children.Add(new TextBlock
        {
            Text = Strings.T("settings.language"),
            Foreground = Brushes.White,
            Margin = new Thickness(0, 0, 0, 6),
        });

        var language = new ComboBox { Width = 200, HorizontalAlignment = HorizontalAlignment.Left };
        language.Items.Add("zh-CN");
        language.Items.Add("en-US");
        language.SelectedItem = _settings.Language == "en-US" ? "en-US" : "zh-CN";
        language.SelectionChanged += (_, _) =>
        {
            string selected = language.SelectedItem as string ?? "zh-CN";
            if (selected == _settings.Language)
            {
                return;
            }

            _settings.Language = selected;
            Strings.Language = selected;
            _settings.Save();
            _onChanged();
            MessageBox.Show(
                this,
                selected == "en-US" ? "Language will apply after reopening the window." : "语言将在重新打开窗口后生效。",
                "TuckDock");
        };
        panel.Children.Add(language);

        return new TabItem { Header = Strings.T("settings.general"), Content = panel };
    }

    private TabItem BuildAppearanceTab()
    {
        var panel = new StackPanel { Margin = new Thickness(16) };

        var autoHide = new CheckBox
        {
            Content = Strings.T("settings.autohide"),
            Foreground = Brushes.White,
            IsChecked = _settings.AutoHide,
        };
        autoHide.Checked += (_, _) => SetAutoHide(true);
        autoHide.Unchecked += (_, _) => SetAutoHide(false);
        panel.Children.Add(autoHide);

        return new TabItem { Header = Strings.T("settings.appearance"), Content = panel };
    }

    private TabItem BuildBehaviorTab()
    {
        var panel = new StackPanel { Margin = new Thickness(16) };

        var openLogs = new Button
        {
            Content = Strings.T("settings.openlogs"),
            Width = 160,
            Height = 30,
            HorizontalAlignment = HorizontalAlignment.Left,
        };
        openLogs.Click += (_, _) =>
        {
            try
            {
                string? logPath = LogService.FilePath;
                string folder = logPath is null
                    ? Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "data", "logs")
                    : Path.GetDirectoryName(logPath)!;

                Directory.CreateDirectory(folder);
                Process.Start(new ProcessStartInfo("explorer.exe", "\"" + folder + "\""));
            }
            catch (Exception ex)
            {
                LogService.Warn("打开日志文件夹失败：" + ex.Message);
            }
        };
        panel.Children.Add(openLogs);

        return new TabItem { Header = Strings.T("settings.behavior"), Content = panel };
    }

    private TabItem BuildAboutTab()
    {
        var panel = new StackPanel { Margin = new Thickness(16) };

        string version = GetType().Assembly.GetName().Version?.ToString(3) ?? "0.1.0";

        panel.Children.Add(new TextBlock
        {
            Text = "TuckDock",
            Foreground = Brushes.White,
            FontSize = 18,
            FontWeight = FontWeights.SemiBold,
            Margin = new Thickness(0, 0, 0, 8),
        });
        panel.Children.Add(new TextBlock
        {
            Text = Strings.T("settings.version") + "：" + version,
            Foreground = new SolidColorBrush(Color.FromArgb(210, 220, 228, 240)),
            Margin = new Thickness(0, 0, 0, 4),
        });
        panel.Children.Add(new TextBlock
        {
            Text = Strings.T("settings.repo") + "：https://github.com/theGu218/TuckDock",
            Foreground = new SolidColorBrush(Color.FromArgb(210, 220, 228, 240)),
            Margin = new Thickness(0, 0, 0, 4),
        });
        panel.Children.Add(new TextBlock
        {
            Text = Strings.T("settings.license") + "：MIT",
            Foreground = new SolidColorBrush(Color.FromArgb(210, 220, 228, 240)),
        });

        return new TabItem { Header = Strings.T("settings.about"), Content = panel };
    }

    private void SetAutoStart(bool enabled)
    {
        if (!AutoStartService.SetEnabled(enabled))
        {
            MessageBox.Show(this, "修改开机自启失败，详见日志。", "TuckDock");
            return;
        }

        _settings.AutoStart = enabled;
        _settings.Save();
        _onChanged();
    }

    private void SetAutoHide(bool enabled)
    {
        _settings.AutoHide = enabled;
        _settings.Save();
        _dock.AutoHide.Enabled = enabled;
        if (!enabled)
        {
            _dock.AutoHide.Expand();
        }
        _onChanged();
    }
}

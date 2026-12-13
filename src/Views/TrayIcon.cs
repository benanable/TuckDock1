using System;
using System.Drawing.Drawing2D;
using System.Windows;
using TuckDock.Services;
using Drawing = System.Drawing;
using WinForms = System.Windows.Forms;

namespace TuckDock.Views;

/// <summary>
/// 系统托盘图标与右键菜单（c4）。
///
/// 菜单：显示/隐藏 Dock、隐藏/显示桌面图标、退出。
/// Dock 窗口本身没有标题栏和关闭按钮，因此这里是唯一的退出入口；
/// 退出时必须先恢复桌面图标，再由 <see cref="Application.Shutdown"/> 结束进程。
/// </summary>
public class TrayIcon : IDisposable
{
    private readonly WinForms.NotifyIcon _notifyIcon;
    private readonly DockWindow _dock;
    private readonly IconVisibilityController _icons;
    private readonly Action _onSettingsChanged;
    private bool _disposed;

    public TrayIcon(DockWindow dock, IconVisibilityController icons, Action onSettingsChanged)
    {
        _dock = dock;
        _icons = icons;
        _onSettingsChanged = onSettingsChanged;

        _notifyIcon = new WinForms.NotifyIcon
        {
            Icon = CreateIcon(),
            Text = "TuckDock", // 托盘提示文字上限 63 字符
            Visible = true,
        };

        RebuildMenu();
        _notifyIcon.DoubleClick += OnToggleDock;

        // 同时打到 stderr：受限环境下日志目录不可写时，验证脚本仍能确认托盘创建成功。
        Console.Error.WriteLine("tray: created, item count=" + (_notifyIcon.ContextMenuStrip?.Items.Count ?? 0));
        LogService.Info("托盘图标已创建");
    }

    /// <summary>语言切换后重建菜单，让文案立即生效。</summary>
    public void RebuildMenu()
    {
        var old = _notifyIcon.ContextMenuStrip;

        var menu = new WinForms.ContextMenuStrip();
        menu.Items.Add(Strings.T("tray.showHide"), null, OnToggleDock);

        var autoHideItem = new WinForms.ToolStripMenuItem(Strings.T("tray.autohide"))
        {
            Checked = _dock.AutoHide.Enabled,
            CheckOnClick = true,
        };
        autoHideItem.CheckedChanged += (_, _) =>
        {
            _dock.AutoHide.Enabled = autoHideItem.Checked;
            if (!autoHideItem.Checked)
            {
                _dock.AutoHide.Expand();
            }
            LogService.Info("托盘：自动隐藏 " + (autoHideItem.Checked ? "开启" : "关闭"));
        };
        menu.Items.Add(autoHideItem);

        menu.Items.Add(Strings.T("tray.icons"), null, OnToggleIcons);
        menu.Items.Add(Strings.T("tray.taskbar"), null, (_, _) => _dock.ToggleTaskbar());
        menu.Items.Add(new WinForms.ToolStripSeparator());

        menu.Items.Add(Strings.T("tray.settings"), null, (_, _) =>
        {
            if (_dock.Settings is null)
            {
                return;
            }

            new SettingsWindow(_dock.Settings, _dock, _onSettingsChanged).ShowDialog();
        });

        menu.Items.Add(new WinForms.ToolStripSeparator());
        menu.Items.Add(Strings.T("tray.exit"), null, OnExit);

        _notifyIcon.ContextMenuStrip = menu;
        old?.Dispose();
    }

    private void OnToggleDock(object? sender, EventArgs e)
    {
        if (_dock.IsVisible)
        {
            _dock.Hide();
            LogService.Info("托盘：已隐藏 Dock");
        }
        else
        {
            _dock.Show();
            LogService.Info("托盘：已显示 Dock");
        }
    }

    private void OnToggleIcons(object? sender, EventArgs e)
    {
        bool target = !_icons.DesiredVisible;

        if (_icons.SetVisible(target, out string error))
        {
            _dock.RefreshIconToggle();
        }
        else
        {
            LogService.Warn("托盘切换桌面图标失败：" + error);
        }
    }

    private void OnExit(object? sender, EventArgs e)
    {
        LogService.Info("托盘：用户选择退出");

        // 统一走 Dock 的退出路径：先恢复桌面图标与任务栏，再关闭窗口并结束进程。
        _dock.ExitApplication();
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }
        _disposed = true;

        try
        {
            _notifyIcon.Visible = false;
            _notifyIcon.Dispose();
        }
        catch (Exception ex)
        {
            LogService.Warn("释放托盘图标失败：" + ex.Message);
        }
    }

    /// <summary>
    /// 程序内绘制托盘图标：深色圆角 Dock 面板 + 四个亮点。
    /// 不依赖外部 .ico 文件，发布时不用额外带资源。
    /// </summary>
    private static Drawing.Icon CreateIcon()
    {
        using var bitmap = new Drawing.Bitmap(32, 32);

        using (Drawing.Graphics g = Drawing.Graphics.FromImage(bitmap))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Drawing.Color.Transparent);

            var panelRect = new Drawing.Rectangle(1, 8, 30, 16);
            using (var path = RoundedRectangle(panelRect, 6))
            using (var panelBrush = new Drawing.SolidBrush(Drawing.Color.FromArgb(255, 28, 32, 42)))
            {
                g.FillPath(panelBrush, path);
            }

            using var dotBrush = new Drawing.SolidBrush(Drawing.Color.FromArgb(255, 200, 220, 240));
            for (int i = 0; i < 4; i++)
            {
                g.FillEllipse(dotBrush, 5 + i * 6, 13, 5, 5);
            }
        }

        IntPtr handle = bitmap.GetHicon();
        try
        {
            using Drawing.Icon temp = Drawing.Icon.FromHandle(handle);
            return (Drawing.Icon)temp.Clone(); // 克隆后与原句柄解耦
        }
        finally
        {
            DestroyIcon(handle);
        }
    }

    private static Drawing.Drawing2D.GraphicsPath RoundedRectangle(Drawing.Rectangle rect, int radius)
    {
        var path = new Drawing.Drawing2D.GraphicsPath();
        int d = radius * 2;
        path.AddArc(rect.X, rect.Y, d, d, 180, 90);
        path.AddArc(rect.Right - d, rect.Y, d, d, 270, 90);
        path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90);
        path.AddArc(rect.X, rect.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern bool DestroyIcon(IntPtr hIcon);
}

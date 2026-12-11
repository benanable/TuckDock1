using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using TuckDock.Services;
using TuckDock.Views;

namespace TuckDock;

internal static class AppHost
{
    /// <summary>
    /// 启动应用。<c>--screenshot &lt;path&gt;</c> 用于验证：把窗口自身渲染成图片后退出，
    /// 不截取屏幕，因此不会带入桌面等隐私内容。
    /// </summary>
    public static int Run(string[] args)
    {
        bool screenshotMode = args.Length >= 2
            && string.Equals(args[0], "--screenshot", StringComparison.OrdinalIgnoreCase);
        string? screenshotPath = screenshotMode ? args[1] : null;

        // --once：启动后 3 秒自动退出，用于验证常驻路径而不必手动结束进程。
        bool onceMode = Array.IndexOf(args, "--once") >= 0;

        var app = new Application
        {
            ShutdownMode = ShutdownMode.OnMainWindowClose,
        };

        app.DispatcherUnhandledException += (_, e) =>
        {
            LogService.Error("UI 线程未处理异常", e.Exception);
        };

        var window = new DockWindow();

        if (onceMode && !screenshotMode)
        {
            var onceTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
            onceTimer.Tick += (_, _) =>
            {
                onceTimer.Stop();
                app.Shutdown();
            };
            onceTimer.Start();
        }

        if (screenshotMode && screenshotPath is not null)
        {
            var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
            timer.Tick += (_, _) =>
            {
                timer.Stop();
                try
                {
                    SaveWindowRender(window, screenshotPath);
                    LogService.Info("窗口截图已保存：" + screenshotPath);
                }
                catch (Exception ex)
                {
                    LogService.Error("保存窗口截图失败", ex);
                }
                app.Shutdown();
            };
            timer.Start();
        }

        app.Run(window);
        return 0;
    }

    /// <summary>把窗口自身内容渲染为 PNG（不使用屏幕捕获）。</summary>
    private static void SaveWindowRender(Window window, string path)
    {
        window.UpdateLayout();

        int width = (int)Math.Ceiling(window.ActualWidth);
        int height = (int)Math.Ceiling(window.ActualHeight);
        if (width <= 0 || height <= 0)
        {
            throw new InvalidOperationException($"窗口尺寸无效：{width}x{height}");
        }

        var bitmap = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(window);

        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));

        string? dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir))
        {
            Directory.CreateDirectory(dir);
        }

        using FileStream stream = File.Create(path);
        encoder.Save(stream);
    }
}
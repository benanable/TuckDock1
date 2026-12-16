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
    /// <c>--icons state|hide|show</c> 用于桌面图标控制（hide 需配合 <c>--hold 秒</c>）。
    /// </summary>
    public static int Run(string[] args)
    {
        // 图标控制命令不需要 UI，先处理掉。
        string? iconCommand = GetOptionValue(args, "--icons");
        if (iconCommand is not null)
        {
            return RunIconCommand(iconCommand, args);
        }

        // 任务栏控制命令（c11）同样不需要 UI。
        string? taskbarCommand = GetOptionValue(args, "--taskbar");
        if (taskbarCommand is not null)
        {
            return RunTaskbarCommand(taskbarCommand, args);
        }

        string? screenshotPath = GetOptionValue(args, "--screenshot");
        bool screenshotMode = screenshotPath is not null;
        bool onceMode = HasFlag(args, "--once");
        bool preview = screenshotMode;
        string dataDir = preview ? Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N")) : new DockConfigService().DataDirectory;
        bool recovery = false;
        if (!preview)
        {
            recovery = VisibilityController.PauseAfterCrash(dataDir, LogonSession.StartUtc());
            if (recovery) LogService.Warn("本次登录异常恢复，跳过自动隐藏");
            IconVisibilityController.RecoverStaleState(dataDir);
            TaskbarVisibilityController.RecoverStaleState(dataDir);
        }
        var settings = new AppSettings(dataDir);
        settings.Load();
        // 更新器回退后留下的失败版本：记住并跳过自动重试。
        if (Directory.Exists(UpdateCoordinator.UpdatesRoot))
        {
            foreach (var dir in Directory.GetDirectories(UpdateCoordinator.UpdatesRoot))
            {
                string failFile = Path.Combine(dir, "failed.txt");
                if (!File.Exists(failFile)) continue;
                settings.UpdateFailedVersion = File.ReadAllText(failFile).Trim();
                try { File.Delete(failFile); } catch { }
                settings.Save();
            }
        }
        string? readyFile = args.FirstOrDefault(x => x.StartsWith("--update-ready=", StringComparison.Ordinal))?.Substring(15);
        Strings.Language = settings.Language;

        var app = new Application
        {
            // 允许 Dock 收起，退出由应用显式触发。
            ShutdownMode = ShutdownMode.OnExplicitShutdown,
        };

        app.DispatcherUnhandledException += (_, e) =>
        {
            LogService.Error("UI 线程未处理异常", e.Exception);
        };

        var window = new DockWindow(preview ? dataDir : null);
        window.Settings = settings;
        if (readyFile != null) window.Loaded += (_, _) => { try { File.WriteAllText(readyFile, DateTime.UtcNow.Ticks.ToString()); } catch { } };
        if (!preview) app.SessionEnding += (_, _) => window.RestoreForExit();
        // 窗口和退出入口准备好后再应用。异常恢复启动、截图和短时验证均保留系统原状。
        if (!preview && !onceMode && !recovery && settings.RememberVisibility)
        {
            void FirstRender(object? sender, EventArgs args)
            {
                window.ContentRendered -= FirstRender;
                window.ApplyVisibility();
            }
            window.ContentRendered += FirstRender;
        }
        if (!settings.AutoHide)
        {
            window.AutoHide.Enabled = false;
        }

        // 截图/自退出模式：关掉自动隐藏，否则截图会拍到收起过程中的窗口。
        if (screenshotMode || onceMode)
        {
            window.AutoHide.Enabled = false;
        }

        // 截图用隔离数据，--once 验证实际托盘与正常退出路径。
        TrayIcon? tray = null;
        window.SettingsChanged = () => window.RenderDock();
        if (!screenshotMode)
        {
            try
            {
                // 设置变更（语言/自动隐藏/自启）后刷新 Dock 与托盘菜单，让改动立即生效。
                Action settingsChanged = () =>
                {
                    window.RenderDock();
                    tray?.RebuildMenu();
                };

                tray = new TrayIcon(window);
                window.SettingsChanged = settingsChanged;
                window.NotifySaveFailure = tray.NotifySaveFailure;
                window.Update = new UpdateCoordinator(window);
                if (!preview && !onceMode && settings.UpdateMode >= 1)
                {
                    var updateTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(12) };
                    updateTimer.Tick += async (_, _) =>
                    {
                        updateTimer.Stop();
                        var release = await window.Update.CheckAsync(false);
                        if (release == null) return;
                        if (settings.UpdateMode == 2 && window.Update.IdleEnough && UpdateTrust.SigningReady)
                            await window.Update.PrepareAndInstallAsync(release);
                        else tray.NotifyUpdate(window.Update.Status ?? "");
                    };
                    updateTimer.Start();
                }
            }
            catch (Exception ex)
            {
                // 仍可右键 Dock 空白处退出。
                Console.Error.WriteLine("tray: FAILED " + ex.GetType().Name + ": " + ex.Message);
                LogService.Error("创建托盘图标失败，将无法从托盘退出", ex);
            }
        }

        if (!preview && !onceMode && settings.Recovery != AppSettings.RecoveryKind.None)
            window.Loaded += (_, _) => {
                string notice = SettingsWindow.RecoveryNotice(settings);
                if (tray != null) tray.NotifyRecovery(notice);
                else DockWindow.Warn(notice);
            };

        int result = 0;
        if (onceMode && !screenshotMode)
        {
            var onceTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
            onceTimer.Tick += (_, _) =>
            {
                onceTimer.Stop();
                if (tray == null) result = 1;
                window.ExitApplication();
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
                    if (window.StatusPanel is { } status)
                        SaveWindowRender(status, Path.ChangeExtension(screenshotPath, "status.png"));
                    var prefs = new SettingsWindow(settings, window, window.RenderDock) { ShowActivated = false, Opacity = 0, IsHitTestVisible = false };
                    prefs.Show();
                    prefs.UpdateLayout();
                    SaveWindowRender((FrameworkElement)prefs.Content, Path.ChangeExtension(screenshotPath, "settings.png"));
                    prefs.ShowAnimationPage();
                    prefs.UpdateLayout();
                    SaveWindowRender((FrameworkElement)prefs.Content, Path.ChangeExtension(screenshotPath, "animation.png"));
                    prefs.ShowAppsPage();
                    prefs.UpdateLayout();
                    SaveWindowRender((FrameworkElement)prefs.Content, Path.ChangeExtension(screenshotPath, "apps.png"));
                    prefs.ShowDesktopPage();
                    prefs.UpdateLayout();
                    SaveWindowRender((FrameworkElement)prefs.Content, Path.ChangeExtension(screenshotPath, "desktop.png"));
                    prefs.Close();
                }
                catch (Exception ex)
                {
                    Console.Error.WriteLine(ex);
                    result = 1;
                }
                app.Shutdown();
            };
            timer.Start();
        }

        app.Run(window);
        tray?.Dispose();
        return result;
    }

    /// <summary>读取形如 <c>--name value</c> 的参数值，与参数位置无关。</summary>
    private static string? GetOptionValue(string[] args, string option)
    {
        for (int i = 0; i < args.Length - 1; i++)
        {
            if (string.Equals(args[i], option, StringComparison.OrdinalIgnoreCase))
            {
                return args[i + 1];
            }
        }
        return null;
    }

    /// <summary>
    /// 桌面图标控制命令（供验证脚本与手动排查使用）。
    /// <list type="bullet">
    /// <item><c>--icons state</c>：输出 visible / hidden / unavailable。</item>
    /// <item><c>--icons hide --hold 5</c>：隐藏 5 秒后自动恢复并退出（安全，不会留下无图标的桌面）。</item>
    /// <item><c>--icons show</c>：恢复图标并退出。</item>
    /// </list>
    /// </summary>
    private static int RunIconCommand(string command, string[] args)
    {
        switch (command.ToLowerInvariant())
        {
            case "state":
                // 位数与完整性级别打到 stderr：桌面图标控制依赖这两个前提。
                Console.Error.WriteLine(
                    "bitness=" + (Environment.Is64BitProcess ? "x64" : "x86")
                    + " integrity=" + DesktopIconService.GetProcessIntegrityLevel());
                if (DesktopIconService.TryGetVisible(out bool visible))
                {
                    Console.WriteLine(visible ? "visible" : "hidden");
                    return 0;
                }
                Console.WriteLine("unavailable");
                return 2;

            case "show":
                if (!DesktopIconService.TrySetVisible(true, out string showError))
                {
                    Console.WriteLine("FAILED: " + showError);
                    return 1;
                }
                Console.WriteLine("visible");
                return 0;

            case "hide":
                if (!int.TryParse(GetOptionValue(args, "--hold"), out int holdSeconds) || holdSeconds <= 0)
                {
                    Console.WriteLine("用法：--icons hide --hold <秒数>（必须带 --hold，避免桌面图标永久消失）");
                    return 1;
                }

                if (!DesktopIconService.TrySetVisible(false, out string hideError))
                {
                    Console.WriteLine("FAILED: " + hideError);
                    return 1;
                }

                Console.WriteLine("hidden");
                LogService.Info($"桌面图标已隐藏，{holdSeconds} 秒后自动恢复");

                System.Threading.Thread.Sleep(holdSeconds * 1000);

                if (!DesktopIconService.TrySetVisible(true, out string restoreError))
                {
                    Console.WriteLine("FAILED(restore): " + restoreError);
                    return 1;
                }
                Console.WriteLine("restored");
                return 0;

            default:
                Console.WriteLine("未知参数：--icons " + command + "（可用：state / hide / show）");
                return 1;
        }
    }

    /// <summary>
    /// 任务栏控制命令（c11，供验证脚本与手动排查使用）。
    /// <c>--taskbar state</c> 输出 visible / hidden / unavailable；
    /// <c>--taskbar hide --hold 秒</c> 隐藏若干秒后自动恢复（安全）；<c>--taskbar show</c> 恢复。
    /// </summary>
    private static int RunTaskbarCommand(string command, string[] args)
    {
        switch (command.ToLowerInvariant())
        {
            case "state":
                Console.Error.WriteLine(
                    "bitness=" + (Environment.Is64BitProcess ? "x64" : "x86")
                    + " integrity=" + DesktopIconService.GetProcessIntegrityLevel());
                if (TaskbarService.TryGetVisible(out bool visible))
                {
                    Console.WriteLine(visible ? "visible" : "hidden");
                    return 0;
                }
                Console.WriteLine("unavailable");
                return 2;

            case "show":
                if (!TaskbarService.TrySetVisible(true, out string showError))
                {
                    Console.WriteLine("FAILED: " + showError);
                    return 1;
                }
                Console.WriteLine("visible");
                return 0;

            case "hide":
                if (!int.TryParse(GetOptionValue(args, "--hold"), out int holdSeconds) || holdSeconds <= 0)
                {
                    Console.WriteLine("用法：--taskbar hide --hold <秒数>（必须带 --hold，避免任务栏永久消失）");
                    return 1;
                }

                if (!TaskbarService.TrySetVisible(false, out string hideError))
                {
                    Console.WriteLine("FAILED: " + hideError);
                    return 1;
                }

                Console.WriteLine("hidden");
                LogService.Info($"任务栏已隐藏，{holdSeconds} 秒后自动恢复");
                System.Threading.Thread.Sleep(holdSeconds * 1000);

                if (!TaskbarService.TrySetVisible(true, out string restoreError))
                {
                    Console.WriteLine("FAILED(restore): " + restoreError);
                    return 1;
                }
                Console.WriteLine("restored");
                return 0;

            default:
                Console.WriteLine("未知参数：--taskbar " + command + "（可用：state / hide / show）");
                return 1;
        }
    }

    /// <summary>判断是否包含某个开关参数。</summary>
    private static bool HasFlag(string[] args, string flag)
        => Array.Exists(args, a => string.Equals(a, flag, StringComparison.OrdinalIgnoreCase));

    /// <summary>把窗口自身内容渲染为 PNG（不使用屏幕捕获）。</summary>
    private static void SaveWindowRender(FrameworkElement window, string path)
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

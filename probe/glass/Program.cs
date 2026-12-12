using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Threading;
using WpfRectangle = System.Windows.Shapes.Rectangle;
using DBitmap = System.Drawing.Bitmap;
using DGraphics = System.Drawing.Graphics;
using DSize = System.Drawing.Size;
using ImageFormat = System.Drawing.Imaging.ImageFormat;

namespace GlassProbe
{
    /// <summary>
    /// c2 毛玻璃验证：实测 DWM 模糊与 WPF AllowsTransparency 的兼容性。
    ///
    /// 为什么不能只用 RenderTargetBitmap：毛玻璃是 DWM 在窗口「后面」合成出来的，
    /// WPF 自渲染抓不到它，必须做真正的屏幕截取。为了不泄露桌面内容，
    /// 程序先铺一块自绘的背景画布（彩色渐变 + 白色竖条 + 深色横条），
    /// 变体窗口叠在画布中央，截屏矩形完全落在画布内部，画面里只有自绘内容。
    /// </summary>
    internal static class Program
    {
        [STAThread]
        private static int Main(string[] args)
        {
            try { File.Delete(TracePath); } catch { /* 首次运行无此文件 */ }
            Trace("main start, args=" + args.Length);

            HideOwnConsole();
            Trace("console hidden");

            string outDir = args.Length > 0
                ? Path.GetFullPath(args[0])
                : Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "out");
            Trace("outDir=" + outDir);

            Directory.CreateDirectory(outDir);
            Directory.CreateDirectory(Path.Combine(outDir, "shots"));
            Trace("output dirs ready");

            var log = new StringBuilder();
            log.AppendLine("=== GlassProbe report (c2) ===");
            log.AppendLine("OS version      : " + Environment.OSVersion.Version);
            log.AppendLine("build           : " + GetBuildNumber());
            log.AppendLine("64-bit OS/process: " + Environment.Is64BitOperatingSystem + " / " + Environment.Is64BitProcess);
            log.AppendLine("output dir      : " + outDir);
            log.AppendLine();

            var variants = BuildVariants();

            var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            Trace("application created");
            app.Startup += (_, _) =>
            {
                Trace("startup fired");
                app.Dispatcher.BeginInvoke(new Action(() =>
                {
                    Trace("RunAll begin");
                    try
                    {
                        RunAll(app, variants, outDir, log);
                    }
                    catch (Exception ex)
                    {
                        log.AppendLine("FATAL: " + ex);
                        Trace("FATAL: " + ex);
                    }
                    finally
                    {
                        try { File.WriteAllText(Path.Combine(outDir, "report.txt"), log.ToString(), Encoding.UTF8); }
                        catch { /* 尽力而为 */ }
                        Trace("report written, shutting down");
                        app.Shutdown();
                    }
                }));
            };

            Trace("app.Run begin");
            app.Run();
            Trace("app.Run returned");
            return 0;
        }

        private static readonly string TracePath =
            Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "trace.log");

        /// <summary>逐步写日志并立即落盘，用于定位卡在哪一步。</summary>
        private static void Trace(string message)
        {
            try
            {
                File.AppendAllText(
                    TracePath,
                    DateTime.Now.ToString("HH:mm:ss.fff") + "  " + message + Environment.NewLine);
            }
            catch
            {
                // 日志失败不影响验证流程。
            }
        }

        private static void RunAll(Application app, List<Variant> variants, string outDir, StringBuilder log)
        {
            Trace("build canvas");
            Window canvas = BuildCanvas();
            canvas.Show();
            Trace("canvas shown");
            Pump(700); // 等画布完成首帧绘制
            Trace("canvas pumped");

            log.AppendLine("canvas: " + canvas.Left + "," + canvas.Top + " " + canvas.ActualWidth + "x" + canvas.ActualHeight);
            log.AppendLine();

            foreach (Variant v in variants)
            {
                Window win = null;
                Trace("variant begin: " + v.Name);
                try
                {
                    win = BuildVariantWindow(v, canvas);
                    win.Show();
                    Trace("variant shown: " + v.Name);
                    Pump(800);
                    Trace("variant capture: " + v.Name);
                    Capture(v, win, outDir, log);
                    Trace("variant done: " + v.Name);
                }
                catch (Exception ex)
                {
                    log.AppendLine("[" + v.Name + "] EXCEPTION: " + ex.GetType().Name + ": " + ex.Message);
                    Trace("variant exception: " + v.Name + " -> " + ex.Message);
                }
                finally
                {
                    if (win != null)
                    {
                        try { win.Close(); } catch { /* 忽略关闭异常 */ }
                        Pump(260);
                    }
                }
            }

            Trace("closing canvas");
            canvas.Close();
            Pump(200);
            log.AppendLine();
            log.AppendLine("done. 截图在 shots\\ 目录，请逐张人工确认模糊是否生效。");
            Trace("RunAll end");
        }

        private static void Capture(Variant v, Window win, string outDir, StringBuilder log)
        {
            var helper = new WindowInteropHelper(win);
            IntPtr hwnd = helper.Handle;

            int exStyle = GetWindowLong(hwnd, GWL_EXSTYLE);
            bool layered = (exStyle & WS_EX_LAYERED) != 0;

            // 先应用窗口合成效果，再等 DWM 合成稳定后截屏。
            int accentResult = int.MinValue;
            if (v.AccentState >= 0)
            {
                accentResult = ApplyAccent(hwnd, v.AccentState);
            }

            int backdropHr = int.MinValue;
            if (v.Backdrop.HasValue)
            {
                backdropHr = ApplyBackdrop(hwnd, v.Backdrop.Value);
            }

            int blurBehindHr = int.MinValue;
            if (v.DwmBlurBehind)
            {
                blurBehindHr = ApplyDwmBlurBehind(hwnd, v.RoundBlurRegion);
            }

            Pump(1000);

            RECT rect;
            if (!GetWindowRect(hwnd, out rect))
            {
                log.AppendLine("[" + v.Name + "] GetWindowRect 失败");
                return;
            }

            int w = rect.Right - rect.Left;
            int h = rect.Bottom - rect.Top;
            if (w <= 0 || h <= 0)
            {
                log.AppendLine("[" + v.Name + "] 窗口尺寸无效: " + w + "x" + h);
                return;
            }

            string shotPath = Path.Combine(outDir, "shots", v.Name + ".png");
            string avg;
            using (var bmp = new DBitmap(w, h))
            {
                using (DGraphics g = DGraphics.FromImage(bmp))
                {
                    g.CopyFromScreen(rect.Left, rect.Top, 0, 0, new DSize(w, h));
                }
                bmp.Save(shotPath, ImageFormat.Png);

                var (r, gg, b) = AverageCenter(bmp);
                avg = "#" + r.ToString("X2") + gg.ToString("X2") + b.ToString("X2");
            }

            log.AppendLine("[" + v.Name + "]");
            log.AppendLine("  note            : " + v.Note);
            log.AppendLine("  AllowsTransparency=" + v.Layered + ", HWND WS_EX_LAYERED=" + layered);
            log.AppendLine("  accent state    : " + (v.AccentState >= 0 ? v.AccentState.ToString() : "n/a")
                              + " -> call result " + (accentResult == int.MinValue ? "n/a" : accentResult.ToString()));
            log.AppendLine("  backdrop type   : " + (v.Backdrop.HasValue ? v.Backdrop.Value.ToString() : "n/a")
                              + " -> HRESULT " + (backdropHr == int.MinValue ? "n/a" : "0x" + backdropHr.ToString("X8")));
            log.AppendLine("  blur-behind     : " + (v.DwmBlurBehind ? "called" : "n/a")
                              + " -> HRESULT " + (blurBehindHr == int.MinValue ? "n/a" : "0x" + blurBehindHr.ToString("X8")));
            log.AppendLine("  window rect     : " + rect.Left + "," + rect.Top + " " + w + "x" + h);
            log.AppendLine("  center avg color: " + avg);
            log.AppendLine("  shot            : shots\\" + v.Name + ".png");
            log.AppendLine();
        }

        // ---------------- 窗口构造 ----------------

        private static List<Variant> BuildVariants() => new List<Variant>
        {
            new Variant
            {
                Name = "A_layered_accent4_acrylic",
                Layered = true,
                AccentState = ACCENT_ENABLE_ACRYLICBLURBEHIND,
                Note = "AllowsTransparency=true + SetWindowCompositionAttribute(ACRYLIC)",
            },
            new Variant
            {
                Name = "B_layered_accent3_blurbehind",
                Layered = true,
                AccentState = ACCENT_ENABLE_BLURBEHIND,
                Note = "AllowsTransparency=true + SetWindowCompositionAttribute(BLURBEHIND)",
            },
            new Variant
            {
                Name = "C_nolayer_accent4_acrylic",
                Layered = false,
                AccentState = ACCENT_ENABLE_ACRYLICBLURBEHIND,
                Note = "AllowsTransparency=false + accent ACRYLIC",
            },
            new Variant
            {
                Name = "D_nolayer_dwm_acrylic3",
                Layered = false,
                Backdrop = DWMSBT_TRANSIENTWINDOW,
                Note = "AllowsTransparency=false + DWMWA_SYSTEMBACKDROP_TYPE=3 (Acrylic)",
            },
            new Variant
            {
                Name = "E_nolayer_dwm_mica2",
                Layered = false,
                Backdrop = DWMSBT_MAINWINDOW,
                Note = "AllowsTransparency=false + DWMWA_SYSTEMBACKDROP_TYPE=2 (Mica)",
            },
            new Variant
            {
                Name = "F_layered_solid_control",
                Layered = true,
                AccentState = -1,
                Note = "对照组：AllowsTransparency=true + 半透明纯色（当前 Dock 的实现）",
            },
            // 下面三个补测：DWM SystemBackdrop 要求窗口带系统框架（标题栏），
            // 上一组的无边框窗口不满足条件，结论不作数。
            new Variant
            {
                Name = "G_standard_mica2",
                Layered = false,
                StandardFrame = true,
                Backdrop = DWMSBT_MAINWINDOW,
                Note = "标准标题栏窗口 + DWMWA_SYSTEMBACKDROP_TYPE=2 (Mica)",
            },
            new Variant
            {
                Name = "H_standard_acrylic3",
                Layered = false,
                StandardFrame = true,
                Backdrop = DWMSBT_TRANSIENTWINDOW,
                Note = "标准标题栏窗口 + DWMWA_SYSTEMBACKDROP_TYPE=3 (Acrylic)",
            },
            new Variant
            {
                Name = "I_layered_dwm_blurbehind",
                Layered = true,
                DwmBlurBehind = true,
                Note = "AllowsTransparency=true + DwmEnableBlurBehindWindow（旧式 blur API）",
            },
            new Variant
            {
                Name = "J_layered_blur_round",
                Layered = true,
                DwmBlurBehind = true,
                RoundBlurRegion = true,
                Note = "同上，但模糊区域裁成圆角（CreateRoundRectRgn），避免圆角外发糊",
            },
            new Variant
            {
                Name = "K_dock_look",
                Layered = true,
                DwmBlurBehind = true,
                RoundBlurRegion = true,
                DockStyle = true,
                Width = 900,
                Height = 130,
                Note = "成品样式：Dock 尺寸 + 圆角 + 半透明深色 + 阴影 + 圆角模糊",
            },
        };

        private static Window BuildCanvas()
        {
            var canvas = new Window
            {
                WindowStyle = WindowStyle.None,
                ResizeMode = ResizeMode.NoResize,
                AllowsTransparency = false,
                Background = new SolidColorBrush(Color.FromRgb(20, 22, 28)),
                Topmost = true,
                ShowInTaskbar = false,
                WindowStartupLocation = WindowStartupLocation.Manual,
                Width = 1400,
                Height = 820,
                Left = 60,
                Top = 60,
            };

            var root = new Canvas();

            var background = new LinearGradientBrush(
                new GradientStopCollection
                {
                    new GradientStop(Color.FromRgb(190, 40, 60), 0.0),
                    new GradientStop(Color.FromRgb(30, 150, 110), 0.5),
                    new GradientStop(Color.FromRgb(40, 80, 210), 1.0),
                },
                new Point(0, 0),
                new Point(1, 1));
            root.Children.Add(new WpfRectangle { Width = 1400, Height = 820, Fill = background });

            var stripeBrush = new SolidColorBrush(Color.FromArgb(150, 255, 255, 255));
            for (int i = 0; i < 12; i++)
            {
                var stripe = new WpfRectangle { Width = 40, Height = 820, Fill = stripeBrush };
                Canvas.SetLeft(stripe, 18 + i * 118);
                root.Children.Add(stripe);
            }

            var barBrush = new SolidColorBrush(Color.FromArgb(120, 0, 0, 0));
            for (int i = 0; i < 6; i++)
            {
                var bar = new WpfRectangle { Width = 1400, Height = 22, Fill = barBrush };
                Canvas.SetTop(bar, 30 + i * 138);
                root.Children.Add(bar);
            }

            var title = new TextBlock
            {
                Text = "GLASS PROBE BACKGROUND",
                FontSize = 46,
                FontWeight = FontWeights.Bold,
                Foreground = Brushes.White,
            };
            Canvas.SetLeft(title, 70);
            Canvas.SetTop(title, 376);
            root.Children.Add(title);

            canvas.Content = root;
            return canvas;
        }

        private static Window BuildVariantWindow(Variant v, Window canvas)
        {
            var win = new Window
            {
                WindowStyle = v.StandardFrame ? WindowStyle.SingleBorderWindow : WindowStyle.None,
                ResizeMode = v.StandardFrame ? ResizeMode.CanResize : ResizeMode.NoResize,
                AllowsTransparency = v.Layered,
                // 非 layered 窗口给深色底：SystemBackdrop 需要窗口有底色才能正确合成。
                Background = v.Layered ? Brushes.Transparent : new SolidColorBrush(Color.FromRgb(24, 26, 32)),
                Topmost = true,
                ShowInTaskbar = false,
                WindowStartupLocation = WindowStartupLocation.Manual,
                Width = v.Width,
                Height = v.Height,
                Left = canvas.Left + (canvas.Width - v.Width) / 2,
                Top = canvas.Top + (canvas.Height - v.Height) / 2,
            };

            // layered 窗口要让 DWM 模糊透出来，WPF 目标背景必须透明，
            // 否则 WPF 会先画一层不透明底色把模糊盖掉。
            if (v.Layered)
            {
                win.SourceInitialized += (_, _) =>
                {
                    if (PresentationSource.FromVisual(win) is HwndSource source && source.CompositionTarget != null)
                    {
                        source.CompositionTarget.BackgroundColor = Colors.Transparent;
                    }
                };
            }

            win.Content = BuildVariantContent(v);
            return win;
        }

        private static UIElement BuildVariantContent(Variant v)
        {
            if (v.DockStyle)
            {
                return BuildDockContent();
            }

            var panel = new StackPanel { Margin = new Thickness(28, 22, 28, 22) };

            panel.Children.Add(new TextBlock
            {
                Text = v.Name + "  —  " + v.Note,
                Foreground = new SolidColorBrush(Color.FromRgb(240, 240, 245)),
                FontSize = 14,
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(4, 0, 0, 14),
            });

            panel.Children.Add(new Border
            {
                Height = 74,
                CornerRadius = new CornerRadius(16),
                Background = new SolidColorBrush(Color.FromArgb(64, 255, 255, 255)),
                Child = new TextBlock
                {
                    Text = "OBSERVE AREA",
                    Foreground = new SolidColorBrush(Color.FromArgb(210, 15, 15, 20)),
                    FontSize = 18,
                    FontWeight = FontWeights.Bold,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                },
            });

            var icons = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 16, 0, 0) };
            for (int i = 0; i < 5; i++)
            {
                icons.Children.Add(new Border
                {
                    Width = 56,
                    Height = 56,
                    CornerRadius = new CornerRadius(14),
                    Margin = new Thickness(5, 0, 5, 0),
                    Background = new SolidColorBrush(Color.FromArgb(38, 255, 255, 255)),
                });
            }
            panel.Children.Add(icons);

            var card = new Border
            {
                CornerRadius = new CornerRadius(24),
                Background = new SolidColorBrush(Color.FromArgb(150, 18, 22, 30)),
                BorderBrush = new SolidColorBrush(Color.FromArgb(70, 255, 255, 255)),
                BorderThickness = new Thickness(1),
                Child = panel,
            };

            // layered 窗口才有真正的窗口外阴影；非 layered 窗口的阴影会被裁在窗口矩形内。
            if (v.Layered)
            {
                card.Effect = new DropShadowEffect
                {
                    BlurRadius = 36,
                    ShadowDepth = 0,
                    Opacity = 0.55,
                    Color = Colors.Black,
                };
            }

            return card;
        }

        /// <summary>Dock 实际外观：圆角半透明条 + 一排图标格子 + 外阴影。</summary>
        private static UIElement BuildDockContent()
        {
            var panel = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(18, 14, 18, 14),
            };

            for (int i = 0; i < 6; i++)
            {
                panel.Children.Add(new Border
                {
                    Width = 58,
                    Height = 58,
                    CornerRadius = new CornerRadius(14),
                    Margin = new Thickness(6, 0, 6, 0),
                    Background = new SolidColorBrush(Color.FromArgb(30, 255, 255, 255)),
                });
            }

            return new Border
            {
                CornerRadius = new CornerRadius(26),
                Background = new SolidColorBrush(Color.FromArgb(150, 14, 18, 26)),
                BorderBrush = new SolidColorBrush(Color.FromArgb(60, 255, 255, 255)),
                BorderThickness = new Thickness(1),
                Effect = new DropShadowEffect
                {
                    BlurRadius = 40,
                    ShadowDepth = 0,
                    Opacity = 0.6,
                    Color = Colors.Black,
                },
                Child = panel,
            };
        }

        // ---------------- 合成效果 ----------------

        private static int ApplyAccent(IntPtr hwnd, int accentState)
        {
            var policy = new AccentPolicy
            {
                AccentState = accentState,
                AccentFlags = 2,
                // ABGR：0x99 透明度，0x20 蓝、0x20 绿、0x20 红 → 深灰玻璃
                GradientColor = unchecked((int)0x99202020),
                AnimationId = 0,
            };

            int size = Marshal.SizeOf(typeof(AccentPolicy));
            IntPtr ptr = Marshal.AllocHGlobal(size);
            try
            {
                Marshal.StructureToPtr(policy, ptr, false);
                var data = new WindowCompositionAttributeData
                {
                    Attribute = WCA_ACCENT_POLICY,
                    Data = ptr,
                    SizeOfData = size,
                };
                return SetWindowCompositionAttribute(hwnd, ref data);
            }
            finally
            {
                Marshal.FreeHGlobal(ptr);
            }
        }

        private static int ApplyBackdrop(IntPtr hwnd, int backdropType)
        {
            int value = backdropType;
            return DwmSetWindowAttribute(hwnd, DWMWA_SYSTEMBACKDROP_TYPE, ref value, sizeof(int));
        }

        /// <summary>旧式 DWM 模糊（Win7/Vista 时代 API），确认在新系统上是否还生效。</summary>
        private static int ApplyDwmBlurBehind(IntPtr hwnd, bool roundRegion)
        {
            IntPtr rgn = IntPtr.Zero;
            try
            {
                int flags = DWM_BB_ENABLE | DWM_BB_TRANSITIONONMAXIMIZED;

                if (roundRegion && GetWindowRect(hwnd, out RECT r))
                {
                    // +1 是因为 CreateRoundRectRgn 的右下边界是开区间。
                    rgn = CreateRoundRectRgn(0, 0, r.Right - r.Left + 1, r.Bottom - r.Top + 1, 52, 52);
                    if (rgn != IntPtr.Zero)
                    {
                        flags |= DWM_BB_BLURREGION;
                    }
                }

                var blur = new DWM_BLURBEHIND
                {
                    dwFlags = flags,
                    fEnable = 1,
                    hRgnBlur = rgn,
                    fTransitionOnMaximized = 1,
                };
                return DwmEnableBlurBehindWindow(hwnd, ref blur);
            }
            finally
            {
                if (rgn != IntPtr.Zero)
                {
                    DeleteObject(rgn);
                }
            }
        }

        // ---------------- 工具 ----------------

        private static void Pump(int milliseconds)
        {
            var frame = new DispatcherFrame();
            var timer = new DispatcherTimer(DispatcherPriority.Background)
            {
                Interval = TimeSpan.FromMilliseconds(milliseconds),
            };
            timer.Tick += (_, _) =>
            {
                timer.Stop();
                frame.Continue = false;
            };
            timer.Start();
            Dispatcher.PushFrame(frame);
        }

        private static (byte R, byte G, byte B) AverageCenter(DBitmap bmp)
        {
            int cw = Math.Min(220, bmp.Width);
            int ch = Math.Min(90, bmp.Height);
            int x0 = (bmp.Width - cw) / 2;
            int y0 = (bmp.Height - ch) / 2;

            long sr = 0, sg = 0, sb = 0;
            for (int y = y0; y < y0 + ch; y++)
            {
                for (int x = x0; x < x0 + cw; x++)
                {
                    var c = bmp.GetPixel(x, y);
                    sr += c.R;
                    sg += c.G;
                    sb += c.B;
                }
            }

            int n = cw * ch;
            return ((byte)(sr / n), (byte)(sg / n), (byte)(sb / n));
        }

        private static string GetBuildNumber()
        {
            try
            {
                using var key = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(
                    @"SOFTWARE\Microsoft\Windows NT\CurrentVersion");
                object build = key?.GetValue("CurrentBuild");
                object ubr = key?.GetValue("UBR");
                return build + "." + ubr;
            }
            catch
            {
                return "unknown";
            }
        }

        /// <summary>
        /// 隐藏控制台，但仅当控制台只属于本进程时；否则会把用户的终端一起隐藏。
        /// </summary>
        private static void HideOwnConsole()
        {
            IntPtr console = GetConsoleWindow();
            if (console == IntPtr.Zero)
            {
                return;
            }

            var processes = new uint[8];
            uint count = GetConsoleProcessList(processes, (uint)processes.Length);
            if (count != 1)
            {
                return;
            }

            ShowWindow(console, 0 /* SW_HIDE */);
        }

        // ---------------- Win32 ----------------

        private const int WCA_ACCENT_POLICY = 19;
        private const int DWMWA_SYSTEMBACKDROP_TYPE = 38;
        private const int GWL_EXSTYLE = -20;
        private const int WS_EX_LAYERED = 0x80000;

        private const int ACCENT_ENABLE_BLURBEHIND = 3;
        private const int ACCENT_ENABLE_ACRYLICBLURBEHIND = 4;

        private const int DWMSBT_MAINWINDOW = 2;      // Mica
        private const int DWMSBT_TRANSIENTWINDOW = 3; // Acrylic

        private sealed class Variant
        {
            public string Name;
            public bool Layered;
            public bool StandardFrame;   // 带系统标题栏（SystemBackdrop 的前提）
            public bool DwmBlurBehind;   // 调用 DwmEnableBlurBehindWindow
            public bool RoundBlurRegion; // 模糊区域裁成圆角
            public bool DockStyle;       // 用 Dock 的紧凑布局
            public int AccentState = -1;
            public int? Backdrop;
            public int Width = 700;
            public int Height = 300;
            public string Note = "";
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct AccentPolicy
        {
            public int AccentState;
            public int AccentFlags;
            public int GradientColor;
            public int AnimationId;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct WindowCompositionAttributeData
        {
            public int Attribute;
            public IntPtr Data;
            public int SizeOfData;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct DWM_BLURBEHIND
        {
            public int dwFlags;
            public int fEnable;
            public IntPtr hRgnBlur;
            public int fTransitionOnMaximized;
        }

        private const int DWM_BB_ENABLE = 0x1;
        private const int DWM_BB_BLURREGION = 0x2;
        private const int DWM_BB_TRANSITIONONMAXIMIZED = 0x4;

        [DllImport("user32.dll")]
        private static extern int SetWindowCompositionAttribute(IntPtr hwnd, ref WindowCompositionAttributeData data);

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int dwAttribute, ref int pvAttribute, int cbAttribute);

        [DllImport("dwmapi.dll")]
        private static extern int DwmEnableBlurBehindWindow(IntPtr hwnd, ref DWM_BLURBEHIND pBlurBehind);

        [DllImport("gdi32.dll")]
        private static extern IntPtr CreateRoundRectRgn(int x1, int y1, int x2, int y2, int w, int h);

        [DllImport("gdi32.dll")]
        private static extern bool DeleteObject(IntPtr hObject);

        [DllImport("user32.dll")]
        private static extern bool GetWindowRect(IntPtr hWnd, out RECT rect);

        [DllImport("user32.dll")]
        private static extern int GetWindowLong(IntPtr hWnd, int nIndex);

        [DllImport("kernel32.dll")]
        private static extern IntPtr GetConsoleWindow();

        [DllImport("user32.dll")]
        private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

        [DllImport("kernel32.dll")]
        private static extern uint GetConsoleProcessList(uint[] processList, uint processCount);
    }
}

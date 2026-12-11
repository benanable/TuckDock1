using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Threading;

class Probe
{
    [DllImport("user32.dll")]
    static extern bool GetWindowRect(IntPtr hWnd, out RECT rect);

    [StructLayout(LayoutKind.Sequential)]
    struct RECT { public int Left, Top, Right, Bottom; }

    [STAThread]
    static void Main()
    {
        string log = @"D:\deepseek_harness\desktop\tuckdock\probe\probe.log";
        string shot = @"D:\deepseek_harness\desktop\tuckdock\probe\probe-shot.png";
        File.WriteAllText(log, "START\r\n");

        var app = new Application();
        app.ShutdownMode = ShutdownMode.OnMainWindowClose;

        var win = new Window();
        win.WindowStyle = WindowStyle.None;
        win.AllowsTransparency = true;
        win.Background = Brushes.Transparent;
        win.Topmost = true;
        win.ShowInTaskbar = false;
        win.Width = 900;
        win.Height = 130;
        win.WindowStartupLocation = WindowStartupLocation.CenterScreen;

        var border = new Border();
        border.CornerRadius = new CornerRadius(26);
        border.Background = new SolidColorBrush(Color.FromArgb(235, 14, 18, 26));
        border.BorderBrush = new SolidColorBrush(Color.FromArgb(40, 255, 255, 255));
        border.BorderThickness = new Thickness(1);
        border.Effect = new DropShadowEffect { BlurRadius = 40, ShadowDepth = 0, Opacity = 0.6, Color = Colors.Black };

        var panel = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(16, 12, 16, 12) };
        string[] icons = new string[] { "\U0001F310", "\U0001F4C1", "\U0001F4DD", "\U0001F4CA", "\U0001F4FD" };
        foreach (var icon in icons)
        {
            var b = new Border();
            b.Width = 58;
            b.Height = 58;
            b.CornerRadius = new CornerRadius(14);
            b.Background = new SolidColorBrush(Color.FromArgb(26, 255, 255, 255));
            b.Margin = new Thickness(6, 0, 6, 0);
            var tb = new TextBlock();
            tb.Text = icon;
            tb.FontSize = 26;
            tb.HorizontalAlignment = HorizontalAlignment.Center;
            tb.VerticalAlignment = VerticalAlignment.Center;
            b.Child = tb;
            panel.Children.Add(b);
        }
        border.Child = panel;
        win.Content = border;

        var timer = new DispatcherTimer();
        timer.Interval = TimeSpan.FromSeconds(6);
        timer.Tick += delegate
        {
            try
            {
                var helper = new System.Windows.Interop.WindowInteropHelper(win);
                RECT r;
                GetWindowRect(helper.Handle, out r);
                int w = r.Right - r.Left;
                int h = r.Bottom - r.Top;
                var bmp = new System.Drawing.Bitmap(w, h);
                using (var g = System.Drawing.Graphics.FromImage(bmp))
                {
                    g.CopyFromScreen(r.Left, r.Top, 0, 0, new System.Drawing.Size(w, h));
                }
                bmp.Save(shot, System.Drawing.Imaging.ImageFormat.Png);
                bmp.Dispose();
                File.AppendAllText(log, "SHOT SAVED " + w + "x" + h + "\r\n");
            }
            catch (Exception ex)
            {
                File.AppendAllText(log, "SHOT FAIL: " + ex.Message + "\r\n");
            }
            win.Close();
        };
        timer.Start();

        File.AppendAllText(log, "SHOWING\r\n");
        app.Run(win);
        File.AppendAllText(log, "CLOSED\r\n");
    }
}

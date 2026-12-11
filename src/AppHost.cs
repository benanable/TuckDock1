using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using TuckDock.Views;

namespace TuckDock
{
    static class AppHost
    {
        public static void Run(string[] args)
        {
            bool screenshotMode = args.Length >= 2 && args[0] == "--screenshot";
            string screenshotPath = screenshotMode ? args[1] : null;

            var app = new Application();
            app.ShutdownMode = ShutdownMode.OnMainWindowClose;

            var window = new DockWindow();

            if (screenshotMode)
            {
                var timer = new DispatcherTimer();
                timer.Interval = TimeSpan.FromSeconds(2);
                timer.Tick += delegate
                {
                    timer.Stop();
                    try
                    {
                        SaveWindowRender(window, screenshotPath);
                    }
                    catch
                    {
                        // Ignore; exit anyway.
                    }
                    app.Shutdown();
                };
                timer.Start();
            }

            app.Run(window);
        }

        /// <summary>Render the window content itself to PNG (no screen capture, no desktop leakage).</summary>
        private static void SaveWindowRender(Window window, string path)
        {
            window.UpdateLayout();
            int width = (int)Math.Ceiling(window.ActualWidth);
            int height = (int)Math.Ceiling(window.ActualHeight);
            if (width <= 0 || height <= 0)
            {
                return;
            }

            RenderTargetBitmap bitmap = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
            bitmap.Render(window);

            PngBitmapEncoder encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(bitmap));

            string dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir))
            {
                Directory.CreateDirectory(dir);
            }
            using (FileStream stream = File.Create(path))
            {
                encoder.Save(stream);
            }
        }
    }
}

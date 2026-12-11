using System;
using System.Windows;
using TuckDock.Views;

namespace TuckDock
{
    static class AppHost
    {
        public static void Run(string[] args)
        {
            var app = new Application();
            app.ShutdownMode = ShutdownMode.OnMainWindowClose;

            var window = new DockWindow();
            app.Run(window);
        }
    }
}

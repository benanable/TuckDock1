using System;
using System.Runtime.InteropServices;

namespace TuckDock
{
    static class Program
    {
        [DllImport("kernel32.dll")]
        private static extern IntPtr GetConsoleWindow();

        [DllImport("user32.dll")]
        private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

        [DllImport("user32.dll")]
        private static extern bool SetProcessDPIAware();

        [STAThread]
        static void Main(string[] args)
        {
            // Console subsystem is used because this machine refuses to launch
            // winexe/GUI-subsystem binaries; hide the console window immediately.
            IntPtr console = GetConsoleWindow();
            if (console != IntPtr.Zero)
            {
                ShowWindow(console, 0); // SW_HIDE
            }

            SetProcessDPIAware();
            AppHost.Run(args);
        }
    }
}

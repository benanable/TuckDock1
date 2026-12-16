using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Interop;

namespace TuckDock.Services;

internal static class ShellActions
{
    [StructLayout(LayoutKind.Sequential)]
    private struct Input
    {
        public uint Type;
        public KeyData Data;
    }
    [StructLayout(LayoutKind.Sequential)]
    private struct KeyData
    {
        public ushort Key, Scan;
        public uint Flags, Time;
        public UIntPtr Extra;
        // INPUT 的联合体还需要容下 MOUSEINPUT。
        public uint Padding1, Padding2;
    }
    [DllImport("user32.dll")] private static extern uint SendInput(uint count, Input[] inputs, int size);

    internal static void Keys(params ushort[] keys)
    {
        Input Key(ushort vk, bool up) => new() { Type = 1, Data = new KeyData {
            Key = vk, Flags = (up ? 2u : 0u) | (vk == 0x5b || vk >= 0xad ? 1u : 0u) } };
        var inputs = keys.Select(k => Key(k, false)).Concat(keys.Reverse().Select(k => Key(k, true))).ToArray();
        if (SendInput((uint)inputs.Length, inputs, Marshal.SizeOf<Input>()) != inputs.Length)
            LogService.Warn("系统快捷键未送达");
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Blur { public int Flags, Enable; public IntPtr Region; public int Transition; }
    [DllImport("dwmapi.dll")] private static extern int DwmEnableBlurBehindWindow(IntPtr hwnd, ref Blur blur);
    [DllImport("gdi32.dll")] private static extern IntPtr CreateRoundRectRgn(int x, int y, int w, int h, int rx, int ry);
    [DllImport("gdi32.dll")] private static extern bool DeleteObject(IntPtr handle);

    internal static void Glass(Window window, AppSettings settings)
    {
        if (PresentationSource.FromVisual(window)?.CompositionTarget is not { } target || window.ActualWidth == 0) return;
        double dpi = target.TransformToDevice.M11;
        int diameter = (int)(settings.Radius * 2 * dpi);
        var blur = new Blur { Flags = 1 };
        if (settings.Glass && settings.Alpha > 0)
        {
            int inset = (int)Math.Round(((FrameworkElement)window.Content).Margin.Left * dpi);
            int top = (int)Math.Round(((FrameworkElement)window.Content).Margin.Top * dpi);
            blur.Region = CreateRoundRectRgn(inset, top, (int)(window.ActualWidth * dpi) - inset + 1,
                (int)(window.ActualHeight * dpi) - inset + 1, diameter, diameter);
            if (blur.Region != IntPtr.Zero) { blur.Enable = 1; blur.Flags = 3; }
        }
        try { DwmEnableBlurBehindWindow(new WindowInteropHelper(window).Handle, ref blur); }
        finally { if (blur.Region != IntPtr.Zero) DeleteObject(blur.Region); }
    }
}

internal sealed class AppWindow
{
    internal IntPtr Handle;
    private int _pid;
    internal static IntPtr Foreground => GetForegroundWindow();
    internal bool Live => IsWindowVisible(Handle) && GetWindowThreadProcessId(Handle, out int pid) != 0 && pid == _pid;
    [DllImport("user32.dll")] private static extern bool PostMessage(IntPtr window, uint message, IntPtr w, IntPtr l);

    internal void RequestClose()
    {
        const uint close = 0x0010;
        if (Live) PostMessage(Handle, close, IntPtr.Zero, IntPtr.Zero);
    }
    internal string Title = "", Path = "";
    private delegate bool Callback(IntPtr hwnd, IntPtr data);
    [DllImport("user32.dll")] private static extern bool EnumWindows(Callback callback, IntPtr data);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr hwnd);
    [DllImport("user32.dll")] private static extern IntPtr GetWindow(IntPtr hwnd, uint command);
    [DllImport("user32.dll")] private static extern int GetWindowLong(IntPtr hwnd, int index);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hwnd, out int pid);
    [DllImport("user32.dll", CharSet=CharSet.Unicode)] private static extern int GetWindowText(IntPtr hwnd, StringBuilder text, int length);
    [DllImport("dwmapi.dll")] private static extern int DwmGetWindowAttribute(IntPtr hwnd, int attribute, out int value, int size);
    [DllImport("user32.dll")] private static extern bool ShowWindowAsync(IntPtr hwnd, int command);
    [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr hwnd);
    [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr hwnd);
    [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
    [DllImport("kernel32.dll")] private static extern IntPtr OpenProcess(uint access, bool inherit, int pid);
    [DllImport("kernel32.dll", CharSet=CharSet.Unicode)] private static extern bool QueryFullProcessImageName(IntPtr process, int flags, StringBuilder path, ref int length);
    [DllImport("kernel32.dll")] private static extern bool CloseHandle(IntPtr handle);
    private static readonly int Self = Process.GetCurrentProcess().Id;

    [DllImport("user32.dll")] private static extern bool IsZoomed(IntPtr hwnd);
    [DllImport("user32.dll")] private static extern bool GetClientRect(IntPtr hwnd, out AreaRect rect);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassName(IntPtr hwnd, StringBuilder text, int length);
    [DllImport("dwmapi.dll", EntryPoint = "DwmGetWindowAttribute")] private static extern int ReadFrame(IntPtr hwnd, int key, out AreaRect rect, int size);
    private static long _nextScan;
    private static readonly List<(AreaRect Rect, bool Zoomed)> Frames = new();
    private static bool _fullscreen, _anyOnPrimary;

    // 两个窗口共用一次轻量扫描，不读取应用标题、图标或进程路径。
    internal static (bool Maximized, bool Ordinary, bool Any, bool FullScreen) Coverage(long now, AreaRect area, int width, int height)
    {
        if (now >= _nextScan)
        {
            _nextScan = now + 150;
            Frames.Clear();
            _fullscreen = _anyOnPrimary = false;
            var foreground = GetForegroundWindow();
            var cls = new StringBuilder(128);
            EnumWindows((h, _) => {
                if (!IsWindowVisible(h) || IsIconic(h) || GetWindow(h, 4) != IntPtr.Zero ||
                    (GetWindowLong(h, -20) & 0x80) != 0) return true;
                GetWindowThreadProcessId(h, out int pid);
                if (pid == Self || (DwmGetWindowAttribute(h, 14, out int cloak, 4) == 0 && cloak != 0) ||
                    ReadFrame(h, 9, out var r, 16) != 0 || r.Right <= r.Left || r.Bottom <= r.Top) return true;
                GetClassName(h, cls, cls.Capacity);
                if (cls.ToString() is "Progman" or "WorkerW" or "Shell_TrayWnd" or "Shell_SecondaryTrayWnd"
                    or "TopLevelWindowForOverflowXamlIsland" or "NotifyIconOverflowWindow") return true;
                if (r.Right-r.Left < 10 || r.Bottom-r.Top < 10) return true;
                // 桌面常驻只看主屏。遮挡判断按栏的实际位置，不能先丢弃其他屏幕上的窗口。
                _anyOnPrimary |= DockAvoidance.Overlaps(r, new AreaRect(0, 0, width, height));
                Frames.Add((r, IsZoomed(h)));
                if (h == foreground)
                {
                    int clientH = GetClientRect(h, out var cr) ? cr.Bottom - cr.Top : 0;
                    _fullscreen = DockAvoidance.FullScreen(r, clientH, width, height, IsZoomed(h), (GetWindowLong(h, -16) & 0xc00000) == 0xc00000);
                }
                return true;
            }, IntPtr.Zero);
        }
        bool maximized = false, ordinary = false;
        foreach (var frame in Frames)
            if (DockAvoidance.Overlaps(frame.Rect, area))
            {
                if (frame.Zoomed) maximized = true;
                else ordinary = true;
            }
        return (maximized, ordinary, _anyOnPrimary, _fullscreen);
    }

    internal static bool IsRunning(string path)
    {
        if (!System.IO.Path.IsPathRooted(path)) return false;
        using var self = Process.GetCurrentProcess();
        var processes = Process.GetProcessesByName(System.IO.Path.GetFileNameWithoutExtension(path));
        try
        {
            foreach (var process in processes)
            {
                try
                {
                    if (process.SessionId != self.SessionId) continue;
                    var handle = OpenProcess(0x1000, false, process.Id);
                    if (handle == IntPtr.Zero) continue;
                    try
                    {
                        var name = new StringBuilder(32768);
                        int size = name.Capacity;
                        if (QueryFullProcessImageName(handle, 0, name, ref size) &&
                            name.ToString().Equals(path, StringComparison.OrdinalIgnoreCase)) return true;
                    }
                    finally { CloseHandle(handle); }
                }
                catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception)
                { /* 进程已退出或无权读取，不凭同名判定。 */ }
            }
            return false;
        }
        finally { foreach (var p in processes) p.Dispose(); }
    }

    internal static List<AppWindow> Read()
    {
        var result = new List<AppWindow>();
        EnumWindows((h, _) => {
            if (!IsWindowVisible(h) || GetWindow(h, 4) != IntPtr.Zero || (GetWindowLong(h, -20) & 0x80) != 0) return true;
            GetWindowThreadProcessId(h, out int pid);
            if (pid == Self || pid == 0 || (DwmGetWindowAttribute(h, 14, out int cloak, 4) == 0 && cloak != 0)) return true;
            var text = new StringBuilder(512);
            if (GetWindowText(h, text, text.Capacity) == 0 || text.ToString() == "Program Manager") return true;
            var process = OpenProcess(0x1000, false, pid);
            if (process == IntPtr.Zero) return true;
            try
            {
                var path = new StringBuilder(1024);
                int size = path.Capacity;
                if (QueryFullProcessImageName(process, 0, path, ref size))
                    result.Add(new AppWindow { Handle = h, _pid = pid, Title = text.ToString(), Path = path.ToString() });
            }
            finally { CloseHandle(process); }
            return true;
        }, IntPtr.Zero);
        return result;
    }

    internal void Activate(bool toggle = true)
    {
        if (!Live) return;
        if (GetForegroundWindow() == Handle && !IsIconic(Handle))
        {
            if (toggle) ShowWindowAsync(Handle, 6);
            return;
        }
        if (IsIconic(Handle)) ShowWindowAsync(Handle, 9);
        SetForegroundWindow(Handle);
    }
}

using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace TuckDock.Services;

// DWM 直接将源窗口合成到预览窗。只持有注册句柄，绝不复制或写出源图像。
internal sealed class WindowThumbnail : IDisposable
{
    [StructLayout(LayoutKind.Sequential)]
    private struct Box { internal int Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential)]
    private struct Properties
    {
        internal int Flags;
        internal Box Destination, Source;
        internal byte Opacity;
        internal int Visible, ClientOnly;
    }
    [StructLayout(LayoutKind.Sequential)]
    private struct Dimensions { internal int Width, Height; }
    [DllImport("dwmapi.dll")] private static extern int DwmRegisterThumbnail(IntPtr target, IntPtr source, out IntPtr handle);
    [DllImport("dwmapi.dll")] private static extern int DwmQueryThumbnailSourceSize(IntPtr handle, out Dimensions size);
    [DllImport("dwmapi.dll")] private static extern int DwmUpdateThumbnailProperties(IntPtr handle, ref Properties properties);
    [DllImport("dwmapi.dll")] private static extern int DwmUnregisterThumbnail(IntPtr handle);
    private IntPtr _handle;

    internal static WindowThumbnail? Attach(Window panel, FrameworkElement slot, AppWindow source)
    {
        if (!source.Live || slot.ActualHeight < 1 || slot.ActualWidth < 1) return null;
        var top = slot.PointToScreen(new Point()) - panel.PointToScreen(new Point());
        var space = slot.PointToScreen(new Point(slot.ActualWidth, slot.ActualHeight)) - slot.PointToScreen(new Point());
        var target = new WindowInteropHelper(panel).Handle;
        if (DwmRegisterThumbnail(target, source.Handle, out var handle) != 0) return null;
        if (DwmQueryThumbnailSourceSize(handle, out var size) == 0 && size.Width > 0 && size.Height > 0)
        {
            double scale = Math.Min(space.X / size.Width, space.Y / size.Height);
            int w = (int)Math.Round(size.Width * scale), h = (int)Math.Round(size.Height * scale);
            int x = (int)Math.Round(top.X + (space.X - w) / 2);
            int y = (int)Math.Round(top.Y + (space.Y - h) / 2);
            const int destination = 1, visible = 8;
            var properties = new Properties { Flags = destination | visible, Visible = 1,
                Destination = new Box { Left = x, Top = y, Right = x + w, Bottom = y + h } };
            if (DwmUpdateThumbnailProperties(handle, ref properties) == 0)
                return new WindowThumbnail { _handle = handle };
        }
        DwmUnregisterThumbnail(handle);
        return null;
    }

    /// <summary>翻页、关闭或失去源窗口时释放 DWM 注册。</summary>
    public void Dispose()
    {
        if (_handle == IntPtr.Zero) return;
        DwmUnregisterThumbnail(_handle);
        _handle = IntPtr.Zero;
    }
}

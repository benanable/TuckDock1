using System;
using System.Runtime.InteropServices;
using System.Windows.Interop;
using TuckDock.Services;

namespace TuckDock.Views;

// Some windows (including the taskbar) don't take focus. Observe button presses
// only while the folder is open. Never capture, consume or replay a click.
internal sealed class OutsideClickMonitor : IDisposable
{
    private readonly HwndSource _source;
    private readonly IntPtr _dock;
    private readonly Action _outside;
    private bool _registered;
    private const uint InputSink = 0x100, Remove = 1, ReadInput = 0x10000003;
    private const int WmInput = 0xff, Root = 2, ButtonDown = 0x155;
    private static readonly uint PacketSize = (uint)Marshal.SizeOf<MousePacket>();

    internal OutsideClickMonitor(IntPtr folder, IntPtr dock, Action outside)
    {
        _source = HwndSource.FromHwnd(folder);
        _dock = dock;
        _outside = outside;
        _registered = Register(InputSink, folder);
        if (_registered) _source.AddHook(Observe);
        else LogService.Warn("无法监听外部点击，使用窗口失焦与 Dock 点击收起文件夹。");
    }

    public void Dispose()
    {
        if (!_registered) return;
        _registered = false;
        if (!_source.IsDisposed) _source.RemoveHook(Observe);
        if (!Register(Remove, IntPtr.Zero)) LogService.Warn("注销文件夹鼠标监听失败。");
    }

    private IntPtr Observe(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (message != WmInput) return IntPtr.Zero;
        uint size = PacketSize;
        if (GetRawInputData(lParam, ReadInput, out var packet, ref size, (uint)(8 + IntPtr.Size * 2)) == PacketSize &&
            packet.Type == 0 && (packet.Buttons & ButtonDown) != 0)
        {
            uint pos = GetMessagePos();
            var point = new Point { X = (short)pos, Y = (short)(pos >> 16) };
            CheckTarget(GetAncestor(WindowFromPoint(point), Root));
        }
        return IntPtr.Zero;
    }

    internal void CheckTarget(IntPtr target)
    {
        // Dock clicks are handled after release so that dragging into a folder still works.
        if (_registered && target != IntPtr.Zero && target != _source.Handle && target != _dock) _outside();
    }

    private static bool Register(uint flags, IntPtr target)
    {
        var mouse = new Device { Page = 1, Usage = 2, Flags = flags, Target = target };
        return RegisterRawInputDevices(ref mouse, 1, (uint)Marshal.SizeOf<Device>());
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Point { internal int X, Y; }

    [StructLayout(LayoutKind.Sequential)]
    private struct Device { internal ushort Page, Usage; internal uint Flags; internal IntPtr Target; }

    // RAWINPUTHEADER followed by RAWMOUSE. The button union is DWORD-aligned.
    [StructLayout(LayoutKind.Sequential)]
    private struct MousePacket
    {
        internal uint Type, Size;
        internal IntPtr Device, Param;
        internal uint FlagsAndPadding;
        internal ushort Buttons, Data;
        internal uint RawButtons;
        internal int X, Y;
        internal uint Extra;
    }

    [DllImport("user32.dll")] private static extern bool RegisterRawInputDevices(ref Device device, uint count, uint size);
    [DllImport("user32.dll")] private static extern uint GetRawInputData(IntPtr input, uint command, out MousePacket packet, ref uint size, uint header);
    [DllImport("user32.dll")] private static extern uint GetMessagePos();
    [DllImport("user32.dll")] private static extern IntPtr WindowFromPoint(Point point);
    [DllImport("user32.dll")] private static extern IntPtr GetAncestor(IntPtr window, int flags);
}

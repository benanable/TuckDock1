using System;

namespace TuckDock.Services;

// RAWMOUSE 的五组按下、松开标记交替排列。只有同一按键在外部完成点击才收起。
internal sealed class FolderClick(IntPtr folder, IntPtr dock)
{
    private const int DownMask = 0x155;
    private int _pressedOutside;

    internal bool ShouldClose(IntPtr target, int buttons, IntPtr preview = default)
    {
        bool outside = target != IntPtr.Zero && target != folder && target != dock && target != preview;
        int down = buttons & DownMask;
        int up = (buttons >> 1) & DownMask;
        _pressedOutside = (_pressedOutside & ~down) | (outside ? down : 0);
        bool close = outside && (_pressedOutside & up) != 0;
        _pressedOutside &= ~up;
        return close;
    }
}

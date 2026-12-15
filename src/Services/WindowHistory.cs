using System;
using System.Collections.Generic;
using System.Linq;

namespace TuckDock.Services;

// 只保存近期窗口句柄。决策始终以点击时仍存在的候选窗口为准。
internal sealed class WindowHistory
{
    private readonly List<IntPtr> _recent = new();

    internal void Visit(IntPtr handle)
    {
        if (handle == IntPtr.Zero) return;
        _recent.Remove(handle);
        _recent.Insert(0, handle);
        if (_recent.Count > 256) _recent.RemoveAt(256);
    }

    internal IntPtr Choose(IntPtr[] live, IntPtr foreground)
    {
        if (live.Contains(foreground)) return IntPtr.Zero;
        foreach (var handle in _recent)
            if (live.Contains(handle)) return handle;
        return live.FirstOrDefault();
    }

    internal static IntPtr Step(IntPtr[] live, IntPtr current, int delta)
    {
        if (live.Length < 2 || delta == 0) return IntPtr.Zero;
        int index = Array.IndexOf(live, current);
        if (index < 0) return live[0];
        return live[(index - Math.Sign(delta) + live.Length) % live.Length];
    }
}

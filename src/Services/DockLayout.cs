using System;

namespace TuckDock.Services;

// 只分配格数。调用方始终保留完整顺序，宽度变化不修改固定列表。
internal readonly struct DockLayout(int size, int tools, int pins, int running, bool more)
{
    internal readonly int Size = size, Tools = tools, Pins = pins, Running = running;
    internal readonly bool More = more;

    internal static DockLayout Fit(double width, int size, int minimum, int gap, int tools, int pins, int running)
    {
        int total = tools + pins + running;
        if (total == 0) return new(size, tools, pins, running, false);
        int floor = Math.Min(size, Math.Max(size - 8, minimum));
        int fit = (int)Math.Floor((width + gap) / total) - gap;
        if (fit >= floor) return new(Math.Min(fit, size), tools, pins, running, false);
        int capacity = (int)Math.Floor((width + gap) / (floor + gap));
        int visibleTools = Math.Min(tools, Math.Max(0, capacity - 1));
        int slots = Math.Max(0, capacity - visibleTools - 1);
        int visiblePins = Math.Min(slots, pins);
        return new(floor, visibleTools, visiblePins, slots - visiblePins, true);
    }
}

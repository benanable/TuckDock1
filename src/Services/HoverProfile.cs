using System;

namespace TuckDock.Services;

internal static class HoverProfile
{
    // 距离以相邻中心间距为单位。末端淡出到零，避免远处突然跳变。
    internal static double Weight(double distance, int style, int influence)
    {
        if (style == 0) return distance <= .75 ? 1 : 0;
        if (distance >= 3) return 0;
        double sigma = (style == 1 ? .41 : .64) + .004 * influence;
        double d = distance / sigma;
        return Math.Exp(-.5 * d * d) * Math.Min(1, 3 - distance);
    }
}

internal struct HoverSpring
{
    internal double Value { get; private set; }
    private double _speed;

    // 临界阻尼的解析解。重新指向另一图标时保留位移和速度。
    internal bool Advance(double target, double seconds, int durationMs)
    {
        double omega = 4900.0 / Math.Max(1, durationMs);
        double delta = Value - target, slope = _speed + omega * delta;
        double decay = Math.Exp(-omega * seconds);
        Value = target + (delta + slope * seconds) * decay;
        _speed = (_speed - omega * slope * seconds) * decay;
        if (Math.Abs(Value - target) > .0005 || Math.Abs(_speed) > .01) return true;
        Value = target;
        _speed = 0;
        return false;
    }
}

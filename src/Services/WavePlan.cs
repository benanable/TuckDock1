using System;

namespace TuckDock.Services;

// 排序按离起点的距离，收起时逆序。限制整段时长，不让长栏末尾的应用一直等待。
internal sealed class WavePlan
{
    private readonly double _origin, _first, _steps, _interval;
    private readonly bool _enter;
    internal double Duration { get; }
    internal double Total { get; }

    internal WavePlan(AppSettings s, int count, int pointer, bool entering)
    {
        _enter = entering;
        int last = Math.Max(0, count - 1);
        _origin = s.Direction switch { 0 => 0, 1 => last / 2.0, _ => Math.Max(0, Math.Min(last, pointer)) };
        _first = _origin % 1;
        _steps = Math.Max(_origin, last - _origin) - _first;
        double speed = s.Speed / 100.0;
        Duration = (entering ? 360 : 260) / speed;
        double cap = entering ? 800 : 650;
        _interval = Math.Min(s.Stagger * (entering ? 1 : 30.0 / 35) / speed, (cap - Duration) / Math.Max(1, _steps));
        Total = Math.Min(cap, Duration + _steps * _interval);
    }

    internal double Delay(int i)
    {
        double distance = Math.Abs(i - _origin) - _first;
        return (_enter ? distance : _steps - distance) * _interval;
    }
}

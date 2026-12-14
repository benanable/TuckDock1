namespace TuckDock.Services;

/// <summary>使用物理屏幕坐标与单调毫秒时钟。主栏和状态区各自记录触底、停留时间。</summary>
internal sealed class DockAvoidance
{
    private long? _edgeSince;
    private long _contact;
    internal void Reset(long now) { _edgeSince = null; _contact = now; }

    internal static bool Overlaps(AreaRect a, AreaRect b) =>
        a.Left < b.Right && a.Right > b.Left && a.Top < b.Bottom && a.Bottom > b.Top;

    internal static bool FullScreen(AreaRect r, int width, int height, bool zoomed, bool caption) =>
        r.Left <= 0 && r.Top <= 0 && r.Right >= width && r.Bottom >= height && !zoomed && !caption;

    internal static bool Dodge(AppSettings? p, bool smart, bool maximized, bool ordinary, bool any) =>
        !smart || (maximized && (p?.DodgeMaximized ?? true)) || (ordinary && (p?.DodgeWindows ?? true))
        || (!any && p?.KeepDesktop == false);

    internal bool Show(long now, bool expanded, bool edge, bool over, bool busy,
        bool shouldHide, bool fullScreen, int delay, int dwell = 150)
    {
        if (fullScreen) { Reset(now); return false; }
        if (!shouldHide || busy) { Reset(now); return true; }
        if (!edge) _edgeSince = null;
        else _edgeSince ??= now;
        if (!expanded) return _edgeSince.HasValue && now - _edgeSince.Value >= dwell;
        if (over || edge) _contact = now;
        return now - _contact < delay;
    }
}

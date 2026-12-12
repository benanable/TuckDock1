using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace TuckDock.Views;

/// <summary>
/// Dock 自动隐藏（c5）。
///
/// 行为：鼠标到达屏幕底边时滑出；离开 Dock 区域一段时间后收回，
/// 收起时只在屏幕底部留一条极窄的「触底条」，并开启鼠标穿透，
/// 不挡用户点击任务栏或窗口。
///
/// 用 Win32 GetCursorPos 轮询而不是 WPF 鼠标事件：Dock 收起后不可见，
/// 收不到鼠标进入事件，只能按全局光标位置判断。
/// </summary>
public class AutoHideController : IDisposable
{
    private const int PollIntervalMs = 100;
    private const int HideDelayMs = 700;
    private const double EdgeTriggerPixels = 2;   // 光标到底边多少 DIP 内算「触底」
    private const double PeekPixels = 4;          // 收起时露在屏幕内的像素，作为触底提示
    private const int AnimationMs = 220;

    private readonly Window _window;
    private readonly DispatcherTimer _timer;
    private bool _expanded = true;
    private bool _disposed;
    private DateTime _leftAt = DateTime.MinValue;
    private bool _clickThrough;

    public AutoHideController(Window window)
    {
        _window = window;

        _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(PollIntervalMs) };
        _timer.Tick += (_, _) => Poll();
        _timer.Start();
    }

    /// <summary>是否启用自动隐藏（托盘/设置可切换）。</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>当前是否处于展开状态。</summary>
    public bool IsExpanded => _expanded;

    /// <summary>展开到屏幕底部常驻位置。</summary>
    public void Expand(bool animate = true)
    {
        if (_expanded && !_clickThrough)
        {
            return;
        }

        _expanded = true;
        SetClickThrough(false);
        MoveTo(DockTop(), animate);
        Console.Error.WriteLine("autohide: expanded");
    }

    /// <summary>收起到屏幕底部，只留一条触底提示。</summary>
    public void Collapse(bool animate = true)
    {
        if (!_expanded)
        {
            return;
        }

        _expanded = false;
        MoveTo(PeekTop(), animate);
        Console.Error.WriteLine("autohide: collapsed");
        // 等动画结束再开穿透，避免动画中闪烁。
        _window.Dispatcher.BeginInvoke(new Action(() => SetClickThrough(true)),
            DispatcherPriority.Background);
    }

    private void Poll()
    {
        if (_disposed || !_window.IsVisible)
        {
            return;
        }

        if (!TryGetCursor(out Point cursorInDips))
        {
            return;
        }

        Rect work = SystemParameters.WorkArea;

        if (!Enabled)
        {
            if (!_expanded)
            {
                _expanded = true;
                SetClickThrough(false);
                MoveTo(DockTop(), animate: false);
            }
            return;
        }

        bool atBottomEdge = cursorInDips.Y >= work.Bottom - EdgeTriggerPixels;
        bool overDock = _window.IsVisible
            && cursorInDips.X >= _window.Left - 40
            && cursorInDips.X <= _window.Left + _window.ActualWidth + 40
            && cursorInDips.Y >= _window.Top - 20;

        if (atBottomEdge && !_expanded)
        {
            Expand();
            _leftAt = DateTime.MinValue;
            return;
        }

        if (_expanded && !overDock && !atBottomEdge)
        {
            if (_leftAt == DateTime.MinValue)
            {
                _leftAt = DateTime.UtcNow;
            }
            else if ((DateTime.UtcNow - _leftAt).TotalMilliseconds >= HideDelayMs)
            {
                Collapse();
                _leftAt = DateTime.MinValue;
            }
        }
        else if (overDock || atBottomEdge)
        {
            _leftAt = DateTime.MinValue;
        }
    }

    private double DockTop() => SystemParameters.WorkArea.Bottom - _window.ActualHeight - 12;

    private double PeekTop() => SystemParameters.WorkArea.Bottom - PeekPixels;

    private void MoveTo(double top, bool animate)
    {
        if (!animate)
        {
            _window.BeginAnimation(Window.TopProperty, null);
            _window.Top = top;
            return;
        }

        var animation = new DoubleAnimation(top, TimeSpan.FromMilliseconds(AnimationMs))
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut },
        };
        _window.BeginAnimation(Window.TopProperty, animation);
    }

    private bool TryGetCursor(out Point cursorInDips)
    {
        cursorInDips = default;
        if (!GetCursorPos(out POINT p))
        {
            return false;
        }

        // 物理像素 → DIP，保证与 WPF 的 Window.Top 同一坐标系。
        PresentationSource? source = PresentationSource.FromVisual(_window);
        if (source?.CompositionTarget is null)
        {
            cursorInDips = new Point(p.X, p.Y);
            return true;
        }

        Matrix transform = source.CompositionTarget.TransformFromDevice;
        cursorInDips = transform.Transform(new Point(p.X, p.Y));
        return true;
    }

    private void SetClickThrough(bool enabled)
    {
        if (_clickThrough == enabled)
        {
            return;
        }

        _clickThrough = enabled;
        IntPtr hwnd = new System.Windows.Interop.WindowInteropHelper(_window).Handle;
        if (hwnd == IntPtr.Zero)
        {
            return;
        }

        int exStyle = GetWindowLong(hwnd, GWL_EXSTYLE);
        exStyle = enabled
            ? exStyle | WS_EX_TRANSPARENT
            : exStyle & ~WS_EX_TRANSPARENT;
        SetWindowLong(hwnd, GWL_EXSTYLE, exStyle);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }
        _disposed = true;
        _timer.Stop();
    }

    private const int GWL_EXSTYLE = -20;
    private const int WS_EX_TRANSPARENT = 0x20;

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT
    {
        public int X;
        public int Y;
    }

    [DllImport("user32.dll")]
    private static extern bool GetCursorPos(out POINT lpPoint);

    [DllImport("user32.dll")]
    private static extern int GetWindowLong(IntPtr hWnd, int nIndex);

    [DllImport("user32.dll")]
    private static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);
}

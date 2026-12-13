using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

namespace TuckDock.Views;

/// <summary>
/// Dock 自动隐藏（c11，覆盖 c5 的时序）。
///
/// 行为：平时完全隐藏；鼠标触及屏幕「物理底边」热区即弹出；弹出后外框贴物理底边不动，
/// 入场动效落在图标上（由 <see cref="Expanded"/> 事件通知 Dock 逐个水滴弹出）；
/// 弹出后连续 60 秒鼠标未接触 Dock 区域则自动收回。
///
/// 关键点：
/// - 隐藏任务栏不会改变 SystemParameters.WorkArea，定位/热区一律按屏幕物理底边判定。
/// - 用 Win32 GetCursorPos 全局轮询：Dock 收起后不可见，收不到 WPF 鼠标事件。
/// - 子窗口（文件夹/搜索/设置）打开期间视为「接触」，由 <see cref="ContactOverride"/> 告知。
/// </summary>
public class AutoHideController : IDisposable
{
    private const int PollIntervalMs = 100;
    public int IdleHideMs { get; set; } = 60_000;
    public bool RightAligned { get; set; }
    public bool AboveTaskbar { get; set; }
    public bool Suspended { get; set; }
    private const double EdgeTriggerPixels = 2;   // 光标到物理底边多少 DIP 内算「触底」

    private readonly Window _window;
    private readonly DispatcherTimer _timer;
    private bool _expanded = true;
    private bool _disposed;
    private DateTime _lastContact = DateTime.UtcNow;
    private bool _clickThrough;

    public AutoHideController(Window window)
    {
        _window = window;
        _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(PollIntervalMs) };
        _timer.Tick += (_, _) => Poll();
        _timer.Start();
    }

    /// <summary>是否启用自动隐藏。开启=隐藏/触底弹出/60 秒收回（默认）；关闭=始终显示。</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>当前是否处于展开状态。</summary>
    public bool IsExpanded => _expanded;

    /// <summary>每次弹出时触发（Dock 订阅它播放图标水滴入场）。</summary>
    public event Action? Expanded;

    /// <summary>返回 true 表示当前应视为「接触」（如有子窗口打开），此时不计时收回。</summary>
    public Func<bool>? ContactOverride { get; set; }

    /// <summary>弹出：显示窗口、贴物理底边、触发入场动效。外框本身不做纵向位移。</summary>
    public void Expand(bool playEntrance = true)
    {
        if (_expanded && _window.IsVisible)
        {
            return;
        }

        _expanded = true;
        _lastContact = DateTime.UtcNow;
        SetClickThrough(false);

        if (!_window.IsVisible)
        {
            _window.Show();
        }

        PositionAtBottom();

        if (playEntrance)
        {
            Expanded?.Invoke();
        }
    }

    /// <summary>收回：完全隐藏窗口（不留提示条）。</summary>
    public void Collapse()
    {
        if (!_expanded)
        {
            return;
        }

        _expanded = false;
        SetClickThrough(false);
        _window.Hide();
    }

    /// <summary>把窗口放到屏幕物理底边水平居中（不避让任务栏、不留间隙）。内容变化后需重调。</summary>
    public void PositionAtBottom()
    {
        _window.UpdateLayout();
        Size screen = ScreenSizeDips();
        _window.Left = RightAligned ? Math.Max(0, screen.Width - _window.ActualWidth - 8) : (screen.Width - _window.ActualWidth) / 2;
        _window.Top = (AboveTaskbar ? SystemParameters.WorkArea.Bottom : screen.Height) - _window.ActualHeight;
    }

    private void Poll()
    {
        if (_disposed || Suspended || !TryGetCursor(out Point cursor))
        {
            return;
        }

        // 关闭自动隐藏 = 始终显示。
        if (!Enabled)
        {
            Expand(playEntrance: false);
            return;
        }

        double bottom = ScreenSizeDips().Height;
        bool atBottomEdge = cursor.Y >= bottom - EdgeTriggerPixels &&
            (!RightAligned || cursor.X >= _window.Left - 20);
        bool overDock = _expanded
            && _window.IsVisible
            && cursor.X >= _window.Left - 40
            && cursor.X <= _window.Left + _window.ActualWidth + 40
            && cursor.Y >= _window.Top - 20;
        bool contact = overDock || atBottomEdge || (ContactOverride?.Invoke() ?? false);

        if (!_expanded)
        {
            if (atBottomEdge)
            {
                Expand();
            }
            return;
        }

        if (contact)
        {
            _lastContact = DateTime.UtcNow;
        }
        else if ((DateTime.UtcNow - _lastContact).TotalMilliseconds >= IdleHideMs)
        {
            Collapse();
        }
    }

    /// <summary>屏幕物理尺寸（DIP）。优先用设备->DIP 变换换算 GetSystemMetrics 的物理像素。</summary>
    private Size ScreenSizeDips()
    {
        int physicalW = GetSystemMetrics(SM_CXSCREEN);
        int physicalH = GetSystemMetrics(SM_CYSCREEN);

        PresentationSource? source = PresentationSource.FromVisual(_window);
        if (source?.CompositionTarget is not null)
        {
            Matrix fromDevice = source.CompositionTarget.TransformFromDevice;
            Point topLeft = fromDevice.Transform(new Point(0, 0));
            Point bottomRight = fromDevice.Transform(new Point(physicalW, physicalH));
            return new Size(bottomRight.X - topLeft.X, bottomRight.Y - topLeft.Y);
        }

        return new Size(SystemParameters.PrimaryScreenWidth, SystemParameters.PrimaryScreenHeight);
    }

    private bool TryGetCursor(out Point cursorInDips)
    {
        cursorInDips = default;
        if (!GetCursorPos(out POINT p))
        {
            return false;
        }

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
        IntPtr hwnd = new WindowInteropHelper(_window).Handle;
        if (hwnd == IntPtr.Zero)
        {
            return;
        }

        int exStyle = GetWindowLong(hwnd, GWL_EXSTYLE);
        exStyle = enabled ? exStyle | WS_EX_TRANSPARENT : exStyle & ~WS_EX_TRANSPARENT;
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
    private const int SM_CXSCREEN = 0;
    private const int SM_CYSCREEN = 1;

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT
    {
        public int X;
        public int Y;
    }

    [DllImport("user32.dll")]
    private static extern bool GetCursorPos(out POINT lpPoint);

    [DllImport("user32.dll")]
    private static extern int GetSystemMetrics(int nIndex);

    [DllImport("user32.dll")]
    private static extern int GetWindowLong(IntPtr hWnd, int nIndex);

    [DllImport("user32.dll")]
    private static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);
}

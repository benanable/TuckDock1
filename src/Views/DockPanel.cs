using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Linq;
using TuckDock.Services;

namespace TuckDock.Views;

/// <summary>固定每个入口的占位与命中范围，只变换图像，不移动运行指示点。</summary>
public class DockPanel : Panel
{
    public double BaseSize { get; set; } = 50;
    public double Spacing { get; set; } = 8;
    public double MaxScale { get; set; } = 1.28;
    private readonly HoverMotion _hover;
    public DockPanel() => _hover = new HoverMotion(this, false);
    internal int AfterTools, BeforeRunning;
    internal System.Windows.Media.Brush Divider = System.Windows.Media.Brushes.SlateGray;

    protected override void OnRender(System.Windows.Media.DrawingContext dc)
    {
        base.OnRender(dc);
        void Draw(int index)
        {
            if (index <= 0 || index >= InternalChildren.Count) return;
            var tile = InternalChildren[index];
            double x = System.Windows.Media.VisualTreeHelper.GetOffset(tile).X - Spacing / 2;
            dc.DrawRoundedRectangle(Divider, null, new Rect(x - .5, ActualHeight * .19, 1, ActualHeight * .62), .5, .5);
        }
        Draw(AfterTools);
        if (BeforeRunning != AfterTools) Draw(BeforeRunning);
    }

    private double _topAllowance;
    internal bool HasPointer => _hover.HasPointer;

    internal void TrackPointer(Point point)
    {
        // 只有从图标区抬起鼠标时才容许越过上沿，不扩大可点击区域。
        double top = HasPointer ? -_topAllowance : 0;
        if (point.X >= 0 && point.X <= ActualWidth && point.Y >= top && point.Y <= ActualHeight + (HasPointer ? 2 : 0))
            SetPointer(point.X);
        else LeavePointer();
    }

    internal void BindHover(AppSettings prefs)
    {
        // 图像有 3px 内边距。图标很密时限制视觉放大，保持相邻点击区不变。
        double pitch = BaseSize + Spacing;
        double cap = Math.Max(0, (pitch - 1) / (BaseSize - 6) - 1);
        double zoom = Math.Min(MaxScale - 1, cap * (prefs.HoverStyle == 2 ? 1.15 : 1.45));
        _topAllowance = prefs.Lift + BaseSize * zoom / 2 + 2;
        _hover.Bind(Children.Cast<Border>(), prefs, pitch, zoom, prefs.Lift);
    }

    /// <summary>以面板内的横坐标更新悬停目标。</summary>
    public void SetPointer(double x) => _hover.PointAt(new Point(x, 0));
    internal void LeavePointer() => _hover.Leave();

    /// <summary>拖动或交互开始时清除悬停效果。</summary>
    public void ClearPointer() => _hover.Reset();

    protected override Size MeasureOverride(Size availableSize)
    {
        foreach (UIElement child in InternalChildren) child.Measure(new Size(BaseSize, BaseSize));
        return new Size(Math.Max(0, InternalChildren.Count * (BaseSize + Spacing) - Spacing), BaseSize);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        for (int i = 0; i < InternalChildren.Count; i++)
            InternalChildren[i].Arrange(new Rect(i * (BaseSize + Spacing), 0, BaseSize, BaseSize));
        return finalSize;
    }
}

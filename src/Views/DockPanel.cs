using System;
using System.Windows;
using System.Windows.Controls;

namespace TuckDock.Views;

/// <summary>
/// Dock 图标布局面板（c6）。
///
/// macOS 风格「相邻挤压」：悬停某个图标时，它会放大，左右相邻的图标
/// 按距离衰减地一起放大，从而把整排图标横向撑开、产生挤压感。
///
/// 关键点：放大不能只靠 RenderTransform —— 那只是把图形画大，
/// 不参与布局，邻居不会被推开。这里在 Measure/Arrange 里直接按
/// 缩放后的尺寸排版，才能实现真正的挤压。
/// </summary>
public class DockPanel : Panel
{
    public double BaseSize { get; set; } = 50;
    public double Spacing { get; set; } = 8;
    public double MaxScale { get; set; } = 1.28;
    private const double Influence = 2.2; // 影响范围 = BaseSize * 这个系数

    private double _mouseX = double.NaN;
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

    /// <summary>鼠标在面板内的横坐标（DIP）。NaN 表示未悬停。</summary>
    public void SetPointer(double x)
    {
        if (Math.Abs(x - _mouseX) < 0.5 || (double.IsNaN(x) && double.IsNaN(_mouseX)))
        {
            return;
        }

        _mouseX = x;
        InvalidateMeasure();
        InvalidateArrange();
    }

    public void ClearPointer()
    {
        if (double.IsNaN(_mouseX))
        {
            return;
        }

        _mouseX = double.NaN;
        InvalidateMeasure();
        InvalidateArrange();
    }

    private double ScaleFor(int index)
    {
        if (double.IsNaN(_mouseX))
        {
            return 1.0;
        }

        double center = index * (BaseSize + Spacing) + BaseSize / 2;
        double distance = Math.Abs(center - _mouseX);
        double ratio = 1.0 - distance / (BaseSize * Influence);

        if (ratio <= 0)
        {
            return 1.0;
        }

        return 1.0 + (MaxScale - 1.0) * ratio * ratio;
    }


    protected override Size MeasureOverride(Size availableSize)
    {
        double width = 0;
        double maxHeight = BaseSize;

        for (int i = 0; i < InternalChildren.Count; i++)
        {
            UIElement child = InternalChildren[i];
            double scale = ScaleFor(i);
            double size = BaseSize * scale;

            child.Measure(new Size(size, size));

            width += size;
            if (i > 0)
            {
                width += Spacing;
            }
            maxHeight = Math.Max(maxHeight, size);
        }

        return new Size(width, maxHeight);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        double x = 0;
        double maxHeight = 0;

        for (int i = 0; i < InternalChildren.Count; i++)
        {
            UIElement child = InternalChildren[i];
            double scale = ScaleFor(i);
            double size = BaseSize * scale;
            double top = (finalSize.Height - size) / 2;

            child.Arrange(new Rect(x, top, size, size));

            x += size;
            if (i + 1 < InternalChildren.Count)
            {
                x += Spacing;
            }
            maxHeight = Math.Max(maxHeight, size);
        }

        return new Size(Math.Max(finalSize.Width, x), Math.Max(finalSize.Height, maxHeight));
    }
}

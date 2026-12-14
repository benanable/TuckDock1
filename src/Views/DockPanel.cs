using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace TuckDock.Views;

/// <summary>固定每个入口的占位与命中范围，只变换图像，不移动运行指示点。</summary>
public class DockPanel : Panel
{
    public double BaseSize { get; set; } = 50;
    public double Spacing { get; set; } = 8;
    public double MaxScale { get; set; } = 1.28;
    private Border? _active;
    internal double Lift = 6;
    internal int HoverMs = 160;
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

    public void SetPointer(double x)
    {
        int index = (int)(x / (BaseSize + Spacing));
        var next = x >= 0 && index < Children.Count && x - index * (BaseSize + Spacing) <= BaseSize
            ? Children[index] as Border : null;
        if (next == _active) return;
        ClearPointer();
        if (next == null || MaxScale <= 1 && Lift == 0) return;
        _active = next;
        SetZIndex(next, 1);
        Magnify(next, MaxScale, Lift, HoverMs);
    }

    public void ClearPointer()
    {
        if (_active == null) return;
        SetZIndex(_active, 0);
        Magnify(_active, 1, 0, HoverMs + 20);
        _active = null;
    }

    internal static void Magnify(Border tile, double factor, double lift, int ms)
    {
        // 运行中的图标多一层包裹，第二个子元素为指示点。
        var content = tile.Child is Decorator layer && layer.GetType() == typeof(Decorator) ? layer.Child : tile.Child;
        var art = content is Grid { Name: "RunningIcon" } grid ? grid.Children[0] : content;
        if (art.RenderTransform is not TransformGroup group)
        {
            art.RenderTransformOrigin = new Point(.5, .5);
            art.RenderTransform = group = new TransformGroup { Children = { new ScaleTransform(), new TranslateTransform() } };
        }
        var scale = (ScaleTransform)group.Children[0];
        var move = (TranslateTransform)group.Children[1];
        DoubleAnimation To(double value) => new(value, TimeSpan.FromMilliseconds(ms))
            { EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut } };
        scale.BeginAnimation(ScaleTransform.ScaleXProperty, To(factor));
        scale.BeginAnimation(ScaleTransform.ScaleYProperty, To(factor));
        move.BeginAnimation(TranslateTransform.YProperty, To(-lift));
    }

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

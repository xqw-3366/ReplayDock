using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace ReplayDock;

/// <summary>Static optical material sampling only our own vector light field.</summary>
public sealed class LiquidGlass : Border
{
    public static readonly DependencyProperty BackdropProperty = DependencyProperty.Register(
        nameof(Backdrop), typeof(FrameworkElement), typeof(LiquidGlass),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));
    public FrameworkElement? Backdrop { get => (FrameworkElement?)GetValue(BackdropProperty); set => SetValue(BackdropProperty, value); }
    public LiquidGlass() { Loaded += (_, _) => InvalidateVisual(); }
    protected override void OnRender(DrawingContext dc)
    {
        var bounds = new Rect(RenderSize);
        double radius = CornerRadius.TopLeft;
        var outline = new RectangleGeometry(bounds, radius, radius);
        if (Backdrop is { ActualWidth: > 0, ActualHeight: > 0 } scene && ActualWidth > 12 && ActualHeight > 12)
        {
            var view = TransformToVisual(scene).TransformBounds(bounds);
            VisualBrush Sample(Rect area) => new(scene) { ViewboxUnits = BrushMappingMode.Absolute, Viewbox = area, Stretch = Stretch.Fill, AlignmentX = AlignmentX.Left, AlignmentY = AlignmentY.Top };
            dc.PushClip(outline);
            dc.PushOpacity(.38); dc.DrawRectangle(Sample(view), null, bounds); dc.Pop();
            // A compressed sample in the edge band bends the light-field contours.
            var inset = bounds; inset.Inflate(-6, -6);
            var edge = new CombinedGeometry(GeometryCombineMode.Exclude, outline, new RectangleGeometry(inset, Math.Max(0, radius - 6), Math.Max(0, radius - 6)));
            var lens = view; lens.Inflate(-view.Width * .045, -view.Height * .045);
            dc.PushClip(edge); dc.PushOpacity(.48); dc.DrawRectangle(Sample(lens), null, bounds); dc.Pop(); dc.Pop(); dc.Pop();
        }
        base.OnRender(dc);
        var rim = new LinearGradientBrush();
        rim.StartPoint = new Point(0, 0); rim.EndPoint = new Point(.7, 1);
        rim.GradientStops.Add(new(Color.FromArgb(240, 255, 255, 255), 0));
        rim.GradientStops.Add(new(Color.FromArgb(50, 255, 255, 255), .4));
        rim.GradientStops.Add(new(Color.FromArgb(190, 255, 255, 255), 1)); rim.Freeze();
        var inside = bounds; inside.Inflate(-1.5, -1.5);
        if (inside.Width > 0 && inside.Height > 0) dc.DrawRoundedRectangle(null, new Pen(rim, 1), inside, Math.Max(0, radius - 1.5), Math.Max(0, radius - 1.5));
    }
}

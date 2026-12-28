using System.Windows;
using System.Windows.Media;

namespace ReplayDock;

// One 24-unit line icon vocabulary. All symbols use the same stroke and no bitmap assets.
public sealed class LineIcon : FrameworkElement
{
    public static readonly DependencyProperty KindProperty = DependencyProperty.Register(nameof(Kind), typeof(string), typeof(LineIcon), new FrameworkPropertyMetadata("replay", FrameworkPropertyMetadataOptions.AffectsRender));
    public static readonly DependencyProperty StrokeProperty = DependencyProperty.Register(nameof(Stroke), typeof(Brush), typeof(LineIcon), new FrameworkPropertyMetadata(Brushes.White, FrameworkPropertyMetadataOptions.AffectsRender));
    public string Kind { get => (string)GetValue(KindProperty); set => SetValue(KindProperty, value); }
    public Brush Stroke { get => (Brush)GetValue(StrokeProperty); set => SetValue(StrokeProperty, value); }
    public LineIcon() { Width = 24; Height = 24; }
    protected override void OnRender(DrawingContext dc)
    {
        var data = Kind switch
        {
            "minimize" => "M5,12 H19",
            "maximize" => "M5,5 H19 V19 H5 Z",
            "close" => "M6,6 L18,18 M18,6 L6,18",
            "library" => "M4,4 H20 V20 H4 Z M9,4 V20 M4,9 H9 M4,15 H9 M13,9 L17,12 L13,15 Z",
            "settings" => "M4,7 H20 M4,17 H20 M9,4 V10 M15,14 V20",
            "help" => "M12,2 A10,10 0 1 1 11.99,2 M9,9 C9,5 16,5 15,10 C15,12 12,12 12,14 M12,17 V18",
            "folder" => "M3,6 H10 L12,8 H21 V20 H3 Z M3,12 H21",
            "save" => "M12,3 V15 M7,10 L12,15 L17,10 M4,15 V21 H20 V15",
            "screen" => "M3,4 H21 V17 H3 Z M8,21 H16 M12,17 V21",
            "play" => "M8,4 L20,12 L8,20 Z",
            "stop" => "M5,5 H19 V19 H5 Z",
            "volume" => "M3,9 H7 L12,5 V19 L7,15 H3 Z M16,8 C20,10 20,14 16,16",
            "clock" => "M12,3 A9,9 0 1 1 11.99,3 M12,7 V12 L16,14",
            "file" => "M5,3 H14 L20,9 V21 H5 Z M14,3 V9 H20 M9,13 H16 M9,17 H15",
            "arrow" => "M4,12 H20 M14,6 L20,12 L14,18",
            _ => "M4,8 A9,9 0 1 1 3,14 M4,3 V8 H9 M12,7 V12 L16,14"
        };
        dc.PushTransform(new ScaleTransform(ActualWidth / 24, ActualHeight / 24));
        dc.DrawGeometry(null, new Pen(Stroke, 1.5) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round }, Geometry.Parse(data)); dc.Pop();
    }
}

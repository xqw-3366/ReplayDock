using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace ReplayDock;

public sealed class LicenseWindow : Window
{
    public LicenseWindow()
    {
        Title = "ReplayDock 开源许可"; Width = 820; Height = 620; MinWidth = 560; MinHeight = 420;
        WindowStartupLocation = WindowStartupLocation.CenterOwner; Background = new SolidColorBrush(Color.FromRgb(244, 247, 251));
        var root = new DockPanel { Margin = new Thickness(20) };
        var close = new Button { Content = "关闭", HorizontalAlignment = HorizontalAlignment.Right, MinWidth = 96, Margin = new Thickness(0, 12, 0, 0), Padding = new Thickness(16, 8, 16, 8) };
        close.Click += (_, _) => Close(); DockPanel.SetDock(close, Dock.Bottom); root.Children.Add(close);
        var text = new TextBox { Text = ReadNotices(), IsReadOnly = true, AcceptsReturn = true, TextWrapping = TextWrapping.NoWrap, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, FontFamily = new FontFamily("Consolas"), FontSize = 12, Padding = new Thickness(12), Background = Brushes.White };
        root.Children.Add(text); Content = root;
    }
    public static string ReadNotices()
    {
        var assembly = typeof(LicenseWindow).Assembly;
        string[] names =
        [
            "ReplayDock.Legal.LICENSE.txt", "ReplayDock.Legal.NOTICE.txt", "ReplayDock.Legal.THIRD_PARTY_NOTICES.md",
            "ReplayDock.Legal.ScreenRecorderLib-LICENSE.txt", "ReplayDock.Legal.dotnet-LICENSE.txt",
            "ReplayDock.Legal.dotnet-THIRD-PARTY-NOTICES.txt", "ReplayDock.Legal.windowsdesktop-LICENSE.txt"
        ];
        return string.Join(Environment.NewLine + Environment.NewLine, names.Select(name =>
        {
            using var stream = assembly.GetManifestResourceStream(name) ?? throw new InvalidOperationException("Embedded license is missing: " + name);
            using var reader = new StreamReader(stream);
            return reader.ReadToEnd();
        }));
    }
}

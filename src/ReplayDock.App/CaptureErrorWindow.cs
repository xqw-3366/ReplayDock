using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace ReplayDock;

public sealed class CaptureErrorWindow : Window
{
    public CaptureErrorWindow(string problem, string report)
    {
        Title = "回录未能启动"; Width = 640; Height = 480; MinWidth = 480; MinHeight = 360;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Background = new SolidColorBrush(Color.FromRgb(247, 248, 250));
        FontFamily = new FontFamily("Microsoft YaHei UI, Segoe UI"); FontSize = 14;
        var root = new Grid { Margin = new Thickness(24) };
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.Children.Add(new TextBlock { Text = "回录未能启动", FontSize = 24, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 16) });
        var details = new TextBox { Text = problem, IsReadOnly = true, TextWrapping = TextWrapping.Wrap, VerticalContentAlignment = VerticalAlignment.Top,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Padding = new Thickness(12), BorderThickness = new Thickness(0), Background = Brushes.White };
        Grid.SetRow(details, 1); root.Children.Add(details);
        var actions = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 16, 0, 0) };
        Button Add(string text, RoutedEventHandler click)
        {
            var button = new Button { Content = text, Padding = new Thickness(12, 8, 12, 8), Margin = new Thickness(8, 0, 0, 0) };
            button.Click += click; actions.Children.Add(button); return button;
        }
        var copy = Add("复制诊断信息", (_, _) => { });
        copy.Click += (_, _) =>
        {
            try { Clipboard.SetText(report); copy.Content = "已复制"; }
            catch (Exception e) { MessageBox.Show(this, "复制未完成，请打开诊断目录获取报告。\n" + e.Message, Title); }
        };
        Add("打开诊断目录", (_, _) =>
        {
            try { Directory.CreateDirectory(App.DataDirectory); Process.Start(new ProcessStartInfo(App.DataDirectory) { UseShellExecute = true }); }
            catch (Exception e) { MessageBox.Show(this, e.Message, Title); }
        });
        Add("关闭", (_, _) => Close()).IsCancel = true;
        Grid.SetRow(actions, 2); root.Children.Add(actions); Content = root;
    }
}

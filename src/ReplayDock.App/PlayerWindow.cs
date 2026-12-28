using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using ReplayDock.Core;

namespace ReplayDock;

public sealed class PlayerWindow : Window
{
    public string ClipPath { get; }
    private readonly MediaElement video; private readonly Slider slider; private readonly TextBlock time; private readonly Button play; private bool playing = true, dragging;
    public PlayerWindow(ClipInfo clip)
    {
        ClipPath = clip.Path;
        Title = "回看片段 · " + clip.Title; Width = 960; Height = 640; MinWidth = 640; MinHeight = 420; WindowStartupLocation = WindowStartupLocation.CenterOwner; Background = new SolidColorBrush(Color.FromRgb(245, 246, 248)); FontFamily = new FontFamily("Microsoft YaHei UI");
        var root = new Grid(); root.RowDefinitions.Add(new() { Height = new GridLength(1, GridUnitType.Star) }); root.RowDefinitions.Add(new() { Height = GridLength.Auto });
        video = new MediaElement { Source = new Uri(clip.Path), LoadedBehavior = MediaState.Manual, UnloadedBehavior = MediaState.Close, Stretch = Stretch.Uniform };
        var surface = new Border { Background = Brushes.Black, Child = video }; root.Children.Add(surface);
        var controls = new StackPanel { Margin = new Thickness(24, 16, 24, 16) }; Grid.SetRow(controls, 1); root.Children.Add(controls);
        slider = new Slider { Minimum = 0, Maximum = Math.Max(clip.Seconds, 1), Height = 24, IsMoveToPointEnabled = true }; controls.Children.Add(slider);
        slider.PreviewMouseLeftButtonDown += (_, _) => dragging = true; slider.PreviewMouseLeftButtonUp += (_, _) => { video.Position = TimeSpan.FromSeconds(slider.Value); dragging = false; };
        slider.ValueChanged += (_, _) => { if (dragging) video.Position = TimeSpan.FromSeconds(slider.Value); };
        var bar = new DockPanel { Margin = new Thickness(0, 12, 0, 0) }; controls.Children.Add(bar);
        play = new Button { Content = "暂停", MinWidth = 80 }; play.Click += (_, _) => Toggle(); DockPanel.SetDock(play, Dock.Left); bar.Children.Add(play);
        var locate = new Button { Content = "复制文件", Margin = new Thickness(8, 0, 0, 0) }; locate.Click += (_, _) => { try { var files = new System.Collections.Specialized.StringCollection { clip.Path }; Clipboard.SetFileDropList(files); locate.Content = "已复制"; } catch (Exception e) { MessageBox.Show(e.Message, "无法复制"); } }; DockPanel.SetDock(locate, Dock.Right); bar.Children.Add(locate);
        time = new TextBlock { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(16, 0, 0, 0), FontSize = 12 }; bar.Children.Add(time);
        var tick = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) }; tick.Tick += (_, _) => { if (!dragging) slider.Value = video.Position.TotalSeconds; time.Text = video.Position.ToString(@"mm\:ss") + " / " + TimeSpan.FromSeconds(slider.Maximum).ToString(@"mm\:ss"); };
        video.MediaOpened += (_, _) => { if (video.NaturalDuration.HasTimeSpan) slider.Maximum = video.NaturalDuration.TimeSpan.TotalSeconds; tick.Start(); };
        video.MediaEnded += (_, _) => { video.Pause(); playing = false; play.Content = "重播"; };
        video.MediaFailed += (_, e) => { tick.Stop(); MessageBox.Show("系统播放器未能打开片段。可在录像库定位文件，使用其他播放器。\n" + e.ErrorException.Message, "回看片段"); };
        Loaded += (_, _) => video.Play(); Closed += (_, _) => { tick.Stop(); video.Close(); };
        KeyDown += (_, e) => { if (e.Key == System.Windows.Input.Key.Space) { Toggle(); e.Handled = true; } else if (e.Key == System.Windows.Input.Key.Escape) Close(); }; Content = root;
    }
    private void Toggle() { if (playing) { video.Pause(); play.Content = "播放"; } else { if (video.NaturalDuration.HasTimeSpan && video.Position >= video.NaturalDuration.TimeSpan) video.Position = TimeSpan.Zero; video.Play(); play.Content = "暂停"; } playing = !playing; }
}

using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using ReplayDock.Core;
using ScreenRecorderLib;

internal static class ColorProbe
{
    // Explicit opt-in: records only this owned color pattern window, no audio.
    public static async Task RunAsync(string output, bool software, int height)
    {
        Directory.CreateDirectory(output);
        var panel = new Grid();
        var colors = new[] { "#FFFFFF", "#000000", "#FF0000", "#00FF00", "#0000FF", "#808080", "#00FFFF", "#202020" };
        for (int i = 0; i < colors.Length; i++) { panel.ColumnDefinitions.Add(new ColumnDefinition()); var cell = new Border { Background = (Brush)new BrushConverter().ConvertFromString(colors[i])! }; Grid.SetColumn(cell, i); panel.Children.Add(cell); }
        var counter = new TextBlock { Foreground = Brushes.White, Background = Brushes.Black, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Bottom };
        Grid.SetColumnSpan(counter, 8); panel.Children.Add(counter);
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(33) }; int frame = 0; timer.Tick += (_, _) => counter.Text = "ReplayDock color probe " + frame++;
        int width = height switch { 1080 => 1920, 720 => 1280, _ => 640 };
        var window = new Window { Title = "ReplayDock owned color pattern", Width = width, Height = height, Content = panel, WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize, ShowInTaskbar = false, ShowActivated = false };
        window.Show(); timer.Start(); await Task.Delay(500);
        var options = new RecorderOptions
        {
            SourceOptions = new SourceOptions { RecordingSources = [new WindowRecordingSource(new WindowInteropHelper(window).Handle) { IsCursorCaptureEnabled = false, IsBorderRequired = true }] },
            OutputOptions = new OutputOptions { RecorderMode = RecorderMode.Video, OutputFrameSize = new ScreenSize(width, height), Stretch = StretchMode.Uniform },
            VideoEncoderOptions = new VideoEncoderOptions { Framerate = 30, Bitrate = 3000000, IsHardwareEncodingEnabled = !software, IsFixedFramerate = false, IsLowLatencyEnabled = true, IsThrottlingDisabled = false, IsMp4FastStartEnabled = false, IsFragmentedMp4Enabled = true, Encoder = new H264VideoEncoder { EncoderProfile = H264Profile.High, BitrateMode = H264BitrateControlMode.CBR } },
            AudioOptions = new AudioOptions { IsAudioEnabled = false },
            MouseOptions = new MouseOptions { IsMouseClicksDetected = false }
        };
        var completed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        string raw = Path.Combine(output, "native.mp4");
        try
        {
            using (var file = File.Create(raw))
            using (var recorder = Recorder.CreateRecorder(options))
            {
                recorder.OnRecordingComplete += (_, _) => completed.TrySetResult();
                recorder.OnRecordingFailed += (_, e) => completed.TrySetException(new Exception(e.Error));
                recorder.Record(file); await Task.Delay(6000); recorder.Stop(); await completed.Task.WaitAsync(TimeSpan.FromSeconds(15));
            }
            var data = await File.ReadAllBytesAsync(raw); using var ring = new ReplayBuffer(10, 32 * 1048576); ring.Write(data);
            await Mp4Exporter.SaveAsync(ring.Snapshot(2), Path.Combine(output, "export.mp4"));
            Console.WriteLine("OWNED WINDOW COLOR PROBE SUCCESS " + output);
        }
        finally { timer.Stop(); window.Close(); }
    }
}

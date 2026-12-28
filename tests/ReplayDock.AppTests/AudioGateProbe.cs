using System.IO;
using System.Media;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using ReplayDock;
using ScreenRecorderLib;

internal static class AudioGateProbe
{
    // Capture ONLY this process's generated test tone and this owned window.
    // Never opens a microphone or a whole-device audio loopback stream.
    public static async Task RunAsync(string output)
    {
        Directory.CreateDirectory(output);
        byte[] wave = MakeSignal();
        var window = new Window { Title = "ReplayDock synthetic audio QA", Width = 640, Height = 360, Content = new TextBlock { Text = "Synthetic audio gate verification", FontSize = 24, Foreground = Brushes.White, Background = Brushes.Black }, ShowInTaskbar = false, ShowActivated = false };
        window.Show(); await Task.Delay(500);
        var results = new List<object>();
        try
        {
            foreach (var config in new[] { (Name: "gate-off", Volume: 1f, Gate: false), (Name: "gate-on", Volume: 1f, Gate: true), (Name: "half-volume", Volume: .5f, Gate: false) })
            {
                var source = new ProcessAudioSource(Environment.ProcessId) { Volume = config.Volume };
                var options = new RecorderOptions
                {
                    SourceOptions = new SourceOptions { RecordingSources = [new WindowRecordingSource(new WindowInteropHelper(window).Handle) { IsCursorCaptureEnabled = false }] },
                    OutputOptions = new OutputOptions { RecorderMode = RecorderMode.Video, OutputFrameSize = new ScreenSize(640, 360) },
                    VideoEncoderOptions = new VideoEncoderOptions { Framerate = 15, Bitrate = 800000, IsHardwareEncodingEnabled = false, IsFragmentedMp4Enabled = true },
                    AudioOptions = new AudioOptions { IsAudioEnabled = true, AudioSources = [source], Bitrate = AudioBitrate.bitrate_192kbps, Channels = AudioChannels.Stereo }
                };
                using var stream = File.Create(Path.Combine(output, config.Name + ".mp4"));
                using var recorder = Recorder.CreateRecorder(options);
                using var gate = config.Gate ? new MicrophoneGateController(recorder, source) : null;
                var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                var complete = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                int packets = 0; double maxPeak = 0;
                recorder.OnStatusChanged += (_, e) => { if (e.Status == RecorderStatus.Recording) started.TrySetResult(); };
                recorder.OnRecordingComplete += (_, _) => complete.TrySetResult();
                recorder.OnRecordingFailed += (_, e) => { var ex = new Exception(e.Error); started.TrySetException(ex); complete.TrySetException(ex); };
                recorder.OnAudioPacketRecorded += (_, e) => { packets++; maxPeak = Math.Max(maxPeak, e.AudioData.Gain); };
                recorder.Record(stream); await started.Task.WaitAsync(TimeSpan.FromSeconds(15));
                await Task.Delay(500);
                using var signalStream = new MemoryStream(wave);
                using var player = new SoundPlayer(signalStream); player.Load(); player.Play();
                await Task.Delay(9000); player.Stop();
                gate?.Dispose(); recorder.Stop(); await complete.Task.WaitAsync(TimeSpan.FromSeconds(15));
                if (packets < 20 || maxPeak < .01 * config.Volume || gate?.Error != null || (config.Gate && gate!.Updates < 5))
                    throw new Exception($"Audio probe failed: {config.Name}, packets={packets}, peak={maxPeak}, gate={gate?.Error}, updates={gate?.Updates}");
                results.Add(new { config.Name, config.Volume, config.Gate, Packets = packets, MaxPeak = maxPeak, Updates = gate?.Updates ?? 0, gate?.Error });
            }
            await File.WriteAllTextAsync(Path.Combine(output, "capture-results.json"), JsonSerializer.Serialize(results, new JsonSerializerOptions { WriteIndented = true }));
            Console.WriteLine("SYNTHETIC PROCESS AUDIO PROBE CAPTURED " + output);
        }
        finally { window.Close(); }
    }
    private static byte[] MakeSignal()
    {
        const int rate = 48000, seconds = 8;
        using var memory = new MemoryStream(); using var w = new BinaryWriter(memory);
        w.Write("RIFF"u8); w.Write(36 + rate * seconds * 2); w.Write("WAVEfmt "u8); w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(rate); w.Write(rate * 2); w.Write((short)2); w.Write((short)16); w.Write("data"u8); w.Write(rate * seconds * 2);
        for (int i = 0; i < rate * seconds; i++)
        {
            double t = i / (double)rate; double amplitude = ((int)t / 2) % 2 == 0 ? .002 : .08;
            w.Write((short)(Math.Sin(2 * Math.PI * 440 * t) * amplitude * short.MaxValue));
        }
        w.Flush(); return memory.ToArray();
    }
}

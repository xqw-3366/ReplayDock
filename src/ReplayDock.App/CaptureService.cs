using ReplayDock.Core;
using ScreenRecorderLib;
using System.IO;
using System.Windows.Forms;

namespace ReplayDock;

public sealed class CaptureService
{
    private Recorder? recorder;
    private MicrophoneGateController? microphoneGate;
    private ReplayBuffer? buffer;
    private TaskCompletionSource? finished;
    private readonly SemaphoreSlim lifecycle = new(1, 1);
    public bool IsRunning { get; private set; }
    public DateTime StartedAt { get; private set; }
    private string? lastError;
    public string? LastError => lastError ?? microphoneGate?.Error ?? buffer?.Failure;
    public BufferStats Stats => buffer?.Stats ?? new(0, 0, 0, 0);
    public event Action<string>? Failed;
    public async Task StartAsync(Preferences p, IntPtr ownedTestWindow = default)
    {
        await lifecycle.WaitAsync();
        try
        {
            if (recorder != null) throw new InvalidOperationException("请先停止当前录制。");
            lastError = null;
            var screen = Screen.AllScreens.FirstOrDefault(x => x.DeviceName == p.DisplayDevice) ?? Screen.PrimaryScreen ?? throw new InvalidOperationException("没有可用显示器。");
            int maxH = p.Quality == "720p30" ? 720 : 1080; double ratio = Math.Min(1, Math.Min(maxH / (double)screen.Bounds.Height, (maxH * 16d / 9) / screen.Bounds.Width));
            int width = Math.Max(2, (int)(screen.Bounds.Width * ratio) / 2 * 2), height = Math.Max(2, (int)(screen.Bounds.Height * ratio) / 2 * 2);
            // The explicit smoke-test path captures only a window created by
            // this process. Normal UI recording always uses the display.
            RecordingSourceBase source = ownedTestWindow == IntPtr.Zero
                ? new DisplayRecordingSource(screen.DeviceName) { RecorderApi = p.CaptureApi == "WindowsGraphicsCapture" ? RecorderApi.WindowsGraphicsCapture : RecorderApi.DesktopDuplication, IsCursorCaptureEnabled = true, IsBorderRequired = true }
                : new WindowRecordingSource(ownedTestWindow) { IsCursorCaptureEnabled = false, IsBorderRequired = true };
            var options = new RecorderOptions
            {
                SourceOptions = new SourceOptions { RecordingSources = [source] },
                OutputOptions = new OutputOptions { RecorderMode = RecorderMode.Video, OutputFrameSize = new ScreenSize(width, height), Stretch = StretchMode.Uniform },
                VideoEncoderOptions = new VideoEncoderOptions { Framerate = p.Quality == "1080p60" ? 60 : 30, Bitrate = p.Quality == "720p30" ? 3000000 : p.Quality == "1080p60" ? 10000000 : 6000000, IsHardwareEncodingEnabled = true, IsFixedFramerate = false, IsLowLatencyEnabled = true, IsThrottlingDisabled = false, IsMp4FastStartEnabled = false, IsFragmentedMp4Enabled = true, Encoder = new H264VideoEncoder { EncoderProfile = H264Profile.High, BitrateMode = H264BitrateControlMode.CBR } },
                AudioOptions = AudioConfiguration.Create(p),
                MouseOptions = new MouseOptions { IsMouseClicksDetected = false },
            };
            buffer = new ReplayBuffer(p.BufferSeconds, p.MemoryMiB * 1024L * 1024);
            finished = new(TaskCreationOptions.RunContinuationsAsynchronously);
            var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            recorder = Recorder.CreateRecorder(options);
            var microphone = options.AudioOptions.AudioSources?.OfType<CaptureAudioSource>().FirstOrDefault();
            if (p.MicrophoneNoiseSuppression && microphone != null) microphoneGate = new(recorder, microphone);
            recorder.OnRecordingComplete += (s, e) => finished?.TrySetResult();
            recorder.OnRecordingFailed += (s, e) => { lastError = e.Error; started.TrySetException(new InvalidOperationException(e.Error)); finished?.TrySetResult(); Failed?.Invoke(e.Error); };
            recorder.OnStatusChanged += (s, e) => { if (e.Status == RecorderStatus.Recording) started.TrySetResult(); };
            IsRunning = true; StartedAt = DateTime.Now;
            recorder.Record(buffer);
            await started.Task.WaitAsync(TimeSpan.FromSeconds(15));
        }
        catch { IsRunning = false; await DisposeRecorderAsync(); throw; }
        finally { lifecycle.Release(); }
    }
    public async Task StopAsync()
    {
        await lifecycle.WaitAsync();
        try { IsRunning = false; microphoneGate?.Dispose(); if (recorder != null) { recorder.Stop(); if (finished != null) await finished.Task.WaitAsync(TimeSpan.FromSeconds(15)); } }
        finally { await DisposeRecorderAsync(); lifecycle.Release(); }
    }
    private async Task DisposeRecorderAsync()
    {
        var r = recorder; recorder = null;
        microphoneGate?.Dispose(); microphoneGate = null;
        if (r != null) await Task.Run(() => r.Dispose());
        buffer?.Dispose(); buffer = null; finished = null;
    }
    public ReplaySnapshot Snapshot(int seconds) => buffer?.Snapshot(seconds) ?? throw new InvalidOperationException("请先开始回录。");
}

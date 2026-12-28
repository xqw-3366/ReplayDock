using System.Diagnostics;
using ReplayDock.Core;
using ScreenRecorderLib;

namespace ReplayDock;

/// <summary>Changes only the selected microphone source, never the system mix.
/// Peak values include the previously applied volume, so undo it for detection.</summary>
public sealed class MicrophoneGateController : IDisposable
{
    private readonly object sync = new();
    private readonly Recorder recorder;
    private readonly AudioSourceBase source;
    private readonly float baseVolume;
    private readonly MicrophoneNoiseGate gate = new();
    private long previous = Stopwatch.GetTimestamp();
    private float applied;
    private bool disposed;
    public string? Error { get; private set; }
    public int Updates { get; private set; }
    public MicrophoneGateController(Recorder recorder, AudioSourceBase source)
    {
        this.recorder = recorder; this.source = source;
        baseVolume = applied = source.Volume;
        recorder.OnAudioPacketRecorded += OnPacket;
    }
    private void OnPacket(object? sender, AudioDataRecordedEventArgs e)
    {
        lock (sync)
        {
            if (disposed || Error != null || baseVolume <= 0) return;
            try
            {
                var packet = e.AudioData?.Sources?.FirstOrDefault(x => x.Id == source.ID);
                if (packet == null) return;
                long now = Stopwatch.GetTimestamp();
                double elapsed = (now - previous) / (double)Stopwatch.Frequency; previous = now;
                double gain = gate.Update(packet.Gain / Math.Max(applied, .000001f), elapsed);
                float next = baseVolume * (float)gain;
                if (Math.Abs(next - applied) < .001f) return;
                source.Volume = next;
                if (recorder.GetDynamicOptionsBuilder().SetUpdatedAudioSource(source).Apply()) { applied = next; Updates++; }
            }
            catch (Exception ex)
            {
                // Never unwind an exception across the native audio callback.
                Error = "麦克风基础降噪发生错误，请停止后关闭降噪重试：" + ex.Message;
            }
        }
    }
    public void Dispose()
    {
        lock (sync) { if (disposed) return; disposed = true; recorder.OnAudioPacketRecorded -= OnPacket; }
    }
}

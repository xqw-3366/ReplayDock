using ReplayDock.Core;
using ScreenRecorderLib;

namespace ReplayDock;

public sealed record AudioInput(string Label, string DeviceId, bool IsDefault);

public static class AudioConfiguration
{
    // Device enumeration opens no recording stream. Re-enumerate at start so an
    // unplugged headset never silently falls back to a different microphone.
    public static List<AudioInput> EnumerateInputs() => Recorder.GetSystemAudioCaptureDevices()
        .Select(x => new AudioInput(x.FriendlyName, x.DeviceName, x.IsDefaultDevice)).ToList();

    public static AudioOptions Create(Preferences p)
    {
        if (!p.SystemAudio && !p.MicrophoneEnabled) return new() { IsAudioEnabled = false };
        var inputs = p.MicrophoneEnabled ? EnumerateInputs() : [];
        var output = p.SystemAudio ? LoopbackAudioSource.Default : null;
        var input = p.MicrophoneEnabled && string.IsNullOrEmpty(p.MicrophoneDevice) ? CaptureAudioSource.Default?.DeviceName : null;
        return Create(p, inputs, output, input);
    }

    // This overload permits testing source selection without recording audio.
    public static AudioOptions Create(Preferences p, IReadOnlyList<AudioInput> inputs, LoopbackAudioSource? output, string? defaultInputId)
    {
        var sources = new List<AudioSourceBase>();
        if (p.SystemAudio) sources.Add(output ?? throw new InvalidOperationException("未找到默认声音输出设备。请连接耳机或关闭“录制系统声音”。"));
        if (p.MicrophoneEnabled)
        {
            var id = string.IsNullOrEmpty(p.MicrophoneDevice) ? defaultInputId : p.MicrophoneDevice;
            if (string.IsNullOrEmpty(id) || !inputs.Any(x => x.DeviceId == id))
                throw new InvalidOperationException("所选麦克风不可用。请连接耳机，在设置中刷新麦克风列表并重新选择；若暂时不录人声，可关闭“录制麦克风”并保存设置后重试。Windows 隐私设置也需允许桌面应用访问麦克风。");
            sources.Add(new CaptureAudioSource(id) { Volume = Math.Clamp(p.MicrophoneVolume, 0, 200) / 100f, IsAudioCaptureEnabled = true });
        }
        return new AudioOptions { IsAudioEnabled = sources.Count > 0, AudioSources = sources, Bitrate = AudioBitrate.bitrate_192kbps, Channels = AudioChannels.Stereo };
    }
}

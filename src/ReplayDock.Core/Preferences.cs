using System.Text.Json;
using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace ReplayDock.Core;

public sealed class Preferences : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;
    private int bufferSeconds = 180, saveSeconds = 180, memoryMiB = 256, hotkeyModifiers = 3, hotkeyKey = 0x58, libraryLimitGiB = 10, maxSessionMinutes, microphoneVolume = 100;
    private string quality = "1080p30", captureApi = "DesktopDuplication", displayDevice = "", microphoneDevice = "";
    private string outputFolder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyVideos), "ReplayDock");
    private bool systemAudio = true, microphoneEnabled = true, minimizeToTray = true, microphoneNoiseSuppression = true, runAtStartup;
    private void Set<T>(ref T field, T value, [CallerMemberName] string? name = null)
    { if (EqualityComparer<T>.Default.Equals(field, value)) return; field = value; PropertyChanged?.Invoke(this, new(name)); }
    public int BufferSeconds { get => bufferSeconds; set => Set(ref bufferSeconds, value); }
    public int SaveSeconds { get => saveSeconds; set => Set(ref saveSeconds, value); }
    public string Quality { get => quality; set => Set(ref quality, value); }
    public int MemoryMiB { get => memoryMiB; set => Set(ref memoryMiB, value); }
    public bool SystemAudio { get => systemAudio; set => Set(ref systemAudio, value); }
    public bool MicrophoneEnabled { get => microphoneEnabled; set => Set(ref microphoneEnabled, value); }
    public string MicrophoneDevice { get => microphoneDevice; set => Set(ref microphoneDevice, value); }
    public int MicrophoneVolume { get => microphoneVolume; set => Set(ref microphoneVolume, value); }
    public bool MicrophoneNoiseSuppression { get => microphoneNoiseSuppression; set => Set(ref microphoneNoiseSuppression, value); }
    public string CaptureApi { get => captureApi; set => Set(ref captureApi, value); }
    public string DisplayDevice { get => displayDevice; set => Set(ref displayDevice, value); }
    public int HotkeyModifiers { get => hotkeyModifiers; set => Set(ref hotkeyModifiers, value); }
    public int HotkeyKey { get => hotkeyKey; set => Set(ref hotkeyKey, value); }
    public string OutputFolder { get => outputFolder; set => Set(ref outputFolder, value); }
    public int LibraryLimitGiB { get => libraryLimitGiB; set => Set(ref libraryLimitGiB, value); }
    public int MaxSessionMinutes { get => maxSessionMinutes; set => Set(ref maxSessionMinutes, value); }
    public bool MinimizeToTray { get => minimizeToTray; set => Set(ref minimizeToTray, value); }
    public bool RunAtStartup { get => runAtStartup; set => Set(ref runAtStartup, value); }
    public void Validate()
    {
        if (!new[] { 30, 60, 120, 180, 300 }.Contains(BufferSeconds)) BufferSeconds = 180;
        if (!new[] { 15, 30, 60, 120, 180, 300 }.Contains(SaveSeconds)) SaveSeconds = 180;
        SaveSeconds = Math.Min(SaveSeconds, BufferSeconds);
        if (!new[] { "720p30", "1080p30", "1080p60" }.Contains(Quality)) Quality = "1080p30";
        if (!new[] { 128, 256, 512, 1024 }.Contains(MemoryMiB)) MemoryMiB = 256;
        if (!new[] { 0, 60, 120, 180, 240 }.Contains(MaxSessionMinutes)) MaxSessionMinutes = 0;
        if (!new[] { 2, 5, 10, 20, 50 }.Contains(LibraryLimitGiB)) LibraryLimitGiB = 10;
        if (CaptureApi != "WindowsGraphicsCapture") CaptureApi = "DesktopDuplication";
        MicrophoneDevice ??= "";
        MicrophoneVolume = Math.Clamp(MicrophoneVolume, 0, 200);
        if (!HotkeyGesture.IsValid(HotkeyModifiers, HotkeyKey)) { HotkeyModifiers = 3; HotkeyKey = 0x58; }
        if (string.IsNullOrWhiteSpace(OutputFolder) || !Path.IsPathFullyQualified(OutputFolder)) OutputFolder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyVideos), "ReplayDock");
    }
    public string HotkeyLabel => HotkeyGesture.Format(HotkeyModifiers, HotkeyKey);
    public static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };
}

public sealed class PreferencesStore(string directory)
{
    public string DirectoryPath { get; } = directory;
    public string? LoadWarning { get; private set; }
    public Preferences Load()
    {
        var path = Path.Combine(DirectoryPath, "settings.json");
        try { var p = File.Exists(path) ? JsonSerializer.Deserialize<Preferences>(File.ReadAllText(path)) ?? new() : new Preferences(); p.Validate(); return p; }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException) { LoadWarning = "设置无法读取，已使用默认值。原设置文件保留。"; return new(); }
    }
    public void Save(Preferences p)
    {
        p.Validate(); Directory.CreateDirectory(DirectoryPath);
        string path = Path.Combine(DirectoryPath, "settings.json"), tmp = path + ".tmp";
        try { File.WriteAllText(tmp, JsonSerializer.Serialize(p, Preferences.JsonOptions)); File.Move(tmp, path, true); }
        finally { try { File.Delete(tmp); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
    }
}

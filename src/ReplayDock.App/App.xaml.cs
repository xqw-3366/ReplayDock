using System.Windows;
using System.Text.Json;
using ReplayDock.Core;

namespace ReplayDock;

public partial class App : System.Windows.Application
{
    private Mutex? instance;
    public static string DataDirectory { get; private set; } = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ReplayDock");
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        int data = Array.IndexOf(e.Args, "--data-dir"); if (data >= 0 && e.Args.Length > data + 1) DataDirectory = Path.GetFullPath(e.Args[data + 1]);
        int smoke = Array.IndexOf(e.Args, "--smoke-test");
        instance = new Mutex(true, "Local\\ReplayDock.Main.v1", out bool created);
        if (!created) { if (!e.Args.Contains("--startup")) MessageBox.Show("回放坞已在运行，请在系统托盘中打开。", "回放坞"); Shutdown(); return; }
        DispatcherUnhandledException += (s, args) => { Log(args.Exception); MessageBox.Show("操作未完成：" + args.Exception.Message + "\n可在使用说明中打开诊断目录。", "回放坞"); args.Handled = true; };
        var store = new PreferencesStore(DataDirectory); var window = new MainWindow(store); MainWindow = window;
        if (smoke >= 0 && e.Args.Length > smoke + 1) window.Loaded += async (s, a) => await RunSmokeAsync(window, Path.GetFullPath(e.Args[smoke + 1]), e.Args);
        window.Show();
    }
    private static async Task RunSmokeAsync(MainWindow window, string folder, string[] args)
    {
        Directory.CreateDirectory(folder);
        Window? pattern = null;
        System.Windows.Threading.DispatcherTimer? animation = null;
        try
        {
            string Option(string name, string fallback) { int i = Array.IndexOf(args, name); return i >= 0 && args.Length > i + 1 ? args[i + 1] : fallback; }
            window.Active.OutputFolder = folder; window.Active.BufferSeconds = 30; window.Active.SaveSeconds = 4;
            window.Active.Quality = Option("--smoke-quality", "720p30");
            window.Active.CaptureApi = Option("--smoke-api", "DesktopDuplication");
            window.Active.SystemAudio = !args.Contains("--smoke-no-audio");
            window.Active.MicrophoneEnabled = args.Contains("--smoke-microphone");
            int delay = int.TryParse(Option("--smoke-delay-ms", "9000"), out int ms) ? Math.Clamp(ms, 4000, 60000) : 9000;
            IntPtr ownedWindow = IntPtr.Zero;
            if (args.Contains("--smoke-owned-window"))
            {
                // Opt-in packaging QA: no desktop or sound is captured.
                window.Active.SystemAudio = false; window.Active.MicrophoneEnabled = false;
                var label = new System.Windows.Controls.TextBlock { FontSize = 32, Foreground = System.Windows.Media.Brushes.White, Margin = new Thickness(24) };
                pattern = new Window { Title = "ReplayDock owned packaging test", Width = 640, Height = 360, Content = label, Background = System.Windows.Media.Brushes.SteelBlue, ShowInTaskbar = false };
                pattern.Show();
                ownedWindow = new System.Windows.Interop.WindowInteropHelper(pattern).Handle;
                int frame = 0;
                animation = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(100) };
                animation.Tick += (_, _) => label.Text = "ReplayDock packaging test\n" + frame++;
                animation.Start(); await Task.Delay(500);
            }
            await window.StartRecordingAsync(ownedWindow); await Task.Delay(delay);
            var before = window.Capture.Stats; var first = await window.SaveReplayAsync(4);
            await Task.Delay(3000); var second = await window.SaveReplayAsync(2);
            await window.StopRecordingAsync("测试结束");
            var result = new { Success = first != null && second != null && window.Capture.Stats.Bytes == 0, OwnedWindow = ownedWindow != IntPtr.Zero, window.Active.CaptureApi, window.Active.Quality, window.Active.SystemAudio, Before = before, After = window.Capture.Stats, First = first, Second = second, OS = Environment.OSVersion.ToString() };
            await File.WriteAllTextAsync(Path.Combine(folder, "smoke-result.json"), JsonSerializer.Serialize(result, Preferences.JsonOptions));
        }
        catch (Exception ex) { Log(ex); await File.WriteAllTextAsync(Path.Combine(folder, "smoke-error.txt"), ex.ToString()); }
        finally { animation?.Stop(); pattern?.Close(); await window.ExitAsync(); }
    }
    public static void Log(Exception e)
    { try { Directory.CreateDirectory(DataDirectory); File.AppendAllText(Path.Combine(DataDirectory, "errors.log"), DateTimeOffset.Now + " " + e + Environment.NewLine); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
    protected override void OnExit(ExitEventArgs e) { instance?.Dispose(); base.OnExit(e); }
}

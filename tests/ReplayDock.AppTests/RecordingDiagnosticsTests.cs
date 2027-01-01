using System.Reflection;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using ReplayDock;
using ReplayDock.Core;
using ScreenRecorderLib;

internal static class RecordingDiagnosticsTests
{
    public static void Run(Action<bool, string> check, string output)
    {
        check(RecordingDiagnostics.CheckEnvironment(new(10, 0, 19041), true, _ => true).Count == 0, "Windows 10 2004 with loadable components passes environment checks");
        check(RecordingDiagnostics.CheckEnvironment(new(10, 0, 22631), true, _ => true).Count == 0, "Windows 11 passes environment checks");
        var old = RecordingDiagnostics.CheckEnvironment(new(10, 0, 17763), true, _ => true);
        check(old.Count == 1 && old[0].Contains("winver"), "older Windows 10 gives actionable build guidance");
        check(RecordingDiagnostics.CheckEnvironment(new(10, 0, 19041), false, _ => true).Single().Contains("x64"), "unsupported architecture is reported");
        var runtime = RecordingDiagnostics.CheckEnvironment(new(10, 0, 19041), true, name => !name.Equals("VCRUNTIME140_1.dll"));
        check(runtime.Count == 1 && runtime[0].Contains("vc_redist.x64.exe") && runtime[0].Contains("VCRUNTIME140_1.dll"), "missing native VC runtime identifies DLL and official x64 installer");
        var media = RecordingDiagnostics.CheckEnvironment(new(10, 0, 19041), true, name => name != "MFPlat.dll");
        check(media.Count == 1 && media[0].Contains("媒体功能包"), "missing Media Foundation is distinguished from VC runtime");
        check(RecordingDiagnostics.CheckEnvironment(new(10, 0, 19041), true, _ => false).Count == 2, "multiple missing component groups are reported together");
        var wrapped = new TypeInitializationException("Recorder", new DllNotFoundException("missing-native-test.dll"));
        check(RecordingDiagnostics.Describe(wrapped).Contains("missing-native-test.dll") && RecordingDiagnostics.Describe(wrapped).Contains("VC++"), "nested native loader errors retain cause and troubleshooting steps");
        check(RecordingDiagnostics.Describe(new TimeoutException()).Contains("720p"), "startup timeout includes a practical capture test");
        var preferences = new Preferences { OutputFolder = "C:/private-folder-must-not-be-exported", MicrophoneDevice = "private-device-id-must-not-be-exported" };
        var report = RecordingDiagnostics.BuildReport(preferences, "test-state", wrapped);
        check(report.Contains("test-state") && report.Contains("系统内部版本") && report.Contains("missing-native-test.dll") && !report.Contains(preferences.OutputFolder) && !report.Contains(preferences.MicrophoneDevice), "diagnostic report retains environment and error without exporting configured path or device ID");
        try
        {
            AudioConfiguration.Create(new Preferences { SystemAudio = false }, [], null, null);
            throw new Exception("expected unavailable microphone");
        }
        catch (InvalidOperationException e) { check(e.Message.Contains("关闭“录制麦克风”") && e.Message.Contains("保存设置"), "missing default microphone explains how to start without recording voice"); }
        try
        {
            AudioConfiguration.Create(new Preferences { MicrophoneEnabled = false }, [], null, null);
            throw new Exception("expected unavailable output");
        }
        catch (InvalidOperationException e) { check(e.Message.Contains("录制系统声音"), "missing system output explains its separate audio switch"); }

        // Exercise the actual StartRecordingAsync failure path. A file used as
        // an output directory fails before the recorder is opened: no capture.
        string isolated = Path.Combine(output, "recording-failure-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(isolated);
        var dataProperty = typeof(App).GetProperty(nameof(App.DataDirectory))!;
        string previousData = App.DataDirectory;
        dataProperty.GetSetMethod(true)!.Invoke(null, [isolated]);
        try
        {
            string invalidFolder = Path.Combine(isolated, "not-a-directory"); File.WriteAllText(invalidFolder, "fixture");
            var store = new PreferencesStore(isolated); store.Save(new Preferences { OutputFolder = invalidFolder, MicrophoneEnabled = false, SystemAudio = false });
            var main = new MainWindow(store);
            var attempt = main.StartRecordingAsync();
            while (!attempt.IsCompleted) System.Windows.Threading.Dispatcher.CurrentDispatcher.Invoke(() => { }, System.Windows.Threading.DispatcherPriority.ApplicationIdle);
            try { attempt.GetAwaiter().GetResult(); throw new Exception("expected recording preflight failure"); }
            catch (Exception) when (attempt.IsFaulted) { }
            check(!main.Capture.IsRunning && main.CanOperate && main.CaptureProblemVisibility == System.Windows.Visibility.Visible && !string.IsNullOrEmpty(main.CaptureProblem), "actual startup failure restores buttons and exposes persistent error banner");
            string saved = File.ReadAllText(Path.Combine(isolated, RecordingDiagnostics.ReportName));
            check(saved.Contains("无法开始回录") && saved.Contains("Exception"), "actual startup failure writes report with underlying exception");
            check(File.ReadAllText(Path.Combine(isolated, "errors.log")).Contains("Exception"), "failure has both report and detailed error log");
            var dialog = new CaptureErrorWindow(main.CaptureProblem!, saved);
            var content = (FrameworkElement)dialog.Content;
            content.Measure(new Size(620, 440)); content.Arrange(new Rect(0, 0, 620, 440)); content.UpdateLayout();
            var bitmap = new RenderTargetBitmap(620, 440, 96, 96, PixelFormats.Pbgra32); bitmap.Render(content);
            var encoder = new PngBitmapEncoder(); encoder.Frames.Add(BitmapFrame.Create(bitmap));
            using (var png = File.Create(Path.Combine(output, "recording-error-dialog.png"))) encoder.Save(png);
            check(((Panel)content).Children.OfType<StackPanel>().Single().Children.OfType<Button>().Count() == 3, "failure dialog exposes copy, diagnostics folder and close actions");
            // Stop only the isolated window timer; no capture or login registration was started.
            typeof(MainWindow).GetMethod("Cleanup", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(main, null);
        }
        finally { dataProperty.GetSetMethod(true)!.Invoke(null, [previousData]); }
    }
}

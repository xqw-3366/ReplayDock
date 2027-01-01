using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Xml.Linq;
using ReplayDock;
using ReplayDock.Core;
using ScreenRecorderLib;

internal static class Program
{
    private static int checks;
    [STAThread]
    private static int Main(string[] args)
    {
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
        try
        {
            if (args.Contains("--audio-gate-probe"))
            {
                var task = AudioGateProbe.RunAsync(args[0]);
                task.ContinueWith(_ => app.Dispatcher.BeginInvoke(() => app.Shutdown()));
                app.Run(); task.GetAwaiter().GetResult(); return 0;
            }
            if (args.Contains("--color-probe"))
            {
                var task = ColorProbe.RunAsync(args[0], args.Contains("--software"), args.Contains("--full-hd") ? 1080 : args.Contains("--hd") ? 720 : 480);
                task.ContinueWith(_ => app.Dispatcher.BeginInvoke(() => app.Shutdown()));
                app.Run(); task.GetAwaiter().GetResult(); return 0;
            }
            string sourceRoot = Path.GetFullPath(args[0]), output = Path.GetFullPath(args[1]);
            Directory.CreateDirectory(output);
            XNamespace wpf = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
            var source = XDocument.Load(Path.Combine(sourceRoot, "src/ReplayDock.App/App.xaml"));
            var dictionary = new XElement(wpf + "ResourceDictionary", new XAttribute(XNamespace.Xmlns + "x", "http://schemas.microsoft.com/winfx/2006/xaml"), source.Root!.Element(wpf + "Application.Resources")!.Elements());
            app.Resources = (ResourceDictionary)XamlReader.Parse(dictionary.ToString());
            var fakeStartupForMain = new FakeStartupRegistration();
            var store = new PreferencesStore(Path.Combine(output, "data-" + Guid.NewGuid().ToString("N")));
            store.Save(new Preferences { OutputFolder = Path.Combine(output, "isolated-recordings") });
            var main = new MainWindow(store, fakeStartupForMain);
            Click(main, "NavSettings"); Layout(main, 1160, 820);
            var page = (FrameworkElement)main.FindName("SettingsPage");
            var combos = Logical(page).OfType<ComboBox>().ToArray();
            Check(combos.Length == 9, "nine named selectors and a freely recorded hotkey");
            foreach (var combo in combos)
            {
                string name = AutomationProperties.GetName(combo);
                Check(!string.IsNullOrWhiteSpace(name) && combo.ToolTip is string tip && tip.Length > 10, name + " has explanatory tooltip");
                AssertLabel(combo, name);
            }
            var mic = combos.Single(x => AutomationProperties.GetName(x) == "麦克风设备");
            Check(main.Draft.MicrophoneEnabled && main.Draft.SystemAudio && mic.IsEnabled, "dual audio defaults enabled without starting capture");
            var micToggle = Logical(page).OfType<CheckBox>().Single(x => AutomationProperties.GetName(x) == "录制麦克风");
            micToggle.IsChecked = false; Pump(); Check(!mic.IsEnabled, "microphone controls disable with input");
            micToggle.IsChecked = true; Pump(); Check(mic.IsEnabled, "microphone control updates immediately");
            var volume = (Slider)main.FindName("MicrophoneVolumeSlider"); volume.Value = 135; Pump();
            var noise = (CheckBox)main.FindName("MicrophoneNoiseToggle"); noise.IsChecked = false; Pump();
            Check(main.Draft.MicrophoneVolume == 135 && !main.Draft.MicrophoneNoiseSuppression, "audio volume and gate controls update actual draft");
            var hotkeyBox = (HotkeyBox)main.FindName("SaveHotkeyBox");
            Check(hotkeyBox.TrySetGesture(6, 0x4b) && main.Draft.HotkeyModifiers == 6 && main.Draft.HotkeyKey == 0x4b && hotkeyBox.Text == "Ctrl + Shift + K", "keyboard control accepts custom letter and modifiers");
            Check(!hotkeyBox.TrySetGesture(0, 0x58) && main.Draft.HotkeyKey == 0x4b, "bare key is rejected without losing selected shortcut");
            var folder = Logical(page).OfType<TextBox>().Single(x => AutomationProperties.GetName(x) == "保存位置");
            folder.Text = Path.Combine(output, "recordings with spaces");
            combos.Single(x => AutomationProperties.GetName(x) == "画质预设").SelectedValue = "1080p60";
            main.Draft.BufferSeconds = 120; main.Draft.SaveSeconds = 60; main.Draft.MemoryMiB = 512; main.Draft.SystemAudio = false;
            Click(main, "NavHome"); Click(main, "NavSettings");
            Check(main.Draft.Quality == "1080p60" && main.Draft.BufferSeconds == 120, "page navigation preserves draft");
            Click(main, "NavSettings"); Check(main.Draft.SaveSeconds == 60, "reselecting Settings preserves draft");
            Click(main, "SaveSettingsButton");
            Check(main.SettingsStatus.StartsWith("已保存"), "actual save button reports success without native hotkey manager");
            var loaded = store.Load();
            Check(loaded.MicrophoneVolume == 135 && !loaded.MicrophoneNoiseSuppression && loaded.HotkeyModifiers == 6 && loaded.HotkeyKey == 0x4b, "custom shortcut, microphone volume and gate persisted");
            Check(loaded.Quality == "1080p60" && loaded.MemoryMiB == 512 && loaded.BufferSeconds == 120 && loaded.SaveSeconds == 60 && loaded.MicrophoneEnabled && !loaded.SystemAudio && loaded.OutputFolder == folder.Text, "actual handler persists edited controls to disk");
            var restored = new MainWindow(store);
            Check(restored.Active.Quality == "1080p60" && restored.Active.MicrophoneEnabled, "new window reloads saved preferences");
            Check(restored.Active.MicrophoneVolume == 135 && !restored.Active.MicrophoneNoiseSuppression, "new window reloads saved microphone controls");
            var beforeInvalid = File.ReadAllText(Path.Combine(store.DirectoryPath, "settings.json"));
            main.Draft.BufferSeconds = 30; main.Draft.SaveSeconds = 300; Click(main, "SaveSettingsButton");
            Check(main.SettingsStatus.StartsWith("未保存") && main.Draft.SaveSeconds == 300 && beforeInvalid == File.ReadAllText(Path.Combine(store.DirectoryPath, "settings.json")), "invalid durations are explained, retained and never silently saved");
            main.Draft.BufferSeconds = 120; main.Draft.SaveSeconds = 60;
            main.Draft.OutputFolder = "relative"; Click(main, "SaveSettingsButton");
            Check(main.SettingsStatus.StartsWith("未保存") && main.Draft.OutputFolder == "relative", "invalid path stays visible instead of silently defaulting");
            main.Draft.OutputFolder = loaded.OutputFolder;
            main.Draft.Quality = "720p30";
            using (var held = new FileStream(Path.Combine(store.DirectoryPath, "settings.json"), FileMode.Open, FileAccess.Read, FileShare.None))
            {
                Click(main, "SaveSettingsButton");
                Check(main.SettingsStatus.StartsWith("未保存") && main.Active.Quality == "1080p60" && main.Draft.Quality == "720p30", "disk write failure keeps active settings and editable draft");
            }
            Check(File.ReadAllText(Path.Combine(store.DirectoryPath, "settings.json")) == beforeInvalid, "failed save preserves previous settings file");
            Click(main, "SaveSettingsButton");
            Check(store.Load().Quality == "720p30" && main.SettingsStatus.StartsWith("已保存"), "save recovers after file becomes writable");
            var scroll = (ScrollViewer)main.FindName("SettingsScroll");
            var save = (Button)main.FindName("SaveSettingsButton");
            foreach (var size in new[] { new Size(1160, 820), new Size(1040, 720) })
            {
                Layout(main, size.Width, size.Height); scroll.ScrollToTop(); Pump();
                var top = save.TranslatePoint(new Point(), page);
                scroll.ScrollToBottom(); Pump();
                var bottom = save.TranslatePoint(new Point(), page);
                Check(top == bottom && bottom.Y + save.ActualHeight <= page.ActualHeight + 1 && bottom.X + save.ActualWidth <= page.ActualWidth + 1, $"fixed save button stays visible at {size}");
            }
            Check(!Logical(main).OfType<TextBlock>().Any(x => x.Text == "关于这个项目" || x.Text == "网吧会话与保存"), "renamed storage and removed About");
            AudioTests(); HotkeyTests(main, store); RecordingDiagnosticsTests.Run(Check, output);
            Check(LicenseWindow.ReadNotices().Contains("ScreenRecorderLib") && LicenseWindow.ReadNotices().Contains("MIT License"), "single-file license resources are embedded");
            Check(store.Load().RunAtStartup == false, "disabled login startup never writes registration");
            Click(main, "RestoreDefaultsButton");
            Check(main.Draft.BufferSeconds == 180 && main.Draft.SaveSeconds == 180 && main.Draft.HotkeyKey == 0x58 && main.Draft.HotkeyModifiers == 3 && main.Draft.SystemAudio && main.Draft.MicrophoneEnabled && main.Draft.MicrophoneVolume == 100 && main.Draft.MicrophoneNoiseSuppression && main.Draft.OutputFolder == loaded.OutputFolder, "restore defaults keeps chosen storage and resets new controls");
            Check(store.Load().Quality == "720p30", "restore defaults remains a draft until saved");
            Click(main, "SaveSettingsButton");
            Check(store.Load().SaveSeconds == 180 && store.Load().HotkeyKey == 0x58, "new defaults save and reload");
            main.Draft.RunAtStartup = true;
            var startup = new MainWindow(store, new FakeStartupRegistration());
            var fakeStartup = (FakeStartupRegistration)typeof(MainWindow).GetField("startupRegistration", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(startup)!;
            Check(!fakeStartup.Enabled, "opening application with auto-start off leaves login registration unchanged");
            Click(startup, "NavSettings"); startup.Draft.RunAtStartup = true; Click(startup, "SaveSettingsButton");
            Check(fakeStartup.Enabled && fakeStartup.Executable == (Environment.ProcessPath ?? throw new Exception("ProcessPath unavailable")) && fakeStartup.Value.Contains("--startup") && store.Load().RunAtStartup, "enabling auto-start registers only current EXE and persists option");
            startup.Draft.RunAtStartup = false; Click(startup, "SaveSettingsButton");
            Check(!fakeStartup.Enabled && !store.Load().RunAtStartup, "disabling auto-start removes registration and persists disabled state");
            Check(Directory.GetCurrentDirectory() == Environment.CurrentDirectory, "startup probe remains isolated");

            // Render a clean, isolated preview rather than the conflict-test state.
            var previewStore = new PreferencesStore(Path.Combine(output, "preview-" + Guid.NewGuid().ToString("N")));
            previewStore.Save(new Preferences { OutputFolder = Path.Combine(output, "isolated-preview-clips") });
            var preview = new MainWindow(previewStore);
            Click(preview, "NavSettings"); Layout(preview, 1160, 820);
            var previewScroll = (ScrollViewer)preview.FindName("SettingsScroll");
            previewScroll.ScrollToTop(); Pump(); Render(preview, Path.Combine(output, "settings-top.png"));
            previewScroll.ScrollToBottom(); Pump(); Render(preview, Path.Combine(output, "settings-bottom.png"));
            previewScroll.ScrollToVerticalOffset(400); Pump(); Render(preview, Path.Combine(output, "settings-audio.png"));
            foreach (string nav in new[] { "NavHome", "NavLibrary", "NavHelp" }) { Click(preview, nav); Pump(); Render(preview, Path.Combine(output, nav + ".png")); }
            if (args.Contains("--library-media")) LibraryTests(preview, sourceRoot, output);
            Console.WriteLine($"{checks} app checks passed. No microphone audio recorded.");
            return 0;
        }
        catch (Exception e) { Console.Error.WriteLine(e); return 1; }
        finally { app.Shutdown(); }
    }
    private static void AudioTests()
    {
        var devices = new[] { new AudioInput("Headset", "headset", false), new AudioInput("Default", "default", true) };
        foreach (bool system in new[] { false, true }) foreach (bool mic in new[] { false, true })
        {
            var p = new Preferences { SystemAudio = system, MicrophoneEnabled = mic, MicrophoneDevice = "headset" };
            var o = AudioConfiguration.Create(p, devices, new LoopbackAudioSource("speaker"), "default");
            Check(o.IsAudioEnabled == (system || mic) && o.AudioSources.Count == (system ? 1 : 0) + (mic ? 1 : 0), $"audio source combination system={system}, mic={mic}");
            if (mic) Check(o.AudioSources.OfType<CaptureAudioSource>().Single().DeviceName == "headset", "explicit headset wins over default microphone");
        }
        var automatic = AudioConfiguration.Create(new Preferences { SystemAudio = false, MicrophoneEnabled = true }, devices, null, "default");
        Check(automatic.AudioSources.OfType<CaptureAudioSource>().Single().DeviceName == "default", "follow-default selects current input");
        try { AudioConfiguration.Create(new Preferences { SystemAudio = false, MicrophoneEnabled = true, MicrophoneDevice = "unplugged" }, devices, null, "default"); throw new Exception("expected missing device error"); }
        catch (InvalidOperationException) { Check(true, "disconnected selected mic never silently falls back"); }
        foreach (int volume in new[] { 0, 65, 100, 200 })
        {
            var audio = AudioConfiguration.Create(new Preferences { MicrophoneVolume = volume }, devices, new LoopbackAudioSource("speaker"), "default");
            Check(Math.Abs(audio.AudioSources.OfType<CaptureAudioSource>().Single().Volume - volume / 100f) < .0001 && audio.AudioSources.OfType<LoopbackAudioSource>().Single().Volume == 1, "mic gain applies independently of system audio at " + volume);
        }
    }
    private static void HotkeyTests(MainWindow main, PreferencesStore store)
    {
        // Hidden message-only windows exercise real RegisterHotKey without recording.
        using var source = new HwndSource(new HwndSourceParameters("ReplayDock regression") { ParentWindow = new IntPtr(-3), Width = 1, Height = 1 });
        using var manager = new HotkeyManager(source.Handle);
        var p = new Preferences { HotkeyKey = 122 };
        Check(manager.Register(p) && manager.Register(p), "unchanged active hotkey does not unregister itself");
        bool blocked = RegisterHotKey(IntPtr.Zero, 0x42C1, 3 | 0x4000, 123);
        try
        {
            if (!blocked) throw new InvalidOperationException("F12 occupied by environment; hotkey regression cannot be completed");
            typeof(MainWindow).GetField("hotkeys", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(main, manager);
            main.Draft.HotkeyKey = 123; main.Draft.HotkeyModifiers = 3; main.Draft.LibraryLimitGiB = 20;
            Click(main, "SaveSettingsButton");
            var saved = store.Load();
            Check(saved.LibraryLimitGiB == 20 && saved.HotkeyKey == main.Active.HotkeyKey && saved.HotkeyKey != 123 && main.SettingsStatus.Contains("冲突"), "hotkey conflict saves unrelated fields and explicitly retains old key");
            typeof(MainWindow).GetField("hotkeys", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(main, null);
        }
        finally { if (blocked) UnregisterHotKey(IntPtr.Zero, 0x42C1); }
        var custom = new Preferences { HotkeyModifiers = 6, HotkeyKey = 0x4b };
        Check(manager.Register(custom), "native RegisterHotKey accepts custom modifiers and letter");
        manager.Suspend();
        Check(manager.Register(custom), "shortcut resumes after keyboard editor releases focus");
    }
    private static void LibraryTests(MainWindow preview, string root, string output)
    {
        string fixture = Path.Combine(output, "owned-fixture/export.mp4");
        if (!File.Exists(fixture))
        {
            var generation = ColorProbe.RunAsync(Path.GetDirectoryName(fixture)!, true, 480);
            while (!generation.IsCompleted) { Pump(); Thread.Sleep(25); }
            generation.GetAwaiter().GetResult();
        }
        Directory.CreateDirectory(preview.Active.OutputFolder);
        var paths = Enumerable.Range(1, 3).Select(i => Path.Combine(preview.Active.OutputFolder, $"ReplayDock_QA_{i}.mp4")).ToArray();
        foreach (var path in paths) File.Copy(fixture, path, true);
        Click(preview, "NavLibrary"); Layout(preview, 1160, 820);
        var until = DateTime.UtcNow.AddSeconds(25);
        while (preview.Clips.Any(x => !x.PreviewLoaded) && DateTime.UtcNow < until) { Pump(); Thread.Sleep(25); }
        Check(preview.Clips.Count == 3 && preview.Clips.All(x => x.Thumbnail != null && x.Info.Seconds > 0), "Windows extracts real previews and durations from owned video fixture");
        Check(preview.Clips.All(x => File.Exists(x.ThumbnailPath)) && !Directory.EnumerateFiles(preview.Active.OutputFolder, "*.json").Any(), "preview cache is centralized outside video folder");
        var list = (ListBox)preview.FindName("ClipList"); list.SelectedItems.Add(preview.Clips[0]); list.SelectedItems.Add(preview.Clips[1]); Pump();
        Check(preview.CanDelete && list.SelectedItems.Count == 2, "multiple selected videos enable deletion");
        Render(preview, Path.Combine(output, "library-with-items.png"));
        string selectedPath = preview.Clips[0].Path;
        Click(preview, "NavLibrary");
        Check(list.SelectedItems.Count == 2 && list.SelectedItems.Cast<ClipItem>().Any(x => x.Path == selectedPath), "refresh preserves selection and loaded previews");
        var task = preview.DeleteClipsAsync(list.SelectedItems.Cast<ClipItem>().ToArray());
        while (!task.IsCompleted) { Pump(); Thread.Sleep(25); }
        Check(task.GetAwaiter().GetResult() == 2 && preview.Clips.Count == 1 && paths.Count(File.Exists) == 1, "actual recycle-bin deletion removes only selected isolated fixtures");
        try { ClipDeletion.MoveToRecycleBin(fixture, preview.Active.OutputFolder); throw new Exception("expected outside-library rejection"); }
        catch (InvalidOperationException) { Check(File.Exists(fixture), "deletion rejects files outside current library"); }
        Layout(preview, 1040, 720); Render(preview, Path.Combine(output, "library-minimum.png"));
    }
    private sealed class FakeStartupRegistration : IStartupRegistration
    {
        public bool Enabled { get; private set; }
        public string Executable { get; private set; } = "";
        public string Value { get; private set; } = "";
        public void SetEnabled(bool enabled, string executablePath) { Enabled = enabled; Executable = executablePath; Value = enabled ? $"\"{executablePath}\" --startup" : ""; }
    }
    [DllImport("user32.dll")] private static extern bool RegisterHotKey(IntPtr hwnd, int id, uint modifiers, uint key);
    [DllImport("user32.dll")] private static extern bool UnregisterHotKey(IntPtr hwnd, int id);
    private static void Click(MainWindow w, string name) { ((Button)w.FindName(name)).RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Pump(); }
    private static void Check(bool ok, string reason) { if (!ok) throw new Exception("FAIL " + reason); checks++; Console.WriteLine("PASS " + reason); }
    private static void Pump() => Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
    private static void Layout(MainWindow w, double width, double height) { w.Width = width; w.Height = height; var root = (FrameworkElement)w.Content; root.Measure(new Size(width, height)); root.Arrange(new Rect(0, 0, width, height)); root.UpdateLayout(); Pump(); }
    private static void Render(FrameworkElement e, string path) { if (e is Window w) e = (FrameworkElement)w.Content; var b = new RenderTargetBitmap((int)e.ActualWidth, (int)e.ActualHeight, 96, 96, PixelFormats.Pbgra32); b.Render(e); var enc = new PngBitmapEncoder(); enc.Frames.Add(BitmapFrame.Create(b)); using var f = File.Create(path); enc.Save(f); }
    private static IEnumerable<DependencyObject> Logical(DependencyObject root) { yield return root; foreach (var child in LogicalTreeHelper.GetChildren(root).OfType<DependencyObject>()) foreach (var nested in Logical(child)) yield return nested; }
    private static IEnumerable<DependencyObject> Visual(DependencyObject root) { yield return root; for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++) foreach (var nested in Visual(VisualTreeHelper.GetChild(root, i))) yield return nested; }
    private static void AssertLabel(ComboBox c, string name) { c.ApplyTemplate(); var p = (ContentPresenter)c.Template.FindName("SelectionPresenter", c); Check(c.SelectedItem != null && Visual(p).OfType<TextBlock>().Any(x => x.Text == c.SelectedItem.ToString()), name + " shows a readable selected label"); }
}

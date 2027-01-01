using System.ComponentModel;
using System.Diagnostics;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;
using ReplayDock.Core;
using Forms = System.Windows.Forms;

namespace ReplayDock;

public sealed record Choice<T>(string Label, T Value)
{
    public override string ToString() => Label;
}
public partial class MainWindow : Window, INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;
    private readonly PreferencesStore store;
    private readonly IStartupRegistration startupRegistration;
    private readonly ClipLibrary library;
    private readonly ThumbnailService thumbnails = new();
    private CancellationTokenSource? libraryPreview;
    private bool deleting;
    public Preferences Active { get; private set; }
    public Preferences Draft { get; private set; }
    public string SettingsStatus { get; private set; } = "更改后点击右侧保存";
    public Brush SettingsStatusBrush { get; private set; } = Brushes.SlateGray;
    public List<Choice<string>> MicrophoneChoices { get; private set; } = [new("跟随系统默认麦克风", "")];
    public string MicrophoneHint { get; private set; } = "选择要录制的麦克风，也可取消录制麦克风。";
    public CaptureService Capture { get; } = new();
    private HotkeyManager? hotkeys; private Forms.NotifyIcon? tray; private readonly DispatcherTimer timer;
    private bool operating, saving, allowClose, exiting, hotkeyReady;
    private Task? stopping;
    private DateTime lastLibraryRefresh = DateTime.MinValue;
    public string Notice { get; private set; } = "尚未录制。先检查显示器与保存位置，再开始回录。";
    public string VersionLabel => typeof(MainWindow).Assembly.GetName().Version?.ToString(3) + "  正式版";
    public string? CaptureProblem { get; private set; }
    public Visibility CaptureProblemVisibility => CaptureProblem == null ? Visibility.Collapsed : Visibility.Visible;
    public List<ClipItem> Clips { get; private set; } = [];
    public IEnumerable<ClipItem> RecentClips => Clips.Take(2);
    public string SelectionLabel => $"已选择 {ClipList?.SelectedItems.Count ?? 0} 个 · 可按 Ctrl 多选";
    public bool CanDelete => !deleting && (ClipList?.SelectedItems.Count ?? 0) > 0;
    public Visibility EmptyLibraryVisibility => Clips.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    public string LibraryLabel => $"{Clips.Count} 个片段  ·  {Clips.Sum(x => x.Bytes) / 1073741824d:0.00} GB / {Active.LibraryLimitGiB} GB  ·  仅显示本工具生成的文件";
    public string StateLabel => operating ? "正在处理" : Capture.IsRunning ? "正在回录" : "尚未开始回录";
    public Brush StateBrush => Capture.IsRunning ? (Brush)FindResource("Accent") : Brushes.Gray;
    public string BufferedClock => TimeSpan.FromSeconds(Math.Floor(Capture.Stats.Seconds)).ToString(@"mm\:ss");
    public string BufferLabel => Capture.IsRunning ? $"当前可回放 / 最长 {Active.BufferSeconds} 秒" : "等待开始 · 缓存只留在本机内存";
    public double BufferPercent => Math.Min(100, Capture.Stats.Seconds / Active.BufferSeconds * 100);
    public string MemoryLabel => $"编码缓存 {Capture.Stats.Bytes / 1048576d:0} / {Active.MemoryMiB} MB";
    public string SaveLabel => saving ? "正在保存…" : $"保存最近 {Active.SaveSeconds} 秒";
    public string HotkeyLabel => Active.HotkeyLabel + (hotkeyReady ? "" : " · 快捷键不可用");
    public string RetentionLabel => $"最近 {Active.BufferSeconds} 秒";
    public string QualityLabel => QualityChoices.First(x => x.Value == Active.Quality).Label;
    public string AudioLabel => (Active.SystemAudio, Active.MicrophoneEnabled) switch { (true, true) => "系统声音 + 麦克风", (true, false) => "系统声音", (false, true) => "仅麦克风", _ => "仅画面" };
    public string StartLabel => Capture.IsRunning ? "停止回录" : "开始回录";
    public bool CanSave => Capture.IsRunning && Capture.Stats.VideoFrames > 0 && !saving && !operating && !deleting;
    public bool CanOperate => !operating && !saving && !deleting; public bool CanEnd => Capture.IsRunning && CanOperate; public bool CanConfigure => !Capture.IsRunning && CanOperate;
    public string SettingsHint => CanConfigure ? "更改后点击保存设置。程序不会自动开始录制。" : "录制中无法修改配置，请先在回放台停止回录。";
    public List<Choice<int>> RetentionChoices { get; } = [.. new[] { 30, 60, 120, 180, 300 }.Select(x => new Choice<int>(x + " 秒", x))];
    public List<Choice<int>> SaveChoices { get; } = [.. new[] { 15, 30, 60, 120, 180, 300 }.Select(x => new Choice<int>(x + " 秒", x))];
    public List<Choice<string>> QualityChoices { get; } = [new("720p · 30 FPS", "720p30"), new("1080p · 30 FPS", "1080p30"), new("1080p · 60 FPS", "1080p60")];
    public List<Choice<int>> MemoryChoices { get; } = [.. new[] { 128, 256, 512, 1024 }.Select(x => new Choice<int>(x + " MB", x))];
    public List<Choice<string>> ApiChoices { get; } = [new("桌面捕获 DXGI", "DesktopDuplication"), new("Windows 图形捕获 WGC", "WindowsGraphicsCapture")];
    public List<Choice<string>> DisplayChoices { get; } = [new("跟随主显示器", ""), .. Forms.Screen.AllScreens.Select((x, i) => new Choice<string>($"显示器 {i + 1} · {x.Bounds.Width} × {x.Bounds.Height}", x.DeviceName))];
    public List<Choice<int>> LibraryChoices { get; } = [.. new[] { 2, 5, 10, 20, 50 }.Select(x => new Choice<int>(x + " GB", x))];
    public List<Choice<int>> SessionChoices { get; } = [new("手动结束", 0), .. new[] { 60, 120, 180, 240 }.Select(x => new Choice<int>(x + " 分钟后停止并清空缓存", x))];
    public MainWindow(PreferencesStore store, IStartupRegistration? startupRegistration = null)
    {
        this.store = store; this.startupRegistration = startupRegistration ?? new StartupRegistration(); library = new ClipLibrary(store.DirectoryPath); Active = store.Load(); Draft = Clone(Active);
        Draft.PropertyChanged += DraftChanged;
        InitializeComponent(); DataContext = this; RefreshMicrophones(); SelectPage(0);
        if (store.LoadWarning != null) Notice = store.LoadWarning;
        SourceInitialized += (_, _) => InitializeNative();
        Capture.Failed += error => Dispatcher.BeginInvoke(async () => { if (!operating) { await StopRecordingAsync("录制已中断：" + error); } });
        timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) }; timer.Tick += TimerTick; timer.Start();
        SystemEvents.SessionSwitch += SessionSwitch; SystemEvents.PowerModeChanged += PowerChanged; SystemEvents.SessionEnding += SessionEnding;
        Closing += WindowClosing; Closed += (_, _) => Cleanup(); RefreshLibrary();
    }
    private void InitializeNative()
    {
        if (Active.RunAtStartup)
        {
            try { startupRegistration.SetEnabled(true, Environment.ProcessPath ?? throw new InvalidOperationException("无法取得程序路径。")); }
            catch (Exception e) { App.Log(e); Notice = "自动启动路径无法更新：" + e.Message; }
        }
        hotkeys = new(new WindowInteropHelper(this).Handle); hotkeys.Pressed += async () => { if (!CanSave) { if (!saving) SetNotice("请先开始回录，并等待缓存就绪。"); return; } await SaveReplayAsync(); };
        hotkeyReady = hotkeys.Register(Active); if (!hotkeyReady) Notice = "保存快捷键被其他程序占用。可在设置中换键，界面保存按钮仍可使用。";
        tray = new Forms.NotifyIcon { Text = "回放坞 · 尚未录制", Icon = System.Drawing.Icon.ExtractAssociatedIcon(Environment.ProcessPath!) ?? System.Drawing.SystemIcons.Application, Visible = true };
        var menu = new Forms.ContextMenuStrip(); menu.Items.Add("显示主界面", null, (_, _) => Dispatcher.Invoke(ShowWindow));
        menu.Items.Add("保存刚才片段", null, async (_, _) => await Dispatcher.InvokeAsync(async () => await SaveReplayAsync()));
        menu.Items.Add("停止回录并退出", null, async (_, _) => await Dispatcher.InvokeAsync(ExitAsync)); tray.ContextMenuStrip = menu; tray.DoubleClick += (_, _) => Dispatcher.Invoke(ShowWindow); Update();
    }
    private void TimerTick(object? sender, EventArgs e)
    {
        Update(true); if (!Capture.IsRunning) return;
        if (Capture.LastError is { } error) { _ = StopRecordingAsync("录制中断：" + error); return; }
        if (Active.MaxSessionMinutes > 0 && DateTime.Now - Capture.StartedAt > TimeSpan.FromMinutes(Active.MaxSessionMinutes)) _ = StopRecordingAsync("已达到设定时长，回录停止，未保存缓存已清空。");
        if (DateTime.Now - lastLibraryRefresh > TimeSpan.FromSeconds(30)) RefreshLibrary();
    }
    private static Preferences Clone(Preferences p) => JsonSerializer.Deserialize<Preferences>(JsonSerializer.Serialize(p))!;
    private void DraftChanged(object? sender, PropertyChangedEventArgs e) => SetSettingsStatus("有未保存的更改");
    private void SetSettingsStatus(string text, bool error = false)
    {
        SettingsStatus = text; SettingsStatusBrush = (Brush)FindResource(error ? "Error" : "Muted");
        PropertyChanged?.Invoke(this, new(nameof(SettingsStatus)));
        PropertyChanged?.Invoke(this, new(nameof(SettingsStatusBrush)));
    }
    private void RefreshMicrophones()
    {
        try
        {
            var inputs = AudioConfiguration.EnumerateInputs();
            MicrophoneChoices = [new("跟随系统默认麦克风", ""), .. inputs.Select(x => new Choice<string>(x.Label + (x.IsDefault ? " · 默认" : ""), x.DeviceId))];
            MicrophoneHint = inputs.Count == 0 ? "未发现麦克风。连接耳机后点击刷新。" : "选择耳机或其他输入设备。两种声音会混合保存到同一音轨。";
            if (!string.IsNullOrEmpty(Draft.MicrophoneDevice) && !inputs.Any(x => x.DeviceId == Draft.MicrophoneDevice))
            { MicrophoneChoices.Add(new("已断开的麦克风 · 请重新选择", Draft.MicrophoneDevice)); MicrophoneHint = "之前选择的麦克风已断开，开始录制前请连接或重新选择。"; }
        }
        catch (Exception e) { App.Log(e); MicrophoneHint = "麦克风列表读取失败。请检查设备后点击刷新。"; }
        PropertyChanged?.Invoke(this, new(nameof(MicrophoneChoices)));
        PropertyChanged?.Invoke(this, new(nameof(MicrophoneHint)));
    }
    private void RefreshMicrophonesClick(object s, RoutedEventArgs e) => RefreshMicrophones();
    private void Update(bool runtimeOnly = false)
    {
        if (runtimeOnly) foreach (var name in new[] { nameof(BufferedClock), nameof(BufferLabel), nameof(BufferPercent), nameof(MemoryLabel), nameof(CanSave) }) PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
        else PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(null));
        if (tray != null) tray.Text = Capture.IsRunning ? "回放坞 · 正在回录" : "回放坞 · 尚未录制";
    }
    private void SetNotice(string s) { Notice = s; Update(); }
    public async Task StartRecordingAsync(IntPtr ownedTestWindow = default)
    {
        if (operating || stopping != null || Capture.IsRunning) return; operating = true; CaptureProblem = null; SetNotice("正在初始化屏幕捕获和编码器…");
        try
        {
            RecordingDiagnostics.Save(Active, "正在检查启动环境");
            RecordingDiagnostics.EnsureSupported();
            ClipLibrary.CheckSpace(Active.OutputFolder, 1048576, Active.LibraryLimitGiB);
            await Capture.StartAsync(Active, ownedTestWindow);
            RecordingDiagnostics.Save(Active, "已开始回录");
            SetNotice("正在回录整块显示器。弹窗、聊天与电脑播放的声音也可能被录入。");
        }
        catch (Exception e)
        {
            App.Log(e); CaptureProblem = RecordingDiagnostics.Describe(e);
            RecordingDiagnostics.Save(Active, "无法开始回录", e);
            SetNotice("回录未启动：" + CaptureProblem); throw;
        }
        finally { operating = false; Update(); }
    }
    public Task StopRecordingAsync(string reason = "已停止回录，未保存缓存已清空。已保存的录像保留。") => stopping ??= StopCoreAsync(reason);
    private async Task StopCoreAsync(string reason)
    {
        // A lock/suspend request arriving during encoder startup must still stop it.
        await Task.Yield();
        while (operating) await Task.Delay(50);
        operating = true; Update();
        try { await Capture.StopAsync(); SetNotice(reason); }
        catch (Exception e) { App.Log(e); SetNotice("停止时发生错误：" + e.Message); }
        finally { operating = false; stopping = null; Update(); }
    }
    public async Task<ClipInfo?> SaveReplayAsync(int? seconds = null)
    {
        if (saving || operating) return null; if (!Capture.IsRunning) { SetNotice("请先开始回录。"); return null; }
        saving = true; Update();
        try
        {
            // Snapshot before any await: a delayed export cannot move the clip endpoint.
            var snapshot = Capture.Snapshot(seconds ?? Active.SaveSeconds);
            var clip = await library.SaveAsync(snapshot, Active); RefreshLibrary();
            SetNotice($"已保存 {clip.Seconds:0.0} 秒 · {clip.FileName}");
            if (!IsVisible || WindowState == WindowState.Minimized) tray?.ShowBalloonTip(2500, "片段已保存", $"{clip.Seconds:0.0} 秒 · 在录像库查看", Forms.ToolTipIcon.None);
            return clip;
        }
        catch (Exception e) { App.Log(e); SetNotice("保存未完成：" + e.Message); if (!IsVisible) tray?.ShowBalloonTip(3500, "保存未完成", e.Message, Forms.ToolTipIcon.None); return null; }
        finally { saving = false; Update(); }
    }
    private void RefreshLibrary()
    {
        if (deleting) return;
        try
        {
            var selected = ClipList?.SelectedItems.OfType<ClipItem>().Select(x => x.Path).ToHashSet(StringComparer.OrdinalIgnoreCase) ?? [];
            var old = Clips.ToDictionary(x => x.Path, StringComparer.OrdinalIgnoreCase);
            Clips = library.Read(Active.OutputFolder).Select(c =>
            {
                string thumb = library.Metadata.ThumbnailPath(new FileInfo(c.Path));
                return old.TryGetValue(c.Path, out var item) && item.ThumbnailPath == thumb ? item : new ClipItem(c, thumb);
            }).ToList();
            lastLibraryRefresh = DateTime.Now;
            libraryPreview?.Cancel(); var cancellation = new CancellationTokenSource(); libraryPreview = cancellation;
            Update();
            if (ClipList != null) foreach (var item in Clips.Where(x => selected.Contains(x.Path))) ClipList.SelectedItems.Add(item);
            _ = LoadPreviewsAsync(Clips.Where(x => !x.PreviewLoaded).ToArray(), cancellation);
        }
        catch (Exception e) { App.Log(e); SetNotice("录像库无法读取：" + e.Message); }
    }
    private async Task LoadPreviewsAsync(ClipItem[] items, CancellationTokenSource cancellation)
    {
        try
        {
            foreach (var item in items)
            {
                cancellation.Token.ThrowIfCancellationRequested();
                try
                {
                    var preview = await thumbnails.LoadAsync(item, cancellation.Token);
                    cancellation.Token.ThrowIfCancellationRequested();
                    if (!Clips.Contains(item)) continue;
                    item.CompletePreview(preview.Image, preview.Seconds);
                    if (preview.Seconds > 0 && File.Exists(item.Path))
                        try { library.Metadata.Put(item.Info); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { App.Log(e); }
                }
                catch (OperationCanceledException) { throw; }
                catch (Exception e) { App.Log(e); item.CompletePreview(null, 0); }
            }
        }
        catch (OperationCanceledException) { }
        finally { if (ReferenceEquals(libraryPreview, cancellation)) libraryPreview = null; cancellation.Dispose(); }
    }
    private void ClipSelectionChanged(object s, SelectionChangedEventArgs e) { PropertyChanged?.Invoke(this, new(nameof(SelectionLabel))); PropertyChanged?.Invoke(this, new(nameof(CanDelete))); }
    private async void DeleteClipsClick(object s, RoutedEventArgs e)
    {
        var selected = ClipList.SelectedItems.OfType<ClipItem>().ToArray();
        if (!CanDelete || selected.Length == 0) return;
        if (MessageBox.Show(this, $"将选中的 {selected.Length} 个视频移到回收站？已打开的对应回看窗口会关闭。其他录像会保留。", "删除所选录像", MessageBoxButton.OKCancel, MessageBoxImage.Question, MessageBoxResult.Cancel) != MessageBoxResult.OK) return;
        await DeleteClipsAsync(selected);
    }
    public async Task<int> DeleteClipsAsync(IReadOnlyList<ClipItem> selected)
    {
        if (deleting || selected.Count == 0) return 0;
        if (selected.Any(x => !Clips.Contains(x))) throw new InvalidOperationException("所选视频已变化，请刷新后重试。");
        deleting = true; libraryPreview?.Cancel(); Update(); int removed = 0; var errors = new List<string>();
        string folder = Active.OutputFolder;
        try
        {
            foreach (var item in selected.Distinct())
            {
                foreach (var player in OwnedWindows.OfType<PlayerWindow>().Where(x => string.Equals(x.ClipPath, item.Path, StringComparison.OrdinalIgnoreCase)).ToArray()) player.Close();
                try
                {
                    await Task.Run(() => ClipDeletion.MoveToRecycleBin(item.Path, folder));
                    if (File.Exists(item.Path)) throw new IOException("文件仍在原位置。");
                    removed++;
                    try { library.Forget(item.Info, item.ThumbnailPath); } catch (Exception x) { App.Log(x); }
                }
                catch (Exception x) { App.Log(x); errors.Add(item.FileName + "：" + x.Message); }
            }
        }
        finally { deleting = false; RefreshLibrary(); }
        SetNotice($"已移到回收站 {removed} 个视频。" + (errors.Count > 0 ? $" {errors.Count} 个未删除：" + errors[0] : ""));
        return removed;
    }
    private void SelectPage(int index)
    {
        FrameworkElement[] pages = [HomePage, LibraryPage, SettingsPage, HelpPage]; Button[] buttons = [NavHome, NavLibrary, NavSettings, NavHelp];
        for (int i = 0; i < pages.Length; i++) { pages[i].Visibility = i == index ? Visibility.Visible : Visibility.Collapsed; buttons[i].Background = i == index ? new SolidColorBrush(Color.FromArgb(210, 255, 255, 255)) : Brushes.Transparent; buttons[i].Foreground = i == index ? (Brush)FindResource("Accent") : (Brush)FindResource("Muted"); }
        if (index == 1) RefreshLibrary();
    }
    private void NavClick(object sender, RoutedEventArgs e) => SelectPage(int.Parse((string)((Button)sender).Tag));
    private void SettingsClick(object s, RoutedEventArgs e) => SelectPage(2); private void LibraryClick(object s, RoutedEventArgs e) => SelectPage(1);
    private async void ToggleCaptureClick(object s, RoutedEventArgs e)
    {
        if (Capture.IsRunning) await StopRecordingAsync();
        else try { await StartRecordingAsync(); }
        catch (Exception error) { ShowCaptureError(error); }
    }
    private void ShowCaptureError(Exception? error = null) => new CaptureErrorWindow(CaptureProblem ?? "未能开始回录，请查看诊断报告。",
        RecordingDiagnostics.BuildReport(Active, "无法开始回录", error)) { Owner = this }.ShowDialog();
    private void CaptureErrorDetailsClick(object s, RoutedEventArgs e)
    {
        string report;
        try { report = File.ReadAllText(Path.Combine(App.DataDirectory, RecordingDiagnostics.ReportName)); }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException) { report = RecordingDiagnostics.BuildReport(Active, CaptureProblem ?? "诊断报告"); }
        new CaptureErrorWindow(CaptureProblem ?? "请查看诊断信息。", report) { Owner = this }.ShowDialog();
    }
    private void GenerateDiagnosticsClick(object s, RoutedEventArgs e)
    {
        // Preserve the last failure and its native exception details until the
        // next recording attempt; generating a report must not erase evidence.
        if (CaptureProblem == null) RecordingDiagnostics.Save(Active, Capture.IsRunning ? "正在回录" : "尚未开始回录");
        OpenDataClick(s, e);
        SetNotice("诊断报告为 " + RecordingDiagnostics.ReportName + "，请将该文本文件反馈给开发者。报告不包含录像或音频。");
    }
    private async void SaveClipClick(object s, RoutedEventArgs e) => await SaveReplayAsync(); private async void EndSessionClick(object s, RoutedEventArgs e) => await StopRecordingAsync();
    private void OpenFolderClick(object s, RoutedEventArgs e) { try { Directory.CreateDirectory(Active.OutputFolder); Process.Start(new ProcessStartInfo(Active.OutputFolder) { UseShellExecute = true }); } catch (Exception x) { SetNotice(x.Message); } }
    private void OpenDataClick(object s, RoutedEventArgs e) { Directory.CreateDirectory(store.DirectoryPath); Process.Start(new ProcessStartInfo(store.DirectoryPath) { UseShellExecute = true }); }
    private void OpenLicensesClick(object s, RoutedEventArgs e) => new LicenseWindow { Owner = this }.ShowDialog();
    private void RefreshLibraryClick(object s, RoutedEventArgs e) => RefreshLibrary();
    private void PlayClipClick(object s, RoutedEventArgs e) { if (((Button)s).Tag is ClipItem item) { var c = item.Info; if (!File.Exists(c.Path)) { SetNotice("文件已被移动，请刷新录像库。"); return; } new PlayerWindow(c) { Owner = this }.Show(); } }
    private void LocateClipClick(object s, RoutedEventArgs e) { if (((Button)s).Tag is ClipItem c) { if (!File.Exists(c.Path)) { SetNotice("文件已被移动，请刷新录像库。"); return; } var start = new ProcessStartInfo("explorer.exe") { UseShellExecute = true }; start.ArgumentList.Add("/select," + c.Path); Process.Start(start); } }
    private void BrowseFolderClick(object s, RoutedEventArgs e) { var dialog = new OpenFolderDialog { Title = "选择录像保存文件夹", InitialDirectory = Directory.Exists(Draft.OutputFolder) ? Draft.OutputFolder : Environment.GetFolderPath(Environment.SpecialFolder.MyVideos) }; if (dialog.ShowDialog(this) == true) { Draft.OutputFolder = dialog.FolderName; Update(); } }
    private void SaveSettingsClick(object s, RoutedEventArgs e)
    {
        if (!CanConfigure) return;
        // Explicitly commit focused editors too; saving must not depend on focus loss.
        foreach (var field in SettingsFields(SettingsPage))
        {
            if (field is TextBox t) t.GetBindingExpression(TextBox.TextProperty)?.UpdateSource();
            if (field is Selector c) c.GetBindingExpression(Selector.SelectedValueProperty)?.UpdateSource();
            if (field is ToggleButton b) b.GetBindingExpression(ToggleButton.IsCheckedProperty)?.UpdateSource();
            if (field is Slider slider) slider.GetBindingExpression(Slider.ValueProperty)?.UpdateSource();
        }
        bool changedHotkey = false, changedStartup = false;
        try
        {
            if (Draft.SaveSeconds > Draft.BufferSeconds) throw new InvalidOperationException("保存片段长度不能大于循环缓存时长，请调整这两个选项。");
            if (string.IsNullOrWhiteSpace(Draft.OutputFolder) || !Path.IsPathFullyQualified(Draft.OutputFolder)) throw new InvalidOperationException("请选择完整的本地保存路径。");
            if (!HotkeyGesture.IsValid(Draft.HotkeyModifiers, Draft.HotkeyKey)) throw new InvalidOperationException("请录入包含 Ctrl、Alt 或 Win 的有效快捷键。");
            var candidate = Clone(Draft); candidate.Validate();
            Directory.CreateDirectory(candidate.OutputFolder); var probe = Path.Combine(candidate.OutputFolder, ".ReplayDock-write-" + Guid.NewGuid().ToString("N")); using (var f = new FileStream(probe, FileMode.CreateNew, FileAccess.Write, FileShare.None, 1, FileOptions.DeleteOnClose)) f.WriteByte(0);
            bool conflict = false;
            if (hotkeys != null && (candidate.HotkeyKey != Active.HotkeyKey || candidate.HotkeyModifiers != Active.HotkeyModifiers || !hotkeyReady))
            {
                changedHotkey = true;
                if (!hotkeys.Register(candidate))
                {
                    candidate.HotkeyKey = Active.HotkeyKey; candidate.HotkeyModifiers = Active.HotkeyModifiers;
                    hotkeyReady = hotkeys.Register(Active); conflict = true;
                }
                else hotkeyReady = true;
            }
            if (candidate.RunAtStartup != Active.RunAtStartup)
            {
                startupRegistration.SetEnabled(candidate.RunAtStartup, Environment.ProcessPath ?? throw new InvalidOperationException("无法取得程序路径。"));
                changedStartup = true;
            }
            store.Save(candidate);
            Active = Clone(candidate); Draft.PropertyChanged -= DraftChanged; Draft = Clone(Active); Draft.PropertyChanged += DraftChanged;
            RefreshLibrary();
            var message = conflict ? $"其他设置已保存；快捷键冲突，仍使用 {Active.HotkeyLabel}。" : "已保存 · 下次开始回录时生效";
            SetSettingsStatus(message, conflict); SetNotice(message);
        }
        catch (Exception x)
        {
            if (changedHotkey && hotkeys != null) hotkeyReady = hotkeys.Register(Active);
            if (changedStartup) try { startupRegistration.SetEnabled(Active.RunAtStartup, Environment.ProcessPath ?? throw new InvalidOperationException("无法取得程序路径。")); } catch (Exception rollback) { App.Log(rollback); }
            SetSettingsStatus("未保存：" + x.Message, true); SetNotice("设置未保存：" + x.Message);
        }
    }
    private static IEnumerable<DependencyObject> SettingsFields(DependencyObject root)
    {
        yield return root;
        foreach (var child in LogicalTreeHelper.GetChildren(root).OfType<DependencyObject>())
            foreach (var nested in SettingsFields(child)) yield return nested;
    }
    private void RestoreDefaultsClick(object s, RoutedEventArgs e)
    {
        if (!CanConfigure) return;
        string folder = Draft.OutputFolder; Draft.PropertyChanged -= DraftChanged;
        Draft = new Preferences { OutputFolder = folder }; Draft.PropertyChanged += DraftChanged;
        RefreshMicrophones(); Update(); SetSettingsStatus("已恢复默认选项，保留保存位置。点击保存设置后生效。");
    }
    private void HotkeyFocus(object s, System.Windows.Input.KeyboardFocusChangedEventArgs e) { hotkeys?.Suspend(); }
    private void HotkeyBlur(object s, System.Windows.Input.KeyboardFocusChangedEventArgs e) { if (hotkeys != null) { hotkeyReady = hotkeys.Register(Active); Update(); } }
    private void SessionSwitch(object sender, SessionSwitchEventArgs e) { if (e.Reason is SessionSwitchReason.SessionLock or SessionSwitchReason.SessionLogoff or SessionSwitchReason.ConsoleDisconnect or SessionSwitchReason.RemoteDisconnect) Dispatcher.BeginInvoke(async () => await StopRecordingAsync("会话已锁定或断开，回录停止并清空缓存。")); }
    private void PowerChanged(object sender, PowerModeChangedEventArgs e) { if (e.Mode == PowerModes.Suspend) Dispatcher.BeginInvoke(async () => await StopRecordingAsync("系统休眠，回录停止并清空缓存。")); }
    private void SessionEnding(object sender, SessionEndingEventArgs e) => Dispatcher.BeginInvoke(async () => await StopRecordingAsync("系统会话结束。"));
    private void ShowWindow() { Show(); WindowState = WindowState.Normal; Activate(); }
    private void MinimizeClick(object s, RoutedEventArgs e) => WindowState = WindowState.Minimized; private void MaximizeClick(object s, RoutedEventArgs e) => WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized; private void CloseClick(object s, RoutedEventArgs e) => Close();
    private async void ExitClick(object s, RoutedEventArgs e) => await ExitAsync();
    public async Task ExitAsync() { if (exiting) return; exiting = true; while (saving || operating || deleting) await Task.Delay(100); await StopRecordingAsync(); allowClose = true; Close(); }
    private async void WindowClosing(object? s, CancelEventArgs e) { if (allowClose) return; e.Cancel = true; if (Capture.IsRunning && Active.MinimizeToTray && !exiting) { Hide(); tray?.ShowBalloonTip(2500, "回录继续进行", "程序已收起到托盘。离机前请停止回录。", Forms.ToolTipIcon.None); } else await ExitAsync(); }
    private void Cleanup() { libraryPreview?.Cancel(); timer.Stop(); hotkeys?.Dispose(); tray?.Dispose(); SystemEvents.SessionSwitch -= SessionSwitch; SystemEvents.PowerModeChanged -= PowerChanged; SystemEvents.SessionEnding -= SessionEnding; }
}

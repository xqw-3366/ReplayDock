using System.Runtime.InteropServices;
using System.Text;
using ReplayDock.Core;

namespace ReplayDock;

// Keep this type independent of ScreenRecorderLib: it must work even when the
// mixed-mode recorder cannot load because a system dependency is missing.
public static class RecordingDiagnostics
{
    public const string ReportName = "recording-diagnostics.txt";
    private static readonly string[] RuntimeLibraries = ["MSVCP140.dll", "CONCRT140.dll", "VCRUNTIME140.dll", "VCRUNTIME140_1.dll"];
    private static readonly string[] MediaLibraries = ["MF.dll", "MFPlat.dll", "MFReadWrite.dll"];

    public static IReadOnlyList<string> CheckEnvironment(Version windows, bool isX64, Func<string, bool> canLoad)
    {
        var issues = new List<string>();
        if (windows.Major < 10 || windows.Build < 19041)
            issues.Add($"当前系统版本为 {windows}。本版本要求 Windows 10 2004（内部版本 19041）或更新的 Windows 10 / 11。请按 Win+R，输入 winver 查看；旧版或精简系统需由网吧管理员确认升级。");
        if (!isX64) issues.Add("此便携版只支持 x64 Windows，当前进程架构不符合要求。");
        var runtime = RuntimeLibraries.Where(x => !canLoad(x)).ToArray();
        if (runtime.Length > 0)
            issues.Add("录屏所需的 Microsoft Visual C++ x64 运行库缺失或无法加载：" + string.Join("、", runtime) + "。请让网吧管理员安装或修复微软官方 Visual C++ 2015–2022 x64 运行库：https://aka.ms/vs/17/release/vc_redist.x64.exe");
        var media = MediaLibraries.Where(x => !canLoad(x)).ToArray();
        if (media.Length > 0)
            issues.Add("Windows 媒体组件缺失或无法加载：" + string.Join("、", media) + "。Windows N / KN 请由管理员添加媒体功能包；精简或无盘系统需恢复媒体组件，重新以管理员运行不能补齐这些组件。");
        return issues;
    }

    public static IReadOnlyList<string> CheckEnvironment() => CheckEnvironment(Environment.OSVersion.Version,
        RuntimeInformation.ProcessArchitecture == Architecture.X64, CanLoadSystemLibrary);

    private static bool CanLoadSystemLibrary(string name)
    {
        // An explicit System32 path avoids loading a same-named DLL from the
        // current working directory. This release uses the system VC runtime.
        if (!NativeLibrary.TryLoad(Path.Combine(Environment.SystemDirectory, name), out var handle)) return false;
        NativeLibrary.Free(handle); return true;
    }

    public static void EnsureSupported()
    {
        var issues = CheckEnvironment();
        if (issues.Count > 0) throw new InvalidOperationException(string.Join("\n\n", issues));
    }

    public static string Describe(Exception exception)
    {
        var messages = new List<string>();
        for (Exception? current = exception; current != null; current = current.InnerException)
            if (!string.IsNullOrWhiteSpace(current.Message) && !messages.Contains(current.Message)) messages.Add(current.Message);
        string detail = string.Join("\n", messages);
        if (exception is TimeoutException)
            detail = "屏幕捕获或编码器在 15 秒内没有完成启动。可先切回桌面，将画质改为 720p · 30 FPS，再切换另一种捕获方式测试。\n" + detail;
        if (Chain(exception).Any(x => x is DllNotFoundException or FileNotFoundException or FileLoadException or BadImageFormatException))
            detail += "\n录屏组件无法加载。请确认使用完整的便携包或正式单文件版，并检查 VC++ x64 运行库及 Windows 媒体组件。";
        return detail;
    }

    private static IEnumerable<Exception> Chain(Exception exception)
    { for (Exception? current = exception; current != null; current = current.InnerException) yield return current; }

    public static string BuildReport(Preferences p, string state, Exception? exception = null)
    {
        var report = new StringBuilder();
        report.AppendLine("ReplayDock 录制诊断报告（不包含视频、截图或音频）");
        report.AppendLine("时间：" + DateTimeOffset.Now.ToString("O"));
        report.AppendLine("程序版本：" + typeof(RecordingDiagnostics).Assembly.GetName().Version);
        report.AppendLine("Windows：" + RuntimeInformation.OSDescription);
        report.AppendLine("系统内部版本：" + Environment.OSVersion.Version);
        report.AppendLine($"系统架构：{RuntimeInformation.OSArchitecture}；进程架构：{RuntimeInformation.ProcessArchitecture}");
        report.AppendLine(".NET：" + RuntimeInformation.FrameworkDescription);
        report.AppendLine("状态：" + state);
        report.AppendLine($"捕获方式：{p.CaptureApi}；画质：{p.Quality}；缓存秒数：{p.BufferSeconds}");
        report.AppendLine($"系统声音：{p.SystemAudio}；麦克风：{p.MicrophoneEnabled}；麦克风选择：{(string.IsNullOrEmpty(p.MicrophoneDevice) ? "跟随默认" : "指定设备")}；降噪：{p.MicrophoneNoiseSuppression}");
        try
        {
            var issues = CheckEnvironment();
            report.AppendLine("组件检查：" + (issues.Count == 0 ? "基础组件可加载（不代表显卡、音频设备及录屏接口一定可用）" : string.Join("\n", issues)));
        }
        catch (Exception e) { report.AppendLine("组件检查未完成：" + e.Message); }
        if (exception != null) { report.AppendLine("错误及调用栈："); report.AppendLine(exception.ToString()); }
        report.AppendLine("请同时反馈：桌面上能否开始回录、游戏名称（若仅游戏内失败），以及网吧是否限制录屏。");
        return report.ToString();
    }

    public static void Save(Preferences p, string state, Exception? exception = null)
    {
        try
        {
            Directory.CreateDirectory(App.DataDirectory);
            File.WriteAllText(Path.Combine(App.DataDirectory, ReportName), BuildReport(p, state, exception));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { App.Log(e); }
    }
}

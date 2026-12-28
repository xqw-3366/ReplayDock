using Microsoft.Win32;

namespace ReplayDock;

public interface IStartupRegistration
{
    void SetEnabled(bool enabled, string executablePath);
}

/// <summary>Per-user logon launch. It opens the UI only; it never begins capture.</summary>
public sealed class StartupRegistration : IStartupRegistration
{
    public const string ValueName = "ReplayDock";
    private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private readonly RegistryKey? testKey;
    public StartupRegistration(RegistryKey? testKey = null) => this.testKey = testKey;

    public void SetEnabled(bool enabled, string executablePath)
    {
        RegistryKey? key = testKey;
        bool dispose = false;
        try
        {
            if (key == null)
            {
                key = enabled ? Registry.CurrentUser.CreateSubKey(RunKeyPath, writable: true) : Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: true);
                dispose = key != null;
            }
            if (key == null) return;
            if (!enabled) { key.DeleteValue(ValueName, throwOnMissingValue: false); return; }
            if (!Path.IsPathFullyQualified(executablePath)) throw new ArgumentException("启动路径必须是完整的 EXE 路径。", nameof(executablePath));
            key.SetValue(ValueName, $"\"{executablePath}\" --startup", RegistryValueKind.String);
        }
        finally { if (dispose) key?.Dispose(); }
    }
}

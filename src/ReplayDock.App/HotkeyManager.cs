using System.Runtime.InteropServices;
using System.Windows.Interop;
using ReplayDock.Core;

namespace ReplayDock;

public sealed class HotkeyManager : IDisposable
{
    private readonly IntPtr hwnd; private readonly HwndSource source; private bool registered;
    private int modifiers, key;
    public event Action? Pressed;
    public HotkeyManager(IntPtr hwnd) { this.hwnd = hwnd; source = HwndSource.FromHwnd(hwnd); source.AddHook(Hook); }
    public bool Register(Preferences p)
    {
        if (registered && modifiers == p.HotkeyModifiers && key == p.HotkeyKey) return true;
        if (registered) UnregisterHotKey(hwnd, 0x52D0);
        registered = RegisterHotKey(hwnd, 0x52D0, (uint)p.HotkeyModifiers | 0x4000, (uint)p.HotkeyKey);
        if (registered) { modifiers = p.HotkeyModifiers; key = p.HotkeyKey; }
        return registered;
    }
    private IntPtr Hook(IntPtr h, int m, IntPtr w, IntPtr l, ref bool handled) { if (m == 0x312 && w.ToInt32() == 0x52D0) { handled = true; Pressed?.Invoke(); } return IntPtr.Zero; }
    public void Suspend() { if (registered) UnregisterHotKey(hwnd, 0x52D0); registered = false; }
    public void Dispose() { Suspend(); source.RemoveHook(Hook); }
    [DllImport("user32.dll", SetLastError = true)] private static extern bool RegisterHotKey(IntPtr h, int id, uint mods, uint key);
    [DllImport("user32.dll")] private static extern bool UnregisterHotKey(IntPtr h, int id);
}

namespace ReplayDock.Core;

public static class HotkeyGesture
{
    // MOD_ALT=1, CONTROL=2, SHIFT=4, WIN=8. Reject plain/Shift-only keys
    // so global shortcuts do not consume ordinary typing or movement keys.
    public static bool IsValid(int modifiers, int key) =>
        (modifiers & ~15) == 0 && (modifiers & 11) != 0 &&
        (key is >= 0x30 and <= 0x39 or >= 0x41 and <= 0x5a or >= 0x60 and <= 0x6f or >= 0x70 and <= 0x87 or
         0x08 or 0x09 or 0x0d or 0x1b or >= 0x20 and <= 0x28 or 0x2d or 0x2e or >= 0xba and <= 0xc0 or >= 0xdb and <= 0xdf or 0xe2);

    public static string Format(int modifiers, int key)
    {
        string name = key switch
        {
            >= 0x41 and <= 0x5a or >= 0x30 and <= 0x39 => ((char)key).ToString(),
            >= 0x70 and <= 0x87 => "F" + (key - 0x6f),
            >= 0x60 and <= 0x69 => "Num " + (key - 0x60),
            0x08 => "Backspace", 0x09 => "Tab", 0x0d => "Enter", 0x1b => "Esc",
            0x20 => "Space", 0x21 => "Page Up", 0x22 => "Page Down", 0x23 => "End", 0x24 => "Home",
            0x25 => "←", 0x26 => "↑", 0x27 => "→", 0x28 => "↓", 0x2d => "Insert", 0x2e => "Delete",
            0x6a => "Num *", 0x6b => "Num +", 0x6c => "Num Separator", 0x6d => "Num -", 0x6e => "Num .", 0x6f => "Num /",
            0xba => ";", 0xbb => "=", 0xbc => ",", 0xbd => "-", 0xbe => ".", 0xbf => "/",
            0xc0 => "OemTilde", 0xdb => "[", 0xdc => "OemPipe", 0xdd => "]", 0xde => "OemQuotes",
            0xdf => "Oem8", 0xe2 => "Oem102", _ => "未知按键"
        };
        return ((modifiers & 2) != 0 ? "Ctrl + " : "") + ((modifiers & 1) != 0 ? "Alt + " : "") +
            ((modifiers & 4) != 0 ? "Shift + " : "") + ((modifiers & 8) != 0 ? "Win + " : "") + name;
    }
}

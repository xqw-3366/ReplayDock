using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using ReplayDock.Core;

namespace ReplayDock;

public sealed class HotkeyBox : TextBox
{
    public static readonly DependencyProperty ModifiersProperty = DependencyProperty.Register(nameof(Modifiers), typeof(int), typeof(HotkeyBox), new FrameworkPropertyMetadata(3, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, Changed));
    public static readonly DependencyProperty KeyCodeProperty = DependencyProperty.Register(nameof(KeyCode), typeof(int), typeof(HotkeyBox), new FrameworkPropertyMetadata(0x58, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, Changed));
    public int Modifiers { get => (int)GetValue(ModifiersProperty); set => SetValue(ModifiersProperty, value); }
    public int KeyCode { get => (int)GetValue(KeyCodeProperty); set => SetValue(KeyCodeProperty, value); }
    public HotkeyBox() { IsReadOnly = true; IsReadOnlyCaretVisible = false; IsUndoEnabled = false; RefreshLabel(); }
    private static void Changed(DependencyObject d, DependencyPropertyChangedEventArgs e) => ((HotkeyBox)d).RefreshLabel();
    private void RefreshLabel() => Text = HotkeyGesture.Format(Modifiers, KeyCode);
    public bool TrySetGesture(int modifiers, int key)
    {
        if (!HotkeyGesture.IsValid(modifiers, key)) return false;
        SetCurrentValue(ModifiersProperty, modifiers); SetCurrentValue(KeyCodeProperty, key); RefreshLabel(); return true;
    }
    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        if (key == Key.Tab && Keyboard.Modifiers is ModifierKeys.None or ModifierKeys.Shift) { base.OnPreviewKeyDown(e); return; }
        e.Handled = true;
        if (key == Key.Escape && Keyboard.Modifiers == ModifierKeys.None) { RefreshLabel(); Keyboard.ClearFocus(); return; }
        if (key is Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt or Key.LeftShift or Key.RightShift or Key.LWin or Key.RWin) return;
        int mods = ((Keyboard.Modifiers & ModifierKeys.Alt) != 0 ? 1 : 0) | ((Keyboard.Modifiers & ModifierKeys.Control) != 0 ? 2 : 0) | ((Keyboard.Modifiers & ModifierKeys.Shift) != 0 ? 4 : 0) | ((Keyboard.Modifiers & ModifierKeys.Windows) != 0 ? 8 : 0);
        if (!TrySetGesture(mods, KeyInterop.VirtualKeyFromKey(key))) Text = "请同时按住 Ctrl、Alt 或 Win";
    }
    protected override void OnLostKeyboardFocus(KeyboardFocusChangedEventArgs e) { RefreshLabel(); base.OnLostKeyboardFocus(e); }
}

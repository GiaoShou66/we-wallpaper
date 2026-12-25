// A hidden window. Windows sends the hotkey to it, and other copies of the app talk to it.
using System;
using System.Windows.Forms;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.Input.KeyboardAndMouse;
using WeWallpaper.Core;

namespace WeWallpaper;

internal sealed class ControlWindow : NativeWindow, IDisposable
{
    public ControlWindow()
    {
        CreateHandle(new CreateParams { Caption = Config.ControlTitle });
    }

    public event Action? HotkeyPressed;
    public event Action? ShowAsked;
    public event Action? StopAsked;

    // "" turns the hotkey off. False when another program already uses it.
    public bool SetHotkey(string hotkey)
    {
        PInvoke.UnregisterHotKey((HWND)Handle, 1);
        if (!Hotkey.TryRead(hotkey, out uint modifiers, out uint key)) return true;
        return PInvoke.RegisterHotKey((HWND)Handle, 1, (HOT_KEY_MODIFIERS)modifiers | HOT_KEY_MODIFIERS.MOD_NOREPEAT, key);
    }

    public void Dispose()
    {
        DestroyHandle();
    }

    protected override void WndProc(ref Message message)
    {
        if (message.Msg == PInvoke.WM_HOTKEY) HotkeyPressed?.Invoke();
        else if (message.Msg == Config.ShowWindowMessage) ShowAsked?.Invoke();
        else if (message.Msg == PInvoke.WM_CLOSE) StopAsked?.Invoke();
        else base.WndProc(ref message);
    }

    // Without this, NativeWindow hides every error in WndProc and the app runs on.
    protected override void OnThreadException(Exception error)
    {
        Program.StopAfter(error);
    }
}

// Finds the windows of Claude Desktop and sets how see-through they are.
using System;
using System.Collections.Generic;
using System.IO;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.WindowsAndMessaging;
using WeWallpaper.Core;

namespace WeWallpaper;

internal static class ClaudeWindows
{
    // Set by --only-pid. The window test uses it, so it never touches the real Claude window.
    public static uint OnlyProcess;

    // Hidden windows too, because Claude hides its window when it goes to the tray.
    public static List<HWND> Find()
    {
        return Native.FindWindows(IsClaude);
    }

    public static bool IsClaude(HWND window)
    {
        if (Native.ClassName(window) != Config.ClaudeClass) return false;
        if (!PInvoke.GetWindow(window, GET_WINDOW_CMD.GW_OWNER).IsNull) return false;
        if (!Native.Style(window).HasFlag(WINDOW_STYLE.WS_CAPTION | WINDOW_STYLE.WS_THICKFRAME)) return false;

        uint processId = Native.ProcessId(window);
        if (OnlyProcess != 0 && processId != OnlyProcess) return false;
        string program = Path.GetFileName(Native.ProgramPath(processId));
        return string.Equals(program, Config.ClaudeProgram, StringComparison.OrdinalIgnoreCase);
    }

    // As it is without a wallpaper.
    public static void Restore(HWND window)
    {
        SetOpacity(window, 100);
        Native.SetAnimations(window, true);
    }

    // Never below the lowest opacity, so the window cannot disappear.
    public static void SetOpacity(HWND window, int percent)
    {
        byte wanted = (byte)(Math.Clamp(percent, Config.LowestOpacity, 100) * 255 / 100);
        WINDOW_EX_STYLE style = Native.ExtendedStyle(window);
        if (!style.HasFlag(WINDOW_EX_STYLE.WS_EX_LAYERED))
        {
            if (wanted == 255) return;
            Native.SetExtendedStyle(window, style | WINDOW_EX_STYLE.WS_EX_LAYERED);
        }
        if (Native.Alpha(window) == wanted) return;
        PInvoke.SetLayeredWindowAttributes(window, default, wanted, LAYERED_WINDOW_ATTRIBUTES_FLAGS.LWA_ALPHA);
    }
}

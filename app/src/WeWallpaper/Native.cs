// Small functions around the Windows API. CsWin32 makes the API calls from the names in NativeMethods.txt.
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Windows.Wdk.System.Threading;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Graphics.Dwm;
using Windows.Win32.System.Threading;
using Windows.Win32.UI.WindowsAndMessaging;

namespace WeWallpaper;

internal static class Native
{
    public static List<HWND> FindWindows(Predicate<HWND> wanted)
    {
        List<HWND> found = new();
        PInvoke.EnumWindows((window, data) =>
        {
            if (wanted(window)) found.Add(window);
            return true;
        }, default);
        return found;
    }

    public static string ClassName(HWND window)
    {
        Span<char> text = stackalloc char[256];
        int length = PInvoke.GetClassName(window, text);
        return text.Slice(0, length).ToString();
    }

    public static string Title(HWND window)
    {
        Span<char> text = stackalloc char[256];
        int length = PInvoke.GetWindowText(window, text);
        return text.Slice(0, length).ToString();
    }

    public static uint ProcessId(HWND window)
    {
        PInvoke.GetWindowThreadProcessId(window, out uint processId);
        return processId;
    }

    // The full path of a running program, or "" when Windows does not tell.
    public static string ProgramPath(uint processId)
    {
        using SafeHandle process = PInvoke.OpenProcess_SafeHandle(
            PROCESS_ACCESS_RIGHTS.PROCESS_QUERY_LIMITED_INFORMATION, false, processId);
        if (process.IsInvalid) return "";
        Span<char> path = stackalloc char[1024];
        uint length = (uint)path.Length;
        if (PInvoke.QueryFullProcessImageName(process, PROCESS_NAME_FORMAT.PROCESS_NAME_WIN32, path, ref length))
        {
            return path.Slice(0, (int)length).ToString();
        }
        return "";
    }

    // The program that started this one, or 0 when Windows does not tell.
    public static unsafe uint ParentProcess(uint processId)
    {
        using SafeHandle process = PInvoke.OpenProcess_SafeHandle(
            PROCESS_ACCESS_RIGHTS.PROCESS_QUERY_LIMITED_INFORMATION, false, processId);
        if (process.IsInvalid) return 0;
        PROCESS_BASIC_INFORMATION found = default;
        uint length = 0;
        Windows.Wdk.PInvoke.NtQueryInformationProcess(process, PROCESSINFOCLASS.ProcessBasicInformation,
            &found, (uint)sizeof(PROCESS_BASIC_INFORMATION), ref length);
        return (uint)found.InheritedFromUniqueProcessId;
    }

    public static WINDOW_STYLE Style(HWND window)
    {
        return (WINDOW_STYLE)PInvoke.GetWindowLongPtr(window, WINDOW_LONG_PTR_INDEX.GWL_STYLE);
    }

    public static void SetStyle(HWND window, WINDOW_STYLE style)
    {
        PInvoke.SetWindowLongPtr(window, WINDOW_LONG_PTR_INDEX.GWL_STYLE, (nint)style);
    }

    public static WINDOW_EX_STYLE ExtendedStyle(HWND window)
    {
        return (WINDOW_EX_STYLE)PInvoke.GetWindowLongPtr(window, WINDOW_LONG_PTR_INDEX.GWL_EXSTYLE);
    }

    public static void SetExtendedStyle(HWND window, WINDOW_EX_STYLE style)
    {
        PInvoke.SetWindowLongPtr(window, WINDOW_LONG_PTR_INDEX.GWL_EXSTYLE, (nint)style);
    }

    // 0 to 255, or -1 when the window has no opacity of its own.
    public static int Alpha(HWND window)
    {
        Span<byte> alpha = stackalloc byte[1];
        if (PInvoke.GetLayeredWindowAttributes(window, out _, alpha, out _)) return alpha[0];
        return -1;
    }

    // The next window below that can be seen. Windows keeps hidden input windows in between.
    public static HWND NextVisible(HWND window)
    {
        do
        {
            window = PInvoke.GetWindow(window, GET_WINDOW_CMD.GW_HWNDNEXT);
        }
        while (!window.IsNull && !PInvoke.IsWindowVisible(window));
        return window;
    }

    // The first window above that is always on top.
    public static HWND LastOnTop(HWND window)
    {
        do
        {
            window = PInvoke.GetWindow(window, GET_WINDOW_CMD.GW_HWNDPREV);
        }
        while (!window.IsNull && !ExtendedStyle(window).HasFlag(WINDOW_EX_STYLE.WS_EX_TOPMOST));
        return window;
    }

    // What the user sees of a window, without its invisible resize border.
    public static RECT FrameBounds(HWND window)
    {
        Span<RECT> place = stackalloc RECT[1];
        HRESULT result = PInvoke.DwmGetWindowAttribute(
            window, DWMWINDOWATTRIBUTE.DWMWA_EXTENDED_FRAME_BOUNDS, MemoryMarshal.AsBytes(place));
        if (result.Failed) PInvoke.GetWindowRect(window, out place[0]);
        return place[0];
    }

    // Cloaked: Windows keeps it out of sight, for example on another virtual desktop.
    public static bool IsCloaked(HWND window)
    {
        Span<int> cloaked = stackalloc int[1];
        HRESULT result = PInvoke.DwmGetWindowAttribute(
            window, DWMWINDOWATTRIBUTE.DWMWA_CLOAKED, MemoryMarshal.AsBytes(cloaked));
        return result.Succeeded && cloaked[0] != 0;
    }

    // Windows 11 rounds the corners of a window, but not when it fills the screen or one side of it.
    public static bool HasRoundCorners(HWND window)
    {
        return !PInvoke.IsZoomed(window) && !IsWindowArranged(window);
    }

    // Windows 10 has no round corners and ignores this.
    public static void SetRoundCorners(HWND window, bool round)
    {
        Span<DWM_WINDOW_CORNER_PREFERENCE> corners = stackalloc DWM_WINDOW_CORNER_PREFERENCE[1];
        if (round) corners[0] = DWM_WINDOW_CORNER_PREFERENCE.DWMWCP_ROUND;
        else corners[0] = DWM_WINDOW_CORNER_PREFERENCE.DWMWCP_DONOTROUND;
        PInvoke.DwmSetWindowAttribute(
            window, DWMWINDOWATTRIBUTE.DWMWA_WINDOW_CORNER_PREFERENCE, MemoryMarshal.AsBytes(corners));
    }

    // Windows 11 draws a thin line around every window with round corners.
    public static void RemoveBorder(HWND window)
    {
        Span<uint> color = stackalloc uint[] { PInvoke.DWMWA_COLOR_NONE };
        PInvoke.DwmSetWindowAttribute(window, DWMWINDOWATTRIBUTE.DWMWA_BORDER_COLOR, MemoryMarshal.AsBytes(color));
    }

    // Windows shows how a window grows and shrinks when it is maximized, restored or minimized.
    public static void SetAnimations(HWND window, bool wanted)
    {
        Span<int> off = stackalloc int[1];
        if (wanted) off[0] = 0;
        else off[0] = 1;
        PInvoke.DwmSetWindowAttribute(
            window, DWMWINDOWATTRIBUTE.DWMWA_TRANSITIONS_FORCEDISABLED, MemoryMarshal.AsBytes(off));
    }

    // Is it snapped to a side of the screen? CsWin32 does not know this one, because it is not in the Windows headers.
    [DllImport("user32.dll")]
    private static extern bool IsWindowArranged(HWND window);
}

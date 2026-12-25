// Black windows that look like Claude windows to the app, so a bug cannot hide the real Claude window.
using System;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Windows.Win32.Foundation;
using WeWallpaper.Core;

namespace WeWallpaper;

internal static class StandIn
{
    public const Keys TestKey = Keys.F24; // no other program uses it
    private const uint WM_KEYDOWN = 0x0100;
    private const uint WM_LBUTTONDOWN = 0x0201;
    private const uint NormalWindow = 0x00CF0000;
    private const uint WindowWithoutFrame = 0x80000000;
    private const int Black = 4;

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct WindowClass
    {
        public uint Style;
        public WindowProcedure Procedure;
        public int ClassExtra;
        public int WindowExtra;
        public nint Instance;
        public nint Icon;
        public nint Cursor;
        public nint Background;
        public string? MenuName;
        public string Name;
    }

    private delegate nint WindowProcedure(nint window, uint message, nint first, nint second);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern ushort RegisterClass(ref WindowClass definition);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern nint CreateWindowEx(uint extended, string className, string title, uint style, int x, int y, int width, int height, nint parent, nint menu, nint instance, nint data);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern nint DefWindowProc(nint window, uint message, nint first, nint second);
    [DllImport("gdi32.dll")]
    private static extern nint GetStockObject(int index);

    private static readonly WindowProcedure procedure = OnMessage; // kept here, so it is not collected while Windows calls it

    public static int Clicks { get; private set; }
    public static int KeyPresses { get; private set; }

    public static void Register()
    {
        WindowClass definition = new();
        definition.Procedure = procedure;
        definition.Background = GetStockObject(Black);
        definition.Name = Config.ClaudeClass;
        RegisterClass(ref definition);
    }

    // Not visible yet.
    public static HWND Create(int x, int y)
    {
        return (HWND)CreateWindowEx(0, Config.ClaudeClass, "WeWallpaper test", NormalWindow, x, y, 900, 600, 0, 0, 0, 0);
    }

    // A window of another program, as the app sees it. Not visible yet.
    public static HWND CreateOther()
    {
        return (HWND)CreateWindowEx(0, "STATIC", "another window", WindowWithoutFrame, 400, 300, 400, 300, 0, 0, 0, 0);
    }

    private static nint OnMessage(nint window, uint message, nint first, nint second)
    {
        if (message == WM_LBUTTONDOWN) Clicks++;
        if (message == WM_KEYDOWN && (Keys)first == TestKey) KeyPresses++;
        return DefWindowProc(window, message, first, second);
    }
}

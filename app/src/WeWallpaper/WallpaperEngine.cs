// Talks to Wallpaper Engine through its command line. Its settings file is only read.
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Text.Json;
using System.Threading;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.WindowsAndMessaging;
using WeWallpaper.Core;

namespace WeWallpaper;

internal static class WallpaperEngine
{
    public const string SettingsName = "config.json";
    private const int LongestStart = 10000;

    // The titles of windows that were asked for and did not come yet.
    private static readonly ConcurrentDictionary<string, Stopwatch> opening = new();

    // Plays a wallpaper in a window with this title. False when Wallpaper Engine is not running.
    public static bool Open(string title, string wallpaper, Size size)
    {
        string program = FindRunning();
        if (program == "") return false;
        Log.Write("Opening " + wallpaper);
        opening[title] = Stopwatch.StartNew();
        string outside = Config.Outside.ToString();
        Run(new ProcessStartInfo(program, new[] { "-control", "openWallpaper", "-file", wallpaper, "-playInWindow", title,
            "-width", size.Width.ToString(), "-height", size.Height.ToString(), "-x", outside, "-y", outside, "-borderless" }));
        return true;
    }

    public static void HasOpened(string title)
    {
        opening.TryRemove(title, out _);
    }

    // Waits for the windows that are still being opened, because only an open window can be closed.
    // Never use -control closeWallpaper for them: while a wallpaper loads, it makes Wallpaper Engine hang.
    public static void WaitForWindows()
    {
        foreach ((string title, Stopwatch time) in opening)
        {
            while (time.ElapsedMilliseconds < LongestStart && PInvoke.FindWindow(Config.WallpaperClass, title).IsNull)
            {
                if (FindRunning() == "") return;
                Thread.Sleep(50);
            }
        }
    }

    // Only the window with this title. The desktop keeps its sound.
    public static void Mute(string title)
    {
        string program = FindRunning();
        if (program == "") return;
        // Wallpaper Engine reads the text between RAW~( and )~END as it is, so its quotes must not be escaped.
        Run(new ProcessStartInfo(program,
            "-control applyProperties -location \"" + title + "\" -properties RAW~({\"volume\":0})~END"));
    }

    public static bool IsOurWindow(HWND window)
    {
        if (Native.ClassName(window) != Config.WallpaperClass) return false;
        return Native.Title(window).StartsWith(Config.WallpaperTitle, StringComparison.Ordinal);
    }

    public static List<HWND> FindWindows()
    {
        return Native.FindWindows(IsOurWindow);
    }

    // The title tells it, because the title is there before the first sound.
    public static bool MayBeHeard(HWND window)
    {
        return Native.Title(window).EndsWith(Config.SoundMark, StringComparison.Ordinal);
    }

    // The program that shows the web page in this window, or 0 when there is no page.
    public static uint PageProcess(HWND window)
    {
        HWND frame = PInvoke.GetWindow(window, GET_WINDOW_CMD.GW_CHILD);
        return Native.ProcessId(PInvoke.GetWindow(frame, GET_WINDOW_CMD.GW_CHILD));
    }

    // The path of the running program, or "".
    public static string FindRunning()
    {
        string found = "";
        foreach (string name in Config.WallpaperEnginePrograms)
        {
            foreach (Process process in Process.GetProcessesByName(name))
            {
                using (process)
                {
                    if (found == "") found = Native.ProgramPath((uint)process.Id);
                }
            }
        }
        return found;
    }

    // Also finds it when it is only installed. "" when it is not there.
    public static string FindProgram()
    {
        string program = FindRunning();
        if (program == "") program = Steam.FindWallpaperEngine();
        return program;
    }

    // The file of the desktop wallpaper, "" when there is none, or null when the settings cannot be read right now.
    public static string? ReadDesktopWallpaper()
    {
        string program = FindProgram();
        if (program == "") return "";
        try
        {
            string settings = File.ReadAllText(Path.Combine(Path.GetDirectoryName(program) ?? "", SettingsName));
            return DesktopWallpaper.Find(settings, Environment.UserName);
        }
        catch (Exception error) when (error is IOException || error is UnauthorizedAccessException || error is JsonException)
        {
            Log.Write("Cannot read the settings of Wallpaper Engine: " + error.Message);
            return null;
        }
    }

    private static void Run(ProcessStartInfo start)
    {
        Process.Start(start)?.Dispose();
    }
}

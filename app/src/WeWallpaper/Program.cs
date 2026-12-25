// Starts and stops the app, or repairs Claude with --restore.
using System;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Windows;
using Windows.Win32;
using Windows.Win32.Foundation;
using WeWallpaper.Core;
using Forms = System.Windows.Forms;

namespace WeWallpaper;

internal static class Program
{
    private static MainWindow? window; // null while it is closed

    // WeWallpaper.exe [--tray | --restore | --cleanup]
    // Only for tests: [--only-pid <process id>] [--data <folder>]
    [STAThread]
    private static void Main(string[] args)
    {
        Forms.Application.SetHighDpiMode(Forms.HighDpiMode.PerMonitorV2);
        Forms.Application.SetColorMode(Forms.SystemColorMode.System); // of the tray menu
        ReadTestOptions(args);
        bool inTray = args.Contains("--tray");
        bool isCleanup = args.Contains("--cleanup");
        if (isCleanup || args.Contains("--restore"))
        {
            StopRunningApp();
            Backdrop.RemoveAll();
            if (isCleanup) RemoveOwnFiles();
            return;
        }
        using Mutex onlyOne = new(true, Config.OnlyOneLock, out bool first);
        if (first) RunApp(inTray);
        else if (!inTray) ShowRunningApp();
    }

    // Exits at once. Otherwise Windows keeps the broken app for an error report.
    public static void StopAfter(object error)
    {
        Log.Write("Stopping after an error: " + error);
        RemoveEverything();
        StatusFile.SaveStatus(false, null, StatusFile.WithTime((error as Exception)?.Message ?? "Unknown error"));
        Environment.Exit(1);
    }

    private static void ReadTestOptions(string[] args)
    {
        int only = Array.IndexOf(args, "--only-pid");
        if (only >= 0) ClaudeWindows.OnlyProcess = uint.Parse(args[only + 1]);
        int data = Array.IndexOf(args, "--data");
        if (data >= 0) Config.DataFolder = args[data + 1];
    }

    private static void RunApp(bool inTray)
    {
        App app = new();
        app.DispatcherUnhandledException += (sender, problem) => StopAfter(problem.Exception);
        Forms.Application.ThreadException += (sender, problem) => StopAfter(problem.Exception);
        AppDomain.CurrentDomain.UnhandledException += (sender, problem) => StopAfter(problem.ExceptionObject);
        app.InitializeComponent();
        Texts.Load();

        Log.Write("Started version " + StatusFile.Version + ".");
        Backdrop.RemoveAll(); // repairs what a killed app left behind
        WebSound.Start();
        // Open until the very end, so --restore can see that the app is still running.
        using ControlWindow control = new();
        Controller controller = new(control);
        control.ShowAsked += () => ShowWindow(controller);
        control.StopAsked += app.Shutdown;
        // Not before Run, because only then "await" comes back to this thread.
        app.Startup += (sender, start) =>
        {
            controller.Start();
            if (!inTray) ShowWindow(controller);
        };
        using (new Tray(controller, () => ShowWindow(controller), app.Shutdown)) app.Run();
        controller.Stop();
        RemoveEverything();
        Log.Write("Stopped.");
    }

    private static void ShowWindow(Controller controller)
    {
        if (window == null)
        {
            window = new MainWindow(controller);
            window.Closed += (sender, end) => window = null;
            window.Show();
            controller.ScanLibrary();
        }
        if (window.WindowState == WindowState.Minimized) window.WindowState = WindowState.Normal;
        window.Activate();
    }

    private static void RemoveEverything()
    {
        Backdrop.IsOver = true;
        Backdrop.RemoveAll();
        WallpaperEngine.WaitForWindows();
        Backdrop.RemoveAll();
    }

    // For the uninstaller, which asks the user about the settings itself.
    private static void RemoveOwnFiles()
    {
        Startup.Set(false);
        StatusFile.Delete();
        Thumbnails.DeleteAll();
    }

    private static HWND FindRunningApp()
    {
        return PInvoke.FindWindow(null, Config.ControlTitle);
    }

    private static void ShowRunningApp()
    {
        HWND running = FindRunningApp();
        PInvoke.AllowSetForegroundWindow(Native.ProcessId(running)); // Windows lets only the program in front do that
        PInvoke.PostMessage(running, Config.ShowWindowMessage, default, default);
    }

    // Waits until it is gone, because Windows locks a running .exe.
    private static void StopRunningApp()
    {
        HWND running = FindRunningApp();
        if (running.IsNull) return;
        try
        {
            using Process app = Process.GetProcessById((int)Native.ProcessId(running));
            // Another program can have a window with this title.
            if (app.ProcessName != Process.GetCurrentProcess().ProcessName) return;
            PInvoke.PostMessage(running, PInvoke.WM_CLOSE, default, default);
            if (!app.WaitForExit(15000)) app.Kill();
        }
        catch (Exception error)
        {
            Log.Write("Cannot stop the running app: " + error.Message); // the repair must go on
        }
    }
}

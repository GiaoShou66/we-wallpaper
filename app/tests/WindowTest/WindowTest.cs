// Runs the real app on stand-in windows, so a bug cannot hide the real Claude window.
// It needs a speaker and Wallpaper Engine with two videos, a scene and a web wallpaper.
// It uses the mouse and keyboard for a moment.
// claude.exe [names of single tests]
// The exit code is the number of failed checks.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Threading;
using System.Windows.Forms;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.WindowsAndMessaging;
using WeWallpaper.Core;

namespace WeWallpaper;

internal static class WindowTest
{
    private const int LongestWait = 15000; // Wallpaper Engine can need some seconds for a window
    private const uint WM_QUERYENDSESSION = 0x0011;
    private const uint WM_ENDSESSION = 0x0016;
    private const uint WM_DISPLAYCHANGE = 0x007E;
    private const uint TrayMessage = 0x0800; // what Windows sends to the app for a click on its icon
    private const int RightButtonUp = 0x0205;
    private const SET_WINDOW_POS_FLAGS MoveOnly =
        SET_WINDOW_POS_FLAGS.SWP_NOSIZE | SET_WINDOW_POS_FLAGS.SWP_NOZORDER | SET_WINDOW_POS_FLAGS.SWP_NOACTIVATE;
    private const SET_WINDOW_POS_FLAGS SizeOnly =
        SET_WINDOW_POS_FLAGS.SWP_NOMOVE | SET_WINDOW_POS_FLAGS.SWP_NOZORDER | SET_WINDOW_POS_FLAGS.SWP_NOACTIVATE;
    private const SET_WINDOW_POS_FLAGS OrderOnly =
        SET_WINDOW_POS_FLAGS.SWP_NOSIZE | SET_WINDOW_POS_FLAGS.SWP_NOMOVE | SET_WINDOW_POS_FLAGS.SWP_NOACTIVATE;

    [DllImport("user32.dll")]
    private static extern nint SendMessage(nint window, uint message, nint first, nint second);
    [DllImport("user32.dll")]
    private static extern nint WindowFromPoint(Point point);
    [DllImport("user32.dll")]
    private static extern nint GetForegroundWindow();
    [DllImport("user32.dll")]
    private static extern void mouse_event(uint flags, int x, int y, int data, nint extra);
    [DllImport("user32.dll")]
    private static extern void keybd_event(byte key, byte scan, uint flags, nint extra);

    private static readonly Action[] tests =
    {
        TestFirstStart, TestTray, TestWindow, TestFollow, TestInput, TestHotkey, TestSurprises, TestChanges, TestWebSound, TestPicture,
        TestSnapBar, TestDesktop, TestBadFiles, TestTwoWindows, TestFiles, TestEarlyStop, TestKill, TestLimits
    };
    private static readonly HWND topmost = (HWND)new IntPtr(-1);
    private static readonly HWND notTopmost = (HWND)new IntPtr(-2);
    private static readonly string program = Path.Combine(AppContext.BaseDirectory, "WeWallpaper.exe");
    private static List<Wallpaper> library = new();
    private static Wallpaper video = Smallest("video", 0);
    private static Wallpaper otherVideo = Smallest("video", 1);
    private static Settings normal = new() { Wallpaper = video.File };
    private static HWND claude;
    private static HWND second; // only TestTwoWindows shows it
    private static HWND other; // only TestSurprises and TestSnapBar show it
    private static Process? app;
    private static int failed;

    [STAThread]
    private static int Main(string[] args)
    {
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        if (!FindControl().IsNull)
        {
            Console.WriteLine("Exit the running WeWallpaper first.");
            return 1;
        }
        Config.DataFolder = Path.Combine(Path.GetTempPath(), "we-wallpaper テスト 1"); // not the user's settings
        if (Directory.Exists(Config.DataFolder)) Directory.Delete(Config.DataFolder, true);
        Directory.CreateDirectory(Config.DataFolder);

        StandIn.Register();
        claude = StandIn.Create(300, 200);
        second = StandIn.Create(500, 100);
        other = StandIn.CreateOther();
        PInvoke.ShowWindow(claude, SHOW_WINDOW_CMD.SW_SHOW);
        Thread steps = new(() => RunTests(args));
        steps.IsBackground = true;
        steps.Start();
        Application.Run();
        Console.WriteLine("Failed checks: " + failed);
        return failed;
    }

    private static void RunTests(string[] names)
    {
        foreach (Action test in tests)
        {
            if (names.Length > 0 && !names.Contains(test.Method.Name)) continue;
            Console.WriteLine(test.Method.Name);
            try
            {
                test();
            }
            catch (Exception error)
            {
                failed++;
                Console.WriteLine(error);
            }
            RunApp("--restore").WaitForExit();
            Check("the app is gone, Claude at 100%, no wallpaper left", () => IsAppGone() && IsClean());
        }
        Application.Exit();
    }

    // No settings yet. The user picks a wallpaper in the window and changes something on the other pages.
    private static void TestFirstStart()
    {
        app = RunApp("--tray");
        Check("runs in the tray", () => ReadStatus("running") == "True");
        CheckStays("without a window and without a wallpaper", () => FindAppWindow().IsNull && IsClean(), 1500);
        RunApp().WaitForExit();
        Check("a second start opens the window", () => !FindAppWindow().IsNull);

        AppWindow window = new(FindAppWindow());
        window.PressOnlyButton(); // of the first page
        window.Type("Search", video.Title);
        window.ChooseTile(video.Title);
        window.Press("ApplyButton");
        Check("Apply shows the wallpaper behind Claude", IsBehind);
        Check("Claude is at 85%", () => HasOpacity(85));
        Check("settings.json has the choice", () => SettingsFile.Load().Wallpaper == video.File);

        window.OpenPage(1);
        window.MoveSlider("OpacitySlider", 60);
        Check("the slider works at once", () => HasOpacity(60), 300);
        window.Switch("OnBox");
        Check("off", IsClean);
        window.Switch("OnBox");
        Check("on again", IsBehind);

        window.OpenPage(2);
        Check("the Status page shows the Claude window", () => window.CountTexts("Claude, ") == 1);
        window.PressOnlyButton();
        Check("Reset Claude window turns everything off", () => IsClean() && !SettingsFile.Load().On);

        window.OpenPage(3);
        window.Close();
        Check("the window is closed", () => FindAppWindow().IsNull);
        PressHotkey();
        Check("the app still runs and the hotkey works", IsBehind);
        RunApp().WaitForExit();
        Check("the window opens again", () => !FindAppWindow().IsNull);
    }

    // Clicks every item of the menu in the tray.
    private static void TestTray()
    {
        Start(normal);
        Check("on", IsBehind);
        ClickTray(0);
        Check("the first item turns it off", IsClean);
        ClickTray(0);
        Check("and on again", IsBehind);
        ClickTray(1);
        Check("the second one shows the next wallpaper", () => SettingsFile.Load().Wallpaper != video.File && IsBehind());
        ClickTray(2);
        Check("the third one opens the window", () => !FindAppWindow().IsNull);
        ClickTray(3);
        Check("the last one ends the app", () => IsAppGone() && IsClean());
    }

    // Uses the window with the real mouse and keyboard.
    private static void TestWindow()
    {
        Start(normal);
        Check("on", IsBehind);
        RunApp().WaitForExit(); // a second start opens the window
        WaitFor(() => !FindAppWindow().IsNull);
        PInvoke.SetWindowPos(FindAppWindow(), topmost, 0, 0, 0, 0, OrderOnly); // the clicks must not reach another program
        AppWindow window = new(FindAppWindow());
        TestTiles(window);
        TestHotkeyButton(window);
        // On the settings page, because Windows does not tell where the one of the library is.
        Click(window.CentreOfControl("PART_ButtonScrollDown"));
        CheckStays("the mouse on the arrow of the scroll bar does not stop the app", () => !FindAppWindow().IsNull, 600);
        TestPictureButtons(window);

        window.OpenPage(3);
        Click(window.CentreOfText("Button", InLanguage("顯示", "Show")));
        Check("the licenses open", () => window.ReadText("LicensesBox").Contains("MIT", StringComparison.Ordinal));
        Click(window.CentreOfText("Button", InLanguage("隱藏", "Hide")));
        Check("and close again", () => !window.Shows("LicensesBox"));
    }

    private static void TestTiles(AppWindow window)
    {
        window.OpenPage(0);
        window.Type("Search", otherVideo.Title);
        Click(window.CentreOfText("RadioButton", otherVideo.Title), 2);
        Check("a double click applies a wallpaper", () => SettingsFile.Load().Wallpaper == otherVideo.File && IsBehind());

        window.Type("Search", "");
        Thread.Sleep(500);
        Click(window.CentreOfText("RadioButton", library[0].Title));
        Press(Keys.Right);
        Press(Keys.Space);
        Check("the arrow keys and the space bar choose another one", () => window.ChosenTile() == library[1].Title);
        for (int i = 0; i < 10 && AppWindow.FocusedControl() != "ApplyButton"; i++)
        {
            Press(Keys.Tab);
            Thread.Sleep(100); // until the focus has moved
        }
        Press(Keys.Space);
        Check("Tab goes to Apply, the space bar applies it", () => SettingsFile.Load().Wallpaper == library[1].File && IsBehind());
    }

    private static void TestHotkeyButton(AppWindow window)
    {
        window.OpenPage(1);
        Click(window.CentreOfControl("HotkeyButton"));
        Press(Keys.ControlKey, Keys.Menu, Keys.ShiftKey, Keys.F11);
        Check("the window reads a new hotkey", () => SettingsFile.Load().Hotkey == "Ctrl+Alt+Shift+F11");
        Click(window.CentreOfControl("HotkeyButton"));
        Press(Keys.Escape);
        CheckStays("Esc keeps it", () => SettingsFile.Load().Hotkey == "Ctrl+Alt+Shift+F11", 600);
        Press(Keys.ControlKey, Keys.Menu, Keys.ShiftKey, Keys.F11);
        Check("the new hotkey turns the wallpaper off", IsClean);
        Press(Keys.ControlKey, Keys.Menu, Keys.ShiftKey, Keys.F11);
        Check("and on", IsBehind);
    }

    private static void TestPictureButtons(AppWindow window)
    {
        string file = Path.Combine(Config.DataFolder, "圖片 2.png");
        MakePicture(file, Color.FromArgb(0, 100, 200));
        window.OpenPage(0);
        Click(window.CentreOfText("Button", InLanguage("加入圖片…", "Add a picture…")));
        WaitFor(() => !FindDialog().IsNull);
        Thread.Sleep(1000); // until it is ready
        AppWindow dialog = new(FindDialog());
        dialog.Type("1148", file); // the number of the file name box in Windows
        Press(Keys.Enter);
        Check("the window adds a picture", () => SettingsFile.Load().Pictures.Contains(file));

        window.Type("Search", "圖片 2");
        Click(window.CentreOfText("RadioButton", "圖片 2.png"));
        Click(window.CentreOfControl("RemoveButton"));
        Check("and removes it, but not the file", () => SettingsFile.Load().Pictures.Count == 0 && File.Exists(file));
        window.Type("Search", "");
    }

    private static HWND FindDialog()
    {
        return Native.FindWindows(window => IsOfApp(window) && Native.ClassName(window) == "#32770").FirstOrDefault();
    }

    private static string InLanguage(string chinese, string english)
    {
        if (System.Globalization.CultureInfo.CurrentUICulture.Name.StartsWith("zh", StringComparison.Ordinal)) return chinese;
        return english;
    }

    private static void TestFollow()
    {
        Start(normal);
        Check("the wallpaper opens directly behind, same place and size", IsBehind);
        Check("Claude is at 85%", () => HasOpacity(85));
        Check("the wallpaper has no taskbar button and ignores clicks", IsQuiet);
        Check("the wallpaper moves", WallpaperMoves);

        CheckSteps("follows 40 moves", 40, step =>
            PInvoke.SetWindowPos(claude, default, 300 + step * 5, 200 + step * 3, 0, 0, MoveOnly));
        CheckSteps("follows 20 resizes", 20, step =>
            PInvoke.SetWindowPos(claude, default, 0, 0, 900 + step * 10, 600 + step * 5, SizeOnly));
        // Like a drag with the mouse: the next move does not wait for the wallpaper.
        for (int step = 1; step <= 400; step++)
        {
            PInvoke.SetWindowPos(claude, default, 300 + step % 200, 200 + step % 100, 0, 0, MoveOnly);
            Thread.Sleep(1);
        }
        Check("is there 200 ms after a fast drag", IsBehind, 200);
        PInvoke.ShowWindow(claude, SHOW_WINDOW_CMD.SW_MAXIMIZE);
        Check("follows maximize", IsBehind);
        Console.WriteLine("      it moves while maximized: " + WallpaperMoves() + " (Wallpaper Engine can pause it)");
        PInvoke.ShowWindow(claude, SHOW_WINDOW_CMD.SW_RESTORE);
        Check("follows restore", IsBehind);

        HWND wallpaper = WallpaperBehind(claude);
        PInvoke.ShowWindow(claude, SHOW_WINDOW_CMD.SW_MINIMIZE);
        Check("hides on minimize", () => !PInvoke.IsWindowVisible(wallpaper));
        PInvoke.ShowWindow(claude, SHOW_WINDOW_CMD.SW_RESTORE);
        Check("comes back after minimize", IsBehind);
        Check("still moves", WallpaperMoves);
        PInvoke.SetWindowPos(claude, default, 300, 200, 900, 600, SET_WINDOW_POS_FLAGS.SWP_NOZORDER);
    }

    private static void TestInput()
    {
        Start(normal);
        Check("on", IsBehind);
        Point centre = Centre(claude);
        BringToTop(claude);
        Check("a click would reach Claude", () => WindowFromPoint(centre) == claude);
        if (WindowFromPoint(centre) != claude) return; // never click on another program

        Point before = Cursor.Position;
        Cursor.Position = centre;
        mouse_event(0x0002 | 0x0004, 0, 0, 0, 0);
        Check("Claude gets a real click", () => StandIn.Clicks == 1);
        Cursor.Position = before;
        Check("Claude is in front", () => GetForegroundWindow() == claude);
        Check("the wallpaper follows Claude to the front", IsBehind);
        if (GetForegroundWindow() != claude) return;
        Press(StandIn.TestKey);
        Check("Claude gets a real key", () => StandIn.KeyPresses == 1);
        Check("the wallpaper shines through a black window and moves on the screen", ShinesThrough);
        CheckChange("another wallpaper, Claude keeps the focus", normal with { Wallpaper = otherVideo.File });
    }

    private static void TestHotkey()
    {
        Start(normal);
        Check("on", IsBehind);
        PressHotkey();
        Check("Ctrl+Alt+B turns it off", IsClean);
        PressHotkey();
        Check("Ctrl+Alt+B turns it on again", IsBehind);
        PressHotkey();
        PressHotkey();
        PressHotkey();
        Thread.Sleep(1500);
        CheckStays("off after three quick presses", IsClean, 1500);

        SettingsFile.Save(normal with { Hotkey = "Ctrl+Alt+Shift+F12" });
        Check("on from settings.json", IsBehind);
        Press(Keys.ControlKey, Keys.Menu, Keys.ShiftKey, Keys.F12);
        Check("the new hotkey works", IsClean);
        PressHotkey();
        CheckStays("the old one does not", IsClean, 1000);
    }

    private static void TestSurprises()
    {
        Start(normal);
        Check("on", IsBehind);
        PInvoke.SetLayeredWindowAttributes(claude, default, 255, LAYERED_WINDOW_ATTRIBUTES_FLAGS.LWA_ALPHA);
        SendToApp(WM_DISPLAYCHANGE, 0);
        Check("sets the opacity again after a monitor change", () => HasOpacity(85));

        PInvoke.SetWindowPos(other, claude, 0, 0, 0, 0, OrderOnly | SET_WINDOW_POS_FLAGS.SWP_SHOWWINDOW);
        Check("a new window cannot stay between Claude and its wallpaper", IsBehind);
        Thread.Sleep(1000);
        PInvoke.SetWindowPos(other, claude, 0, 0, 0, 0, OrderOnly);
        Check("an old window that comes there cannot either, not even for 3 pictures", IsBehind, 40);
        PInvoke.SetWindowPos(other, claude, 0, 0, 0, 0, OrderOnly);
        Thread.Sleep(20);
        PInvoke.SetWindowPos(other, claude, 0, 0, 0, 0, OrderOnly);
        Check("and not when it comes again at once", IsBehind, 100);
        PInvoke.ShowWindow(other, SHOW_WINDOW_CMD.SW_HIDE);
        PInvoke.SetWindowPos(claude, topmost, 0, 0, 0, 0, OrderOnly);
        Check("stays behind a Claude window that is always on top", IsBehind);
        PInvoke.SetWindowPos(claude, notTopmost, 0, 0, 0, 0, OrderOnly);
        Check("and behind a normal one again", IsBehind);

        PInvoke.PostMessage(WallpaperBehind(claude), PInvoke.WM_CLOSE, default, default);
        CheckStays("only the app can close the window behind Claude", IsBehind, 500);
        PInvoke.PostMessage(Playing(), PInvoke.WM_CLOSE, default, default);
        Check("Claude at 100% when somebody closes the wallpaper", () => IsFull(claude) && WallpaperBehind(claude).IsNull);
        Check("the app opens it again", IsBehind);

        SendToApp(WM_QUERYENDSESSION, 0);
        SendToApp(WM_ENDSESSION, 1);
        Check("Claude at 100% at sign-out, the app ends", () => IsAppGone() && IsClean());
    }

    // Another program, such as the plugin, changes settings.json while the app runs.
    private static void TestChanges()
    {
        Start(normal);
        Check("on", IsBehind);
        SettingsFile.Save(normal with { Opacity = 70 });
        Check("a new opacity from settings.json works within a second", () => HasOpacity(70), 1000);
        SettingsFile.Save(normal with { ReadableTheme = true });
        Check("60% with the readable theme", () => HasOpacity(60));
        SettingsFile.Save(normal);
        Check("85% again", () => HasOpacity(85));

        CheckChange("changes to a scene", normal with { Wallpaper = Smallest("scene", 0).File });
        CheckChange("changes to a web wallpaper", normal with { Wallpaper = Smallest("web", 0).File });
        CheckChange("changes to a video", normal);
        CheckChange("opens it again for sound", normal with { Sound = true }); // this video has no sound
        CheckChange("opens it again without sound", normal);
        SettingsFile.Save(normal with { On = false });
        Check("off from settings.json", IsClean);
    }

    // The app mutes web pages in the volume mixer of Windows, and Windows would remember that for the desktop.
    private static void TestWebSound()
    {
        Settings silent = normal with { Wallpaper = MakePage() };
        Start(silent);
        Check("a web page without sound is muted", () => IsMuted(Playing(), true));
        CheckChange("opens it again for sound", silent with { Sound = true });
        Check("now it is not muted", () => IsMuted(Playing(), false));
        CheckChange("opens it again without sound", silent);
        Check("muted again", () => IsMuted(Playing(), true));
        app!.Kill();
        app.WaitForExit();
        RunApp("--restore").WaitForExit();
        const string title = "a web page on the desktop";
        WallpaperEngine.Open(title, silent.Wallpaper, Native.FrameBounds(claude).Size);
        Check("the next web page on the desktop is not muted",
            () => IsMuted(PInvoke.FindWindow(Config.WallpaperClass, title), false));
        Backdrop.CloseWindow(PInvoke.FindWindow(Config.WallpaperClass, title));
    }

    private static void TestPicture()
    {
        string file = Path.Combine(Config.DataFolder, "圖片 'テスト' 1.png");
        MakePicture(file, Color.FromArgb(200, 100, 0));
        Settings settings = normal with { Wallpaper = file, Pictures = new[] { file } };
        Start(settings);
        Check("the picture is directly behind Claude, same place and size", IsBehind);
        Check("Claude is at 85%", () => HasOpacity(85));
        Check("it has no taskbar button and ignores clicks", IsQuiet);
        BringToTop(claude);
        Check("its color shines through the black window", () => IsNear(ReadScreen(Centre(claude)), Color.FromArgb(30, 15, 0)));
        CheckSteps("follows 40 moves", 40, step =>
            PInvoke.SetWindowPos(claude, default, 500 - step * 5, 320 - step * 3, 0, 0, MoveOnly));
        CheckSteps("follows 20 resizes", 20, step =>
            PInvoke.SetWindowPos(claude, default, 0, 0, 1100 - step * 10, 700 - step * 5, SizeOnly));
        // Here Claude is only when it is maximized. The real Claude has its color there at once, this window soon after.
        Point edge = new(Screen.PrimaryScreen!.Bounds.Right - 20, 500);
        PInvoke.ShowWindow(claude, SHOW_WINDOW_CMD.SW_SHOWMAXIMIZED);
        Thread.Sleep(40);
        CheckStays("Claude covers the whole wallpaper when it is maximized",
            () => !IsNear(ReadScreen(edge), Color.FromArgb(200, 100, 0)), 360);
        Check("and its color shines through there", () => IsNear(ReadScreen(edge), Color.FromArgb(30, 15, 0)));
        PInvoke.ShowWindow(claude, SHOW_WINDOW_CMD.SW_RESTORE);
        Check("is behind the restored window", IsBehind);
        CheckChange("changes to a video", normal);
        CheckChange("changes to a picture", settings);
    }

    // Windows 11 draws Claude small while the mouse holds it over the bar at the top of the screen.
    private static void TestSnapBar()
    {
        string file = Path.Combine(Config.DataFolder, "blue.png");
        MakePicture(file, Color.Blue);
        Start(normal with { Wallpaper = file, Pictures = new[] { file } });
        Check("on", () => IsBehind() && HasOpacity(85));
        BringToTop(claude);
        // Below them a window of one color, so all blue on the screen comes from the wallpaper.
        Rectangle screen = Screen.PrimaryScreen!.Bounds;
        PInvoke.SetWindowPos(other, claude, screen.X, screen.Y, screen.Width, screen.Height,
            SET_WINDOW_POS_FLAGS.SWP_NOACTIVATE | SET_WINDOW_POS_FLAGS.SWP_SHOWWINDOW);
        foreach (Size size in new[] { new Size(1300, 500), new Size(700, 850) })
        {
            PInvoke.SetWindowPos(claude, default, 300, 200, size.Width, size.Height, SET_WINDOW_POS_FLAGS.SWP_NOZORDER);
            Check("ready at " + size, IsBehind);
            Point title = new(300 + size.Width / 3, 215);
            Check("the mouse would hold Claude", () => WindowFromPoint(title) == claude);
            if (WindowFromPoint(title) != claude) break; // never drag another program
            Cursor.Position = title;
            mouse_event(0x0002, 0, 0, 0, 0);
            MoveMouse(new Point(screen.Width / 2, 0));
            CheckBlue("at the top of the screen nothing covers the wallpaper", 1);
            MoveMouse(new Point(screen.Width / 2, 60));
            CheckBlue("on the bar both are small", 250.0 / size.Width);
            MoveMouse(new Point(screen.Width / 2, 300));
            CheckBlue("below the bar both are large again", 1);
            PInvoke.SetWindowPos(claude, default, 0, 0, 0, 0, OrderOnly); // Windows does that too when the user lets go
            HWND first = Native.FindWindows(window => window == claude || IsMirror(window))[0];
            Check("Claude cannot come in front of the wallpaper", () => IsMirror(first));
            mouse_event(0x0004, 0, 0, 0, 0);
        }
        PInvoke.ShowWindow(other, SHOW_WINDOW_CMD.SW_HIDE);
        PInvoke.SetWindowPos(claude, default, 300, 200, 0, 0, MoveOnly);
        Check("and Claude works as before", IsBehind);
    }

    private static void TestDesktop()
    {
        Start(normal with { FollowDesktop = true });
        Check("shows the wallpaper of the desktop", () => IsBehind()
            && Path.GetFullPath(WallpaperEngine.ReadDesktopWallpaper() ?? "none") == ReadStatus("wallpaper"));
        Check("Claude is at 85%", () => HasOpacity(85));
        CheckChange("changes to the chosen one", normal);
    }

    private static void TestBadFiles()
    {
        Start(normal);
        Check("on", IsBehind);
        DataFile.Write(SettingsFile.Name, "{ damaged");
        Check("reports a damaged settings.json", () => ReadStatus("lastError") != "");
        CheckStays("and keeps the wallpaper", IsBehind, 1000);
        SettingsFile.Save(normal with { Wallpaper = @"C:\nothing here\project.json" });
        Check("Claude at 100% when the wallpaper does not exist", IsClean);
        Check("reports that too", () => ReadStatus("lastError").Contains("nothing here", StringComparison.Ordinal));
        SettingsFile.Save(normal);
        Check("works again", IsBehind);
    }

    private static void TestTwoWindows()
    {
        PInvoke.ShowWindow(second, SHOW_WINDOW_CMD.SW_SHOW);
        Start(normal);
        Check("both Claude windows have their own wallpaper", IsBehind);
        Check("both are at 85%", () => HasOpacity(85));
        CheckSteps("both follow 40 moves", 40, step =>
        {
            PInvoke.SetWindowPos(claude, default, 300 + step * 5, 200 + step * 3, 0, 0, MoveOnly);
            PInvoke.SetWindowPos(second, default, 500 - step * 5, 100 + step * 3, 0, 0, MoveOnly);
        });
        CheckSteps("10 times the other one comes to the front with its wallpaper", 10, step =>
        {
            Thread.Sleep(200); // Windows mixes up the order when Claude goes to the top while a request is on its way
            if (step % 2 == 0) BringToTop(second);
            else BringToTop(claude);
        });
        Check("the taskbar is still on top", IsTaskbarOnTop);

        SettingsFile.Save(normal with { ClaudeWindows = 1 });
        Check("only one with the limit 1", () => FindWallpapers().Count == 1 && VisibleStandIns().Count(IsFull) == 1);
        SettingsFile.Save(normal);
        Check("both again", IsBehind);

        PInvoke.ShowWindow(second, SHOW_WINDOW_CMD.SW_HIDE);
        Check("a hidden Claude window has no wallpaper", () => IsBehind() && IsFull(second));
        PInvoke.ShowWindow(second, SHOW_WINDOW_CMD.SW_SHOW);
        Check("it gets one when it comes back", IsBehind);
        PInvoke.PostMessage(second, PInvoke.WM_CLOSE, default, default);
        Check("the wallpaper of a closed Claude window closes too", () => VisibleStandIns().Count == 1 && IsBehind());
    }

    // The plugin reads these files.
    private static void TestFiles()
    {
        Start(normal);
        Check("status.json has the program and its version", () =>
            ReadStatus("program") == program && ReadStatus("version") == StatusFile.Version);
        Check("status.json has the wallpaper", () =>
            ReadStatus("wallpaper") == video.File && ReadStatus("title") == video.Title && ReadStatus("running") == "True");
        Check("wallpapers.json has the whole library", () => CountInFile() == library.Count);
        Check("every preview has a small picture", () => library.TrueForAll(HasThumbnail), 60000);
        RunApp("--restore").WaitForExit();
        Check("status.json knows that the app ended", () => ReadStatus("running") == "False");
    }

    // Stops the app while Wallpaper Engine is still opening the window.
    private static void TestEarlyStop()
    {
        foreach (int delay in new[] { 0, 200 })
        {
            Start(normal);
            WaitFor(() => !FindControl().IsNull);
            Thread.Sleep(delay);
            PInvoke.PostMessage(FindControl(), PInvoke.WM_CLOSE, default, default);
            CheckEnd("ends when stopped " + delay + " ms after the start");
        }
        Start(normal);
        Check("on", IsBehind);
        // Off, on and stop, so the app ends some milliseconds after it asked for the wallpaper.
        HWND control = FindControl();
        PInvoke.PostMessage(control, PInvoke.WM_HOTKEY, default, default);
        PInvoke.PostMessage(control, PInvoke.WM_HOTKEY, default, default);
        PInvoke.PostMessage(control, PInvoke.WM_CLOSE, default, default);
        CheckEnd("ends when stopped while the wallpaper opens");
    }

    private static void CheckEnd(string name)
    {
        Check(name, () => IsAppGone() && IsClean());
        CheckStays("nothing comes later", IsClean, 2500);
    }

    private static HWND FindControl()
    {
        return PInvoke.FindWindow(null, Config.ControlTitle);
    }
    private static void TestKill()
    {
        PInvoke.ShowWindow(claude, SHOW_WINDOW_CMD.SW_MINIMIZE);
        Start(normal);
        Thread.Sleep(3000);
        PInvoke.ShowWindow(claude, SHOW_WINDOW_CMD.SW_RESTORE);
        Check("starts while Claude is minimized", IsBehind);
        app!.Kill();
        app.WaitForExit();
        CheckStays("a killed app leaves Claude at 85%", () => HasOpacity(85), 500);
        RunApp("--restore").WaitForExit();
        Check("--restore repairs it", IsClean);
    }

    // The Claude window can never disappear, whatever number comes in.
    private static void TestLimits()
    {
        foreach (int percent in new[] { -1000, 0, 39, 40 })
        {
            ClaudeWindows.SetOpacity(claude, percent);
            Check("opacity " + percent + " gives 40%", () => HasOpacity(40));
        }
        ClaudeWindows.SetOpacity(claude, 1000);
        Check("opacity 1000 gives 100%", () => HasOpacity(100));
    }

    private static void Start(Settings settings)
    {
        SettingsFile.Save(settings);
        app = RunApp("--tray");
    }

    private static Process RunApp(params string[] arguments)
    {
        ProcessStartInfo start = new(program, arguments);
        start.ArgumentList.Add("--only-pid");
        start.ArgumentList.Add(Environment.ProcessId.ToString());
        start.ArgumentList.Add("--data");
        start.ArgumentList.Add(Config.DataFolder);
        return Process.Start(start)!;
    }

    private static bool IsAppGone()
    {
        return app == null || app.HasExited;
    }

    // Reports the slowest step, or fails at the first step that the wallpaper does not follow.
    private static void CheckSteps(string name, int count, Action<int> doStep)
    {
        long slowest = 0;
        for (int step = 1; step <= count && slowest >= 0; step++)
        {
            doStep(step);
            long time = WaitFor(IsBehind);
            if (time < 0) slowest = -1;
            else slowest = Math.Max(slowest, time);
        }
        Report(name, slowest);
    }

    // The old wallpaper stays until the new one is there. Neither of them ever plays on the screen itself,
    // and the focus stays where it is.
    private static void CheckChange(string name, Settings settings)
    {
        HWND before = Playing();
        nint front = GetForegroundWindow();
        int gaps = 0;
        int flashes = 0;
        int otherFronts = 0;
        SettingsFile.Save(settings);
        long time = WaitFor(() =>
        {
            if (WallpaperBehind(claude).IsNull || !HasOpacity(85))
            {
                if (gaps == 0) Describe(Native.NextVisible(claude));
                gaps++;
            }
            if (FindWallpapers().Exists(IsOnScreen)) flashes++;
            if (GetForegroundWindow() != front) otherFronts++;
            return !PInvoke.IsWindowVisible(before) && !Playing().IsNull;
        });
        if (gaps > 0 || flashes > 0 || otherFronts > 0)
        {
            Console.WriteLine("      moments without a wallpaper: " + gaps + ", with one in a wrong place: " + flashes
                + ", without the focus: " + otherFronts);
            time = -1;
        }
        Report(name, time);
        Check("the old window closes", IsBehind);
    }

    private static bool IsOnScreen(HWND window)
    {
        return PInvoke.IsWindowVisible(window) && Native.FrameBounds(window).X < SystemInformation.VirtualScreen.Right;
    }

    private static void Check(string name, Func<bool> condition, int longest = LongestWait)
    {
        Report(name, WaitFor(condition, longest));
    }

    // The condition must be true all the time.
    private static void CheckStays(string name, Func<bool> condition, int milliseconds)
    {
        Stopwatch clock = Stopwatch.StartNew();
        bool holds = true;
        while (holds && clock.ElapsedMilliseconds < milliseconds)
        {
            holds = condition();
            Thread.Sleep(10);
        }
        if (holds) Report(name, milliseconds);
        else Report(name, -1);
    }

    private static void Report(string name, long time)
    {
        if (time >= 0)
        {
            Console.WriteLine("ok    " + name + " (" + time + " ms)");
            return;
        }
        failed++;
        Console.WriteLine("FAILED " + name);
        foreach (HWND window in VisibleStandIns().Concat(Native.FindWindows(IsMirror)).Concat(FindWallpapers())) Describe(window);
        Console.WriteLine("      last error of the app: " + ReadStatus("lastError"));
    }

    private static void Describe(HWND window)
    {
        PInvoke.GetWindowRect(window, out RECT place);
        Console.WriteLine("      " + Native.Title(window) + ": " + place.X + "," + place.Y + " " + place.Width + "x" + place.Height
            + ", alpha " + Native.Alpha(window) + ", visible " + (bool)PInvoke.IsWindowVisible(window));
    }

    // Milliseconds until the condition is true, or -1 when that takes too long.
    private static long WaitFor(Func<bool> condition, int longest = LongestWait)
    {
        Stopwatch clock = Stopwatch.StartNew();
        while (clock.ElapsedMilliseconds < longest)
        {
            if (condition()) return clock.ElapsedMilliseconds;
            Thread.Sleep(0);
        }
        return -1;
    }

    private static List<HWND> VisibleStandIns()
    {
        return new[] { claude, second }.Where(window => PInvoke.IsWindowVisible(window)).ToList();
    }

    private static List<HWND> FindWallpapers()
    {
        return Native.FindWindows(IsWallpaper);
    }

    private static bool IsWallpaper(HWND window)
    {
        return WallpaperEngine.IsOurWindow(window) || Native.Title(window) == "WeWallpaper picture";
    }

    // The window outside of the screens where the wallpaper plays.
    private static HWND Playing()
    {
        return FindWallpapers().Find(window => PInvoke.IsWindowVisible(window));
    }

    // The window that shows the wallpaper behind Claude.
    private static bool IsMirror(HWND window)
    {
        return Native.Title(window) == "WeWallpaper mirror";
    }

    // The next window below. Null when that does not show a wallpaper, or when its place or size is wrong.
    private static HWND WallpaperBehind(HWND window)
    {
        HWND below = Native.NextVisible(window);
        // Nobody sees the windows outside of the screens.
        while (!below.IsNull && !IsOnScreen(below)) below = Native.NextVisible(below);
        PInvoke.GetWindowRect(below, out RECT place);
        if (IsMirror(below) && place.Equals(Native.FrameBounds(window))) return below;
        return HWND.Null;
    }

    // Every visible stand-in has a wallpaper, and no other wallpaper window is left.
    private static bool IsBehind()
    {
        List<HWND> windows = VisibleStandIns();
        if (windows.Exists(window => WallpaperBehind(window).IsNull)) return false;
        return FindWallpapers().Count == windows.Count && Native.FindWindows(IsMirror).Count == windows.Count;
    }

    // A request in the wrong moment can put normal windows above the taskbar, and Windows leaves them there.
    private static bool IsTaskbarOnTop()
    {
        List<HWND> all = Native.FindWindows(window => true);
        int taskbar = all.IndexOf(PInvoke.FindWindow("Shell_TrayWnd", null));
        return taskbar < all.IndexOf(claude) && taskbar < all.IndexOf(second);
    }
    private static bool HasOpacity(int percent)
    {
        return VisibleStandIns().TrueForAll(window => Native.Alpha(window) == percent * 255 / 100);
    }

    private static bool IsFull(HWND window)
    {
        int alpha = Native.Alpha(window);
        return alpha == 255 || alpha == -1;
    }

    private static bool IsClean()
    {
        return IsFull(claude) && IsFull(second) && FindWallpapers().Count == 0 && Native.FindWindows(IsMirror).Count == 0;
    }

    private static bool IsQuiet()
    {
        return FindWallpapers().Append(WallpaperBehind(claude)).All(window =>
            Native.Style(window).HasFlag(WINDOW_STYLE.WS_DISABLED) && !Native.Style(window).HasFlag(WINDOW_STYLE.WS_CAPTION)
            && Native.ExtendedStyle(window).HasFlag(WINDOW_EX_STYLE.WS_EX_TOOLWINDOW | WINDOW_EX_STYLE.WS_EX_NOACTIVATE));
    }

    private static bool WallpaperMoves()
    {
        HWND wallpaper = Playing();
        byte[] before = Screenshot.OfWindow(wallpaper);
        Thread.Sleep(300);
        return Screenshot.Difference(before, Screenshot.OfWindow(wallpaper)) > 0.1;
    }

    // The stand-in is black, so all light on the screen there comes from the wallpaper.
    private static bool ShinesThrough()
    {
        byte[] before = Screenshot.OfScreen(claude);
        Thread.Sleep(300);
        byte[] after = Screenshot.OfScreen(claude);
        double light = Screenshot.Difference(new byte[before.Length], after);
        double change = Screenshot.Difference(before, after);
        Console.WriteLine("      light through the black window: " + light.ToString("0.0") + ", change in 0.3 s: " + change.ToString("0.00"));
        return light > 1 && light < 39 && change > 0.02; // more than 15% of 255 comes from another window in front
    }

    private static Color ReadScreen(Point place)
    {
        using Bitmap picture = new(1, 1);
        using Graphics graphics = Graphics.FromImage(picture);
        graphics.CopyFromScreen(place, Point.Empty, picture.Size);
        return picture.GetPixel(0, 0);
    }

    private static bool IsNear(Color one, Color two)
    {
        return Math.Abs(one.R - two.R) < 4 && Math.Abs(one.G - two.G) < 4 && Math.Abs(one.B - two.B) < 4;
    }

    // Claude is black, so the blue wallpaper is dark blue behind it and bright blue around it.
    // The scale is what Windows should draw.
    private static void CheckBlue(string name, double scale)
    {
        Thread.Sleep(700);
        byte[] all = Screenshot.OfPlace(Screen.PrimaryScreen!.Bounds);
        int behind = 0;
        int around = 0;
        for (int i = 0; i < all.Length; i += 4)
        {
            if (all[i + 1] > 8 || all[i + 2] > 8) continue; // green or red
            if (all[i] > 200) around++;
            else if (all[i] > 30 && all[i] < 46) behind++;
        }
        RECT place = Native.FrameBounds(claude);
        double wanted = place.Width * (place.Height - 32) * scale * scale; // without the title bar
        Console.WriteLine("      dark blue " + behind + ", bright blue " + around + ", Claude " + (int)wanted);
        bool isRight = behind > wanted * 0.75 && behind < wanted * 1.05 && around < wanted * 0.03;
        if (isRight) Report(name, 0);
        else Report(name, -1);
    }

    private static void MakePicture(string file, Color color)
    {
        using Bitmap picture = new(640, 360);
        using Graphics graphics = Graphics.FromImage(picture);
        graphics.Clear(color);
        picture.Save(file, ImageFormat.Png);
    }

    // A web wallpaper with a very quiet tone.
    private static string MakePage()
    {
        string folder = Path.Combine(Config.DataFolder, "page");
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, "index.html"), "<!DOCTYPE html><script>const all = new AudioContext(),"
            + " tone = all.createOscillator(), volume = all.createGain(); volume.gain.value = 0.005;"
            + " tone.connect(volume); volume.connect(all.destination); tone.start();</script>");
        string file = Path.Combine(folder, "project.json");
        File.WriteAllText(file, "{\"file\":\"index.html\",\"title\":\"Tone\",\"type\":\"web\"}");
        return file;
    }

    // False as long as the web page in the window plays no sound.
    private static bool IsMuted(HWND window, bool expected)
    {
        MixerLine? line = VolumeMixer.FindLines().Find(one => WebSound.IsFrom(one, window));
        return line != null && line.IsMuted == expected;
    }

    private static Point Centre(HWND window)
    {
        RECT place = Native.FrameBounds(window);
        return new Point(place.X + place.Width / 2, place.Y + place.Height / 2);
    }

    // A program in the background cannot take the front, but it can be on top for a moment.
    private static void BringToTop(HWND window)
    {
        PInvoke.SetWindowPos(window, topmost, 0, 0, 0, 0, OrderOnly);
        PInvoke.SetWindowPos(window, notTopmost, 0, 0, 0, 0, OrderOnly);
    }

    // Small ones, because they open fast.
    private static Wallpaper Smallest(string type, int number)
    {
        if (library.Count == 0) library = Library.Find(Steam.FindLibraries(), Array.Empty<string>());
        return library.FindAll(one => one.Type == type).OrderBy(SizeOfFolder).ElementAt(number);
    }

    private static long SizeOfFolder(Wallpaper wallpaper)
    {
        DirectoryInfo folder = new(Path.GetDirectoryName(wallpaper.File)!);
        return folder.EnumerateFiles("*", SearchOption.AllDirectories).Sum(file => file.Length);
    }

    private static HWND FindAppWindow()
    {
        return Native.FindWindows(window => Native.ProcessId(window) == app!.Id && PInvoke.IsWindowVisible(window)
            && Native.Title(window) == "WeWallpaper").FirstOrDefault();
    }

    // "" when the file does not have it.
    private static string ReadStatus(string field)
    {
        Thread.Sleep(20); // the app must be able to replace the file
        string text = DataFile.Read("status.json");
        if (text == "") return "";
        using JsonDocument status = JsonDocument.Parse(text);
        return status.RootElement.GetProperty(field).ToString();
    }

    private static int CountInFile()
    {
        Thread.Sleep(20);
        string text = DataFile.Read("wallpapers.json");
        if (text == "") return 0;
        using JsonDocument file = JsonDocument.Parse(text);
        return file.RootElement.GetProperty("wallpapers").GetArrayLength();
    }

    private static bool HasThumbnail(Wallpaper wallpaper)
    {
        return wallpaper.Preview == "" || File.Exists(Path.Combine(Config.DataFolder, "thumbs", wallpaper.ThumbnailName()));
    }

    // What Windows sends to every program when a monitor changes or the user signs out.
    private static void SendToApp(uint message, nint value)
    {
        foreach (HWND window in Native.FindWindows(one => Native.ProcessId(one) == app!.Id)) SendMessage(window, message, value, 0);
    }

    private static void Press(params Keys[] pressed)
    {
        foreach (Keys key in pressed) keybd_event((byte)key, 0, 0, 0);
        Array.Reverse(pressed);
        foreach (Keys key in pressed) keybd_event((byte)key, 0, 2, 0);
    }

    private static void ClickTray(int item)
    {
        foreach (HWND window in Native.FindWindows(IsOfApp)) PInvoke.PostMessage(window, TrayMessage, default, (nint)RightButtonUp);
        WaitFor(() => !FindMenu().IsNull);
        Thread.Sleep(300); // until it is open
        Click(new AppWindow(FindMenu()).CentreOfItem(item));
    }

    private static void Click(Point place, int times = 1)
    {
        Point before = Cursor.Position;
        Cursor.Position = place;
        for (int i = 0; i < times; i++) mouse_event(0x0002 | 0x0004, 0, 0, 0, 0);
        Thread.Sleep(100);
        Cursor.Position = before;
    }

    // In small steps, like a hand.
    private static void MoveMouse(Point goal)
    {
        Point start = Cursor.Position;
        for (int step = 1; step <= 30; step++)
        {
            Cursor.Position = new Point(start.X + (goal.X - start.X) * step / 30, start.Y + (goal.Y - start.Y) * step / 30);
            mouse_event(0x0001, 0, 0, 0, 0);
            Thread.Sleep(8);
        }
    }

    private static HWND FindMenu()
    {
        return Native.FindWindows(window => IsOfApp(window) && PInvoke.IsWindowVisible(window) && !IsMirror(window)
            && Native.ClassName(window).StartsWith("WindowsForms10", StringComparison.Ordinal)).FirstOrDefault();
    }

    private static bool IsOfApp(HWND window)
    {
        return Native.ProcessId(window) == app!.Id;
    }

    private static void PressHotkey()
    {
        Press(Keys.ControlKey, Keys.Menu, Keys.B);
        Thread.Sleep(50);
    }
}

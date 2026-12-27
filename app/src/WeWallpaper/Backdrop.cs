// Keeps one wallpaper directly behind one Claude window. It plays in a window outside of all screens,
// and Mirror.cs shows that window behind Claude.
using System;
using System.Diagnostics;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.WindowsAndMessaging;
using WeWallpaper.Core;

namespace WeWallpaper;

internal sealed class Backdrop
{
    private const int MostTries = 3;
    private static readonly TimeSpan previewTime = TimeSpan.FromMilliseconds(200);
    private static readonly TimeSpan longestWait = TimeSpan.FromSeconds(14); // Windows may start this app first
    private static readonly TimeSpan longestOpening = TimeSpan.FromSeconds(20);
    private static readonly Wallpaper nothing = new("", "", "", "");

    public readonly HWND Claude;
    private readonly DispatcherTimer muteTimer = new() { Interval = TimeSpan.FromSeconds(2.5) };
    private readonly Stopwatch missing = new(); // since the wallpaper should be here but is not
    private readonly Stopwatch asked = new(); // since the last try to open it
    private Wallpaper wallpaper = nothing;
    private bool sound;
    private int tries;
    private int mutesLeft;
    private string title = ""; // of the window that Wallpaper Engine opens
    private HWND old; // the window of the wallpaper before this one
    private bool isDrawn; // a new window is black for some moments
    private readonly Mirror mirror = new(); // the window that the user sees
    private readonly DispatcherTimer everyPicture = new(); // runs only while the scale changes
    private double scale = 1; // how large Windows draws Claude
    private double oldScale = 1;
    private double newScale = 1;
    private long changed; // when Windows began to change it
    private Point held; // the point of the screen that the mouse holds, the same in every scale
    private long dropped; // when the user let go of Claude
    private bool? round;

    public Backdrop(HWND claude)
    {
        Claude = claude;
        muteTimer.Tick += (sender, tick) => Mute();
        everyPicture.Tick += (sender, tick) =>
        {
            everyPicture.Stop();
            PInvoke.DwmFlush(); // waits for the next picture on the screen
            Sync(); // starts it again
        };
    }

    public event Action<string>? ProblemFound;

    // Set at the end of the app, so an event that is still on its way does not bring a wallpaper back.
    public static bool IsOver { get; set; }

    // Where the wallpaper plays. Null while there is no such window.
    public HWND Window { get; private set; }

    public bool IsMissing => missing.IsRunning;

    public int Opacity { get; set; } = 100;

    // Where the mouse holds Claude. Null while the user does not drag it.
    public Grip? Grip { get; set; }

    public void Drop()
    {
        Grip = null;
        dropped = Stopwatch.GetTimestamp();
    }

    // The old wallpaper stays until the new one can be seen.
    public void Show(Wallpaper wanted, bool withSound)
    {
        if (wanted == wallpaper && withSound == sound) return;
        wallpaper = wanted;
        sound = withSound;
        tries = 0;
        missing.Restart();
        Open();
    }

    public void Close()
    {
        ClaudeWindows.Restore(Claude);
        mirror.Close();
        CloseWindow(Window);
        CloseWindow(old);
        Window = HWND.Null;
        old = HWND.Null;
        wallpaper = nothing;
        title = "";
        missing.Reset();
        muteTimer.Stop();
    }

    // Takes the window that Wallpaper Engine opened for this. False when it is for something else.
    public bool Take(HWND window)
    {
        if (window == Window) return true;
        if (Native.Title(window) != title) return false;
        RemoveFrame(window);
        Use(window);
        if (!sound && wallpaper.Type != "web") // WebSound mutes the web pages
        {
            mutesLeft = 3;
            Mute();
            muteTimer.Start();
        }
        return true;
    }

    // Somebody else closed the wallpaper window, or Wallpaper Engine stopped.
    public void Lose()
    {
        ClaudeWindows.Restore(Claude);
        mirror.Hide();
        Window = HWND.Null;
        if (IsMissing) return; // the next one is already on its way
        if (asked.Elapsed > TimeSpan.FromMinutes(1)) tries = 0; // it did work for a while
        asked.Reset();
        missing.Restart();
    }

    // Runs every few seconds while the wallpaper is missing.
    public void CheckMissing()
    {
        if (!IsMissing) return;
        if (!asked.IsRunning)
        {
            Open(); // maybe Wallpaper Engine is running now
            if (!asked.IsRunning && missing.Elapsed > longestWait) ProblemFound?.Invoke(Texts.Get("problemStopped"));
        }
        else if (asked.Elapsed > longestOpening)
        {
            if (tries < MostTries) Open();
            else GiveUp();
        }
    }

    // Runs after every event of the Claude window, so it changes only what is wrong.
    // It does not wait for Wallpaper Engine, so the app keeps working when Wallpaper Engine hangs.
    // False when another window was between Claude and its wallpaper.
    public bool Sync()
    {
        if (Window.IsNull || IsOver) return true;
        if (!PInvoke.IsWindowVisible(Claude) || PInvoke.IsIconic(Claude) || Native.IsCloaked(Claude))
        {
            mirror.Hide();
            if (PInvoke.IsWindowVisible(Window)) PInvoke.ShowWindowAsync(Window, SHOW_WINDOW_CMD.SW_HIDE);
            CloseOld();
            return true;
        }
        PlaceWindow();
        UpdateScale();
        if (scale != newScale) everyPicture.Start();
        bool isReady = isDrawn && PInvoke.IsWindowVisible(Window);
        if (isReady) ChooseSide();
        bool isNext = IsNext();
        RECT claude = Native.FrameBounds(Claude);
        if (Grip != null) held = Grip.Find(claude, Cursor.Position);
        RECT place = Shrink.Place(claude, held, scale);
        if (!isNext || !IsAt(mirror.Window, place)) mirror.Place(Claude, place, isNext);
        SetCorners(scale == 1 && Native.HasRoundCorners(Claude));
        // Until then Claude stays at 100%, or keeps the wallpaper before this one.
        if (!isReady) return isNext;
        mirror.Show(Window);
        if (mirror.IsInFront) ClaudeWindows.SetOpacity(Claude, 100);
        else ClaudeWindows.SetOpacity(Claude, Opacity);
        // Otherwise Windows draws how Claude grows when it is maximized, but the wallpaper has its new size at once.
        // They are already off while the user drags Claude, and doing it for every move makes the wallpaper later.
        if (Grip == null) Native.SetAnimations(Claude, false);
        CloseOld();
        return isNext;
    }

    // Puts every Claude window back to 100% and closes every wallpaper window, also those of a killed app.
    public static void RemoveAll()
    {
        foreach (HWND window in ClaudeWindows.Find()) ClaudeWindows.Restore(window);
        foreach (HWND window in WallpaperEngine.FindWindows()) CloseWindow(window);
        WebSound.Wait();
    }

    public static void CloseWindow(HWND window)
    {
        if (window.IsNull) return;
        PInvoke.ShowWindowAsync(window, SHOW_WINDOW_CMD.SW_HIDE); // a web wallpaper needs some seconds to close
        if (WebSound.IsOurs) WebSound.Close(window); // and takes the mute back
        else PInvoke.PostMessage(window, PInvoke.WM_CLOSE, default, default);
    }

    private void Open()
    {
        if (IsOver) return;
        muteTimer.Stop(); // it belongs to the window before
        title = Config.WallpaperTitle + Guid.NewGuid();
        if (sound) title += Config.SoundMark;
        if (wallpaper.IsPicture)
        {
            OpenPicture(wallpaper);
        }
        else if (!WallpaperEngine.Open(title, wallpaper.File, MonitorSize()))
        {
            asked.Reset(); // it is not running, so CheckMissing tries again
            return;
        }
        tries++;
        asked.Restart();
    }

    private async void OpenPicture(Wallpaper wanted)
    {
        BitmapSource? picture = await Task.Run(() => PictureFile.Load(wanted.File, Config.PictureSize));
        if (wanted != wallpaper) return; // the user chose something else meanwhile
        if (picture == null) GiveUp();
        else Use(PictureWindow.Open(picture));
    }

    private async void Use(HWND window)
    {
        CloseOld();
        old = Window;
        Window = window;
        missing.Reset();
        isDrawn = false;
        Sync();
        await Task.Delay(250);
        if (window != Window) return; // there is a newer one
        isDrawn = true;
        Sync();
    }

    private void GiveUp()
    {
        missing.Reset();
        ProblemFound?.Invoke(Texts.Get("problemOpen", wallpaper.Title));
    }

    private void CloseOld()
    {
        CloseWindow(old);
        old = HWND.Null;
    }

    private Size MonitorSize()
    {
        return Screen.FromHandle(Claude).Bounds.Size;
    }

    // Wallpaper Engine draws in the size of the monitor and not of Claude, because every new size takes it 0.1 seconds.
    private void PlaceWindow()
    {
        PInvoke.GetWindowRect(Window, out RECT now);
        Size size = now.Size;
        if (WallpaperEngine.IsOurWindow(Window)) size = MonitorSize(); // a picture keeps its own
        RECT place = new(new Point(Config.Outside, Config.Outside), size);
        if (now.Equals(place) && PInvoke.IsWindowVisible(Window)) return;
        PInvoke.SetWindowPos(Window, default, place.X, place.Y, place.Width, place.Height,
            SET_WINDOW_POS_FLAGS.SWP_NOZORDER | SET_WINDOW_POS_FLAGS.SWP_NOACTIVATE
            | SET_WINDOW_POS_FLAGS.SWP_SHOWWINDOW | SET_WINDOW_POS_FLAGS.SWP_ASYNCWINDOWPOS);
    }

    // Windows 11 draws Claude small while the user holds it over the bar at the top of the screen.
    // No function tells that, but only then the bar is directly below Claude.
    private void UpdateScale()
    {
        HWND below = Native.NextVisible(Claude);
        while (Native.ProcessId(below) == Environment.ProcessId) below = Native.NextVisible(below); // the wallpaper
        double wanted = 1;
        if (Grip != null && OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22000) && Native.ClassName(below) == Config.SnapBarClass)
        {
            PInvoke.GetWindowRect(Claude, out RECT whole);
            wanted = Shrink.SmallWidth * PInvoke.GetDpiForWindow(Claude) / 96.0 / whole.Width;
        }
        if (wanted != newScale)
        {
            oldScale = scale;
            newScale = wanted;
            changed = Stopwatch.GetTimestamp();
        }
        scale = Shrink.Scale(oldScale, newScale, Stopwatch.GetElapsedTime(changed));
    }

    // While the user drags Claude, Windows draws its own things directly behind it: the bar at the top of the screen
    // and a preview made of glass, which stays a little longer. So the wallpaper goes in front of Claude then,
    // as see-through as Claude was solid. That gives the same colors.
    private void ChooseSide()
    {
        int wanted = 100;
        bool hasPreview = Grip != null || (IsNext() && Stopwatch.GetElapsedTime(dropped) < previewTime);
        if (hasPreview || scale != 1) wanted -= Math.Max(Opacity, Config.LowestOpacity);
        if (wanted == mirror.Opacity) return;
        PInvoke.DwmFlush(); // so the changes of both windows come with the same picture on the screen
        // Before the wallpaper goes behind it, so the user never sees Claude without the wallpaper.
        if (wanted == 100) ClaudeWindows.SetOpacity(Claude, Opacity);
        mirror.Opacity = wanted;
    }

    // Is nothing between Claude and the wallpaper?
    private bool IsNext()
    {
        if (mirror.IsInFront) return Native.NextVisible(mirror.Window) == Claude;
        return Native.NextVisible(Claude) == mirror.Window;
    }

    private static bool IsAt(HWND window, RECT place)
    {
        PInvoke.GetWindowRect(window, out RECT now);
        return now.Equals(place);
    }

    private void SetCorners(bool wanted)
    {
        if (round == wanted) return;
        round = wanted;
        Native.SetRoundCorners(mirror.Window, wanted);
    }

    // No frame and no taskbar button. It ignores clicks and never takes the focus.
    private static void RemoveFrame(HWND window)
    {
        WINDOW_EX_STYLE style = Native.ExtendedStyle(window);
        style |= WINDOW_EX_STYLE.WS_EX_TOOLWINDOW | WINDOW_EX_STYLE.WS_EX_NOACTIVATE;
        style &= ~WINDOW_EX_STYLE.WS_EX_APPWINDOW;
        // The taskbar notices the change only when the window is shown again.
        PInvoke.ShowWindow(window, SHOW_WINDOW_CMD.SW_HIDE);
        Native.SetStyle(window, WINDOW_STYLE.WS_POPUP | WINDOW_STYLE.WS_CLIPSIBLINGS | WINDOW_STYLE.WS_DISABLED);
        Native.SetExtendedStyle(window, style);
        PInvoke.SetWindowPos(window, default, 0, 0, 0, 0,
            SET_WINDOW_POS_FLAGS.SWP_NOMOVE | SET_WINDOW_POS_FLAGS.SWP_NOSIZE | SET_WINDOW_POS_FLAGS.SWP_NOZORDER
            | SET_WINDOW_POS_FLAGS.SWP_NOACTIVATE | SET_WINDOW_POS_FLAGS.SWP_FRAMECHANGED);
    }

    // A wallpaper that is still loading can miss this, so it is sent three times.
    private void Mute()
    {
        WallpaperEngine.Mute(title);
        mutesLeft--;
        if (mutesLeft == 0) muteTimer.Stop();
    }
}

// Gives the Claude windows their wallpaper. Windows reports every change as an event, so nothing polls.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Threading;
using Microsoft.Win32;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.Accessibility;
using WeWallpaper.Core;

namespace WeWallpaper;

internal sealed class Engine
{
    private static readonly TimeSpan shortestWait = TimeSpan.FromMilliseconds(50);
    private static readonly TimeSpan longestWait = TimeSpan.FromSeconds(5);

    private readonly WINEVENTPROC onEvent; // kept here, so it is not collected while Windows calls it
    private readonly List<Backdrop> backdrops = new();
    private readonly Dictionary<uint, HWINEVENTHOOK> moveHooks = new(); // one for each Claude program
    // Once more after the last event, because Claude and Wallpaper Engine can change their windows a little later.
    private readonly DispatcherTimer lateCheck = new() { Interval = TimeSpan.FromMilliseconds(500) };
    private readonly DispatcherTimer orderCheck = new() { Interval = shortestWait };
    private readonly DispatcherTimer missingCheck = new() { Interval = TimeSpan.FromSeconds(5) };
    private Wallpaper? wallpaper; // null while it is turned off
    private int opacity = 100;
    private bool sound;
    private bool isInOrder = true; // when orderCheck or a change of the order made us look the last time
    private TimeSpan pause = shortestWait; // after a correction that did not last
    private int mostWindows;
    private string lastProblem = "";

    public Engine()
    {
        onEvent = OnEvent;
        Listen(PInvoke.EVENT_SYSTEM_FOREGROUND, PInvoke.EVENT_SYSTEM_FOREGROUND, 0);
        Listen(PInvoke.EVENT_SYSTEM_MOVESIZESTART, PInvoke.EVENT_SYSTEM_MOVESIZEEND, 0);
        Listen(PInvoke.EVENT_OBJECT_DESTROY, PInvoke.EVENT_OBJECT_REORDER, 0); // also show and hide
        Listen(PInvoke.EVENT_OBJECT_CLOAKED, PInvoke.EVENT_OBJECT_UNCLOAKED, 0);
        lateCheck.Tick += (sender, tick) => { lateCheck.Stop(); Sync(); };
        orderCheck.Tick += (sender, tick) => CheckOrder();
        missingCheck.Tick += (sender, tick) => CheckMissing();
        SystemEvents.DisplaySettingsChanged += (sender, change) => RunSafely(SyncTwice);
        SystemEvents.SessionEnding += (sender, end) => Backdrop.RemoveAll();
    }

    public event Action<string>? ProblemFound;

    private bool IsDragged => backdrops.Exists(one => one.Grip != null);

    // Null turns the wallpaper off.
    public void Apply(Wallpaper? wanted, int percent, bool withSound, int windows)
    {
        if (wanted != wallpaper) lastProblem = "";
        wallpaper = wanted;
        opacity = percent;
        sound = withSound;
        mostWindows = windows;
        Refresh();
    }

    // For the Status page: every visible Claude window and what is behind it.
    public List<StatusLine> Describe()
    {
        List<StatusLine> lines = new();
        foreach (HWND claude in FindVisible())
        {
            RECT place = Native.FrameBounds(claude);
            Backdrop? backdrop = backdrops.Find(one => one.Claude == claude);
            bool hasWallpaper = backdrop != null && !backdrop.Window.IsNull;
            lines.Add(new StatusLine(hasWallpaper, "Claude, " + place.Width + " × " + place.Height, DescribeOne(backdrop)));
        }
        return lines;
    }

    // Windows and SystemEvents can hide an error in an event, and then the app would run on.
    public static void RunSafely(Action work)
    {
        try
        {
            work();
        }
        catch (Exception error)
        {
            Program.StopAfter(error);
        }
    }

    private string DescribeOne(Backdrop? backdrop)
    {
        if (wallpaper == null) return Texts.Get("off");
        if (backdrop == null) return Texts.Get("notShown", mostWindows);
        if (!backdrop.Window.IsNull) return Texts.Get("shown", opacity);
        if (backdrop.IsMissing) return Texts.Get("opening");
        return Texts.Get("failed");
    }

    private static List<HWND> FindVisible()
    {
        return ClaudeWindows.Find().FindAll(window => PInvoke.IsWindowVisible(window));
    }

    // Gives the visible Claude windows a wallpaper, as many as the user allows. All others lose theirs.
    private void Refresh()
    {
        List<HWND> visible = FindVisible();
        foreach (Backdrop backdrop in backdrops.ToArray())
        {
            bool isAllowed = wallpaper != null && backdrops.IndexOf(backdrop) < mostWindows;
            if (isAllowed && visible.Contains(backdrop.Claude)) continue;
            backdrops.Remove(backdrop);
            backdrop.Close();
        }
        foreach (HWND claude in visible)
        {
            if (wallpaper == null || backdrops.Count >= mostWindows) break;
            if (backdrops.Exists(one => one.Claude == claude)) continue;
            Backdrop backdrop = new(claude);
            backdrop.ProblemFound += Report;
            backdrops.Add(backdrop);
        }
        ListenToMoves();
        if (wallpaper == null) return;

        foreach (Backdrop backdrop in backdrops)
        {
            // Only one of them plays sound, because two at the same time make an echo.
            bool playsSound = sound && !wallpaper.IsPicture && backdrop == backdrops[0];
            backdrop.Opacity = opacity;
            backdrop.Show(wallpaper, playsSound);
        }
        Sync();
        if (backdrops.Exists(one => one.IsMissing)) missingCheck.Start();
    }

    // False when another window was between a Claude window and its wallpaper.
    private bool Sync()
    {
        bool isRight = true;
        foreach (Backdrop backdrop in backdrops)
        {
            if (!backdrop.Sync()) isRight = false;
        }
        return isRight;
    }

    // Looks again soon after every correction. When Windows refuses it, or another program wants the same place,
    // the next try waits twice as long, so this cannot run without end.
    private void CheckOrder()
    {
        if (IsDragged) return; // every change of the order makes it look then
        bool isSoon = orderCheck.Interval == shortestWait;
        orderCheck.Interval = shortestWait;
        isInOrder = Sync();
        if (isInOrder)
        {
            orderCheck.Stop();
            pause = shortestWait;
        }
        else if (isSoon)
        {
            if (pause < longestWait) pause *= 2;
            orderCheck.Interval = pause;
        }
    }

    private void SyncTwice()
    {
        Sync();
        lateCheck.Stop(); // starts the time again
        lateCheck.Start();
    }

    private void CheckMissing()
    {
        foreach (Backdrop backdrop in backdrops) backdrop.CheckMissing();
        if (!backdrops.Exists(one => one.IsMissing)) missingCheck.Stop();
    }

    private void Report(string problem)
    {
        if (problem == lastProblem) return;
        lastProblem = problem;
        ProblemFound?.Invoke(problem);
    }

    private HWINEVENTHOOK Listen(uint first, uint last, uint processId)
    {
        return PInvoke.SetWinEventHook(first, last, HMODULE.Null, onEvent, processId, 0, PInvoke.WINEVENT_SKIPOWNPROCESS);
    }

    // Only for the programs of these Claude windows, because every move of the mouse is such an event too.
    private void ListenToMoves()
    {
        HashSet<uint> wanted = backdrops.Select(one => Native.ProcessId(one.Claude)).ToHashSet();
        foreach (uint process in moveHooks.Keys.Except(wanted).ToArray())
        {
            PInvoke.UnhookWinEvent(moveHooks[process]);
            moveHooks.Remove(process);
        }
        foreach (uint process in wanted.Except(moveHooks.Keys).ToArray())
        {
            moveHooks[process] = Listen(PInvoke.EVENT_OBJECT_LOCATIONCHANGE, PInvoke.EVENT_OBJECT_LOCATIONCHANGE, process);
        }
    }

    private void OnEvent(HWINEVENTHOOK hook, uint change, HWND window, int objectId, int childId, uint thread, uint time)
    {
        if (change == PInvoke.EVENT_OBJECT_REORDER)
        {
            // The desktop holds all windows, so one of them went up or down, maybe between Claude and its wallpaper.
            if (window != PInvoke.GetDesktopWindow()) return;
            if (IsDragged) RunSafely(() => Sync()); // Claude can be small now
            else if (isInOrder) // otherwise orderCheck does it
            {
                orderCheck.Start();
                RunSafely(() => isInOrder = Sync());
            }
            return;
        }
        if (objectId != 0 || childId != 0) return; // not the window itself, but the caret or a control in it
        RunSafely(() => Handle(change, window));
    }

    private void Handle(uint change, HWND window)
    {
        if (change == PInvoke.EVENT_SYSTEM_FOREGROUND)
        {
            SyncTwice();
        }
        else if (change == PInvoke.EVENT_OBJECT_SHOW && WallpaperEngine.IsOurWindow(window))
        {
            WallpaperEngine.HasOpened(Native.Title(window));
            // Nobody waits for it when the user turned it off or chose another wallpaper meanwhile.
            if (!backdrops.Exists(one => one.Take(window))) Backdrop.CloseWindow(window);
            SyncTwice();
        }
        else if (backdrops.Find(one => one.Claude == window) is Backdrop backdrop)
        {
            if (change == PInvoke.EVENT_SYSTEM_MOVESIZESTART) backdrop.Grip = new Grip();
            if (change == PInvoke.EVENT_SYSTEM_MOVESIZEEND) backdrop.Drop(); // the late check puts the wallpaper behind it
            if (change == PInvoke.EVENT_OBJECT_HIDE || change == PInvoke.EVENT_OBJECT_DESTROY) Refresh();
            else SyncTwice();
        }
        else if (change == PInvoke.EVENT_OBJECT_SHOW)
        {
            if (ClaudeWindows.IsClaude(window)) Refresh();
            else orderCheck.Start(); // a new window can open between Claude and its wallpaper
        }
        else if (change == PInvoke.EVENT_OBJECT_DESTROY)
        {
            Backdrop? loser = backdrops.Find(one => one.Window == window);
            if (loser == null) return;
            loser.Lose();
            missingCheck.Start();
        }
    }
}

// Connects the settings, the library and the engine. The window, the tray icon and the hotkey all use it.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows.Threading;
using WeWallpaper.Core;

namespace WeWallpaper;

internal sealed class Controller
{
    private readonly Engine engine = new();
    private readonly ControlWindow control;
    private readonly DispatcherTimer saveTimer = new() { Interval = TimeSpan.FromMilliseconds(300) };
    private readonly List<FileSystemWatcher> watchers = new(); // kept here, so they are not collected
    private string knownText = ""; // of settings.json
    private string desktopFile = ""; // the wallpaper of the desktop
    private string file = ""; // the wallpaper that Claude should have now
    private string hotkey = "";
    private IReadOnlyList<string>? scanning; // the pictures of the scan that runs now

    public Controller(ControlWindow control)
    {
        this.control = control;
        control.HotkeyPressed += Toggle;
        engine.ProblemFound += Report;
        saveTimer.Tick += (sender, tick) => Save();
    }

    // After every change of the values below.
    public event Action? Changed;
    public event Action<string>? ProblemFound;

    public Settings Settings { get; private set; } = new();
    public IReadOnlyList<Wallpaper> Wallpapers { get; private set; } = new List<Wallpaper>();
    public Wallpaper? Current { get; private set; } // null while no wallpaper is on
    public string LastError { get; private set; } = "";

    // Until the user picks a wallpaper for the first time.
    public bool IsFirstStart => Settings.Wallpaper == "" && !Settings.FollowDesktop;

    public void Start()
    {
        LastError = StatusFile.ReadLastError();
        Directory.CreateDirectory(Config.DataFolder);
        Watch(Config.DataFolder, SettingsFile.Name, ReadSettings);
        string program = WallpaperEngine.FindProgram();
        if (program != "") Watch(Path.GetDirectoryName(program)!, WallpaperEngine.SettingsName, ReadDesktop);
        desktopFile = WallpaperEngine.ReadDesktopWallpaper() ?? "";
        ReadSettings();
        Apply();
        StatusFile.SaveStatus(true, Current, LastError);
        ScanLibrary();
    }

    public void Stop()
    {
        if (saveTimer.IsEnabled) Save();
        StatusFile.SaveStatus(false, Current, LastError);
    }

    // Works at once. The file follows a moment later, because a slider changes many times in a second.
    public void Change(Settings settings)
    {
        bool hasOtherPictures = settings.Pictures != Settings.Pictures;
        Settings = settings;
        saveTimer.Stop();
        saveTimer.Start();
        Apply();
        if (hasOtherPictures) ScanLibrary();
    }

    public void Toggle()
    {
        Change(Settings with { On = !Settings.On });
    }

    public void Use(Wallpaper wallpaper)
    {
        Change(Settings with { On = true, FollowDesktop = false, Wallpaper = wallpaper.File });
    }

    // The one after this in the library, or the first one.
    public void UseNext()
    {
        if (Wallpapers.Count == 0) return;
        string now = Current?.File ?? Settings.Wallpaper;
        int index = Wallpapers.ToList().FindIndex(one => string.Equals(one.File, now, StringComparison.OrdinalIgnoreCase));
        Use(Wallpapers[(index + 1) % Wallpapers.Count]);
    }

    public void AddPictures(IEnumerable<string> files)
    {
        List<string> pictures = Settings.Pictures.ToList();
        foreach (string picture in files)
        {
            if (Library.Read(picture) == null) Report(Texts.Get("problemWallpaper", picture));
            else if (!pictures.Contains(picture, StringComparer.OrdinalIgnoreCase)) pictures.Add(picture);
        }
        Change(Settings with { Pictures = pictures });
    }

    public void RemovePicture(string picture)
    {
        // The list can hold the same path in another form, because other programs write it too.
        List<string> others = Settings.Pictures.Where(
            one => !string.Equals(Path.GetFullPath(one), picture, StringComparison.OrdinalIgnoreCase)).ToList();
        Change(Settings with { Pictures = others });
    }

    // Repairs Claude: everything off, also what the app does not know about.
    public void Reset()
    {
        Change(Settings with { On = false });
        Backdrop.RemoveAll();
    }

    public List<StatusLine> DescribeClaude()
    {
        return engine.Describe();
    }

    // Until ChangeHotkey, so the Settings page can read every key.
    public void PauseHotkey()
    {
        hotkey = "";
        control.SetHotkey("");
    }

    // False when another program already uses it. Then the old one stays.
    public bool ChangeHotkey(string wanted)
    {
        bool isFree = control.SetHotkey(wanted);
        if (isFree)
        {
            hotkey = wanted;
            Change(Settings with { Hotkey = wanted });
        }
        else
        {
            hotkey = "";
            Apply(); // takes the old one again
        }
        return isFree;
    }

    // Finds new wallpapers. This can take a moment, so it runs in the background.
    public async void ScanLibrary()
    {
        IReadOnlyList<string> pictures = Settings.Pictures;
        if (scanning != null && scanning.SequenceEqual(pictures)) return; // the same scan is already running
        scanning = pictures;
        List<Wallpaper> found = await Task.Run(() => Library.Find(Steam.FindLibraries(), pictures));
        if (scanning != pictures) return; // another scan with other pictures has started
        if (!found.SequenceEqual(Wallpapers))
        {
            Wallpapers = found;
            Changed?.Invoke();
        }
        await Task.Run(() =>
        {
            StatusFile.SaveWallpapers(found);
            Thumbnails.MakeAll(found);
        });
        if (scanning == pictures) scanning = null;
    }

    private void Apply()
    {
        string wanted = "";
        if (Settings.On && Settings.FollowDesktop) wanted = desktopFile;
        else if (Settings.On) wanted = Settings.Wallpaper;
        if (wanted != file) Open(wanted);

        engine.Apply(Current, Settings.OpacityInUse, Settings.Sound, Settings.ClaudeWindows);
        if (Settings.Hotkey != hotkey)
        {
            hotkey = Settings.Hotkey;
            if (!control.SetHotkey(hotkey)) Report(Texts.Get("problemHotkey", hotkey));
        }
        Changed?.Invoke();
    }

    private void Open(string wanted)
    {
        file = wanted;
        Current = null;
        if (file == "") return;
        Current = Library.Read(file);
        if (Current == null) Report(Texts.Get("problemWallpaper", file));
    }

    private void Save()
    {
        saveTimer.Stop();
        try
        {
            SettingsFile.Save(Settings);
            knownText = DataFile.Read(SettingsFile.Name);
        }
        catch (Exception error) when (error is IOException || error is UnauthorizedAccessException)
        {
            Report(Texts.Get("problemSave", error.Message));
        }
        StatusFile.SaveStatus(true, Current, LastError);
    }

    // At the start, and after another program changed the file.
    private void ReadSettings()
    {
        if (saveTimer.IsEnabled) return; // newer values are on their way to the file
        try
        {
            string text = DataFile.Read(SettingsFile.Name);
            if (text == knownText) return;
            knownText = text;
            Settings settings = SettingsFile.Read(text);
            bool hasOtherPictures = !settings.Pictures.SequenceEqual(Settings.Pictures);
            Settings = settings;
            Apply();
            if (hasOtherPictures) ScanLibrary();
            StatusFile.SaveStatus(true, Current, LastError);
        }
        catch (Exception error) when (error is IOException || error is UnauthorizedAccessException || error is JsonException)
        {
            Report(Texts.Get("problemSettings", error.Message));
        }
    }

    // After Wallpaper Engine changed its settings.
    private void ReadDesktop()
    {
        string? found = WallpaperEngine.ReadDesktopWallpaper();
        if (found == null) return; // it is still writing them
        desktopFile = found;
        if (!Settings.FollowDesktop) return;
        Apply();
        StatusFile.SaveStatus(true, Current, LastError);
    }

    private void Report(string problem)
    {
        Log.Write(problem);
        LastError = StatusFile.WithTime(problem);
        StatusFile.SaveStatus(true, Current, LastError);
        ProblemFound?.Invoke(problem);
        Changed?.Invoke();
    }

    // Runs the action on this thread, a moment after somebody wrote the file.
    private void Watch(string folder, string name, Action action)
    {
        DispatcherTimer timer = new() { Interval = TimeSpan.FromMilliseconds(50) };
        timer.Tick += (sender, tick) =>
        {
            timer.Stop();
            action();
        };
        void Restart(object sender, FileSystemEventArgs change)
        {
            timer.Dispatcher.BeginInvoke(() =>
            {
                timer.Stop();
                timer.Start();
            });
        }
        FileSystemWatcher watcher = new(folder, name);
        watcher.Changed += Restart;
        watcher.Created += Restart;
        watcher.Renamed += Restart;
        watcher.EnableRaisingEvents = true;
        watchers.Add(watcher);
    }
}

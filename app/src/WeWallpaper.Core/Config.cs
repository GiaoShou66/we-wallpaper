// Names, paths and limits. No logic here.
using System;
using System.IO;

namespace WeWallpaper.Core;

public static class Config
{
    // The app's hidden window has this title, so a second copy can find the running app.
    public const string ControlTitle = "WeWallpaper control";
    public const string OnlyOneLock = @"Local\WeWallpaper";
    public const int ShowWindowMessage = 0x8001; // WM_APP + 1

    public const string ClaudeProgram = "claude.exe";
    public const string ClaudeClass = "Chrome_WidgetWin_1";
    public const int MostClaudeWindows = 4;
    public const string SnapBarClass = "XamlExplorerHostIslandWindow"; // at the top of the screen in Windows 11

    public static readonly string[] WallpaperEnginePrograms = { "wallpaper64", "wallpaper32" };
    public const string WallpaperEngineId = "431960"; // its number in Steam
    public const string WallpaperClass = "WPEOverlappedWallpaper";
    public const string WallpaperTitle = "we-wallpaper window ";
    public const string SoundMark = " with sound"; // at the end of the title when the window may be heard
    public const int Outside = 30000; // left and top of a window that is outside of all screens
    public const string WebProgram = "webwallpaper"; // shows the web wallpapers, 64 or 32 follows

    public const int DefaultOpacity = 85;
    public const int ReadableOpacity = 60;
    public const int LowestOpacity = 40;
    public const int ThumbnailSize = 192; // the shorter side, like the next one
    public const int PictureSize = 2160;
    public const string DefaultHotkey = "Ctrl+Alt+B";

    public const string GitHubPage = "https://github.com/GiaoShou66/we-wallpaper";
    public const string ReleasesPage = GitHubPage + "/releases/latest";
    public const string ClaudeSettingsPage = "claude://claude.ai/settings/general"; // Claude opens this link itself

    // Not in AppData: programs that run inside Claude's package see their own copy of AppData.
    // Only the tests use another folder.
    public static string DataFolder { get; set; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".we-wallpaper");
}

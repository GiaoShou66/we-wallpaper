// What the user wants. SettingsFile.cs keeps it in settings.json.
using System.Collections.Generic;

namespace WeWallpaper.Core;

public sealed record Settings
{
    public bool On { get; init; } = true;
    public string Wallpaper { get; init; } = ""; // the project.json or the picture to show
    public bool FollowDesktop { get; init; }
    public int? Opacity { get; init; } // null until the user moves the slider
    public bool Sound { get; init; }
    public bool ReadableTheme { get; init; } // the plugin applies it in the Code tab
    public int ClaudeWindows { get; init; } = 2; // how many get a wallpaper
    public string Hotkey { get; init; } = Config.DefaultHotkey;
    public IReadOnlyList<string> Pictures { get; init; } = new List<string>(); // the user's own files

    public int OpacityInUse
    {
        get
        {
            if (Opacity != null) return Opacity.Value;
            if (ReadableTheme) return Config.ReadableOpacity;
            return Config.DefaultOpacity;
        }
    }
}

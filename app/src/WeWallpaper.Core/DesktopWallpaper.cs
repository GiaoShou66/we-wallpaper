// Finds the wallpaper of the desktop in the settings text of Wallpaper Engine.
// The command -control getWallpaper prints to a console, and this app has none.
using System.IO;
using System.Text.Json;

namespace WeWallpaper.Core;

public static class DesktopWallpaper
{
    // The path of its project.json, or "" when there is none. Throws JsonException when the text is not JSON.
    public static string Find(string settings, string userName)
    {
        using JsonDocument document = JsonDocument.Parse(settings);
        JsonElement part = document.RootElement;
        foreach (string name in new[] { userName, "general", "wallpaperconfig", "selectedwallpapers" })
        {
            if (part.ValueKind != JsonValueKind.Object || !part.TryGetProperty(name, out JsonElement child)) return "";
            part = child;
        }
        if (part.ValueKind != JsonValueKind.Object) return "";

        // shortcut: the first monitor for every Claude window, match them when a user has another wallpaper on each monitor
        foreach (JsonProperty monitor in part.EnumerateObject())
        {
            string project = ProjectOf(monitor.Value);
            if (project != "") return project;
        }
        return "";
    }

    // The settings name a file in the wallpaper's folder, for example scene.pkg.
    private static string ProjectOf(JsonElement monitor)
    {
        string file = Json.Text(monitor, "file");
        if (!Library.IsLocal(file)) return "";

        string project = Path.Combine(Path.GetDirectoryName(file) ?? "", "project.json");
        if (File.Exists(project)) return Path.GetFullPath(project);
        if (File.Exists(file)) return Path.GetFullPath(file);
        return "";
    }
}

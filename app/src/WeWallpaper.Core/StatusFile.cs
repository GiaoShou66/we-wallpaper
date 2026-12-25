// Writes status.json and wallpapers.json. The plugin reads them to know the app and its wallpapers.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace WeWallpaper.Core;

public static class StatusFile
{
    private const string StatusName = "status.json";
    private const string WallpapersName = "wallpapers.json";

    private static readonly JsonSerializerOptions readable = new()
    {
        WriteIndented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    public static string Version
    {
        get { return Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? ""; }
    }

    public static string WithTime(string error)
    {
        return DateTime.Now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) + " " + error;
    }

    public static void SaveStatus(bool running, Wallpaper? wallpaper, string lastError)
    {
        Save(StatusName, new JsonObject
        {
            ["schemaVersion"] = 1,
            ["version"] = Version,
            ["program"] = Environment.ProcessPath,
            ["running"] = running,
            ["wallpaper"] = wallpaper?.File ?? "",
            ["title"] = wallpaper?.Title ?? "",
            ["lastError"] = lastError,
        });
    }

    // The error from before this start, for example the reason of a crash.
    public static string ReadLastError()
    {
        try
        {
            using JsonDocument status = JsonDocument.Parse(DataFile.Read(StatusName));
            return Json.Text(status.RootElement, "lastError");
        }
        catch (Exception error) when (error is IOException || error is UnauthorizedAccessException || error is JsonException)
        {
            return "";
        }
    }

    public static void SaveWallpapers(IEnumerable<Wallpaper> wallpapers)
    {
        JsonArray list = new();
        foreach (Wallpaper wallpaper in wallpapers)
        {
            list.Add(new JsonObject
            {
                ["file"] = wallpaper.File,
                ["title"] = wallpaper.Title,
                ["type"] = wallpaper.Type,
                ["thumbnail"] = wallpaper.ThumbnailName(),
            });
        }
        Save(WallpapersName, new JsonObject { ["schemaVersion"] = 1, ["wallpapers"] = list });
    }

    // For the uninstaller. Without status.json the plugin knows that the app is gone.
    public static void Delete()
    {
        DataFile.Delete(StatusName);
        DataFile.Delete(WallpapersName);
    }

    // The app works without these files, so it goes on when they cannot be written.
    private static void Save(string name, JsonObject file)
    {
        try
        {
            DataFile.Write(name, file.ToJsonString(readable));
        }
        catch (Exception error) when (error is IOException || error is UnauthorizedAccessException)
        {
            Log.Write("Cannot write " + name + ": " + error.Message);
        }
    }
}

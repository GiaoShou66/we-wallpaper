// Finds wallpapers: the projects of Wallpaper Engine and the user's own pictures.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace WeWallpaper.Core;

public static class Library
{
    private static readonly string[] pictureEndings = { ".jpg", ".jpeg", ".png" };
    private static readonly string[] videoEndings = { ".mp4", ".webm", ".mkv", ".mov", ".avi", ".wmv" };
    // Not "application", because that one starts a program.
    private static readonly string[] projectTypes = { "scene", "video", "web" };
    private static readonly JsonDocumentOptions lenient = new()
    {
        AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip
    };

    // All of them, sorted by title.
    public static List<Wallpaper> Find(IEnumerable<string> steamLibraries, IEnumerable<string> pictures)
    {
        List<string> files = new(pictures);
        foreach (string library in steamLibraries)
        {
            AddProjects(files, Path.Combine(library, "steamapps", "workshop", "content", Config.WallpaperEngineId));
            AddProjects(files, Path.Combine(library, "steamapps", "common", "wallpaper_engine", "projects", "myprojects"));
        }
        List<Wallpaper> found = new();
        foreach (string file in files)
        {
            Wallpaper? wallpaper = Read(file);
            if (wallpaper != null) found.Add(wallpaper);
        }
        return found.OrderBy(one => one.Title, StringComparer.CurrentCultureIgnoreCase)
            .ThenBy(one => one.File, StringComparer.Ordinal).ToList();
    }

    // Null when the file cannot be shown. The path can come from a settings file, so it is checked here.
    public static Wallpaper? Read(string file)
    {
        if (!IsLocal(file) || !File.Exists(file)) return null;
        string path = Path.GetFullPath(file);
        string ending = Path.GetExtension(path).ToLowerInvariant();
        if (pictureEndings.Contains(ending)) return new Wallpaper(path, Path.GetFileName(path), "picture", path);
        if (videoEndings.Contains(ending)) return new Wallpaper(path, Path.GetFileName(path), "video", "");
        if (!string.Equals(Path.GetFileName(path), "project.json", StringComparison.OrdinalIgnoreCase)) return null;
        try
        {
            return ReadProject(path);
        }
        catch (Exception error) when (error is IOException || error is UnauthorizedAccessException || error is JsonException)
        {
            Log.Write("Cannot read " + path + ": " + error.Message);
            return null;
        }
    }

    // A full path on a drive of this PC. A path like \\server\share would make the app use the network.
    public static bool IsLocal(string path)
    {
        return path.Length > 3 && char.IsAsciiLetter(path[0]) && path[1] == ':' && Path.IsPathFullyQualified(path);
    }

    private static void AddProjects(List<string> files, string folder)
    {
        if (!Directory.Exists(folder)) return;
        try
        {
            foreach (string project in Directory.EnumerateDirectories(folder)) files.Add(Path.Combine(project, "project.json"));
        }
        catch (Exception error) when (error is IOException || error is UnauthorizedAccessException)
        {
            Log.Write("Cannot read " + folder + ": " + error.Message);
        }
    }

    private static Wallpaper? ReadProject(string path)
    {
        using JsonDocument document = JsonDocument.Parse(File.ReadAllText(path), lenient);
        JsonElement project = document.RootElement;
        string type = Json.Text(project, "type").ToLowerInvariant();
        if (!projectTypes.Contains(type)) return null;

        string folder = Path.GetDirectoryName(path) ?? "";
        string title = Json.Text(project, "title").Trim();
        if (title == "") title = Path.GetFileName(folder);
        return new Wallpaper(path, title, type, FindPreview(folder, Json.Text(project, "preview")));
    }

    // Only a file in the wallpaper's own folder.
    private static string FindPreview(string folder, string name)
    {
        if (name == "" || name.Contains('\0')) return "";
        string file = Path.GetFullPath(Path.Combine(folder, name));
        bool isInside = file.StartsWith(folder + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
        if (isInside && File.Exists(file)) return file;
        return "";
    }
}

// Finds the Steam libraries on this PC and Wallpaper Engine in them.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace WeWallpaper.Core;

public static class Steam
{
    // A line such as: "path"    "D:\\Steam Library"
    private static readonly Regex pathLine = new("\"path\"\\s+\"((?:[^\"\\\\]|\\\\.)*)\"");

    // Empty when Steam is not installed.
    public static List<string> FindLibraries()
    {
        string steam = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath", "") as string ?? "";
        if (!Library.IsLocal(steam)) return new List<string>();
        try
        {
            return ReadLibraries(steam, File.ReadAllText(Path.Combine(steam, "steamapps", "libraryfolders.vdf")));
        }
        catch (Exception error) when (error is IOException || error is UnauthorizedAccessException)
        {
            Log.Write("Cannot read the list of Steam libraries: " + error.Message);
            return new List<string> { steam };
        }
    }

    // The Steam folder itself is always one of them.
    public static List<string> ReadLibraries(string steamFolder, string libraryFolders)
    {
        List<string> libraries = new() { Path.GetFullPath(steamFolder) };
        foreach (Match line in pathLine.Matches(libraryFolders))
        {
            string path = line.Groups[1].Value.Replace("\\\\", "\\");
            if (!Library.IsLocal(path) || path.Contains('\0')) continue;
            path = Path.GetFullPath(path);
            if (!libraries.Contains(path, StringComparer.OrdinalIgnoreCase)) libraries.Add(path);
        }
        return libraries;
    }

    // The path of wallpaper64.exe, or "" when it is not installed.
    public static string FindWallpaperEngine()
    {
        foreach (string library in FindLibraries())
        {
            string program = Path.Combine(
                library, "steamapps", "common", "wallpaper_engine", Config.WallpaperEnginePrograms[0] + ".exe");
            if (File.Exists(program)) return program;
        }
        return "";
    }
}

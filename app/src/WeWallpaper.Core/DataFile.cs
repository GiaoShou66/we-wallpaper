// Reads and writes the small files in the data folder. Other programs use them at the same time.
using System;
using System.IO;
using System.Threading;

namespace WeWallpaper.Core;

public static class DataFile
{
    private const int MostTries = 20;
    private static readonly Lock writing = new(); // two scans of the library can end at the same time

    // The text of the file, or "" when there is no file.
    public static string Read(string name)
    {
        string path = Path.Combine(Config.DataFolder, name);
        if (!File.Exists(path)) return "";
        // Another program may replace the file while it is open here.
        using FileStream stream = new(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using StreamReader reader = new(stream);
        return reader.ReadToEnd();
    }

    // Swaps the whole file at once, so nobody can read half of it.
    public static void Write(string name, string text)
    {
        Directory.CreateDirectory(Config.DataFolder);
        string path = Path.Combine(Config.DataFolder, name);
        lock (writing)
        {
            File.WriteAllText(path + ".new", text);
            int tries = 1;
            while (!TryReplace(path, tries == MostTries))
            {
                tries++;
                Thread.Sleep(10);
            }
        }
    }

    // Removes a file, or a folder with everything in it.
    public static void Delete(string name)
    {
        string path = Path.Combine(Config.DataFolder, name);
        try
        {
            if (Directory.Exists(path)) Directory.Delete(path, true);
            else if (File.Exists(path)) File.Delete(path);
        }
        catch (Exception error) when (error is IOException || error is UnauthorizedAccessException)
        {
            Log.Write("Cannot delete " + name + ": " + error.Message);
        }
    }

    // False when another program reads the file at this moment. The last try throws the error.
    private static bool TryReplace(string path, bool isLast)
    {
        try
        {
            File.Move(path + ".new", path, true);
            return true;
        }
        catch (Exception error) when (!isLast && (error is IOException || error is UnauthorizedAccessException))
        {
            return false;
        }
    }
}

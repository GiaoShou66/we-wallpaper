// Writes plain lines to WeWallpaper.log in the data folder.
using System;
using System.Globalization;
using System.IO;

namespace WeWallpaper.Core;

public static class Log
{
    // A log that cannot be written must not stop the app.
    public static void Write(string message)
    {
        string time = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
        try
        {
            Directory.CreateDirectory(Config.DataFolder);
            // shortcut: the log only grows, trim it once a user reports a large file
            File.AppendAllText(Path.Combine(Config.DataFolder, "WeWallpaper.log"), time + " " + message + Environment.NewLine);
        }
        catch (Exception error) when (error is IOException || error is UnauthorizedAccessException)
        {
        }
    }
}

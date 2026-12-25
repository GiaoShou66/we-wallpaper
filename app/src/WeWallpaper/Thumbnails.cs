// Small copies of the previews. They are kept as files, because the previews are large and the plugin shows them too.
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Media.Imaging;
using WeWallpaper.Core;

namespace WeWallpaper;

internal static class Thumbnails
{
    private const string Folder = "thumbs";
    private const int MostAtOnce = 3;
    private static readonly Stack<(Wallpaper Wallpaper, Action<BitmapSource> Show)> waiting = new();
    private static readonly Lock saving = new();
    private static int workers;

    // Loads one in the background. The newest request goes first, because that one is on the screen now.
    public static void Load(Wallpaper wallpaper, Action<BitmapSource> show)
    {
        waiting.Push((wallpaper, show));
        if (workers < MostAtOnce) Work();
    }

    // Null when the wallpaper has no preview that can be shown.
    public static BitmapSource? Read(Wallpaper wallpaper)
    {
        string path = PathOf(wallpaper);
        if (path == "") return null;
        if (File.Exists(path)) return PictureFile.Load(path, Config.ThumbnailSize);
        BitmapSource? picture = PictureFile.Load(wallpaper.Preview, Config.ThumbnailSize);
        if (picture != null) Save(picture, path);
        return picture;
    }

    // Makes the files that are not there yet, so the first look at the library is fast.
    public static void MakeAll(IEnumerable<Wallpaper> wallpapers)
    {
        foreach (Wallpaper wallpaper in wallpapers)
        {
            if (!File.Exists(PathOf(wallpaper))) Read(wallpaper);
        }
    }

    // For the uninstaller.
    public static void DeleteAll()
    {
        DataFile.Delete(Folder);
    }

    private static async void Work()
    {
        workers++;
        while (waiting.TryPop(out (Wallpaper Wallpaper, Action<BitmapSource> Show) next))
        {
            BitmapSource? picture = await Task.Run(() => Read(next.Wallpaper));
            if (picture != null) next.Show(picture);
        }
        workers--;
    }

    private static string PathOf(Wallpaper wallpaper)
    {
        string name = wallpaper.ThumbnailName();
        if (name == "") return "";
        return Path.Combine(Config.DataFolder, Folder, name);
    }

    // The file gets its name when it is complete, because other threads and programs read it.
    private static void Save(BitmapSource picture, string path)
    {
        PngBitmapEncoder encoder = new();
        encoder.Frames.Add(BitmapFrame.Create(picture));
        lock (saving)
        {
            if (File.Exists(path)) return; // another thread was faster
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                using (FileStream stream = File.Create(path + ".new")) encoder.Save(stream);
                File.Move(path + ".new", path);
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException)
            {
                Log.Write("Cannot save a thumbnail: " + error.Message);
            }
        }
    }
}

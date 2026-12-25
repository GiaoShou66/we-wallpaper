// Reads picture files. They can come from anywhere, so a damaged one gives null and not an error.
using System;
using System.IO;
using System.Windows.Media.Imaging;
using WeWallpaper.Core;

namespace WeWallpaper;

internal static class PictureFile
{
    private const string JpegRotation = "/app1/ifd/{ushort=274}";

    // Makes large pictures smaller, until the shorter side has this length. Every thread can use the result.
    public static BitmapSource? Load(string path, int shorterSide)
    {
        try
        {
            using FileStream stream = File.OpenRead(path);
            return Read(stream, shorterSide);
        }
        catch (Exception error) // the decoders of Windows give almost any kind of error for a damaged file
        {
            Log.Write("Cannot read the picture " + path + ": " + error.Message);
            return null;
        }
    }

    private static BitmapImage Read(FileStream stream, int shorterSide)
    {
        BitmapFrame file = BitmapFrame.Create(stream, BitmapCreateOptions.DelayCreation, BitmapCacheOption.None);
        bool isLandscape = file.PixelWidth > file.PixelHeight;
        bool isLarge = Math.Min(file.PixelWidth, file.PixelHeight) > shorterSide;
        Rotation rotation = ReadRotation(file);

        stream.Position = 0;
        BitmapImage picture = new();
        picture.BeginInit();
        picture.StreamSource = stream;
        picture.CacheOption = BitmapCacheOption.OnLoad;
        picture.CreateOptions = BitmapCreateOptions.IgnoreColorProfile;
        picture.Rotation = rotation;
        if (isLarge && isLandscape) picture.DecodePixelHeight = shorterSide;
        if (isLarge && !isLandscape) picture.DecodePixelWidth = shorterSide;
        picture.EndInit();
        picture.Freeze();
        return picture;
    }

    // A phone saves an upright photo lying on its side, with a note how to turn it.
    private static Rotation ReadRotation(BitmapFrame file)
    {
        try
        {
            object? note = (file.Metadata as BitmapMetadata)?.GetQuery(JpegRotation);
            if (note is ushort and 3) return Rotation.Rotate180;
            if (note is ushort and 6) return Rotation.Rotate90;
            if (note is ushort and 8) return Rotation.Rotate270;
        }
        catch (Exception) // only JPEG files have this note, and it can be damaged too
        {
        }
        return Rotation.Rotate0;
    }
}
